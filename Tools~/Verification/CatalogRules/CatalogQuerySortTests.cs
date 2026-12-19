using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;

namespace Yedan.EagleTexturePicker.CatalogRules
{
    /// <summary>
    /// Eight importable rows with controlled names, notes, tags, ids, modified
    /// times, areas and sizes. Tag/annotation order is intentionally opposite
    /// to their modified times so relevance precedence is observable.
    /// </summary>
    internal sealed class SortFixture
    {
        public SortFixture()
        {
            EagleLibraryData data = TestData.Library(
                "Sort Library",
                @"Q:\Eagle\Sort",
                TestData.Folder("all", "All"));
            Items = new[]
            {
                TestData.Item(
                    "a-exact", "Hero", size: 500, width: 100, height: 100,
                    annotation: "none", tags: new[] { "Misc" }, folders: new[] { "all" },
                    lastModified: 100, modificationTime: 9999),
                TestData.Item(
                    "b-prefix", "Hero Sword", size: 700, width: 50, height: 100,
                    annotation: "blade", tags: new[] { "Weapon" }, folders: new[] { "all" },
                    lastModified: 900),
                TestData.Item(
                    "c-contain", "My Hero Portrait", size: 800, width: 200, height: 100,
                    annotation: "face", tags: new[] { "Character" }, folders: new[] { "all" },
                    lastModified: 800),
                TestData.Item(
                    "hero", "Unrelated Relic", size: 900, width: 10, height: 10,
                    annotation: "ancient object", tags: new[] { "Relic" }, folders: new[] { "all" },
                    lastModified: 700),
                TestData.Item(
                    "d-tag", "Flame Burst", size: 1000, width: 20, height: 20,
                    annotation: "bright flame", tags: new[] { "Hero", "VFX" }, folders: new[] { "all" },
                    lastModified: 450),
                TestData.Item(
                    "e-note", "Dragon Scale", size: 1100, width: 30, height: 30,
                    annotation: "hero armor detail", tags: new[] { "Material" }, folders: new[] { "all" },
                    lastModified: 550),
                TestData.Item(
                    "hero-extra", "Stone Wall", size: 1200, width: 40, height: 40,
                    annotation: "rough", tags: new[] { "Environment" }, folders: new[] { "all" },
                    lastModified: 400),
                TestData.Item(
                    "g-reversed", "Sword of the Hero", size: 600, width: 60, height: 60,
                    annotation: "legend", tags: new[] { "Weapon" }, folders: new[] { "all" },
                    lastModified: 950)
            };
            Snapshot = new CatalogSnapshot(data, Items);
            Engine = new CatalogQueryEngine(Snapshot);
        }

        public EagleItem[] Items { get; }

        public CatalogSnapshot Snapshot { get; }

        public CatalogQueryEngine Engine { get; }
    }

    public sealed class CatalogQuerySortTests
    {
        private static readonly string[] NameOrder =
        {
            "e-note", "d-tag", "a-exact", "b-prefix", "c-contain", "hero-extra", "g-reversed", "hero"
        };

        private static readonly string[] ModifiedOrder =
        {
            "g-reversed", "b-prefix", "c-contain", "hero", "e-note", "d-tag", "hero-extra", "a-exact"
        };

        private static readonly string[] ResolutionOrder =
        {
            "c-contain", "a-exact", "b-prefix", "g-reversed", "hero-extra", "e-note", "d-tag", "hero"
        };

        private static readonly string[] SizeOrder =
        {
            "hero-extra", "e-note", "d-tag", "hero", "c-contain", "b-prefix", "g-reversed", "a-exact"
        };

