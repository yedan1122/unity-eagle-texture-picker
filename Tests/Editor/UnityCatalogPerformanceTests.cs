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
    /// Reproducible in-memory catalog-engine measurements inside the real Unity
    /// Mono runtime. This is intentionally NOT the complete plan 10.3 UI,
    /// thumbnail, filesystem, Profiler or memory acceptance benchmark.
    /// Opt in with EAGLE_PERF_TESTS=1 and optionally set
    /// EAGLE_PERF_RESULTS_PATH for the report location.
    /// </summary>
    public sealed class UnityCatalogPerformanceTests
    {
        private static readonly string[] Tokens =
        {
            "hero", "rock", "water", "fire", "ice", "metal",
            "wood", "cloth", "blood", "energy", "smoke", "magic"
        };

        private sealed class QueryStat
        {
            public string name;
            public int resultCount;
            public int facetTotal;
            public double medianMs;
            public double p95Ms;
            public double minMs;
            public double maxMs;
            public double coldMs;
        }

        private sealed class DatasetStat
        {
            public int items;
            public double fixtureMiB;
            public double snapshotDeltaMiB;
            public double postQuerySnapshotDeltaMiB;
            public double buildMs;
            public List<QueryStat> queries = new List<QueryStat>();
        }

        private static string ItemName(int index)
        {
            return Tokens[index % Tokens.Length] + "_" +
                   (index % 97).ToString("D2", CultureInfo.InvariantCulture) + "_" +
                   index.ToString("D6", CultureInfo.InvariantCulture);
        }

        [Test]
        [Category("PerformanceProbe")]
        public void CatalogQueryEngine_PerformanceProbe_RecordsLatenciesFor10k40k100k()
        {
            if (Environment.GetEnvironmentVariable("EAGLE_PERF_TESTS") != "1")
                Assert.Ignore("Set EAGLE_PERF_TESTS=1 to run the in-memory catalog performance probe.");

            int[] sizes = { 10000, 40000, 100000 };
            var datasets = new List<DatasetStat>();
            foreach (int size in sizes)
                datasets.Add(MeasureDataset(size));

            string report = BuildJson(datasets);
            string output = Environment.GetEnvironmentVariable("EAGLE_PERF_RESULTS_PATH");
            if (string.IsNullOrEmpty(output))
            {
                output = Path.Combine(
                    Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                    "Library", "EagleTexturePickerPerf", "unity-catalog-perf.json");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(output, report, new UTF8Encoding(false));
            TestContext.WriteLine("Performance probe report: " + output);

            // Sanity thresholds for this narrow metadata-only probe. The
            // documentation records the numbers separately from full plan 10.3
            // UI/Profiler acceptance.
            DatasetStat fortyK = datasets[1];
            QueryStat common = fortyK.queries.Find(q => q.name == "search_common_hero");
            QueryStat all = fortyK.queries.Find(q => q.name == "all_default");
            Assert.IsNotNull(common);
            Assert.IsNotNull(all);
            Assert.Greater(common.resultCount, 0);
            Assert.AreEqual((40000 + 11) / 12, common.resultCount);
            Assert.LessOrEqual(common.p95Ms, 100.0,
                "40k search engine p95 should leave room within the ~300ms debounce budget.");
            Assert.LessOrEqual(all.p95Ms, 100.0,
                "40k unfiltered query engine p95 should leave room within the ~300ms debounce budget.");
        }

        private static DatasetStat MeasureDataset(int size)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long beforeFixture = GC.GetTotalMemory(true);

            var children = new EagleFolder[8];
            for (int i = 0; i < children.Length; i++)
                children[i] = new EagleFolder { id = "f" + i, name = "类别 " + i, children = new EagleFolder[0] };
            var library = new EagleLibraryData
            {
                library = new EagleLibraryDescriptor
                {
                    path = "Z:/PerfLibrary_" + size + ".library",
                    name = "Perf Library " + size
                },
                folders = new[]
                {
                    new EagleFolder { id = "root", name = "特效纹理素材", children = children }
                }
            };
            var raw = new EagleItem[size];
            for (int i = 0; i < size; i++)
            {
                int token = i % Tokens.Length;
                int sizeStep = i & 3;
                int side = sizeStep == 0 ? 128 : sizeStep == 1 ? 256 : sizeStep == 2 ? 512 : 1024;
                raw[i] = new EagleItem
                {
                    id = "perf-" + i.ToString("D6", CultureInfo.InvariantCulture),
                    name = ItemName(i),
                    ext = i % 10 == 0 ? "jpg" : "png",
                    size = 10000 + (i % 500),
                    width = side,
                    height = side,
                    tags = new[] { Tokens[token], "sprite", i % 3 == 0 ? "fx" : "ui" },
                    folders = new[] { "f" + (i % 8) },
                    modificationTime = 1700000000000L + i,
                    lastModified = 1700000000000L + i
                };
            }
            long afterFixture = GC.GetTotalMemory(true);

            var buildWatch = Stopwatch.StartNew();
            var snapshot = new CatalogSnapshot(library, raw);
            buildWatch.Stop();
            long afterSnapshot = GC.GetTotalMemory(true);
            Assert.AreEqual(size, snapshot.TotalCount);

            var engine = new CatalogQueryEngine(snapshot);
            var queries = new List<KeyValuePair<string, CatalogQuery>>
            {
                new KeyValuePair<string, CatalogQuery>("all_default", new CatalogQuery()),
                new KeyValuePair<string, CatalogQuery>("search_common_hero",
                    new CatalogQuery("hero", null, null, CatalogSortMode.RelevanceOrNewest)),
                new KeyValuePair<string, CatalogQuery>("search_multi_hero_fx",
                    new CatalogQuery("hero fx", null, null, CatalogSortMode.RelevanceOrNewest)),
                new KeyValuePair<string, CatalogQuery>("folder_root_search_hero",
                    new CatalogQuery("hero", "root", null, CatalogSortMode.RelevanceOrNewest)),
                new KeyValuePair<string, CatalogQuery>("png_size_desc",
                    new CatalogQuery(null, "root", "png", CatalogSortMode.Size)),
                new KeyValuePair<string, CatalogQuery>("search_rare_exact",
                    new CatalogQuery(ItemName(size - 1), null, null, CatalogSortMode.Name))
            };
            var dataset = new DatasetStat
            {
                items = size,
                fixtureMiB = (afterFixture - beforeFixture) / (1024.0 * 1024.0),
                snapshotDeltaMiB = (afterSnapshot - afterFixture) / (1024.0 * 1024.0),
                buildMs = buildWatch.Elapsed.TotalMilliseconds
            };

            const int Warmups = 3;
            const int Rounds = 15;
            CatalogQueryResult result = null;
            foreach (KeyValuePair<string, CatalogQuery> pair in queries)
            {
                var coldWatch = Stopwatch.StartNew();
                result = engine.Execute(pair.Value);
                coldWatch.Stop();
                double coldMs = coldWatch.Elapsed.TotalMilliseconds;
                for (int w = 0; w < Warmups; w++)
                    result = engine.Execute(pair.Value);
                Assert.IsNotNull(result);
                var samples = new double[Rounds];
                for (int r = 0; r < Rounds; r++)
                {
                    var watch = Stopwatch.StartNew();
                    result = engine.Execute(pair.Value);
                    watch.Stop();
                    samples[r] = watch.Elapsed.TotalMilliseconds;
                }
                Array.Sort(samples);
                int p95Index = Math.Min(Rounds - 1, (int)Math.Ceiling(0.95 * Rounds) - 1);
                dataset.queries.Add(new QueryStat
                {
                    name = pair.Key,
                    resultCount = result.TotalCount,
                    facetTotal = result.FacetTotal,
                    medianMs = samples[Rounds / 2],
                    p95Ms = samples[p95Index],
                    minMs = samples[0],
                    maxMs = samples[Rounds - 1],
                    coldMs = coldMs
                });
            }
            if (size == 40000)
            {
                DatasetStat same = dataset;
                Assert.AreEqual(40000, same.items);
            }
            result = null;
            engine = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long afterQueries = GC.GetTotalMemory(true);
            dataset.postQuerySnapshotDeltaMiB = (afterQueries - afterSnapshot) / (1024.0 * 1024.0);
            GC.KeepAlive(snapshot);
            raw = null;
            snapshot = null;
            engine = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            return dataset;
        }

        private static string BuildJson(List<DatasetStat> datasets)
        {
            var json = new StringBuilder();
            json.AppendLine("{");
            json.AppendLine("  \"probe\": \"in-memory CatalogQueryEngine inside Unity EditMode (no UI, IO, thumbnails or Profiler)\",");
            json.AppendLine("  \"unityVersion\": \"" + Escape(Application.unityVersion) + "\",");
            json.AppendLine("  \"processorCount\": " + Environment.ProcessorCount + ",");
            json.AppendLine("  \"capturedAtUtc\": \"" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "\",");
            json.AppendLine("  \"warmups\": 3,");
            json.AppendLine("  \"measuredRounds\": 15,");
            json.AppendLine("  \"p95Method\": \"nearest-rank on 15 samples\",");
            json.AppendLine("  \"datasets\": [");
            for (int d = 0; d < datasets.Count; d++)
            {
                DatasetStat ds = datasets[d];
                json.AppendLine("    {");
                json.AppendLine("      \"items\": " + ds.items + ",");
                json.AppendLine("      \"rawFixtureDeltaMiB\": " + Num(ds.fixtureMiB) + ",");
                json.AppendLine("      \"snapshotDeltaMiB\": " + Num(ds.snapshotDeltaMiB) + ",");
                json.AppendLine("      \"postQuerySnapshotDeltaMiB\": " + Num(ds.postQuerySnapshotDeltaMiB) + ",");
                json.AppendLine("      \"snapshotBuildMs\": " + Num(ds.buildMs) + ",");
                json.AppendLine("      \"queries\": [");
                for (int q = 0; q < ds.queries.Count; q++)
                {
                    QueryStat s = ds.queries[q];
                    json.Append("        {\"name\": \"" + Escape(s.name) + "\", \"resultCount\": " + s.resultCount +
                                ", \"facetTotal\": " + s.facetTotal +
                                ", \"medianMs\": " + Num(s.medianMs) +
                                    ", \"p95Ms\": " + Num(s.p95Ms) +
                                    ", \"minMs\": " + Num(s.minMs) +
                                    ", \"maxMs\": " + Num(s.maxMs) +
                                    ", \"coldMs\": " + Num(s.coldMs) + "}");
                    json.AppendLine(q + 1 < ds.queries.Count ? "," : string.Empty);
                }
                json.AppendLine("      ]");
                json.AppendLine(d + 1 < datasets.Count ? "    }," : "    }");
            }
            json.AppendLine("  ]");
            json.AppendLine("}");
            return json.ToString();
        }

        private static string Num(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
