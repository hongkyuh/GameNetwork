using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class BuildWindows
{
    [MenuItem("Build/Windows client")]
    public static void Build()
    {
        var output = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../../Build/Client/AnimalFighter.exe"));
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/Main.unity" }, output, BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("Windows build: " + report.summary.result);
    }
}
