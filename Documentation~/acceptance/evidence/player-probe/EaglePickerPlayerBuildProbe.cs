using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class EaglePickerPlayerBuildProbe
{
    private const string OutputDirectory = @"Q:\Products\DeepSeedWorkStatesion\UnityFieldTest\PlayerProbeBuild";
    private const string ResultPath = @"Q:\Products\DeepSeedWorkStatesion\UnityFieldTest\player-probe-build-result.txt";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    public static void Build()
    {
        try
        {
            Directory.CreateDirectory(OutputDirectory);
            string executablePath = Path.Combine(OutputDirectory, "EaglePickerPlayerProbe.exe");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = executablePath,
                options = BuildOptions.None,
                target = BuildTarget.StandaloneWindows64
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            string result = "result=" + summary.result +
                            " errors=" + summary.totalErrors +
                            " warnings=" + summary.totalWarnings +
                            " sizeBytes=" + (ulong)summary.totalSize +
                            " timeSeconds=" + summary.totalTime.TotalSeconds +
                            " output=" + summary.outputPath;
            File.WriteAllText(ResultPath, result);
            Debug.Log("EAGLE_PLAYER_BUILD " + result);
            if (summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
        catch (Exception exception)
        {
            File.WriteAllText(ResultPath, "EXCEPTION " + exception);
            Debug.LogException(exception);
            EditorApplication.Exit(2);
        }
    }
}
