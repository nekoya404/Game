using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using SystemProcess = System.Diagnostics.Process;
using SystemProcessStartInfo = System.Diagnostics.ProcessStartInfo;

/// <summary>
/// Build script for multiplayer testing.
/// Run from the Unity Editor top menu under "Build Script".
///
/// [2Player(Mac)]     : Build for macOS then auto-launch 2 instances
/// [2Player(Windows)] : Build for Windows 64-bit (run manually on Windows)
/// </summary>
public static class BuildScript
{
    /// <summary>List of scenes to include in the build</summary>
    private static readonly string[] Scenes = { "Assets/Scenes/SampleScene.unity" };

    /// <summary>Build output root path (Builds/ folder relative to project root)</summary>
    private static string BuildRoot => Path.Combine(Directory.GetCurrentDirectory(), "Builds");

    // ─────────────────────────────────────────────
    // Mac Build
    // ─────────────────────────────────────────────

    [MenuItem("Build Script/2Player(Mac)")]
    public static void Build2PlayerMac()
    {
        string buildPath = Path.Combine(BuildRoot, "Mac", "Game.app");

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = Scenes,
            locationPathName = buildPath,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None
        };

        ApplyWindowSettings();
        Debug.Log($"[Build] macOS build started → {buildPath}");

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[Build] macOS build succeeded! Total size: {summary.totalSize / 1024 / 1024} MB");

            // Launch two instances of the same app for multiplayer testing
            LaunchMacApp(buildPath);
            LaunchMacApp(buildPath);
        }
        else
        {
            Debug.LogError($"[Build] macOS build failed: {summary.result}");
        }
    }

    // ─────────────────────────────────────────────
    // Windows Build
    // ─────────────────────────────────────────────

    [MenuItem("Build Script/2Player(Windows)")]
    public static void Build2PlayerWindows()
    {
        string buildPath = Path.Combine(BuildRoot, "Windows", "Game.exe");

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = Scenes,
            locationPathName = buildPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        ApplyWindowSettings();
        Debug.Log($"[Build] Windows build started → {buildPath}");

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[Build] Windows build succeeded! Total size: {summary.totalSize / 1024 / 1024} MB");
            Debug.Log($"[Build] Build location: {buildPath}");
            Debug.Log("[Build] Please launch 2 instances manually on Windows.");

            // Open the build folder in Finder for convenience
            OpenInFinder(Path.GetDirectoryName(buildPath));
        }
        else
        {
            Debug.LogError($"[Build] Windows build failed: {summary.result}");
        }
    }

    // ─────────────────────────────────────────────
    // Helper Methods
    // ─────────────────────────────────────────────

    /// <summary>
    /// Applies window size and fullscreen mode to PlayerSettings before build.
    /// Built app runs in windowed mode at 600x600 by default.
    /// </summary>
    private static void ApplyWindowSettings()
    {
        const int windowWidth = 600;
        const int windowHeight = 600;

        PlayerSettings.defaultScreenWidth = windowWidth;
        PlayerSettings.defaultScreenHeight = windowHeight;
        // Disable fullscreen → run in windowed mode
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;

        Debug.Log($"[Build] Window size set: {windowWidth}×{windowHeight}, windowed mode");
    }


    /// <summary>
    /// Launches an app as a new instance (-n) on macOS.
    /// Allows multiple launches of the same .app, suitable for multiplayer testing.
    /// </summary>
    private static void LaunchMacApp(string appPath)
    {
        SystemProcess.Start(new SystemProcessStartInfo
        {
            FileName = "open",
            // -n : Force open a new instance even if already running
            Arguments = $"-n \"{appPath}\"",
            UseShellExecute = false
        });
    }

    /// <summary>
    /// Opens the specified path in macOS Finder.
    /// </summary>
    private static void OpenInFinder(string path)
    {
        if (Directory.Exists(path))
        {
            SystemProcess.Start(new SystemProcessStartInfo
            {
                FileName = "open",
                Arguments = $"\"{path}\"",
                UseShellExecute = false
            });
        }
    }
}