        [Fact]
        public void RelevanceOrNewest_WithSearch_OrdersByLegacyScoreBucketsThenModifiedThenName()
        {
            var fixture = new SortFixture();

            CatalogQueryResult result = fixture.Engine.Execute(new CatalogQuery("hero"));
            string[] expected =
            {
                // score 0: id exact (checked after name-contains in legacy, still returns 0) and name exact
                "hero", "a-exact",
                // score 1: name prefix
                "b-prefix",
                // score 2: name contains, newest first (g-reversed 950 before c-contain 800)
                "g-reversed", "c-contain",
                // score 3: tag contains (despite older modified time than the annotation hit below)
                "d-tag",
                // score 4: annotation contains
                "e-note",
                // score 5: matched only because the id contains the term
                "hero-extra"
            };

            Assert.Equal(expected, TestData.Ids(result.Items));
            Assert.Equal(8, result.TotalCount);
            Assert.Equal(8, result.FacetTotal);
            Assert.Equal(8, result.FacetCounts["all"]);
            Assert.True(result.UsedRelevance);
            Assert.Equal(CatalogSortMode.RelevanceOrNewest, result.SortMode);

            var order = TestData.Ids(result.Items).ToList();
            Assert.True(order.IndexOf("hero") < order.IndexOf("a-exact"));
            Assert.True(order.IndexOf("hero") < order.IndexOf("b-prefix")); // id exact score 0 beats prefix 1
            Assert.True(order.IndexOf("b-prefix") < order.IndexOf("g-reversed")); // prefix 1 beats contains 2
            Assert.True(order.IndexOf("g-reversed") < order.IndexOf("d-tag")); // name contains 2 beats tag 3
            Assert.True(order.IndexOf("d-tag") < order.IndexOf("e-note")); // tag 3 beats annotation 4
            Assert.True(order.IndexOf("e-note") < order.IndexOf("hero-extra")); // annotation 4 beats fallback 5

            // Leading/trailing whitespace and case do not change relevance scoring.
            CatalogQueryResult trimmed = fixture.Engine.Execute(new CatalogQuery("  HERO  "));
            Assert.Equal(expected, TestData.Ids(trimmed.Items));
            Assert.True(trimmed.UsedRelevance);
        }

        [Fact]
        public void Relevance_MultiTermFilterIsAnded_ButScoreUsesWholeTrimmedQueryLikeLegacy()
        {
            var fixture = new SortFixture();

            // Both rows contain "hero" and "sword", but only "Hero Sword" contains the whole phrase.
            CatalogQueryResult phrase = fixture.Engine.Execute(new CatalogQuery("hero sword"));
            Assert.Equal(new[] { "b-prefix", "g-reversed" }, TestData.Ids(phrase.Items));
            Assert.Equal(2, phrase.TotalCount);
            Assert.Equal(2, phrase.FacetTotal);
            Assert.True(phrase.UsedRelevance);

            // With a comma and no space, the legacy scorer sees "hero,sword" as one
            // phrase: neither name contains it, so both rows fall back to score 5
            // and are ordered by modified time (g-reversed 950 before b-prefix 900).
            CatalogQueryResult comma = fixture.Engine.Execute(new CatalogQuery("hero,sword"));
            Assert.Equal(new[] { "g-reversed", "b-prefix" }, TestData.Ids(comma.Items));

            // "hero" rows with no "sword" are filtered out even though their relevance score would be high.
            Assert.Equal(new[] { "b-prefix", "g-reversed" }, TestData.Ids(fixture.Engine.Execute(new CatalogQuery("hero sword")).Items));
            Assert.Empty(fixture.Engine.Execute(new CatalogQuery("hero missing")).Items);
        }

        [Fact]
        public void RelevanceOrNewest_WithoutSearchTerms_FallsBackToNewestModified()
        {
            var fixture = new SortFixture();

            foreach (CatalogQuery query in new[]
            {
                new CatalogQuery(),
                new CatalogQuery(null, null, null, CatalogSortMode.RelevanceOrNewest),
                new CatalogQuery("   "),
                new CatalogQuery(" , ")
            })
            {
                CatalogQueryResult result = fixture.Engine.Execute(query);
                Assert.Equal(ModifiedOrder, TestData.Ids(result.Items));
                Assert.False(result.UsedRelevance);
                Assert.Equal(CatalogSortMode.RelevanceOrNewest, result.SortMode);
            }
        }

