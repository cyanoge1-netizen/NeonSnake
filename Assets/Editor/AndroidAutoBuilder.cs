using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class AndroidAutoBuilder
{
    public static void BuildApk()
    {
        RunAndroidBuild(false);
    }

    public static void BuildAab()
    {
        RunAndroidBuild(true);
    }

    private static void ConfigureAndroidToolchains()
    {
        string sdk = Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT")
            ?? Environment.GetEnvironmentVariable("ANDROID_HOME")
            ?? "/opt/unity/Editor/Data/PlaybackEngines/AndroidPlayer/SDK";
        if (Directory.Exists(sdk))
            EditorPrefs.SetString("AndroidSdkRoot", sdk);

        string ndk = Environment.GetEnvironmentVariable("ANDROID_NDK_HOME")
            ?? Environment.GetEnvironmentVariable("ANDROID_NDK_ROOT")
            ?? "/opt/unity/Editor/Data/PlaybackEngines/AndroidPlayer/NDK";
        if (Directory.Exists(ndk))
            EditorPrefs.SetString("AndroidNdkRoot", ndk);

        string jdk = Environment.GetEnvironmentVariable("JAVA_HOME")
            ?? "/opt/unity/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK";
        if (Directory.Exists(jdk))
            EditorPrefs.SetString("JdkPath", jdk);

        Debug.Log($"[AndroidAutoBuilder] Toolchains -> SDK={sdk}, NDK={ndk}, JDK={jdk}");
    }

    private static void RunAndroidBuild(bool appBundle)
    {
        ConfigureAndroidToolchains();

        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
            throw new Exception("No enabled scenes found in EditorBuildSettings.asset!");

        EditorUserBuildSettings.buildAppBundle = appBundle;
        PlayerSettings.Android.useCustomKeystore = false;
        PlayerSettings.Android.optimizedFramePacing = false;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.agystudio.neonsnake");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

        string outDir = "build/Android";
        Directory.CreateDirectory(outDir);
        string outFile = Path.Combine(outDir, appBundle ? "game-release.aab" : "game-arm64.apk");

        var opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outFile,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(opts);
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception($"Android build failed: {report.summary.result} ({report.summary.totalErrors} errors)");

        Debug.Log($"[AndroidAutoBuilder] Build succeeded -> {outFile} ({report.summary.totalSize} bytes)");
    }
}
