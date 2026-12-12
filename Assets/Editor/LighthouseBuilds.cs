using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

public static class LighthouseBuilds
{
    private const string Scene = "Assets/Scenes/LighthouseDefense.unity";

    [MenuItem("Tools/Fener Nöbeti/Build Listen")]
    public static void Listen()
    {
        Build("Builds/listen/FenerNobeti.exe", Array.Empty<string>(), BuildOptions.Development);
    }

    [MenuItem("Tools/Fener Nöbeti/Build Dedicated")]
    public static void Dedicated()
    {
        Build("Builds/dedicated/server/FenerNobetiServer.exe", new[] { "LIGHTHOUSE_DEDICATED_SERVER" },
            BuildOptions.None);
        DedicatedClient();
    }

    public static void DedicatedClient()
    {
        Build("Builds/dedicated/client/FenerNobeti.exe", new[] { "LIGHTHOUSE_DEDICATED_CLIENT" },
            BuildOptions.Development);
    }

    public static void All()
    {
        Listen();
        Dedicated();
    }

    public static void Clients()
    {
        Listen();
        DedicatedClient();
    }

    private static void Build(string output, string[] defines, BuildOptions options)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { Scene },
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            subtarget = (int)StandaloneBuildSubtarget.Player,
            extraScriptingDefines = defines,
            options = options
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"{output}: {report.summary.result}");
    }
}
