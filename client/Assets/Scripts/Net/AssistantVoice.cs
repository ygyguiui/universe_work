using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace Starforge
{
    /// <summary>
    /// Optional voice I/O for the AI coach. Output: assistant replies are posted to GET /api/v1/assistant/speak
    /// (backend renders WAV with the Windows zh-CN SAPI voice) and played through a local AudioSource.
    /// Input: the microphone is recorded at 16 kHz mono, trimmed and uploaded to POST /api/v1/assistant/transcribe
    /// (backend faster-whisper) before the recognised text is submitted as a normal question.
    /// Every failure degrades silently to the existing text flow.
    /// </summary>
    public class AssistantVoice : MonoBehaviour
    {
        private const string VoiceOutputPref = "starforge.assistant.voice_out";
        private const int SampleRate = 16000;
        private const int MaxRecordSeconds = 10;
        private const float MinRecordSeconds = 0.35f;
        private const float TtsTimeoutSeconds = 8f;
        private const float AsrTimeoutSeconds = 45f;
        private const int ClipCacheCap = 24;
        private const int MaxSpeechChars = 220;
        private const float SpeechThreshold = 0.012f;
        /// <summary>Raw capture peak below which the clip is treated as "mic is deaf". Weak built-in mics (Realtek at
        /// full Windows volume can record speech around -35 dBFS = 0.018 peak) still transcribe fine after
        /// NormalizeSegment, so only near-silence is rejected here.</summary>
        private const float SilenceGate = 0.006f;

        private class TranscribeReply
        {
            public string text;
            public string language;
            public int durationMs;
            public string error;
            public string detail;
        }

        private CyberForgeApp app;
        private GameUI ui;
        private AudioSource source;
        private bool voiceOut;
        private bool recording;
        private bool transcribing;
        private bool micStarting;
        /// <summary>True when this voice session runs outside the modal chat and uses the compact bubble beside Miibot.</summary>
        private bool bubbleFlow;
        private string micDevice;
        private AudioClip recordClip;
        private float recordStart;
        private Coroutine speakRoutine;
        private int speakGeneration;
        private readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();
        private readonly List<string> clipOrder = new List<string>();

        public bool VoiceOutputEnabled { get { return voiceOut; } }
        public bool IsRecording { get { return recording; } }
        public bool IsTranscribing { get { return transcribing; } }
        public bool IsSpeaking { get { return source != null && source.isPlaying; } }
        public AudioClip CurrentClip { get { return source != null ? source.clip : null; } }

        public void Initialize(CyberForgeApp application, GameUI gameUI)
        {
            app = application;
            ui = gameUI;
            voiceOut = PlayerPrefs.GetInt(VoiceOutputPref, 1) == 1;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = 0.92f;
            source.ignoreListenerPause = true;
            Debug.Log("[Voice] 初始化完成: 朗读开关=" + voiceOut + " 后端=" + ServerConfig.BaseUrl);
            PushUi();
        }

        private void OnDisable()
        {
            CancelAll();
        }

        private void Update()
        {
            if (recording)
            {
                if (app == null || (!app.ChatOpen && !bubbleFlow))
                {
                    CancelRecording();
                    return;
                }
                if (Time.unscaledTime - recordStart >= MaxRecordSeconds) StopRecordingAndTranscribe();
            }
        }

        // ── Voice output (TTS playback) ───────────────────────────────────────

        public void ToggleVoiceOutput()
        {
            voiceOut = !voiceOut;
            PlayerPrefs.SetInt(VoiceOutputPref, voiceOut ? 1 : 0);
            PlayerPrefs.Save();
            if (!voiceOut) StopSpeaking();
            PushUi();
            Flash(voiceOut ? "语音播报已开启，助教回答会自动朗读" : "语音播报已关闭", 2.0f);
        }

        /// <summary>Speak an assistant reply / explanation. Skips silently when disabled or offline.</summary>
        public void Speak(string raw)
        {
            if (!voiceOut || string.IsNullOrEmpty(raw) || !isActiveAndEnabled)
            {
                if (!voiceOut) Debug.Log("[Voice] 朗读开关为关，跳过播报");
                return;
            }
            string text = NormalizeSpeech(raw);
            if (text.Length == 0) return;
            if (text.Length > MaxSpeechChars) text = text.Substring(0, MaxSpeechChars);
            StopSpeakingInternal(false);
            speakRoutine = StartCoroutine(SpeakRoutine(text));
        }

        public void StopSpeaking()
        {
            StopSpeakingInternal(true);
        }

        private void StopSpeakingInternal(bool stopAudio)
        {
            speakGeneration++;
            if (speakRoutine != null)
            {
                StopCoroutine(speakRoutine);
                speakRoutine = null;
            }
            if (stopAudio && source != null && source.isPlaying) source.Stop();
        }

        private IEnumerator SpeakRoutine(string text)
        {
            int gen = ++speakGeneration;
            AudioClip cached;
            if (clipCache.TryGetValue(text, out cached) && cached != null)
            {
                PlayClip(cached);
                yield break;
            }
            string url = ServerConfig.BaseUrl + ApiRoutes.Speak + "?text=" + UnityWebRequest.EscapeURL(text);
            // Download the raw WAV and decode it ourselves. UnityWebRequestMultimedia.GetAudioClip hands back a
            // streaming clip on Android whose loadState is still Unloaded/Loading when the request finishes, so the
            // old "loadState == Loaded" gate silently destroyed every TTS reply on the PICO build (the editor was
            // fast enough to pass). The backend voice (Windows SAPI, Microsoft Huihui) emits plain 16 kHz/22 kHz
            // mono 16-bit PCM, which DecodeWav turns straight into a fully loaded AudioClip.
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.CeilToInt(TtsTimeoutSeconds);
                string token = ServerConfig.AuthToken;
                if (!string.IsNullOrEmpty(token)) req.SetRequestHeader("Authorization", "Bearer " + token);
                yield return req.SendWebRequest();
                if (gen != speakGeneration) yield break;
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[Voice] 朗读请求失败: http=" + req.responseCode + " err=" + req.error + " url=" + ServerConfig.BaseUrl);
                }
                else
                {
                    byte[] wav = req.downloadHandler.data;
                    AudioClip clip = DecodeWav(wav, "tts");
                    if (clip != null)
                    {
                        CacheClip(text, clip);
                        if (gen == speakGeneration) PlayClip(clip);
                    }
                    else
                    {
                        Debug.LogWarning("[Voice] 朗读音频解码失败: bytes=" + (wav != null ? wav.Length : 0) +
                                         " head=" + DescribeBytes(wav, 12));
                    }
                }
            }
            if (gen == speakGeneration) speakRoutine = null;
        }

        private void PlayClip(AudioClip clip)
        {
            if (source == null || clip == null) return;
            source.Stop();
            source.clip = clip;
            source.Play();
            Debug.Log("[Voice] 开始朗读: 时长=" + clip.length.ToString("0.00") + "s 声道=" + clip.channels +
                      " 采样率=" + clip.frequency + " isPlaying=" + source.isPlaying + " vol=" + source.volume +
                      " mute=" + AudioListener.pause + "/" + AudioListener.volume);
        }

        /// <summary>
        /// Minimal RIFF/WAVE decoder: PCM 8/16/24/32-bit, any channel count, finds the fmt/data chunks even when
        /// extra chunks (LIST, fact, bext) sit in front of the samples. Returns a fully loaded AudioClip or null.
        /// </summary>
        private static AudioClip DecodeWav(byte[] wav, string clipName)
        {
            if (wav == null || wav.Length < 44) return null;
            if (!(wav[0] == 'R' && wav[1] == 'I' && wav[2] == 'F' && wav[3] == 'F')) return null;
            if (!(wav[8] == 'W' && wav[9] == 'A' && wav[10] == 'V' && wav[11] == 'E')) return null;
            int pos = 12;
            int format = 0, channels = 0, rate = 0, bits = 0, dataOffset = -1, dataLength = 0;
            while (pos + 8 <= wav.Length)
            {
                int size = BitConverter.ToInt32(wav, pos + 4);
                int body = pos + 8;
                if (wav[pos] == 'f' && wav[pos + 1] == 'm' && wav[pos + 2] == 't' && wav[pos + 3] == ' ' && body + 16 <= wav.Length)
                {
                    format = BitConverter.ToUInt16(wav, body);
                    channels = BitConverter.ToUInt16(wav, body + 2);
                    rate = BitConverter.ToInt32(wav, body + 4);
                    bits = BitConverter.ToUInt16(wav, body + 14);
                    // WAVE_FORMAT_EXTENSIBLE: the real format code lives at offset 24 of the fmt chunk.
                    if (format == 0xFFFE && size >= 26 && body + 26 <= wav.Length) format = BitConverter.ToUInt16(wav, body + 24);
                }
                else if (wav[pos] == 'd' && wav[pos + 1] == 'a' && wav[pos + 2] == 't' && wav[pos + 3] == 'a')
                {
                    dataOffset = body;
                    dataLength = size <= 0 || size > wav.Length - body ? wav.Length - body : size;
                    break;
                }
                if (size < 0) break;
                pos = body + size + (size & 1);
            }
            if (format != 1 || dataOffset < 0 || channels <= 0 || rate <= 0) return null;
            if (bits != 8 && bits != 16 && bits != 24 && bits != 32) return null;
            int bytesPerFrame = (bits / 8) * channels;
            int frames = dataLength / bytesPerFrame;
            if (frames <= 0) return null;
            float[] samples = new float[frames * channels];
            int p = dataOffset;
            int total = frames * channels;
            for (int i = 0; i < total; i++)
            {
                float v;
                if (bits == 16)
                {
                    v = (short)(wav[p] | (wav[p + 1] << 8)) / 32768f;
                    p += 2;
                }
                else if (bits == 8)
                {
                    v = (wav[p] - 128) / 128f;
                    p += 1;
                }
                else if (bits == 24)
                {
                    int x = wav[p] | (wav[p + 1] << 8) | (wav[p + 2] << 16);
                    if ((x & 0x800000) != 0) x |= unchecked((int)0xFF000000);
                    v = x / 8388608f;
                    p += 3;
                }
                else
                {
                    v = BitConverter.ToInt32(wav, p) / 2147483648f;
                    p += 4;
                }
                samples[i] = Mathf.Clamp(v, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(clipName, frames, channels, rate, false);
            if (clip == null) return null;
            if (!clip.SetData(samples, 0))
            {
                Destroy(clip);
                return null;
            }
            return clip;
        }

        private static string DescribeBytes(byte[] data, int count)
        {
            if (data == null) return "null";
            int n = Mathf.Min(count, data.Length);
            var sb = new System.Text.StringBuilder(n * 3);
            for (int i = 0; i < n; i++) sb.Append(data[i].ToString("X2")).Append(' ');
            return sb.ToString();
        }

        private void CacheClip(string key, AudioClip clip)
        {
            if (clipCache.TryGetValue(key, out AudioClip old) && old != null && old != clip) Destroy(old);
            else if (!clipCache.ContainsKey(key)) clipOrder.Add(key);
            clipCache[key] = clip;
            while (clipOrder.Count > ClipCacheCap)
            {
                string staleKey = clipOrder[0];
                clipOrder.RemoveAt(0);
                AudioClip stale;
                if (clipCache.TryGetValue(staleKey, out stale))
                {
                    clipCache.Remove(staleKey);
                    if (stale != null && (source == null || source.clip != stale)) Destroy(stale);
                }
            }
        }

        private static string NormalizeSpeech(string raw)
        {
            string text = raw.Replace("\r", " ").Replace("\n", " ").Replace("*", "").Trim();
            if (text.StartsWith("（离线提示）", StringComparison.Ordinal)) text = text.Substring("（离线提示）".Length);
            if (text.StartsWith("（本地诊断）", StringComparison.Ordinal)) text = text.Substring("（本地诊断）".Length);
            while (text.Contains("  ")) text = text.Replace("  ", " ");
            return text.Trim();
        }

        // ── Voice input (record → WAV → transcribe) ───────────────────────────

        /// <summary>
        /// Called by desktop V, VR right B (both outside the modal: non-modal bubble beside Miibot) and by the chat
        /// panel microphone button (inside the modal).
        /// </summary>
        public void ToggleVoiceInput()
        {
            if (app == null) return;
            bool modalChat = app.ChatOpen;
            if (!modalChat && !app.PlayerInputEnabled)
            {
                Flash("现在无法语音提问，请先回到工作台", 1.5f);
                return;
            }
            if (transcribing)
            {
                if (bubbleFlow && ui != null) ui.SetVoiceBubbleStatus("正在识别语音，请稍候…");
                else Flash("正在识别语音，请稍候…", 1.5f);
                return;
            }
            if (recording)
            {
                StopRecordingAndTranscribe();
                return;
            }
            if (micStarting)
            {
                if (bubbleFlow && ui != null) ui.SetVoiceBubbleStatus("正在请求麦克风权限…");
                else Flash("正在请求麦克风权限…", 1.5f);
                return;
            }
            bubbleFlow = !modalChat;
            if (bubbleFlow && ui != null) ui.OpenVoiceBubble("正在准备麦克风…");
            StartCoroutine(BeginRecordingRoutine());
        }

        private IEnumerator BeginRecordingRoutine()
        {
            micStarting = true;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                if (bubbleFlow && ui != null) ui.SetVoiceBubbleStatus("请在弹出的系统提示中允许使用麦克风…");
                else Flash("请在弹出的系统提示中允许使用麦克风…", 0f);
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                float waitUntil = Time.unscaledTime + 12f;
                while (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone) &&
                       Time.unscaledTime < waitUntil)
                    yield return new WaitForSecondsRealtime(0.2f);
                if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                {
                    micStarting = false;
                    ReportFailure("未获得麦克风权限，请在系统设置中开启后重试", 3.0f);
                    yield break;
                }
            }
#endif
            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                micStarting = false;
                ReportFailure("未检测到麦克风，请用快捷问题或文字输入", 3.0f);
                yield break;
            }
            micDevice = PickMicrophoneDevice(Microphone.devices);
            Debug.Log("[Voice] 录音设备列表: " + string.Join(" | ", Microphone.devices) + " → 选用: " + micDevice);
            recordClip = Microphone.Start(micDevice, false, MaxRecordSeconds, SampleRate);
            if (recordClip == null)
            {
                micStarting = false;
                ReportFailure("麦克风启动失败，请检查系统录音权限或输入设备", 3.0f);
                yield break;
            }
            recording = true;
            micStarting = false;
            recordStart = Time.unscaledTime;
            StopSpeaking();
            if (bubbleFlow && ui != null) ui.SetVoiceBubbleStatus("正在听你说话… 再按一次结束（最长 10 秒）");
            else if (ui != null) ui.ClearVoiceFlash();
            PushUi();
            yield break;
        }

        private void StopRecordingAndTranscribe()
        {
            if (!recording) return;
            recording = false;
            AudioClip clip = recordClip;
            recordClip = null;
            try { Microphone.End(micDevice); } catch (Exception) { }
            if (clip == null)
            {
                PushUi();
                return;
            }
            float elapsed = Time.unscaledTime - recordStart;
            if (elapsed < MinRecordSeconds)
            {
                Destroy(clip);
                PushUi();
                ReportFailure("说话时间太短，请再试一次", 2.5f);
                return;
            }
            float[] samples;
            int channels = Mathf.Max(1, clip.channels);
            int frames = clip.samples;
            try
            {
                samples = new float[frames * channels];
                clip.GetData(samples, 0);
            }
            catch (Exception)
            {
                Destroy(clip);
                PushUi();
                ReportFailure("读取麦克风数据失败，请重试", 2.5f);
                return;
            }
            int actualRate = clip.frequency > 0 ? clip.frequency : SampleRate;
            Destroy(clip);
            int speechEnd = FindSpeechEnd(samples, channels, frames, actualRate);
            float speechSeconds = speechEnd / (float)actualRate;
            if (speechSeconds < MinRecordSeconds)
            {
                PushUi();
                ReportFailure("没有听清，请靠近麦克风再试一次", 2.5f);
                return;
            }
            float rawPeak = PeakOf(samples, channels, speechEnd);
            if (rawPeak < SilenceGate)
            {
                // Noise-floor level input: uploading it only makes Whisper hallucinate on noise, so tell the
                // player to check the mic instead. The clip is still saved for diagnosis.
                byte[] quietWav = EncodeWav(samples, channels, actualRate, speechEnd);
                Debug.LogWarning("[Voice] 麦克风几乎没有声音: 设备=" + micDevice + " 峰值=" + rawPeak.ToString("0.0000") +
                                 " 录音=" + DumpDebugWav(quietWav));
                PushUi();
                ReportFailure("麦克风几乎没有声音，请检查系统输入设备或音量", 3.0f);
                return;
            }
            float gain = NormalizeSegment(samples, channels, speechEnd, 0.8f);
            Debug.Log("[Voice] 录音完成: 设备=" + micDevice + " 时长=" + elapsed.ToString("0.00") + "s 有效语音=" +
                      speechSeconds.ToString("0.00") + "s 峰值=" + rawPeak.ToString("0.0000") + " 增益=" + gain.ToString("0.0") +
                      " 采样率=" + actualRate + " 声道=" + channels);
            byte[] wav = EncodeWav(samples, channels, actualRate, speechEnd);
            string lastWav = DumpDebugWav(wav);
            Debug.Log("[Voice] 最近一次录音已保存: " + lastWav);
            transcribing = true;
            if (bubbleFlow && ui != null) ui.SetVoiceBubbleStatus("正在识别语音…");
            else if (ui != null) ui.ClearVoiceFlash();
            PushUi();
            StartCoroutine(TranscribeRoutine(wav, speechSeconds));
        }

        private IEnumerator TranscribeRoutine(byte[] wav, float durationSeconds)
        {
            string url = ServerConfig.BaseUrl + ApiRoutes.Transcribe + "?language=zh";
            string said = null;
            string failure = null;
            using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(wav);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "audio/wav");
                req.timeout = Mathf.CeilToInt(AsrTimeoutSeconds);
                string token = ServerConfig.AuthToken;
                if (!string.IsNullOrEmpty(token)) req.SetRequestHeader("Authorization", "Bearer " + token);
                yield return req.SendWebRequest();
                transcribing = false;
                long code = req.responseCode;
                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var reply = JsonConvert.DeserializeObject<TranscribeReply>(req.downloadHandler.text ?? "{}");
                        said = reply != null ? (reply.text ?? string.Empty).Trim() : string.Empty;
                    }
                    catch (Exception)
                    {
                        failure = "语音识别返回格式异常，请重试或用文字输入";
                    }
                    if (failure == null && string.IsNullOrEmpty(said))
                    {
                        // Keep the exact clip that the backend rejected as "no speech" so the capture side can be checked.
                        string dump = DumpDebugWav(wav);
                        Debug.LogWarning("[Voice] 识别结果为空，已把录音另存为: " + dump + "（可直接用播放器听，或发给后端排查）");
                        failure = "没有听清你说的话，请再试一次";
                    }
                }
                else if (code == 503)
                {
                    failure = "语音识别未就绪：后端缺少 faster-whisper 或模型未下载";
                }
                else if (code == 0)
                {
                    failure = "后端未连接，无法识别语音，请用文字或快捷问题";
                }
                else if (code == 401 || code == 403)
                {
                    failure = "后端开启了登录校验，请登录后再使用语音";
                }
                else
                {
                    failure = "语音识别失败（HTTP " + code + "），请重试或用文字输入";
                }
            }
            PushUi();
            if (failure != null)
            {
                ReportFailure(failure, 3.2f);
                yield break;
            }
            if (app == null) yield break;
            if (!app.ChatOpen && !bubbleFlow) yield break;
            if (bubbleFlow)
            {
                // The Ask pipeline appends the user line + answer to the speech bubble; clear the "listening" hint.
                if (ui != null) ui.SetVoiceBubbleStatus(string.Empty);
            }
            else if (ui != null)
            {
                ui.FlashVoiceStatus("识别：" + said, 2.0f);
            }
            app.SubmitAssistantQuestion(said);
        }

        /// <summary>
        /// Picks the real microphone instead of whatever the OS lists first. On Windows the capture list can start with
        /// virtual / loopback endpoints (Nahimic mirroring, NVIDIA Virtual Audio, Stereo Mix); recording those yields the
        /// game's own sound, which passes the energy check but transcribes to an empty string.
        /// </summary>
        private static string PickMicrophoneDevice(string[] devices)
        {
            if (devices == null || devices.Length == 0) return null;
            string[] virtualHints =
            {
                "stereo mix", "立体声混音", "virtual", "虚拟", "nahimic", "mirror", "loopback", "wave out", "what u hear"
            };
            for (int i = 0; i < devices.Length; i++)
            {
                string name = devices[i] ?? string.Empty;
                string lower = name.ToLowerInvariant();
                bool isVirtual = false;
                for (int h = 0; h < virtualHints.Length; h++)
                {
                    if (lower.Contains(virtualHints[h])) { isVirtual = true; break; }
                }
                if (!isVirtual) return name;
            }
            return devices[0];
        }

        private static float PeakOf(float[] samples, int channels, int frames)
        {
            float peak = 0f;
            int count = Mathf.Min(frames, samples.Length / Mathf.Max(1, channels));
            for (int f = 0; f < count; f++)
            {
                int baseIdx = f * channels;
                for (int c = 0; c < channels; c++)
                {
                    float v = Mathf.Abs(samples[baseIdx + c]);
                    if (v > peak) peak = v;
                }
            }
            return peak;
        }

        /// <summary>
        /// Scales the speech part of the clip so its peak reaches <paramref name="targetPeak"/> (capped at +24 dB).
        /// Quiet laptop / headset microphones otherwise reach Whisper as near-silence and come back as empty text.
        /// </summary>
        private static float NormalizeSegment(float[] samples, int channels, int frames, float targetPeak)
        {
            float peak = PeakOf(samples, channels, frames);
            if (peak < 0.0005f) return 1f;
            float gain = Mathf.Clamp(targetPeak / peak, 1f, 16f);
            if (gain <= 1.001f) return 1f;
            int count = Mathf.Min(frames, samples.Length / Mathf.Max(1, channels));
            for (int f = 0; f < count; f++)
            {
                int baseIdx = f * channels;
                for (int c = 0; c < channels; c++) samples[baseIdx + c] = Mathf.Clamp(samples[baseIdx + c] * gain, -1f, 1f);
            }
            return gain;
        }

        private static string DumpDebugWav(byte[] wav)
        {
            try
            {
                string path = System.IO.Path.Combine(Application.persistentDataPath, "voice_debug.wav");
                System.IO.File.WriteAllBytes(path, wav);
                return path;
            }
            catch (Exception)
            {
                return "(保存失败)";
            }
        }

        private static int FindSpeechEnd(float[] samples, int channels, int frames, int rate)
        {
            int last = -1;
            for (int f = frames - 1; f >= 0; f--)
            {
                float peak = 0f;
                int baseIdx = f * channels;
                for (int c = 0; c < channels; c++)
                {
                    float v = Mathf.Abs(samples[baseIdx + c]);
                    if (v > peak) peak = v;
                }
                if (peak > SpeechThreshold)
                {
                    last = f;
                    break;
                }
            }
            if (last < 0) return 0;
            int padded = Mathf.Min(frames - 1, last + Mathf.RoundToInt(Mathf.Max(1, rate) * 0.25f));
            return Mathf.Max(1, padded + 1);
        }

        private static byte[] EncodeWav(float[] samples, int channels, int rate, int frames)
        {
            int monoCount = frames;
            byte[] wav = new byte[44 + monoCount * 2];
            int dataBytes = monoCount * 2;
            WriteAscii(wav, 0, "RIFF");
            WriteInt(wav, 4, 36 + dataBytes);
            WriteAscii(wav, 8, "WAVE");
            WriteAscii(wav, 12, "fmt ");
            WriteInt(wav, 16, 16);
            WriteShort(wav, 20, 1);
            WriteShort(wav, 22, 1);
            WriteInt(wav, 24, rate);
            WriteInt(wav, 28, rate * 2);
            WriteShort(wav, 32, 2);
            WriteShort(wav, 34, 16);
            WriteAscii(wav, 36, "data");
            WriteInt(wav, 40, dataBytes);
            int offset = 44;
            for (int f = 0; f < monoCount; f++)
            {
                float acc = 0f;
                int baseIdx = f * channels;
                for (int c = 0; c < channels; c++) acc += samples[baseIdx + c];
                float value = Mathf.Clamp(acc / channels, -1f, 1f);
                short pcm = (short)Mathf.RoundToInt(value * 32767f);
                wav[offset++] = (byte)(pcm & 0xFF);
                wav[offset++] = (byte)((pcm >> 8) & 0xFF);
            }
            return wav;
        }

        private static void WriteAscii(byte[] buffer, int offset, string text)
        {
            for (int i = 0; i < text.Length; i++) buffer[offset + i] = (byte)text[i];
        }

        private static void WriteInt(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static void WriteShort(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        // ── Lifecycle helpers ────────────────────────────────────────────────

        public void CancelRecording()
        {
            if (!recording && recordClip == null) return;
            recording = false;
            if (recordClip != null)
            {
                try { Microphone.End(micDevice); } catch (Exception) { }
                Destroy(recordClip);
                recordClip = null;
            }
            PushUi();
        }

        /// <summary>Cancels a recording that was started from the non-modal speech bubble (used when the typed chat opens).</summary>
        public void CancelBubbleRecording()
        {
            if (!bubbleFlow) return;
            bubbleFlow = false;
            CancelRecording();
        }

        /// <summary>Stops recording/playback when the session restarts (F2).</summary>
        public void CancelAll()
        {
            bubbleFlow = false;
            CancelRecording();
            StopSpeakingInternal(true);
        }

        private void ReportFailure(string message, float seconds)
        {
            if (ui == null) return;
            if (bubbleFlow) ui.ShowVoiceBubbleError(message);
            else ui.FlashVoiceStatus(message, seconds);
        }

        private void PushUi()
        {
            if (ui != null) ui.RefreshVoiceUi(voiceOut, recording, transcribing);
        }

        private void Flash(string message, float seconds)
        {
            if (ui != null) ui.FlashVoiceStatus(message, seconds);
        }
    }
}
