using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Yedan.EagleTexturePicker.CatalogRules
{
    public sealed class CatalogQueryFilterTests
    {
        private static void AssertIds(string[] expected, CatalogQueryResult result)
        {
            Assert.Equal(expected, TestData.Ids(result.Items));
        }

        private static void AssertFacets(CatalogQueryResult result, params KeyValuePair<string, int>[] expected)
        {
            foreach (KeyValuePair<string, int> pair in expected)
                Assert.Equal(pair.Value, result.FacetCounts[pair.Key]);
        }

        private static KeyValuePair<string, int> Facet(string id, int count)
        {
            return new KeyValuePair<string, int>(id, count);
        }

        [Fact]
        public void NoFilter_ReturnsAllImportableItems_NewestModifiedFirst()
        {
            var sample = new SampleCatalog();
            CatalogQueryResult result = sample.Engine.Execute(new CatalogQuery());

            Assert.Equal(6, result.TotalCount);
            Assert.Equal(6, result.ResultCount);
            Assert.Equal(6, result.FacetTotal);
            Assert.Equal(6, result.FacetTotalCount);
            Assert.Equal(6, result.Items.Count);
            Assert.Equal(6, result.Results.Count);
            AssertIds(
                new[] { "ui-button", "hero-walk", "hero-run", "asset-0042", "fire-loop", "concept-hero" },
                result);
            Assert.Null(result.SelectedFolderId);
            Assert.Null(result.Extension);
            Assert.Equal(CatalogSortMode.RelevanceOrNewest, result.SortMode);
            Assert.False(result.UsedRelevance);

            Assert.Equal(7, result.FacetCounts.Count);
            AssertFacets(
                result,
                Facet("fx", 5),
                Facet("seq", 4),
                Facet("water", 3),
                Facet("fire", 0),
                Facet("ui", 1),
                Facet("concept", 1),
                Facet("sketch", 1));
        }

        [Fact]
        public void Search_SingleAndMultipleTerms_AreCaseInsensitiveAndAnded()
        {
            CatalogQueryEngine engine = new SampleCatalog().Engine;

            CatalogQueryResult hero = engine.Execute(new CatalogQuery("hero"));
            AssertIds(new[] { "hero-walk", "hero-run", "concept-hero" }, hero);
            Assert.Equal(3, hero.FacetTotal);
            Assert.Equal(3, hero.TotalCount);
            Assert.True(hero.UsedRelevance);
            AssertFacets(
                hero,
                Facet("fx", 2),
                Facet("seq", 2),
                Facet("water", 1),
                Facet("ui", 0),
                Facet("sketch", 1),
                Facet("concept", 1),
                Facet("fire", 0));

            // Every term must match at least one of name/id/annotation/tags.
            AssertIds(new[] { "hero-walk", "hero-run" }, engine.Execute(new CatalogQuery("hero character")));
            AssertIds(new[] { "hero-walk" }, engine.Execute(new CatalogQuery("character walk")));
            AssertIds(new[] { "hero-walk" }, engine.Execute(new CatalogQuery("hero, walk")));
            AssertIds(new[] { "hero-walk" }, engine.Execute(new CatalogQuery("HERO, WALK")));
            AssertIds(new[] { "hero-walk" }, engine.Execute(new CatalogQuery("HERO\twalk")));
            AssertIds(new[] { "hero-walk" }, engine.Execute(new CatalogQuery("hero\nwalk")));
            AssertIds(new[] { "concept-hero" }, engine.Execute(new CatalogQuery("hero，concept")));
            AssertIds(new[] { "concept-hero" }, engine.Execute(new CatalogQuery("  hero \t concept\nhero ")));
            AssertIds(new[] { "concept-hero" }, engine.Execute(new CatalogQuery("hero,concept")));
            AssertIds(new[] { "hero-walk" }, engine.Execute(new CatalogQuery("HERO WALK")));

            CatalogQueryResult none = engine.Execute(new CatalogQuery("hero missing"));
            Assert.Empty(none.Items);
            Assert.Equal(0, none.TotalCount);
            Assert.Equal(0, none.FacetTotal);
            Assert.Equal(7, none.FacetCounts.Count);
            Assert.All(none.FacetCounts.Values, count => Assert.Equal(0, count));
        }

        [Fact]
        public void Search_MatchesNameIdAnnotationAndTagsIncludingUnicode()
        {
            CatalogQueryEngine engine = new SampleCatalog().Engine;

            // id-only match
            AssertIds(new[] { "asset-0042" }, engine.Execute(new CatalogQuery("0042")));
            AssertIds(new[] { "asset-0042" }, engine.Execute(new CatalogQuery("ASSET-0042")));

            // annotation matches
            AssertIds(new[] { "fire-loop" }, engine.Execute(new CatalogQuery("seamless")));
            AssertIds(new[] { "ui-button" }, engine.Execute(new CatalogQuery("rounded corners")));

            // tag matches (case-insensitive and non-ASCII)
            AssertIds(new[] { "hero-walk", "hero-run" }, engine.Execute(new CatalogQuery("character")));
            AssertIds(new[] { "fire-loop" }, engine.Execute(new CatalogQuery("vfx")));
            AssertIds(new[] { "fire-loop" }, engine.Execute(new CatalogQuery("火焰")));

            // "hero video" only belongs to the non-importable mp4 trailer, which never enters results.
            CatalogQueryResult video = engine.Execute(new CatalogQuery("video"));
            Assert.Empty(video.Items);
            Assert.Equal(0, video.FacetTotal);
            Assert.Equal(0, video.FacetCounts["seq"]);
        }

        [Fact]
        public void Search_WhitespaceOrCommaOnly_BehavesLikeNoSearch()
        {
            CatalogQueryEngine engine = new SampleCatalog().Engine;
            string[] expected = { "ui-button", "hero-walk", "hero-run", "asset-0042", "fire-loop", "concept-hero" };

            foreach (string search in new[] { "", "   ", "\t\r\n", ",", ",,,", " ， ,\t\n" })
            {
                CatalogQueryResult result = engine.Execute(new CatalogQuery(search));
                AssertIds(expected, result);
                Assert.Equal(6, result.TotalCount);
                Assert.Equal(6, result.FacetTotal);
                Assert.False(result.UsedRelevance);
                Assert.Equal(CatalogSortMode.RelevanceOrNewest, result.SortMode);
            }
        }

        [Fact]
        public void FacetCounts_IncludeAncestors_AndCountAnItemOncePerFolderNode()
        {
            CatalogQueryResult sample = new SampleCatalog().Engine.Execute(new CatalogQuery());

            // fire-loop is listed in both water and its parent seq; fx sees five items, never six.
            AssertFacets(
                sample,
                Facet("fx", 5),
                Facet("seq", 4),
                Facet("water", 3),
                Facet("fire", 0),
                Facet("ui", 1),
                Facet("concept", 1),
                Facet("sketch", 1));
            Assert.Equal(7, sample.FacetCounts.Count);

            var data = TestData.Library(
                "L",
                @"C:\L",
                TestData.Folder(
                    "root",
                    "Root",
                    TestData.Folder("mid", "Mid", TestData.Folder("leaf", "Leaf"))));
            var snapshot = new CatalogSnapshot(
                data,
                new[]
                {
                    TestData.Item("a", "A", folders: new[] { "leaf", "leaf", "mid", "unknown" }),
                    TestData.Item("b", "B", folders: new[] { "mid", "mid" }),
                    TestData.Item("c", "C", folders: null),
                    TestData.Item("d", "D", folders: new string[0]),
                    TestData.Item("e", "E", folders: new[] { "missing" }),
                    TestData.Item("skip", "Deleted", folders: new[] { "leaf" }, isDeleted: true)
                });
            var engine = new CatalogQueryEngine(snapshot);
            CatalogQueryResult result = engine.Execute(new CatalogQuery());

            Assert.Equal(5, result.TotalCount);
            Assert.Equal(5, result.FacetTotal);
            Assert.Equal(3, result.FacetCounts.Count);
            AssertFacets(result, Facet("root", 2), Facet("mid", 2), Facet("leaf", 1));
            Assert.Equal(2, engine.Execute(new CatalogQuery(null, "root")).TotalCount);
            Assert.Equal(2, engine.Execute(new CatalogQuery(null, "mid")).TotalCount);
            Assert.Equal(1, engine.Execute(new CatalogQuery(null, "leaf")).TotalCount);
            Assert.Equal(new[] { "a" }, TestData.Ids(engine.Execute(new CatalogQuery(null, "leaf")).Items));
        }

        [Fact]
        public void ExtensionFilter_NormalizesInput_AndRejectsNonImportableExtensions()
        {
            CatalogQueryEngine engine = new SampleCatalog().Engine;

            foreach (string filter in new[] { "png", "PNG", " png ", ".png", "..PnG", ".PNG" })
            {
                CatalogQueryResult result = engine.Execute(new CatalogQuery { Extension = filter });
                Assert.Equal("png", result.Extension);
                AssertIds(new[] { "ui-button", "hero-walk" }, result);
                Assert.Equal(2, result.TotalCount);
                Assert.Equal(2, result.FacetTotal);
                AssertFacets(
                    result,
                    Facet("fx", 2),
                    Facet("seq", 1),
                    Facet("water", 1),
                    Facet("fire", 0),
                    Facet("ui", 1),
                    Facet("concept", 0),
                    Facet("sketch", 0));
            }

            CatalogQueryResult jpg = engine.Execute(new CatalogQuery { Extension = " .JPG " });
            AssertIds(new[] { "hero-run" }, jpg);
            Assert.Equal("jpg", jpg.Extension);
            AssertFacets(jpg, Facet("fx", 1), Facet("seq", 1), Facet("water", 0));

            CatalogQueryResult tga = engine.Execute(new CatalogQuery { Extension = "tga" });
            AssertIds(new[] { "fire-loop" }, tga);
            AssertFacets(tga, Facet("fx", 1), Facet("seq", 1), Facet("water", 1));

            CatalogQueryResult psd = engine.Execute(new CatalogQuery { Extension = "psd" });
            AssertIds(new[] { "concept-hero" }, psd);
            AssertFacets(psd, Facet("fx", 0), Facet("concept", 1), Facet("sketch", 1));

            CatalogQueryResult bmp = engine.Execute(new CatalogQuery { Extension = "bmp" });
            AssertIds(new[] { "asset-0042" }, bmp);
            AssertFacets(bmp, Facet("fx", 1), Facet("water", 1), Facet("seq", 1));

            foreach (string all in new[] { null, "", "   ", ".", ".." })
            {
                CatalogQueryResult result = engine.Execute(new CatalogQuery { Extension = all });
                Assert.Null(result.Extension);
                Assert.Equal(6, result.TotalCount);
                Assert.Equal(6, result.FacetTotal);
            }

            foreach (string excluded in new[] { "mp4", "webp", "exe", "jpeg" })
            {
                CatalogQueryResult result = engine.Execute(new CatalogQuery { Extension = excluded });
                Assert.Equal(excluded, result.Extension);
                Assert.Empty(result.Items);
                Assert.Equal(0, result.TotalCount);
                Assert.Equal(0, result.FacetTotal);
                Assert.Equal(7, result.FacetCounts.Count);
                Assert.All(result.FacetCounts.Values, count => Assert.Equal(0, count));
            }
        }

        [Fact]
        public void SearchAndExtension_CombineIntoFacetsAndTotals()
        {
            CatalogQueryEngine engine = new SampleCatalog().Engine;

            CatalogQueryResult heroPng = engine.Execute(new CatalogQuery("hero", extension: "png"));
            AssertIds(new[] { "hero-walk" }, heroPng);
            Assert.Equal(1, heroPng.TotalCount);
            Assert.Equal(1, heroPng.FacetTotal);
            Assert.Equal("png", heroPng.Extension);
            AssertFacets(
                heroPng,
                Facet("fx", 1),
                Facet("seq", 1),
                Facet("water", 1),
                Facet("ui", 0),
                Facet("concept", 0),
                Facet("sketch", 0),
                Facet("fire", 0));

            CatalogQueryResult heroJpg = engine.Execute(new CatalogQuery("hero", extension: "jpg"));
            AssertIds(new[] { "hero-run" }, heroJpg);
            Assert.Equal(1, heroJpg.TotalCount);
            Assert.Equal(1, heroJpg.FacetTotal);
            AssertFacets(heroJpg, Facet("fx", 1), Facet("seq", 1), Facet("water", 0));

            CatalogQueryResult heroTga = engine.Execute(new CatalogQuery("hero", extension: "tga"));
            Assert.Empty(heroTga.Items);
            Assert.Equal(0, heroTga.TotalCount);
            Assert.Equal(0, heroTga.FacetTotal);
            Assert.All(heroTga.FacetCounts.Values, count => Assert.Equal(0, count));

            AssertIds(new[] { "hero-walk" }, engine.Execute(new CatalogQuery("character", extension: "png")));
            AssertIds(new[] { "fire-loop" }, engine.Execute(new CatalogQuery("seamless", extension: "tga")));
            Assert.Empty(engine.Execute(new CatalogQuery("seamless", extension: "jpg")).Items);
        }

        private static readonly string[] FolderIds = { "fx", "seq", "water", "fire", "ui", "concept", "sketch" };

        [Fact]
        public void FolderFilter_TotalAlwaysEqualsSelectedFolderFacet_ForAllSearchAndExtensionCombos()
        {
            var sample = new SampleCatalog();
            CatalogSnapshot snapshot = sample.Snapshot;
            CatalogQueryEngine engine = sample.Engine;
            string[] searches = { null, "", "hero", "hero character", "vfx", "character" };
            string[] extensions = { null, "", "png", "jpg", "tga", "mp4" };
            string[] folderFilters = new string[] { null, "", "unknown", "fx", "seq", "water", "fire", "ui", "concept", "sketch" };

            foreach (string search in searches)
            {
                foreach (string extension in extensions)
                {
                    CatalogQueryResult baseline = engine.Execute(new CatalogQuery(search, null, extension));
                    foreach (string folderId in folderFilters)
                    {
                        CatalogQueryResult result = engine.Execute(new CatalogQuery(search, folderId, extension));
                        bool known = folderId != null && snapshot.FoldersById.ContainsKey(folderId);

                        Assert.Equal(baseline.FacetTotal, result.FacetTotal);
                        Assert.Equal(baseline.FacetCounts.Count, result.FacetCounts.Count);
                        foreach (string id in FolderIds)
                            Assert.Equal(baseline.FacetCounts[id], result.FacetCounts[id]);
                        Assert.Equal(result.FacetCounts.Count, result.FacetCounts.Keys.Distinct(StringComparer.Ordinal).Count());

                        if (known)
                        {
                            Assert.Equal(folderId, result.SelectedFolderId);
                            Assert.Equal(result.FacetCounts[folderId], result.TotalCount);
                            Assert.True(result.TotalCount <= result.FacetTotal);
                        }
                        else
                        {
                            Assert.Null(result.SelectedFolderId);
                            Assert.Equal(result.FacetTotal, result.TotalCount);
                            AssertIds(TestData.Ids(baseline.Items), result);
                        }
                        Assert.Equal(result.TotalCount, result.Items.Count);
                    }
                }
            }
        }

        [Fact]
        public void FolderFilter_SelectsWholeSubtree_AndDoesNotAlterFacets()
        {
            var sample = new SampleCatalog();
            CatalogSnapshot snapshot = sample.Snapshot;
            CatalogQueryEngine engine = sample.Engine;
            CatalogQueryResult all = engine.Execute(new CatalogQuery());
            var expectedCounts = new Dictionary<string, int>
            {
                { "fx", 5 }, { "seq", 4 }, { "water", 3 }, { "fire", 0 },
                { "ui", 1 }, { "concept", 1 }, { "sketch", 1 }
            };
            var expectedIds = new Dictionary<string, string[]>
            {
                { "fx", new[] { "ui-button", "hero-walk", "hero-run", "asset-0042", "fire-loop" } },
                { "seq", new[] { "hero-walk", "hero-run", "asset-0042", "fire-loop" } },
                { "water", new[] { "hero-walk", "asset-0042", "fire-loop" } },
                { "fire", new string[0] },
                { "ui", new[] { "ui-button" } },
                { "concept", new[] { "concept-hero" } },
                { "sketch", new[] { "concept-hero" } }
            };

            foreach (KeyValuePair<string, int> pair in expectedCounts)
            {
                CatalogFolderNode selected = snapshot.FindFolder(pair.Key);
                CatalogQueryResult result = engine.Execute(new CatalogQuery(null, pair.Key));

                Assert.Equal(pair.Key, result.SelectedFolderId);
                Assert.Equal(pair.Value, result.TotalCount);
                Assert.Equal(pair.Value, result.FacetCounts[pair.Key]);
                Assert.Equal(pair.Value, result.Items.Count);
                AssertIds(expectedIds[pair.Key], result);
                Assert.Equal(all.FacetTotal, result.FacetTotal);
                foreach (string id in FolderIds)
                    Assert.Equal(all.FacetCounts[id], result.FacetCounts[id]);

                foreach (EagleItem item in result.Items)
                {
                    Assert.True(
                        item.folders.Any(folderId =>
                        {
                            CatalogFolderNode node = snapshot.FindFolder(folderId);
                            return node != null && selected.Contains(node);
                        }),
                        "Selected folder should contain one of the item's folders: " + item.id);
                }
            }

            // Parent filter includes children; child filter excludes items assigned only to the parent.
            CatalogQueryResult heroInFx = engine.Execute(new CatalogQuery("hero", "fx"));
            AssertIds(new[] { "hero-walk", "hero-run" }, heroInFx);
            Assert.Equal(2, heroInFx.TotalCount);
            Assert.Equal(heroInFx.FacetCounts["fx"], heroInFx.TotalCount);
            Assert.Equal(3, heroInFx.FacetTotal);
            // Facets stay global: concept-hero matches "hero" even while browsing fx.
            Assert.Equal(1, heroInFx.FacetCounts["sketch"]);

            CatalogQueryResult heroInSeq = engine.Execute(new CatalogQuery("hero", "seq"));
            AssertIds(new[] { "hero-walk", "hero-run" }, heroInSeq);
            Assert.Equal(2, heroInSeq.TotalCount);
            Assert.Equal(heroInSeq.FacetCounts["seq"], heroInSeq.TotalCount);
            Assert.Equal(3, heroInSeq.FacetTotal);

            // Selecting a folder with no matching items still returns the unfiltered facet totals.
            CatalogQueryResult noneInFire = engine.Execute(new CatalogQuery("hero", "fire"));
            Assert.Empty(noneInFire.Items);
            Assert.Equal(0, noneInFire.TotalCount);
            Assert.Equal(0, noneInFire.FacetCounts["fire"]);
            Assert.Equal(3, noneInFire.FacetTotal);
            Assert.Equal(2, noneInFire.FacetCounts["fx"]);

            // Extension + folder + search together.
            CatalogQueryResult pngInSeq = engine.Execute(new CatalogQuery("hero", "seq", "png"));
            AssertIds(new[] { "hero-walk" }, pngInSeq);
            Assert.Equal(1, pngInSeq.TotalCount);
            Assert.Equal(pngInSeq.FacetCounts["seq"], pngInSeq.TotalCount);
            CatalogQueryResult jpgInFx = engine.Execute(new CatalogQuery("hero", "fx", "jpg"));
            AssertIds(new[] { "hero-run" }, jpgInFx);
            Assert.Equal(jpgInFx.FacetCounts["fx"], jpgInFx.TotalCount);
        }

        [Fact]
        public void FolderFilter_NullEmptyOrUnknown_MeansAllFolders()
        {
            CatalogQueryEngine engine = new SampleCatalog().Engine;

            foreach (string folderId in new[] { null, "", "does-not-exist" })
            {
                CatalogQueryResult result = engine.Execute(new CatalogQuery("hero", folderId));
                Assert.Null(result.SelectedFolderId);
                AssertIds(new[] { "hero-walk", "hero-run", "concept-hero" }, result);
                Assert.Equal(3, result.TotalCount);
                Assert.Equal(3, result.FacetTotal);
                Assert.Equal(2, result.FacetCounts["fx"]);
                Assert.Equal(1, result.FacetCounts["sketch"]);
            }
        }

        [Fact]
        public void QueryObject_IsReadOnlyToTheEngine_AndSortAliasWorks()
        {
            CatalogQueryEngine engine = new SampleCatalog().Engine;
            var query = new CatalogQuery("hero", "fx", "png", CatalogSortMode.Name);

            CatalogQueryResult first = engine.Execute(query);
            CatalogQueryResult second = engine.Execute(query);

            Assert.Equal("hero", query.Search);
            Assert.Equal("fx", query.FolderId);
            Assert.Equal("png", query.Extension);
            Assert.Equal(CatalogSortMode.Name, query.SortMode);
            Assert.NotSame(first, second);
            AssertIds(new[] { "hero-walk" }, first);
            Assert.Equal(TestData.Ids(first.Items), TestData.Ids(second.Items));
            Assert.Equal(first.TotalCount, second.TotalCount);
            Assert.Equal(first.FacetTotal, second.FacetTotal);

            var aliasQuery = new CatalogQuery { Search = "hero", Sort = CatalogSortMode.Name };
            Assert.Equal(CatalogSortMode.Name, aliasQuery.SortMode);
            aliasQuery.SortMode = CatalogSortMode.Size;
            Assert.Equal(CatalogSortMode.Size, aliasQuery.Sort);
            CatalogQueryResult sized = engine.Execute(aliasQuery);
            AssertIds(new[] { "concept-hero", "hero-run", "hero-walk" }, sized);
        }

        [Fact]
        public void Execute_NullQueryAndUnknownSortMode_FallBackSafely()
        {
            CatalogQueryEngine engine = new SampleCatalog().Engine;

            CatalogQueryResult defaults = engine.Execute(null);
            AssertIds(
                new[] { "ui-button", "hero-walk", "hero-run", "asset-0042", "fire-loop", "concept-hero" },
                defaults);
            Assert.Equal(CatalogSortMode.RelevanceOrNewest, defaults.SortMode);
            Assert.False(defaults.UsedRelevance);

            CatalogQueryResult invalidSort = engine.Execute(new CatalogQuery
            {
                Search = "hero",
                SortMode = (CatalogSortMode)999
            });
            Assert.Equal(CatalogSortMode.RelevanceOrNewest, invalidSort.SortMode);
            Assert.True(invalidSort.UsedRelevance);
            // Both name-prefix items score 1; concept-hero only contains the term and has score 2.
            AssertIds(new[] { "hero-walk", "hero-run", "concept-hero" }, invalidSort);
        }
    }
}
