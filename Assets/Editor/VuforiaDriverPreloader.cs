#if UNITY_EDITOR_WIN
using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Fixes "DRIVER CONFIG LOAD ERROR / Vuforia driver library load error" in Play Mode.
/// Vuforia opens UnityDriver.dll by bare name, which only works if the Editor process
/// already has it loaded. Unity 6.6 sometimes only loads it in the asset-import worker,
/// so we load the drivers into the Editor by full path on every editor load / play.
/// </summary>
[InitializeOnLoad]
static class VuforiaDriverPreloader
{
    const string PackageName = "com.ptc.vuforia.engine";
    static readonly string[] Drivers = { "UnityDriver.dll", "FileDriver.dll" };

    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr LoadLibraryW(string path);

    static VuforiaDriverPreloader()
    {
        Preload();
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.ExitingEditMode) Preload();
        };
    }

    static void Preload()
    {
        var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/" + PackageName);
        if (pkg == null) return;

        var dir = Path.Combine(pkg.resolvedPath, "Vuforia", "Plugins", "Windows", "x64");
        foreach (var name in Drivers)
        {
            var path = Path.Combine(dir, name);
            if (!File.Exists(path)) continue;
            if (LoadLibraryW(path) == IntPtr.Zero)
                Debug.LogWarning($"[VuforiaDriverPreloader] Could not load {path} (Win32 error {Marshal.GetLastWin32Error()})");
        }
    }
}
#endif
