using System;
using System.IO;
using UnityEditor.Android;
using UnityEngine;

/// <summary>
/// 打包 Android 时把麦克风权限写进生成的 AndroidManifest.xml。
///
/// 为什么需要：Android 上「录音」属于危险权限，只有清单里声明了 RECORD_AUDIO，
/// 运行时 Permission.RequestUserPermission(Microphone) 才会弹系统授权框；没声明的话会直接被拒绝，
/// 头显上语音输入永远走到「未获得麦克风权限」。工程里原本没有任何 AndroidManifest.xml
/// （PICO SDK 也不带），BuildAndroid.cs 只设置了 forceInternetPermission（只加 INTERNET）。
///
/// 这里挂在 Gradle 工程生成之后的回调上，不管 Player Settings 里有没有勾 "Custom Main Manifest" 都生效，
/// 也不需要手改 ProjectSettings。任何异常都只记日志、不阻断构建。
/// </summary>
public class AndroidBuildPermissions : IPostGenerateGradleAndroidProject
{
    public int callbackOrder { get { return 0; } }

    private static readonly string[] Permissions =
    {
        "android.permission.RECORD_AUDIO",
        "android.permission.MODIFY_AUDIO_SETTINGS",
    };

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        try
        {
            string root = FindGradleRoot(path);
            if (string.IsNullOrEmpty(root))
            {
                Debug.LogWarning("[AndroidBuildPermissions] 未找到 Gradle 工程目录，跳过权限注入: " + path);
                return;
            }
            Inject(Path.Combine(root, "launcher", "src", "main", "AndroidManifest.xml"));
            Inject(Path.Combine(root, "unityLibrary", "src", "main", "AndroidManifest.xml"));
        }
        catch (Exception e)
        {
            Debug.LogWarning("[AndroidBuildPermissions] 注入权限失败（构建继续）: " + e.Message);
        }
    }

    private static string FindGradleRoot(string path)
    {
        string dir = (path ?? string.Empty).TrimEnd('/', '\\');
        for (int i = 0; i < 3 && !string.IsNullOrEmpty(dir); i++)
        {
            if (File.Exists(Path.Combine(dir, "launcher", "src", "main", "AndroidManifest.xml")) ||
                File.Exists(Path.Combine(dir, "unityLibrary", "src", "main", "AndroidManifest.xml")))
                return dir;
            string parent = Path.GetDirectoryName(dir);
            if (string.IsNullOrEmpty(parent) || parent == dir) break;
            dir = parent;
        }
        return null;
    }

    private static void Inject(string manifestPath)
    {
        if (!File.Exists(manifestPath)) return;
        string xml = File.ReadAllText(manifestPath);
        string additions = string.Empty;
        for (int i = 0; i < Permissions.Length; i++)
        {
            if (xml.IndexOf(Permissions[i], StringComparison.Ordinal) >= 0) continue;
            additions += "    <uses-permission android:name=\"" + Permissions[i] + "\" />\n";
        }
        if (additions.Length == 0)
        {
            Debug.Log("[AndroidBuildPermissions] 清单已包含麦克风权限: " + manifestPath);
            return;
        }
        int idx = xml.LastIndexOf("</manifest>", StringComparison.Ordinal);
        if (idx < 0)
        {
            Debug.LogWarning("[AndroidBuildPermissions] 清单缺少 </manifest>，未写入: " + manifestPath);
            return;
        }
        File.WriteAllText(manifestPath, xml.Insert(idx, additions));
        Debug.Log("[AndroidBuildPermissions] 已写入麦克风权限: " + manifestPath);
    }
}
