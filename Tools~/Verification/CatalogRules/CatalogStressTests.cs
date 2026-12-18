using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;

namespace Yedan.EagleTexturePicker.CatalogRules
{
    public sealed class CatalogStressTests
    {
        private const int ImportableRowCount = 10000;
        private const int NonImportableRowCount = 200;
        private readonly ITestOutputHelper _output;

        public CatalogStressTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private static bool ContainsText(string text, string term)
        {
            return !string.IsNullOrEmpty(text) &&
                   text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string NormalizeExtension(string extension)
        {
            return (extension ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
        }

        private static string[] SplitTerms(string search)
        {
            return (search ?? string.Empty).Split(
                new[] { ' ', '\t', '\r', '\n', ',', '，' },
                StringSplitOptions.RemoveEmptyEntries);
        }

        private static bool MatchesAllTerms(EagleItem item, string[] terms)
        {
            foreach (string term in terms)
            {
                if (ContainsText(item.name, term) ||
                    ContainsText(item.id, term) ||
                    ContainsText(item.annotation, term))
                {
                    continue;
                }
                bool tagHit = item.tags != null && item.tags.Any(tag => ContainsText(tag, term));
                if (!tagHit)
                    return false;
            }
            return true;
        }

        // Independent legacy scoring oracle used only by this test.
        private static int Score(EagleItem item, string search)
        {
            if (string.IsNullOrEmpty(search))
                return 99;
            if (string.Equals(item.name, search, StringComparison.OrdinalIgnoreCase))
                return 0;
            if (item.name != null && item.name.StartsWith(search, StringComparison.OrdinalIgnoreCase))
                return 1;
            if (ContainsText(item.name, search))
                return 2;
            if (string.Equals(item.id, search, StringComparison.OrdinalIgnoreCase))
                return 0;
            if (item.tags != null && item.tags.Any(tag => ContainsText(tag, search)))
                return 3;
            if (ContainsText(item.annotation, search))
                return 4;
            return 5;
        }

        private static List<EagleItem> OracleFilter(
            IEnumerable<EagleItem> items,
            string search,
            string extension)
        {
            string normalizedExtension = NormalizeExtension(extension);
            string[] terms = SplitTerms(search);
            var result = new List<EagleItem>();
            foreach (EagleItem item in items)
            {
                if (normalizedExtension.Length > 0 &&
                    !string.Equals(NormalizeExtension(item.ext), normalizedExtension, StringComparison.Ordinal))
                {
                    continue;
                }
                if (terms.Length > 0 && !MatchesAllTerms(item, terms))
                    continue;
                result.Add(item);
            }
            return result;
        }

        private static string[] OracleSort(IEnumerable<EagleItem> items, CatalogSortMode mode, string search)
        {
            string trimmedSearch = (search ?? string.Empty).Trim();
            bool useRelevance = mode == CatalogSortMode.RelevanceOrNewest && SplitTerms(search).Length > 0;
            IOrderedEnumerable<EagleItem> ordered;
            if (mode == CatalogSortMode.Name)
            {
                ordered = items
                    .OrderBy(item => item.name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(item => item.id, StringComparer.Ordinal);
            }
            else if (mode == CatalogSortMode.Resolution)
            {
                ordered = items
                    .OrderByDescending(item => (long)item.width * item.height)
                    .ThenBy(item => item.name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(item => item.id, StringComparer.Ordinal);
            }
            else if (mode == CatalogSortMode.Size)
            {
                ordered = items
                    .OrderByDescending(item => item.size)
                    .ThenBy(item => item.name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(item => item.id, StringComparer.Ordinal);
            }
            else if (useRelevance)
            {
                ordered = items
                    .OrderBy(item => Score(item, trimmedSearch))
                    .ThenByDescending(item => item.lastModified)
                    .ThenBy(item => item.name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(item => item.id, StringComparer.Ordinal);
            }
            else
            {
                ordered = items
                    .OrderByDescending(item => item.lastModified)
                    .ThenBy(item => item.name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(item => item.id, StringComparer.Ordinal);
            }
            return ordered.Select(item => item.id).ToArray();
        }

        private static int OracleFacetCount(
            CatalogSnapshot snapshot,
            CatalogFolderNode folder,
            IEnumerable<EagleItem> matchingItems)
        {
            int count = 0;
            foreach (EagleItem item in matchingItems)
            {
                if (item.folders == null)
                    continue;
                foreach (string folderId in item.folders)
                {
                    if (string.IsNullOrEmpty(folderId))
                        continue;
                    CatalogFolderNode node = snapshot.FindFolder(folderId);
                    if (node != null && folder.Contains(node))
                    {
                        count++;
                        break;
                    }
                }
            }
            return count;
        }

        [Fact]
        public void TenThousandImportableRows_QueryAndSortSmoke_WithOracleAndParallelReaders()
        {
            var buildTimer = Stopwatch.StartNew();
            var data = BuildStressLibrary(out List<EagleItem> importable, out EagleItem[] rawItems, out string[] leafIds);
            var snapshot = new CatalogSnapshot(data, rawItems);
            var engine = new CatalogQueryEngine(snapshot);
            buildTimer.Stop();
            _output.WriteLine("Build snapshot of " + rawItems.Length + " raw rows: " + buildTimer.ElapsedMilliseconds + " ms");

            Assert.Equal(rawItems.Length, snapshot.SourceItemCount);
            Assert.Equal(10300, snapshot.SourceItemCount);
            Assert.Equal(100, snapshot.SkippedItemCount);
            Assert.Equal(10200, snapshot.TotalCount);
            Assert.Equal(ImportableRowCount, snapshot.ImportableCount);
            Assert.Equal(NonImportableRowCount, snapshot.NonImportableCount);
            Assert.Equal(30, snapshot.FolderCount);
            Assert.Equal(3, snapshot.FolderRoots.Count);
            Assert.Equal(leafIds.Length, snapshot.FoldersById.Values.Count(node => node.Children.Count == 0));
            Assert.Equal(ImportableRowCount, snapshot.ExtensionCounts.Values.Sum());

            // 1) All-folder baseline.
            var queryTimer = Stopwatch.StartNew();
            CatalogQueryResult all = engine.Execute(new CatalogQuery());
            queryTimer.Stop();
            Assert.Equal(ImportableRowCount, all.TotalCount);
            Assert.Equal(ImportableRowCount, all.FacetTotal);
            Assert.Equal(ImportableRowCount, all.Items.Count);
            Assert.Equal(ImportableRowCount, snapshot.FolderRoots.Sum(root => all.FacetCounts[root.Id]));
            Assert.Equal(ImportableRowCount, snapshot.FoldersById.Values.Where(node => node.Children.Count == 0).Sum(node => all.FacetCounts[node.Id]));
            _output.WriteLine("Query all (sort + clones): " + queryTimer.ElapsedMilliseconds + " ms");

            // 2) Search + relevance ordering against an independent oracle.
            queryTimer.Restart();
            CatalogQueryResult hero = engine.Execute(new CatalogQuery("hero"));
            queryTimer.Stop();
            _output.WriteLine("Query 'hero' (" + hero.TotalCount + " hits): " + queryTimer.ElapsedMilliseconds + " ms");
            List<EagleItem> expectedHero = OracleFilter(importable, "hero", null);
            Assert.Equal(expectedHero.Count, hero.TotalCount);
            Assert.Equal(expectedHero.Count, hero.FacetTotal);
            Assert.True(hero.UsedRelevance);
            Assert.Equal(OracleSort(expectedHero, CatalogSortMode.RelevanceOrNewest, "hero"), TestData.Ids(hero.Items));
            Assert.Equal(30, hero.FacetCounts.Count);

            // 3) Search + extension + folder selection; facets match the oracle for every node.
            queryTimer.Restart();
            CatalogQueryResult heroPng = engine.Execute(new CatalogQuery("hero", null, "png"));
            queryTimer.Stop();
            _output.WriteLine("Query 'hero' + png (" + heroPng.TotalCount + " hits): " + queryTimer.ElapsedMilliseconds + " ms");
            List<EagleItem> expectedHeroPng = OracleFilter(importable, "hero", "png");
            Assert.Equal(expectedHeroPng.Count, heroPng.TotalCount);
            Assert.Equal(expectedHeroPng.Count, heroPng.FacetTotal);
            Assert.Equal(OracleSort(expectedHeroPng, CatalogSortMode.RelevanceOrNewest, "hero"), TestData.Ids(heroPng.Items));
            foreach (CatalogFolderNode node in snapshot.FoldersById.Values)
            {
                Assert.Equal(
                    OracleFacetCount(snapshot, node, expectedHeroPng),
                    heroPng.FacetCounts[node.Id]);
            }

            // Multi-term + extension + selected folder.
            CatalogQueryResult grassPngInFolder = engine.Execute(new CatalogQuery("hero, grass", "r1-c2", "png"));
            List<EagleItem> expectedGrass = OracleFilter(importable, "hero, grass", "png");
            Assert.Equal(expectedGrass.Count, grassPngInFolder.FacetTotal);
            CatalogFolderNode selectedGrassFolder = snapshot.FindFolder("r1-c2");
            List<EagleItem> expectedGrassInFolder = expectedGrass
                .Where(item => item.folders != null && item.folders.Any(folderId =>
                {
                    CatalogFolderNode node = snapshot.FindFolder(folderId);
                    return node != null && selectedGrassFolder.Contains(node);
                }))
                .ToList();
            Assert.Equal(expectedGrassInFolder.Count, grassPngInFolder.TotalCount);
            Assert.Equal(
                OracleFacetCount(snapshot, selectedGrassFolder, expectedGrass),
                grassPngInFolder.TotalCount);
            Assert.Equal(grassPngInFolder.FacetCounts["r1-c2"], grassPngInFolder.TotalCount);
            Assert.Equal(
                OracleSort(expectedGrassInFolder, CatalogSortMode.RelevanceOrNewest, "hero, grass"),
                TestData.Ids(grassPngInFolder.Items));
            Assert.True(grassPngInFolder.TotalCount > 0);

            // 4) Every sort mode, full result set against the oracle.
            foreach (CatalogSortMode mode in new[]
            {
                CatalogSortMode.Name,
                CatalogSortMode.Modified,
                CatalogSortMode.Resolution,
                CatalogSortMode.Size,
                CatalogSortMode.RelevanceOrNewest
            })
            {
                queryTimer.Restart();
                CatalogQueryResult sorted = engine.Execute(new CatalogQuery(null, null, null, mode));
                queryTimer.Stop();
                _output.WriteLine("Query all sort=" + mode + ": " + queryTimer.ElapsedMilliseconds + " ms");
                Assert.Equal(ImportableRowCount, sorted.TotalCount);
                Assert.Equal(OracleSort(importable, mode, null), TestData.Ids(sorted.Items));
            }

            // Selected root and leaf totals agree with their facet counts.
            foreach (string folderId in new[] { "r0", "r2-c1", "r0-c0-g0", "r2-c2-g1" })
            {
                CatalogQueryResult selected = engine.Execute(new CatalogQuery(null, folderId, null));
                Assert.Equal(folderId, selected.SelectedFolderId);
                Assert.Equal(selected.FacetCounts[folderId], selected.TotalCount);
                Assert.Equal(selected.TotalCount, selected.Items.Count);
                Assert.Equal(ImportableRowCount, selected.FacetTotal);
            }

            // 5) Shared engine + shared query objects are safe for concurrent readers.
            var sharedQueries = new[]
            {
                new CatalogQuery(),
                new CatalogQuery("hero"),
                new CatalogQuery("hero", null, "png"),
                new CatalogQuery("hero, grass", "r1-c2", "png", CatalogSortMode.Name)
            };
            int[] expectedCounts = sharedQueries.Select(query => engine.Execute(query).TotalCount).ToArray();
            int[] expectedFacetTotals = sharedQueries.Select(query => engine.Execute(query).FacetTotal).ToArray();
            string[] expectedFirstIds = sharedQueries.Select(query =>
            {
                CatalogQueryResult result = engine.Execute(query);
                return result.TotalCount == 0 ? null : result.Items[0].id;
            }).ToArray();

            var parallelTimer = Stopwatch.StartNew();
            Parallel.For(0, 32, i =>
            {
                int index = i % sharedQueries.Length;
                CatalogQueryResult result = engine.Execute(sharedQueries[index]);
                Assert.Equal(expectedCounts[index], result.TotalCount);
                Assert.Equal(expectedFacetTotals[index], result.FacetTotal);
                if (expectedFirstIds[index] != null)
                    Assert.Equal(expectedFirstIds[index], result.Items[0].id);
                if (result.SelectedFolderId != null)
                    Assert.Equal(result.FacetCounts[result.SelectedFolderId], result.TotalCount);
            });
            parallelTimer.Stop();
            _output.WriteLine("32 parallel mixed queries: " + parallelTimer.ElapsedMilliseconds + " ms");

            // Shared query objects remain unchanged by concurrent reads.
            Assert.Null(sharedQueries[0].Search);
            Assert.Equal("hero", sharedQueries[1].Search);
            Assert.Equal("png", sharedQueries[2].Extension);
            Assert.Equal("r1-c2", sharedQueries[3].FolderId);
            Assert.Equal(CatalogSortMode.Name, sharedQueries[3].SortMode);
        }

        private static EagleLibraryData BuildStressLibrary(
            out List<EagleItem> importable,
            out EagleItem[] rawItems,
            out string[] leafIds)
        {
            var roots = new EagleFolder[3];
            var leaves = new List<string>();
            for (int r = 0; r < 3; r++)
            {
                var children = new EagleFolder[3];
                for (int c = 0; c < 3; c++)
                {
                    var grandchildren = new EagleFolder[2];
                    for (int g = 0; g < 2; g++)
                    {
                        string id = "r" + r + "-c" + c + "-g" + g;
                        grandchildren[g] = TestData.Folder(id, "Leaf " + r + "-" + c + "-" + g);
                        leaves.Add(id);
                    }
                    children[c] = TestData.Folder("r" + r + "-c" + c, "Child " + r + "-" + c, grandchildren);
                }
                roots[r] = TestData.Folder("r" + r, "Root " + r, children);
            }
            leafIds = leaves.ToArray();

            EagleLibraryData data = TestData.Library("Stress Library", @"Q:\Eagle\Stress\", roots);
            var random = new Random(20261219);
            var raw = new List<EagleItem>(10300);
            importable = new List<EagleItem>(ImportableRowCount);
            string[] kindPool = { "hero", "grass", "stone", "water", "fire", "lava", "ice", "crystal" };
            string[] tagPool = { "Hero", "Environment", "Character", "VFX", "Grass", "Stone", "Water", "Fire", "UI", "Background" };
            string[] notePool = { null, "seamless tile", "hero armor detail", "hand painted", "bright and bold", "grass meadow loop", "water flow" };
            string[] extensions = { "png", "jpg", "jpeg", "tga", "bmp", "tif", "tiff", "psd", "exr", "hdr", "dds", "gif", "iff", "pict", "pic", "pct" };

            for (int i = 0; i < ImportableRowCount; i++)
            {
                int root = random.Next(3);
                int child = random.Next(3);
                int grandchild = random.Next(2);
                string leafId = "r" + root + "-c" + child + "-g" + grandchild;
                var folders = new List<string>(4) { leafId };
                if (random.Next(5) == 0)
                    folders.Add("r" + root + "-c" + child); // ancestor duplicate
                if (random.Next(10) == 0)
                    folders.Add(leafId); // same-folder duplicate
                if (random.Next(20) == 0)
                    folders.Add("ghost-folder"); // unknown id must be ignored
                if (random.Next(12) == 0)
                    folders.Add("r" + root); // root duplicate must still count the item once

                string kind = kindPool[random.Next(kindPool.Length)];
                string indexText = i.ToString("00000", CultureInfo.InvariantCulture);
                string name;
                switch (random.Next(4))
                {
                    case 0:
                        name = kind + " texture " + indexText;
                        break;
                    case 1:
                        name = "Hero " + kind + " " + indexText;
                        break;
                    case 2:
                        name = kind + " hero " + indexText;
                        break;
                    default:
                        name = "Variant " + indexText + " " + kind;
                        break;
                }

                var tags = new List<string>(4);
                int tagCount = 2 + random.Next(2);
                for (int t = 0; t < tagCount; t++)
                    tags.Add(tagPool[random.Next(tagPool.Length)]);
                if (random.Next(5) == 0 && !tags.Contains("Hero"))
                    tags.Add("Hero");

                long lastModified = 1700000000000L + random.Next(1000000);
                EagleItem item = TestData.Item(
                    "stress-" + indexText,
                    name,
                    extensions[random.Next(extensions.Length)],
                    size: random.Next(500, 500001),
                    width: random.Next(16, 2049),
                    height: random.Next(16, 2049),
                    annotation: notePool[random.Next(notePool.Length)],
                    tags: tags.ToArray(),
                    folders: folders.ToArray(),
                    lastModified: lastModified,
                    modificationTime: lastModified - random.Next(1000));
                importable.Add(item);
                raw.Add(item);
            }

            string[] nonImportableExtensions = { "mp4", "mov", "webp", "txt", "wav" };
            for (int i = 0; i < NonImportableRowCount; i++)
            {
                string indexText = i.ToString("000", CultureInfo.InvariantCulture);
                raw.Add(TestData.Item(
                    "nonimport-" + indexText,
                    "hero video " + indexText,
                    nonImportableExtensions[i % nonImportableExtensions.Length],
                    tags: new[] { "Hero", "Video" },
                    folders: new[] { leaves[random.Next(leaves.Count)] },
                    lastModified: 1800000000000L + i));
            }

            for (int i = 0; i < 50; i++)
            {
                raw.Add(TestData.Item(
                    "deleted-" + i,
                    "hero deleted " + i,
                    "png",
                    tags: new[] { "Hero" },
                    folders: new[] { leaves[i % leaves.Count] },
                    lastModified: 1900000000000L + i,
                    isDeleted: true));
            }
            for (int i = 0; i < 25; i++)
            {
                EagleItem duplicate = importable[i];
                raw.Add(TestData.Item(
                    duplicate.id,
                    "hero duplicate " + i,
                    "jpg",
                    tags: new[] { "Hero" },
                    folders: new[] { "r2" },
                    lastModified: 2000000000000L + i));
            }
            for (int i = 0; i < 10; i++)
            {
                raw.Add(TestData.Item("", "empty id hero " + i, "png", folders: new[] { "r0" }));
            }
            for (int i = 0; i < 15; i++)
                raw.Add(null);

            rawItems = raw.ToArray();
            return data;
        }
    }
}
