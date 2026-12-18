using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

public static class IronWindowsBuild
{
    [MenuItem("Iron Seraph/Build Windows PC VR")]
    public static void Build()
    {
        const BuildTarget target = BuildTarget.StandaloneWindows64;
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            throw new InvalidOperationException("Windows player support is missing");

        ConfigureIronSeraphOpenXr.Run();
        FuturiftAndVestAudit.Run();
        VrCockpitAudit.Run();
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
        PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
        var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        if (scenes.Length == 0 || !scenes[0].EndsWith("/MainMenu.unity"))
            throw new InvalidOperationException("Missing main menu build scene");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            target = target,
            scenes = scenes,
            locationPathName = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Build", "Iron Seraph.exe"),
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Windows build: " + report.summary.result);
        AssetDatabase.SaveAssets();
        Debug.Log("IRON SERAPH WINDOWS BUILD PASSED");
    }
}
