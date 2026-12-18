using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Android (PICO Neo3) 一键构建入口。
/// 批处理：Unity.exe -batchmode -quit -buildTarget Android -executeMethod BuildAndroid.Build
/// 菜单：BuildItVR/构建 Android APK (PICO Neo3)
/// </summary>
public static class BuildAndroid
{
    private const string PackageName = "com.universe_work.client";
    private const string ApkName = "BuildItVR.apk";

    private static readonly string[] Scenes =
    {
        "Assets/Scenes/SampleScene.unity",
    };

    [MenuItem("BuildItVR/构建 Android APK (PICO Neo3)")]
    public static void Build()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string outDir = Path.GetFullPath(Path.Combine(projectRoot, "..", "dist", "android"));
        Directory.CreateDirectory(outDir);
        string apkPath = Path.Combine(outDir, ApkName);

        // 与 PRD §8.3 验收清单保持一致；每项都是 PICO 真机能否启动的硬条件
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, PackageName);
        PlayerSettings.Android.forceInternetPermission = true;

        // 签名：有发布 keystore 就用发布签名，否则退回 Unity 默认 debug 签名（仅演示包）
        string ksPath = Environment.GetEnvironmentVariable("BUILDIT_KEYSTORE");
        string ksPass = Environment.GetEnvironmentVariable("BUILDIT_KEYSTORE_PASS");
        string ksAlias = Environment.GetEnvironmentVariable("BUILDIT_KEYSTORE_ALIAS");
        string ksAliasPass = Environment.GetEnvironmentVariable("BUILDIT_KEYSTORE_ALIAS_PASS");
        if (!string.IsNullOrEmpty(ksPath) && File.Exists(ksPath))
        {
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = ksPath;
            PlayerSettings.Android.keystorePass = ksPass ?? "";
            PlayerSettings.Android.keyaliasName = ksAlias ?? "buildit";
            PlayerSettings.Android.keyaliasPass = ksAliasPass ?? "";
        }
        else
        {
            PlayerSettings.Android.useCustomKeystore = false;
            Debug.LogWarning("[BuildAndroid] 未设置 BUILDIT_KEYSTORE，使用 debug 签名，仅用于演示，不可上架");
        }

        var options = new BuildPlayerOptions
        {
            scenes = Scenes,
            locationPathName = apkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary s = report.summary;
        string msg = "result=" + s.result +
                     " errors=" + s.totalErrors +
                     " warnings=" + s.totalWarnings +
                     " size=" + s.totalSize +
                     " time=" + s.totalTime;
        File.WriteAllText(Path.Combine(outDir, "build-android-result.txt"), msg);
        Debug.Log("[BuildAndroid] " + msg);
        EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
    }
}
