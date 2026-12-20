using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace Yedan.EagleTexturePicker.Tests
{
    /// <summary>
    /// Opt-in real-Unity microbenchmark for the workbench's 4 Hz idle
    /// material-channel fingerprint poll. The probe creates a controlled
    /// 64-renderer scene sharing one Standard Material and measures one
    /// ComputeFingerprint call per sample. It is a main-thread editor cost
    /// probe, not a full frame-time or gated UI acceptance suite.
    /// </summary>
    public sealed class UnityInteractionPerformanceTests
    {
        [Test]
        [Category("PerformanceProbe")]
        public void MaterialChannelFingerprint_PerformanceProbe_RecordsIdlePollCost()
        {
            if (Environment.GetEnvironmentVariable("EAGLE_PERF_TESTS") != "1")
                Assert.Ignore("Set EAGLE_PERF_TESTS=1 to run the interaction performance probe.");

            Shader shader = Shader.Find("Standard");
            Assert.IsNotNull(shader, "Standard shader must exist for the channel fingerprint probe.");
            var material = new Material(shader) { name = "Perf Probe Material" };
            var objects = new List<GameObject>(64);
            try
            {
                for (int i = 0; i < 64; i++)
                {
                    var go = new GameObject("PerfProbeRenderer_" + i);
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    objects.Add(go);
                }

                int rounds = 30;
                int warmups = 5;
                string fingerprint = string.Empty;
                for (int i = 0; i < warmups; i++)
                    fingerprint = MaterialChannelInventory.ComputeFingerprint(new[] { material });
                Assert.IsFalse(string.IsNullOrEmpty(fingerprint));

                var samples = new double[rounds];
                for (int r = 0; r < rounds; r++)
                {
                    var watch = Stopwatch.StartNew();
                    fingerprint = MaterialChannelInventory.ComputeFingerprint(new[] { material });
                    watch.Stop();
                    samples[r] = watch.Elapsed.TotalMilliseconds;
                }

                double[] sorted = (double[])samples.Clone();
                Array.Sort(sorted);
                double median = sorted[rounds / 2];
                double p95 = sorted[Math.Min(rounds - 1, (int)Math.Ceiling(0.95 * rounds) - 1)];

                var json = new StringBuilder();
                json.AppendLine("{");
                json.AppendLine("  \"probe\": \"MaterialChannelInventory.ComputeFingerprint inside Unity EditMode (64 renderers, 1 Standard Material, main thread)\",");
                json.AppendLine("  \"unityVersion\": \"" + Application.unityVersion + "\",");
                json.AppendLine("  \"processorCount\": " + Environment.ProcessorCount + ",");
                json.AppendLine("  \"capturedAtUtc\": \"" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "\",");
                json.AppendLine("  \"renderers\": 64,");
                json.AppendLine("  \"materials\": 1,");
                json.AppendLine("  \"warmups\": " + warmups + ",");
                json.AppendLine("  \"measuredRounds\": " + rounds + ",");
                json.AppendLine("  \"fingerprintLength\": " + fingerprint.Length + ",");
                json.AppendLine("  \"samplesMs\": [" + string.Join(", ", Array.ConvertAll(samples, v => v.ToString("0.0000", CultureInfo.InvariantCulture))) + "],");
                json.AppendLine("  \"medianMs\": " + median.ToString("0.0000", CultureInfo.InvariantCulture) + ",");
                json.AppendLine("  \"p95Ms\": " + p95.ToString("0.0000", CultureInfo.InvariantCulture) + ",");
                json.AppendLine("  \"minMs\": " + sorted[0].ToString("0.0000", CultureInfo.InvariantCulture) + ",");
                json.AppendLine("  \"maxMs\": " + sorted[rounds - 1].ToString("0.0000", CultureInfo.InvariantCulture) + ",");
                json.AppendLine("  \"pollHz\": 4,");
                json.AppendLine("  \"estimatedIdleCpuPercent\": " + (median * 4.0 / 10.0).ToString("0.000", CultureInfo.InvariantCulture));
                json.AppendLine("}");

                string output = Environment.GetEnvironmentVariable("EAGLE_INTERACTION_PERF_RESULTS_PATH");
                if (string.IsNullOrEmpty(output))
                    output = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                        "Library", "EagleTexturePickerPerf", "unity-interaction-perf.json");
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(output, json.ToString(), new UTF8Encoding(false));
                TestContext.WriteLine("Fingerprint polling medianMs=" + median.ToString("0.000", CultureInfo.InvariantCulture) +
                    " p95Ms=" + p95.ToString("0.000", CultureInfo.InvariantCulture));
            }
            finally
            {
                for (int i = 0; i < objects.Count; i++)
                {
                    if (objects[i] != null)
                        UnityEngine.Object.DestroyImmediate(objects[i]);
                }
                UnityEngine.Object.DestroyImmediate(material);
            }
        }
    }
}