        [Fact]
        public void ExplicitSortModes_UseLegacyDescendingKeysAndNameTieBreak()
        {
            var fixture = new SortFixture();
            var expectations = new Dictionary<CatalogSortMode, string[]>
            {
                { CatalogSortMode.Name, NameOrder },
                { CatalogSortMode.Modified, ModifiedOrder },
                { CatalogSortMode.Resolution, ResolutionOrder },
                { CatalogSortMode.Size, SizeOrder }
            };

            CultureInfo previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("en-US");

                foreach (KeyValuePair<CatalogSortMode, string[]> expectation in expectations)
                {
                    CatalogQueryResult result = fixture.Engine.Execute(
                        new CatalogQuery(null, null, null, expectation.Key));
                    Assert.Equal(expectation.Value, TestData.Ids(result.Items));
                    Assert.Equal(8, result.TotalCount);
                    Assert.Equal(8, result.FacetTotal);
                    Assert.Equal(expectation.Key, result.SortMode);
                    Assert.False(result.UsedRelevance);
                }

                // Modified uses lastModified, never modificationTime (a-exact has modificationTime 9999).
                CatalogQueryResult modified = fixture.Engine.Execute(new CatalogQuery(null, null, null, CatalogSortMode.Modified));
                Assert.Equal("a-exact", TestData.Ids(modified.Items).Last());

                // An explicit sort mode still wins when search terms are present.
                CatalogQueryResult nameWithSearch = fixture.Engine.Execute(
                    new CatalogQuery("hero", null, null, CatalogSortMode.Name));
                Assert.Equal(NameOrder, TestData.Ids(nameWithSearch.Items));
                Assert.False(nameWithSearch.UsedRelevance);
                CatalogQueryResult sizeWithSearch = fixture.Engine.Execute(
                    new CatalogQuery("hero", null, null, CatalogSortMode.Size));
                Assert.Equal(SizeOrder, TestData.Ids(sizeWithSearch.Items));
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        [Fact]
        public void NameSort_UsesCurrentCultureIgnoreCase_NotOrdinal()
        {
            EagleLibraryData data = TestData.Library("Name culture", @"C:\NameCulture", TestData.Folder("all", "All"));
            var snapshot = new CatalogSnapshot(
                data,
                new[]
                {
                    TestData.Item("upper", "Beta", folders: new[] { "all" }),
                    TestData.Item("lower", "alpha", folders: new[] { "all" }),
                    TestData.Item("cap", "Istanbul", folders: new[] { "all" }),
                    TestData.Item("small", "item", folders: new[] { "all" })
                });
            var engine = new CatalogQueryEngine(snapshot);

            CultureInfo previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("en-US");
                CatalogQueryResult result = engine.Execute(new CatalogQuery(null, null, null, CatalogSortMode.Name));

                // Ordinal would put "Beta"/"Istanbul" (uppercase) first; culture-aware ignores case.
                Assert.Equal(new[] { "lower", "upper", "cap", "small" }, TestData.Ids(result.Items));
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        [Fact]
        public void Sorting_TiesBreakByNameThenId_AndAreDeterministicAcrossInputOrders()
        {
            EagleLibraryData data = TestData.Library("Tie", @"C:\Tie");
            EagleItem[] items =
            {
                TestData.Item("id-c", "SAME", size: 100, width: 10, height: 10, lastModified: 20),
                TestData.Item("id-b", "Same", size: 100, width: 10, height: 10, lastModified: 20),
                TestData.Item("id-a", "same", size: 100, width: 10, height: 10, lastModified: 20),
                TestData.Item("m2", "Beta", size: 200, width: 10, height: 10, lastModified: 30),
                TestData.Item("m1", "Alpha", size: 200, width: 10, height: 10, lastModified: 30),
                TestData.Item("m3", "Gamma", size: 100, width: 5, height: 5, lastModified: 40)
            };
            var forward = new CatalogQueryEngine(new CatalogSnapshot(data, items));
            var reversed = new CatalogQueryEngine(new CatalogSnapshot(data, items.Reverse().ToArray()));

            var expectations = new Dictionary<CatalogSortMode, string[]>
            {
                { CatalogSortMode.Name, new[] { "m1", "m2", "m3", "id-a", "id-b", "id-c" } },
                { CatalogSortMode.Modified, new[] { "m3", "m1", "m2", "id-a", "id-b", "id-c" } },
                { CatalogSortMode.Resolution, new[] { "m1", "m2", "id-a", "id-b", "id-c", "m3" } },
                { CatalogSortMode.Size, new[] { "m1", "m2", "m3", "id-a", "id-b", "id-c" } },
                { CatalogSortMode.RelevanceOrNewest, new[] { "m3", "m1", "m2", "id-a", "id-b", "id-c" } }
            };

            CultureInfo previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("en-US");
                foreach (KeyValuePair<CatalogSortMode, string[]> expectation in expectations)
                {
                    for (int run = 0; run < 5; run++)
                    {
                        CatalogQueryResult first = forward.Execute(new CatalogQuery(null, null, null, expectation.Key));
                        CatalogQueryResult second = reversed.Execute(new CatalogQuery(null, null, null, expectation.Key));
                        Assert.Equal(expectation.Value, TestData.Ids(first.Items));
                        Assert.Equal(expectation.Value, TestData.Ids(second.Items));
                    }
                }

                string[] relevant = TestData.Ids(
                    forward.Execute(new CatalogQuery("same")).Items);
                Assert.Equal(new[] { "id-a", "id-b", "id-c" }, relevant);
                Assert.Equal(
                    relevant,
                    TestData.Ids(reversed.Execute(new CatalogQuery("same")).Items));
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        [Fact]
        public void SizeSort_PreparedNameKeys_MatchCultureIgnoreCaseAndOrdinalIdTieBreak()
        {
            CultureInfo previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("en-US");
                var data = new EagleLibraryData
                {
                    library = new EagleLibraryDescriptor { path = @"Q:\SortTieKeys", name = "Sort Tie Keys" },
                    folders = new EagleFolder[0]
                };
                string[] names =
                {
                    "Éclair", "eclair", "alpha", "Alpha", "a-b", "ab",
                    "中文", "Zeta", "å", "A", "Istanbul", "item"
                };
                var items = new List<EagleItem>();
                for (int i = 0; i < names.Length; i++)
                {
                    items.Add(new EagleItem
                    {
                        id = "tie-" + i.ToString("D2", CultureInfo.InvariantCulture),
                        name = names[i], ext = "png", size = 500,
                        width = 16, height = 16, tags = new string[0], folders = new string[0],
                        lastModified = 100 + i
                    });
                }
                items.Add(new EagleItem
                {
                    id = "larger", name = "zzz", ext = "png", size = 900,
                    width = 16, height = 16, tags = new string[0], folders = new string[0],
                    lastModified = 200
                });
                var oracle = new List<EagleItem>(items);
                oracle.Sort((left, right) =>
                {
                    int bySize = right.size.CompareTo(left.size);
                    if (bySize != 0)
                        return bySize;
                    int byName = StringComparer.CurrentCultureIgnoreCase.Compare(left.name, right.name);
                    return byName != 0 ? byName : string.CompareOrdinal(left.id, right.id);
                });
                var engine = new CatalogQueryEngine(new CatalogSnapshot(data, items.ToArray()));
                CatalogQueryResult result = engine.Execute(
                    new CatalogQuery(null, null, null, CatalogSortMode.Size));
                Assert.Equal(oracle.Select(item => item.id), TestData.Ids(result.Items));
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }
    }
}
