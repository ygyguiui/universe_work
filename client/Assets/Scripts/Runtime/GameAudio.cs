using System;
using UnityEngine;

namespace Starforge
{
    /// <summary>All sound is synthesized at runtime so the demo has tactile feedback without external audio assets.</summary>
    public class GameAudio : MonoBehaviour
    {
        private const int Rate = 44100;
        private AudioSource ambient;
        private AudioSource sfx;
        private AudioClip studioAmbient, marketAmbient;
        private AudioClip click, select, install, error, portal, powerOn, bootChime, success;
        private AudioClip leverClick, latchClick, screwRatchet;
        private string currentAmbient;

        public static GameAudio Create(Transform parent)
        {
            var go = new GameObject("Game Audio // Runtime Synth");
            go.transform.SetParent(parent, false);
            return go.AddComponent<GameAudio>();
        }

        private void Awake()
        {
            ambient = gameObject.AddComponent<AudioSource>();
            ambient.loop = true;
            ambient.playOnAwake = false;
            ambient.spatialBlend = 0f;
            ambient.volume = 0.11f;
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.loop = false;
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            sfx.volume = 0.62f;
            click = Make("ui_click", 0.055f, t => Mathf.Sin(2f * Mathf.PI * 790f * t) * Mathf.Exp(-t * 75f) * 0.55f + Mathf.Sin(2f * Mathf.PI * 1480f * t) * Mathf.Exp(-t * 90f) * 0.18f);
            select = Make("ui_select", 0.28f, t => (Mathf.Sin(2f * Mathf.PI * (t < 0.08f ? 660f : 990f) * t) * 0.42f + Mathf.Sin(2f * Mathf.PI * (t < 0.08f ? 1320f : 1980f) * t) * 0.10f) * Mathf.Exp(-t * 10f) * Env(t, 0.28f, 0.04f));
            install = Make("part_install", 0.36f, t =>
            {
                float thud = Mathf.Sin(2f * Mathf.PI * 92f * t) * Mathf.Exp(-t * 24f) * 0.85f;
                float sweep = Mathf.Sin(2f * Mathf.PI * (t * 900f + 26000f * t * t) * t) * Mathf.Exp(-t * 12f) * 0.22f;
                float latches = (t > 0.13f && t < 0.17f) ? Mathf.Sin(2f * Mathf.PI * 1900f * t) * 0.25f * Mathf.Exp(-(t - 0.13f) * 70f) : 0f;
                return (thud + sweep + latches) * Env(t, 0.36f, 0.02f);
            });
            error = Make("ui_error", 0.32f, t =>
            {
                float phase = t < 0.15f ? 185f : 135f;
                float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * phase * t)) * 0.14f + Mathf.Sin(2f * Mathf.PI * phase * t) * 0.17f;
                return sq * Env(t, 0.32f, 0.02f) * (t < 0.15f || t > 0.17f ? 1f : 0.35f);
            });
            portal = Make("portal_whoosh", 0.92f, t =>
            {
                float p = t / 0.92f;
                float f = Mathf.Lerp(110f, 720f, p * p) + Mathf.Sin(2f * Mathf.PI * 6f * t) * 30f;
                float tone = Mathf.Sin(2f * Mathf.PI * f * t) * 0.30f + Mathf.Sin(2f * Mathf.PI * f * 1.5f * t) * 0.11f;
                float air = Mathf.PerlinNoise(t * 16f, 3.1f) * 0.24f - 0.12f;
                return (tone + air) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(p)) * Env(t, 0.92f, 0.10f);
            });
            powerOn = Make("power_on", 1.25f, t =>
            {
                float click = t < 0.04f ? Mathf.Sin(2f * Mathf.PI * 1100f * t) * Mathf.Exp(-t * 90f) * 0.75f : 0f;
                float f = Mathf.Lerp(48f, 118f, Mathf.Clamp01(t / 0.9f));
                float hum = Mathf.Sin(2f * Mathf.PI * f * t) * 0.32f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.10f;
                float rise = Mathf.Clamp01(t / 0.55f) * Mathf.Exp(-Mathf.Max(0f, t - 0.72f) * 3.5f);
                float fan = Mathf.PerlinNoise(t * 18f, 11.2f) * 0.09f * rise;
                return (click + hum * rise + fan) * Env(t, 1.25f, 0.18f);
            });
            bootChime = Make("boot_chime", 1.9f, t =>
            {
                float[] freqs = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.51f };
                float sum = 0f;
                for (int i = 0; i < freqs.Length; i++)
                {
                    float start = i * 0.12f;
                    if (t >= start)
                    {
                        float lt = t - start;
                        sum += Mathf.Sin(2f * Mathf.PI * freqs[i] * lt) * Mathf.Exp(-lt * (i == 4 ? 2.6f : 4.1f)) * (i == 4 ? 0.42f : 0.34f);
                    }
                }
                float sub = Mathf.Sin(2f * Mathf.PI * 130.81f * t) * Mathf.Exp(-t * 2.2f) * 0.16f;
                return (sum + sub) * Env(t, 1.9f, 0.16f);
            });
            success = Make("part_selected_success", 0.5f, t => Mathf.Sin(2f * Mathf.PI * (t < 0.12f ? 659.25f : 987.77f) * t) * Mathf.Exp(-t * 7.5f) * 0.32f * Env(t, 0.5f, 0.06f));
            // Hands-on sub-action foley: sprung steel lever, plastic latch, screwdriver ratchet.
            leverClick = Make("cpu_lever", 0.34f, t =>
            {
                float snap = Mathf.Sin(2f * Mathf.PI * 1320f * t) * Mathf.Exp(-t * 95f) * 0.55f;
                float steel = Mathf.Sin(2f * Mathf.PI * 410f * t) * Mathf.Exp(-t * 22f) * 0.42f + Mathf.Sin(2f * Mathf.PI * 1230f * t) * Mathf.Exp(-t * 26f) * 0.16f;
                float scrape = (t > 0.02f && t < 0.16f) ? Mathf.Sin(2f * Mathf.PI * (240f + 500f * t) * t) * 0.12f * Mathf.Exp(-(t - 0.02f) * 22f) : 0f;
                return (snap + steel + scrape) * Env(t, 0.34f, 0.012f);
            });
            latchClick = Make("slot_latch", 0.20f, t =>
            {
                float tick = Mathf.Sin(2f * Mathf.PI * 2100f * t) * Mathf.Exp(-t * 120f) * 0.48f;
                float body = Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 55f) * 0.34f;
                float second = t > 0.055f ? Mathf.Sin(2f * Mathf.PI * 1780f * (t - 0.055f)) * Mathf.Exp(-(t - 0.055f) * 130f) * 0.30f : 0f;
                return (tick + body + second) * Env(t, 0.20f, 0.010f);
            });
            screwRatchet = Make("screw_ratchet", 0.44f, t =>
            {
                float sum = 0f;
                for (int k = 0; k < 6; k++)
                {
                    float start = k * 0.062f;
                    if (t < start) continue;
                    float lt = t - start;
                    sum += Mathf.Sin(2f * Mathf.PI * (1450f + k * 40f) * lt) * Mathf.Exp(-lt * 150f) * 0.36f;
                    sum += Mathf.Sin(2f * Mathf.PI * 360f * lt) * Mathf.Exp(-lt * 60f) * 0.22f;
                }
                return sum * Env(t, 0.44f, 0.010f);
            });
            studioAmbient = MakeLoop("ambient_studio", 8f, t =>
            {
                float lfo = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * t / 8f);
                float drone = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.16f + Mathf.Sin(2f * Mathf.PI * 82.5f * t) * 0.08f + Mathf.Sin(2f * Mathf.PI * 110f * t + 0.4f * Mathf.Sin(2f * Mathf.PI * t / 4f)) * 0.045f;
                float air = Mathf.Sin(2f * Mathf.PI * 440f * t + 0.6f * Mathf.Sin(2f * Mathf.PI * t / 8f)) * 0.010f;
                return drone * lfo + air;
            });
            marketAmbient = MakeLoop("ambient_market", 8f, t =>
            {
                float lfo = 0.74f + 0.26f * Mathf.Sin(2f * Mathf.PI * t / 8f + 1.1f);
                float drone = Mathf.Sin(2f * Mathf.PI * 65.41f * t) * 0.15f + Mathf.Sin(2f * Mathf.PI * 98.0f * t) * 0.07f + Mathf.Sin(2f * Mathf.PI * 196f * t + 0.5f * Mathf.Sin(2f * Mathf.PI * t / 2f)) * 0.026f;
                float shimmer = Mathf.Sin(2f * Mathf.PI * 329.63f * t) * 0.022f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 2f * t)) + Mathf.Sin(2f * Mathf.PI * 440f * t + 1.4f) * 0.010f;
                return drone * lfo + shimmer;
            });
        }

        private static float Env(float t, float duration, float attack)
        {
            if (t < 0f || t > duration) return 0f;
            float a = Mathf.Clamp01(t / Mathf.Max(0.001f, attack));
            float r = Mathf.Clamp01((duration - t) / Mathf.Min(0.08f, duration * 0.35f));
            return a * r;
        }

        private static AudioClip Make(string name, float duration, Func<float, float> fn)
        {
            int count = Mathf.CeilToInt(Rate * duration);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                data[i] = Mathf.Clamp(fn(t), -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeLoop(string name, float duration, Func<float, float> fn)
        {
            int count = Mathf.CeilToInt(Rate * duration);
            var data = new float[count];
            float peak = 0.001f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                data[i] = fn(t);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            // Leave the loop nearly periodic and softly faded at the seam.
            int fade = Rate / 20;
            for (int i = 0; i < count; i++)
            {
                float s = Mathf.Min(1f, i / (float)fade) * Mathf.Min(1f, (count - 1 - i) / (float)fade);
                data[i] = (data[i] / peak) * 0.36f * s;
            }
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void SetRoom(string room)
        {
            if (currentAmbient == room) return;
            currentAmbient = room;
            ambient.clip = room == "market" ? marketAmbient : studioAmbient;
            ambient.volume = room == "market" ? 0.12f : 0.10f;
            ambient.Play();
        }

        public void Click() { Play(click, 0.55f); }
        public void Select() { Play(select, 0.72f); }
        public void Install() { Play(install, 0.86f); }
        public void Error() { Play(error, 0.72f); }
        public void Portal() { Play(portal, 0.85f); }
        public void PowerOn() { Play(powerOn, 0.86f); }
        public void BootChime() { Play(bootChime, 0.74f); }
        public void Success() { Play(success, 0.78f); }
        public void Lever() { Play(leverClick, 0.74f); }
        public void Latch() { Play(latchClick, 0.68f); }
        public void Screw() { Play(screwRatchet, 0.66f); }

        private void Play(AudioClip clip, float volume)
        {
            if (sfx != null && clip != null) sfx.PlayOneShot(clip, volume);
        }
    }
}
