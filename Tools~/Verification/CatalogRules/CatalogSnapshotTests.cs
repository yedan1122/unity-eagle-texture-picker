using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Yedan.EagleTexturePicker.CatalogRules
{
    public sealed class CatalogSnapshotTests
    {
        [Fact]
        public void Ingestion_NormalizesExtAndSkipsNullDeletedEmptyAndDuplicateIds()
        {
            var sample = new SampleCatalog();
            CatalogSnapshot snapshot = sample.Snapshot;

            Assert.Equal(11, snapshot.SourceItemCount);
            Assert.Equal(7, snapshot.TotalCount);
            Assert.Equal(6, snapshot.ImportableCount);
            Assert.Equal(1, snapshot.NonImportableCount);
            Assert.Equal(4, snapshot.SkippedItemCount);
            Assert.Equal(
                new[] { "hero-walk", "hero-run", "fire-loop", "ui-button", "concept-hero", "asset-0042", "trailer" },
                TestData.Ids(snapshot.Items));

            EagleItem walk = snapshot.GetItem("hero-walk");
            Assert.Equal("Hero Walk", walk.name);
            Assert.Equal("png", walk.ext);
            Assert.Equal("armor loop", walk.annotation);
            Assert.Equal("https://example.test/hero-walk", walk.url);
            Assert.Equal(101, walk.modificationTime);
            Assert.Equal(500, walk.lastModified);
            Assert.Equal(256, walk.width);
            Assert.Equal(256, walk.height);
            Assert.Equal(1000, walk.size);
            Assert.False(walk.isDeleted);
            Assert.Equal(new[] { "Character", "Walk" }, walk.tags);
            Assert.Equal(new[] { "water" }, walk.folders);

            // The later duplicate is ignored even though it uses a different ext/folder.
            Assert.Equal("png", snapshot.GetItem("hero-walk").ext);
            Assert.Equal("jpg", snapshot.GetItem("hero-run").ext);
            Assert.Equal("tga", snapshot.GetItem("fire-loop").ext);
            Assert.False(snapshot.ContainsItem("deleted-hero"));
            Assert.False(snapshot.ContainsItem(""));
            Assert.False(snapshot.TryGetItem("deleted-hero", out EagleItem deleted));
            Assert.Null(deleted);
            Assert.Null(snapshot.GetItem("deleted-hero"));
            Assert.Null(snapshot.GetItem(null));
            Assert.False(snapshot.ContainsItem(null));

            // Returned items are copies: mutating them cannot reach the snapshot.
            walk.tags[0] = "Mutated";
            walk.folders[0] = "ui";
            Assert.Equal("Character", snapshot.GetItem("hero-walk").tags[0]);
            Assert.Equal("water", snapshot.GetItem("hero-walk").folders[0]);
        }

        [Fact]
        public void Ingestion_NullNameBecomesEmpty_WhitespaceNamePreserved_ExtRulesMatchLegacy()
        {
            EagleItem[] items =
            {
                TestData.Item("a", null, " .PNG "),
                TestData.Item("b", "  Spaced  ", ""),
                TestData.Item("c", null, "..JpG")
            };
            var snapshot = new CatalogSnapshot(TestData.Library("L", @"C:\L"), items);

            Assert.Equal(string.Empty, snapshot.GetItem("a").name);
            Assert.Equal("png", snapshot.GetItem("a").ext);
            // Legacy normalization only replaced a null name; it did not trim it.
            Assert.Equal("  Spaced  ", snapshot.GetItem("b").name);
            Assert.Equal(string.Empty, snapshot.GetItem("b").ext);
            Assert.Equal(string.Empty, snapshot.GetItem("c").name);
            Assert.Equal("jpg", snapshot.GetItem("c").ext);

            Assert.Equal(3, snapshot.TotalCount);
            Assert.Equal(2, snapshot.ImportableCount);
            Assert.Equal(1, snapshot.NonImportableCount);
        }

        [Fact]
        public void FolderTree_PreservesThreeLevelsParentLinksChildrenAndPaths()
        {
            CatalogSnapshot snapshot = new SampleCatalog().Snapshot;

            Assert.Equal(7, snapshot.FolderCount);
            Assert.Equal(7, snapshot.FoldersById.Count);
            Assert.Equal(new[] { "fx", "concept" }, snapshot.FolderRoots.Select(node => node.Id));

            CatalogFolderNode fx = snapshot.FindFolder("fx");
            Assert.NotNull(fx);
            Assert.Null(fx.Parent);
            Assert.Null(fx.ParentId);
            Assert.True(fx.IsRoot);
            Assert.Equal(0, fx.Depth);
            Assert.Equal("fx", fx.Id);
            Assert.Equal("特效纹理素材", fx.Name);
            Assert.Equal("特效纹理素材", fx.Path);
            Assert.Equal("description:特效纹理素材", fx.Description);
            Assert.Equal(new[] { "folder-tag" }, fx.Tags);
            Assert.Equal(new[] { "seq", "ui" }, fx.Children.Select(node => node.Id));
            Assert.True(fx.HasChildren);
            Assert.Same(fx, snapshot.FoldersById["fx"]);

            CatalogFolderNode seq = snapshot.FindFolder("seq");
            Assert.Same(fx, seq.Parent);
            Assert.Equal("fx", seq.ParentId);
            Assert.Equal(1, seq.Depth);
            Assert.Equal("特效纹理素材 / 序列帧", seq.Path);
            Assert.Equal(new[] { "water", "fire" }, seq.Children.Select(node => node.Id));

            CatalogFolderNode water = snapshot.FindFolder("water");
            Assert.Same(seq, water.Parent);
            Assert.Equal("seq", water.ParentId);
            Assert.Equal(2, water.Depth);
            Assert.Equal("特效纹理素材 / 序列帧 / 水与流体", water.Path);
            Assert.Equal("特效纹理素材 / 序列帧 / 水与流体", snapshot.GetFolderPath("water"));
            Assert.False(water.HasChildren);
            Assert.Empty(water.Children);
            Assert.True(fx.Contains(water));
            Assert.True(seq.Contains(water));
            Assert.True(water.Contains(water));
            Assert.False(water.Contains(fx));
            Assert.False(fx.Contains(null));

            CatalogFolderNode sketch = snapshot.FindFolder("sketch");
            Assert.Equal(1, sketch.Depth);
            Assert.Equal("概念图 / 草图", sketch.Path);
            Assert.Same(snapshot.FindFolder("concept"), sketch.Parent);
            Assert.Equal("特效纹理素材 / 界面", snapshot.GetFolderPath("ui"));

            Assert.Equal(string.Empty, snapshot.GetFolderPath("missing"));
            Assert.Equal(string.Empty, snapshot.GetFolderPath(null));
            Assert.Null(snapshot.FindFolder("missing"));
            Assert.Null(snapshot.FindFolder(null));
            Assert.False(snapshot.TryGetFolder("", out CatalogFolderNode missing));
            Assert.Null(missing);
        }

        [Fact]
        public void FolderTree_SkipsNullEmptyAndDuplicateIds_AndGuardsCycles()
        {
            EagleFolder firstChild = TestData.Folder("dup-child", "Child");
            EagleFolder duplicate = TestData.Folder("dup", "First", firstChild);
            duplicate.children = new[]
            {
                firstChild,
                duplicate,
                TestData.Folder("dup-child", "Duplicate Child"),
                TestData.Folder("dup-child-2", "Child2")
            };

            EagleLibraryData data = TestData.Library(
                "L",
                @"C:\L",
                null,
                TestData.Folder("", "Empty id", TestData.Folder("orphan", "Orphan child")),
                duplicate,
                TestData.Folder("dup", "Second", TestData.Folder("second-child", "Second child")),
                TestData.Folder("root", "Root"));

            var snapshot = new CatalogSnapshot(data, null);

            Assert.Equal(new[] { "dup", "root" }, snapshot.FolderRoots.Select(node => node.Id));
            Assert.Equal("First", snapshot.FindFolder("dup").Name);
            Assert.Equal(
                new[] { "dup-child", "dup-child-2" },
                snapshot.FindFolder("dup").Children.Select(node => node.Id));
            Assert.Equal("First / Child", snapshot.GetFolderPath("dup-child"));
            Assert.Equal("First / Child2", snapshot.GetFolderPath("dup-child-2"));
            Assert.Equal("Root", snapshot.GetFolderPath("root"));
            Assert.Null(snapshot.FindFolder("orphan"));
            Assert.Null(snapshot.FindFolder("second-child"));
            Assert.Equal(4, snapshot.FolderCount);

            // A self-referencing folder id is ignored on the second visit.
            var loop = TestData.Folder("loop", "Loop");
            loop.children = new[] { loop };
            var loopSnapshot = new CatalogSnapshot(TestData.Library("Loop", @"C:\Loop", loop), null);
            Assert.Single(loopSnapshot.FolderRoots);
            Assert.Equal(1, loopSnapshot.FolderCount);
            Assert.False(loopSnapshot.FolderRoots[0].HasChildren);
        }

        [Fact]
        public void LibraryIdentity_IsDeterministicAndDistinguishesNameAndPath()
        {
            CatalogSnapshot baseline = CatalogSnapshot.Create(
                TestData.Library("Demo Library", @"Q:\Eagle\LibA"),
                null);
            CatalogSnapshot normalizedVariant = CatalogSnapshot.Create(
                TestData.Library("  Demo Library  ", "Q:/Eagle/LibA/"),
                null);
            CatalogSnapshot sameNameOtherPath = CatalogSnapshot.Create(
                TestData.Library("Demo Library", @"Q:\Eagle\LibB"),
                null);
            CatalogSnapshot otherNameSamePath = CatalogSnapshot.Create(
                TestData.Library("Other Library", @"Q:\Eagle\LibA"),
                null);

            Assert.Equal("Demo Library", baseline.LibraryName);
            Assert.Equal("Q:/Eagle/LibA", baseline.LibraryPath);
            Assert.Matches("^[0-9a-f]{64}$", baseline.LibraryKey);
            Assert.Equal(baseline.LibraryKey, normalizedVariant.LibraryKey);
            Assert.Equal(baseline.LibraryPath, normalizedVariant.LibraryPath);
            Assert.NotEqual(baseline.LibraryKey, sameNameOtherPath.LibraryKey);
            Assert.NotEqual(baseline.LibraryKey, otherNameSamePath.LibraryKey);

            // The key is derived from library identity, not from items/folders.
            CatalogSnapshot sameIdentityWithContent = CatalogSnapshot.Create(
                TestData.Library("Demo Library", @"Q:\Eagle\LibA", TestData.Folder("f", "F")),
                new[] { TestData.Item("i", "I") });
            Assert.Equal(baseline.LibraryKey, sameIdentityWithContent.LibraryKey);

            CatalogSnapshot uncOne = CatalogSnapshot.Create(
                TestData.Library("N", @"\\Server\Share\Lib\"),
                null);
            CatalogSnapshot uncTwo = CatalogSnapshot.Create(
                TestData.Library("N", "//Server//Share/Lib//"),
                null);
            Assert.Equal("//Server/Share/Lib", uncOne.LibraryPath);
            Assert.Equal(uncOne.LibraryKey, uncTwo.LibraryKey);
        }

        [Fact]
        public void LibraryIdentity_UsesLeafPathAsNameFallbackAndHandlesMissingDescriptor()
        {
            CatalogSnapshot fallback = CatalogSnapshot.Create(
                TestData.Library("  ", @"Q:\Eagle\FallbackName\"),
                null);
            Assert.Equal("FallbackName", fallback.LibraryName);
            Assert.Equal("Q:/Eagle/FallbackName", fallback.LibraryPath);
            Assert.Matches("^[0-9a-f]{64}$", fallback.LibraryKey);

            CatalogSnapshot blankData = CatalogSnapshot.Create(new EagleLibraryData(), null);
            CatalogSnapshot nullData = CatalogSnapshot.Create(null, null);
            Assert.Equal(string.Empty, blankData.LibraryName);
            Assert.Equal(string.Empty, blankData.LibraryPath);
            Assert.Equal(string.Empty, nullData.LibraryName);
            Assert.Equal(string.Empty, nullData.LibraryPath);
            Assert.Equal(blankData.LibraryKey, nullData.LibraryKey);
            Assert.Matches("^[0-9a-f]{64}$", blankData.LibraryKey);
        }

        [Fact]
        public void ExtensionStats_OnlyCountActiveDeduplicatedImportableItems()
        {
            CatalogSnapshot snapshot = new SampleCatalog().Snapshot;

            Assert.Equal(6, snapshot.ImportableCount);
            Assert.Equal(snapshot.ImportableCount, snapshot.ExtensionCounts.Values.Sum());
            Assert.Equal(new[] { "png", "bmp", "jpg", "psd", "tga" }, snapshot.Extensions);
            Assert.Equal(2, snapshot.ExtensionCounts["png"]);
            Assert.Equal(1, snapshot.ExtensionCounts["bmp"]);
            Assert.Equal(1, snapshot.ExtensionCounts["jpg"]);
            Assert.Equal(1, snapshot.ExtensionCounts["psd"]);
            Assert.Equal(1, snapshot.ExtensionCounts["tga"]);
            Assert.False(snapshot.ExtensionCounts.ContainsKey("mp4"));

            string[] expected = { "png", "jpg", "jpeg", "tga", "bmp", "tif", "tiff", "psd", "exr", "hdr", "dds", "gif", "iff", "pict", "pic", "pct" };
            Assert.Equal(16, CatalogFileFormats.ImportableExtensions.Count);
            foreach (string ext in expected)
                Assert.Contains(ext, CatalogFileFormats.ImportableExtensions);

            Assert.True(CatalogFileFormats.IsImportableExtension(".PNG"));
            Assert.True(CatalogFileFormats.IsImportableExtension(" JpEg "));
            Assert.False(CatalogFileFormats.IsImportableExtension("mp4"));
            Assert.False(CatalogFileFormats.IsImportableExtension(""));
            Assert.False(CatalogFileFormats.IsImportableExtension(null));
            Assert.False(CatalogFileFormats.IsImportableExtension("   "));
            Assert.Equal("png", CatalogFileFormats.NormalizeExtension(" .PNG "));
            Assert.Equal("jpg", CatalogFileFormats.NormalizeExtension("..JpG"));
            Assert.Equal(string.Empty, CatalogFileFormats.NormalizeExtension(null));
            Assert.Equal(string.Empty, CatalogFileFormats.NormalizeExtension("."));
        }

        [Fact]
        public void Snapshot_IsNotAffectedByMutatingSourceObjectsAfterConstruction()
        {
            EagleFolder root = TestData.Folder("root", "Root", TestData.Folder("child", "Child"));
            EagleLibraryData data = TestData.Library("Original Library", @"Q:\Libs\Original", root);
            EagleItem[] raw =
            {
                TestData.Item(
                    "item-1",
                    "Original Name",
                    " .PNG ",
                    size: 123,
                    width: 10,
                    height: 20,
                    annotation: "original note",
                    tags: new[] { "original-tag" },
                    folders: new[] { "child" },
                    lastModified: 10)
            };
            var snapshot = new CatalogSnapshot(data, raw);
            var engine = new CatalogQueryEngine(snapshot);

            data.library.name = "Changed Library";
            data.library.path = @"X:\Changed";
            root.name = "Changed Root";
            root.description = "changed";
            root.tags[0] = "changed";
            root.children[0].name = "Changed Child";
            raw[0].name = "Changed Name";
            raw[0].ext = "bmp";
            raw[0].tags[0] = "changed-tag";
            raw[0].folders[0] = "root";
            raw[0].annotation = "changed note";
            raw[0] = TestData.Item("other", "Other", "jpg");

            Assert.Equal("Original Library", snapshot.LibraryName);
            Assert.Equal("Q:/Libs/Original", snapshot.LibraryPath);
            Assert.Equal("Root", snapshot.FolderRoots[0].Name);
            Assert.Equal("Root / Child", snapshot.FolderRoots[0].Children[0].Path);
            Assert.Equal("Root / Child", snapshot.GetFolderPath("child"));
            Assert.Equal("description:Root", snapshot.FolderRoots[0].Description);
            Assert.Equal("folder-tag", snapshot.FolderRoots[0].Tags[0]);

            EagleItem item = snapshot.GetItem("item-1");
            Assert.NotNull(item);
            Assert.Equal("Original Name", item.name);
            Assert.Equal("png", item.ext);
            Assert.Equal("original note", item.annotation);
            Assert.Equal("original-tag", item.tags[0]);
            Assert.Equal("child", item.folders[0]);
            Assert.Equal(123, item.size);
            Assert.Equal(10, item.width);
            Assert.Equal(20, item.height);
            Assert.False(snapshot.ContainsItem("other"));

            CatalogQueryResult result = engine.Execute(new CatalogQuery("original"));
            Assert.Equal(new[] { "item-1" }, TestData.Ids(result.Items));
            Assert.Equal(1, result.FacetTotal);
            Assert.Equal(1, result.FacetCounts["child"]);
            Assert.Equal(1, result.FacetCounts["root"]);
            Assert.Empty(engine.Execute(new CatalogQuery("changed")).Items);
        }

        [Fact]
        public void SnapshotAndResults_ExposeReadOnlyCollectionsAndDefensiveCopies()
        {
            var sample = new SampleCatalog();
            CatalogSnapshot snapshot = sample.Snapshot;
            CatalogQueryEngine engine = sample.Engine;

            CatalogQueryResult result = engine.Execute(new CatalogQuery("hero"));
            EagleItem walkResult = result.Items.First(item => item.id == "hero-walk");
            walkResult.name = "Hacked";
            walkResult.tags[0] = "Hacked";
            walkResult.folders[0] = "ui";
            walkResult.lastModified = long.MaxValue;

            Assert.Equal("Hero Walk", snapshot.GetItem("hero-walk").name);
            Assert.Equal("Character", snapshot.GetItem("hero-walk").tags[0]);
            Assert.Equal("water", snapshot.GetItem("hero-walk").folders[0]);
            Assert.Equal(500, snapshot.GetItem("hero-walk").lastModified);
            Assert.Equal(
                "Hero Walk",
                engine.Execute(new CatalogQuery("hero")).Items.First(item => item.id == "hero-walk").name);

            EagleItem copy = snapshot.GetItem("hero-walk");
            copy.tags[1] = "Hacked";
            Assert.Equal("Walk", snapshot.GetItem("hero-walk").tags[1]);

            Assert.Throws<NotSupportedException>(() =>
            {
                ((IList<CatalogFolderNode>)snapshot.FolderRoots)[0] = null;
            });
            Assert.Throws<NotSupportedException>(() =>
            {
                ((IList<CatalogFolderNode>)snapshot.FindFolder("fx").Children).Clear();
            });
            Assert.Throws<NotSupportedException>(() =>
            {
                ((IDictionary<string, CatalogFolderNode>)snapshot.FoldersById).Add("x", null);
            });
            Assert.Throws<NotSupportedException>(() =>
            {
                ((IDictionary<string, int>)snapshot.ExtensionCounts)["png"] = 999;
            });
            Assert.Throws<NotSupportedException>(() =>
            {
                ((IList<string>)snapshot.Extensions).Add("gif");
            });
            Assert.Throws<NotSupportedException>(() =>
            {
                ((IList<EagleItem>)snapshot.Items).Clear();
            });
            Assert.Throws<NotSupportedException>(() =>
            {
                ((IList<EagleItem>)result.Items).Clear();
            });
            Assert.Throws<NotSupportedException>(() =>
            {
                ((IDictionary<string, int>)result.FacetCounts)["water"] = 999;
            });
            Assert.True(((IList<EagleItem>)snapshot.Items).IsReadOnly);

            Assert.All(
                typeof(CatalogFolderNode).GetProperties(BindingFlags.Public | BindingFlags.Instance),
                property => Assert.Null(property.SetMethod));
            Assert.All(
                typeof(CatalogSnapshot).GetProperties(BindingFlags.Public | BindingFlags.Instance),
                property => Assert.Null(property.SetMethod));
            Assert.All(
                typeof(CatalogQueryResult).GetProperties(BindingFlags.Public | BindingFlags.Instance),
                property => Assert.Null(property.SetMethod));
        }

        [Fact]
        public void WithUpdatedItem_ReplacesOneRow_AndPreservesIdentityFoldersAndOtherRows()
        {
            var sample = new SampleCatalog();
            CatalogSnapshot original = sample.Snapshot;
            var fresh = TestData.Item(
                "hero-walk",
                "Hero Walk Revisited",
                " .gif ",
                size: 1111,
                width: 64,
                height: 32,
                annotation: "updated hero note",
                tags: new[] { "Updated", "Character" },
                folders: new[] { "ui", "ui" },
                lastModified: 1234,
                modificationTime: 202,
                url: "https://example.test/new");

            CatalogSnapshot updated = original.WithUpdatedItem(fresh);

            Assert.NotSame(original, updated);
            Assert.Equal(original.LibraryKey, updated.LibraryKey);
            Assert.Equal(original.LibraryName, updated.LibraryName);
            Assert.Equal(original.LibraryPath, updated.LibraryPath);
            Assert.Equal(original.SourceItemCount, updated.SourceItemCount);
            Assert.Equal(original.FolderCount, updated.FolderCount);
            Assert.Equal(
                original.FolderRoots.Select(node => node.Id),
                updated.FolderRoots.Select(node => node.Id));
            Assert.Same(original.FindFolder("water"), updated.FindFolder("water"));
            Assert.Same(original.FindFolder("seq").Children[0], updated.FindFolder("seq").Children[0]);

            Assert.Equal(original.TotalCount, updated.TotalCount);
            Assert.Equal(original.ImportableCount, updated.ImportableCount);
            Assert.Equal(6, updated.ImportableCount);
            Assert.Equal(1, updated.ExtensionCounts["gif"]);
            Assert.Equal(1, updated.ExtensionCounts["png"]);
            Assert.Equal(1, updated.ExtensionCounts["jpg"]);
            Assert.Equal(6, updated.ExtensionCounts.Values.Sum());
            Assert.Equal(new[] { "bmp", "gif", "jpg", "png", "psd", "tga" }, updated.Extensions);

            EagleItem row = updated.GetItem("hero-walk");
            Assert.Equal("Hero Walk Revisited", row.name);
            Assert.Equal("gif", row.ext);
            Assert.Equal(1111, row.size);
            Assert.Equal(64, row.width);
            Assert.Equal(32, row.height);
            Assert.Equal("updated hero note", row.annotation);
            Assert.Equal(new[] { "Updated", "Character" }, row.tags);
            Assert.Equal(new[] { "ui", "ui" }, row.folders);
            Assert.Equal(1234, row.lastModified);
            Assert.Equal(202, row.modificationTime);
            Assert.Equal("https://example.test/new", row.url);
            Assert.Equal(new[] { "Updated", "Character" }, updated.GetItem("hero-walk").tags);

            foreach (string otherId in new[] { "hero-run", "fire-loop", "ui-button", "concept-hero", "asset-0042", "trailer" })
            {
                EagleItem before = original.GetItem(otherId);
                EagleItem after = updated.GetItem(otherId);
                Assert.Equal(before.name, after.name);
                Assert.Equal(before.ext, after.ext);
                Assert.Equal(before.annotation, after.annotation);
                Assert.Equal(before.lastModified, after.lastModified);
                Assert.Equal(before.tags, after.tags);
                Assert.Equal(before.folders, after.folders);
            }

            // Original snapshot is untouched.
            Assert.Equal("Hero Walk", original.GetItem("hero-walk").name);
            Assert.Equal("png", original.GetItem("hero-walk").ext);
            Assert.Equal(new[] { "Character", "Walk" }, original.GetItem("hero-walk").tags);
            Assert.Equal(new[] { "water" }, original.GetItem("hero-walk").folders);
            Assert.Equal(2, original.ExtensionCounts["png"]);
            Assert.Equal(0, original.ExecuteCount("updated"));

            // Facets and results recompute from the updated row and its new folders.
            CatalogQueryResult all = new CatalogQueryEngine(updated).Execute(new CatalogQuery());
            Assert.Equal(6, all.FacetTotal);
            Assert.Equal(2, all.FacetCounts["water"]);
            Assert.Equal(3, all.FacetCounts["seq"]);
            Assert.Equal(5, all.FacetCounts["fx"]);
            Assert.Equal(2, all.FacetCounts["ui"]);
            Assert.Equal(1, all.FacetCounts["sketch"]);
            Assert.Equal(new[] { "hero-walk" }, TestData.Ids(new CatalogQueryEngine(updated).Execute(new CatalogQuery("updated")).Items));
            Assert.Equal(2, new CatalogQueryEngine(updated).Execute(new CatalogQuery(null, "ui")).TotalCount);

            // Mutating fresh after the call cannot affect the new snapshot.
            fresh.tags[0] = "Mutated";
            fresh.folders[0] = "root";
            fresh.name = "Mutated";
            Assert.Equal("Hero Walk Revisited", updated.GetItem("hero-walk").name);
            Assert.Equal("Updated", updated.GetItem("hero-walk").tags[0]);
            Assert.Equal("ui", updated.GetItem("hero-walk").folders[0]);

            // Chained updates keep both previous snapshots untouched.
            EagleItem secondFresh = updated.GetItem("hero-walk");
            secondFresh.annotation = "second update";
            secondFresh.tags = new[] { "Second" };
            CatalogSnapshot secondUpdate = updated.WithUpdatedItem(secondFresh);
            Assert.NotSame(updated, secondUpdate);
            Assert.Equal("second update", secondUpdate.GetItem("hero-walk").annotation);
            Assert.Equal(new[] { "Second" }, secondUpdate.GetItem("hero-walk").tags);
            Assert.Equal("updated hero note", updated.GetItem("hero-walk").annotation);
            Assert.Equal("armor loop", original.GetItem("hero-walk").annotation);
        }

        [Fact]
        public void WithUpdatedItem_InvalidInputsAreNoOps_AndTryReportsExplicitFailure()
        {
            CatalogSnapshot original = new SampleCatalog().Snapshot;
            var fresh = TestData.Item("hero-walk", "Hero Walk", "png", tags: new[] { "New" });

            Assert.Same(original, original.WithUpdatedItem(null));
            Assert.Same(original, original.WithUpdatedItem(TestData.Item("", "No Id", "png")));
            Assert.Same(original, original.WithUpdatedItem(TestData.Item("not-found", "Unknown", "png")));
            // Deleted rows are not active, so they cannot be updated.
            Assert.Same(original, original.WithUpdatedItem(TestData.Item("deleted-hero", "Deleted", "png")));

            CatalogSnapshot rejected;
            EagleItem mismatched = TestData.Item("hero-run", "Wrong id", "png", tags: new[] { "New" });
            Assert.False(original.TryWithUpdatedItem("hero-walk", mismatched, out rejected));
            Assert.Same(original, rejected);
            Assert.Equal("Hero Run", original.GetItem("hero-run").name);
            Assert.Equal(new[] { "Character", "Walk" }, original.GetItem("hero-walk").tags);

            Assert.False(original.TryWithUpdatedItem("hero-walk", null, out rejected));
            Assert.Same(original, rejected);
            Assert.False(original.TryWithUpdatedItem(null, fresh, out rejected));
            Assert.Same(original, rejected);
            Assert.False(original.TryWithUpdatedItem("missing", fresh, out rejected));
            Assert.Same(original, rejected);
            Assert.False(original.TryWithUpdatedItem("deleted-hero", TestData.Item("deleted-hero", "Deleted", "png"), out rejected));
            Assert.Same(original, rejected);

            CatalogSnapshot accepted;
            Assert.True(original.TryWithUpdatedItem("hero-walk", fresh, out accepted));
            Assert.NotSame(original, accepted);
            Assert.Equal(new[] { "New" }, accepted.GetItem("hero-walk").tags);
            Assert.Equal(new[] { "Character", "Walk" }, original.GetItem("hero-walk").tags);
        }

        [Fact]
        public void WithUpdatedItem_DeletedFreshRemovesRow_AndNonImportableFreshRecounts()
        {
            CatalogSnapshot original = new SampleCatalog().Snapshot;

            CatalogSnapshot removed = original.WithUpdatedItem(
                TestData.Item("hero-walk", "Hero Walk", "png", isDeleted: true));
            Assert.NotSame(original, removed);
            Assert.False(removed.ContainsItem("hero-walk"));
            Assert.Equal(6, removed.TotalCount);
            Assert.Equal(5, removed.ImportableCount);
            Assert.Equal(1, removed.NonImportableCount);
            Assert.Equal(original.SourceItemCount, removed.SourceItemCount);
            Assert.Equal(5, removed.SkippedItemCount);
            Assert.Equal(original.LibraryKey, removed.LibraryKey);
            Assert.Same(original.FindFolder("water"), removed.FindFolder("water"));
            CatalogQueryResult removedAll = new CatalogQueryEngine(removed).Execute(new CatalogQuery());
            Assert.Equal(5, removedAll.FacetTotal);
            Assert.Equal(2, removedAll.FacetCounts["water"]);
            Assert.Equal(4, removedAll.FacetCounts["fx"]);
            Assert.Equal(1, original.ExecuteCount("Hero Walk"));
            Assert.Empty(new CatalogQueryEngine(removed).Execute(new CatalogQuery("Hero Walk")).Items);
            Assert.True(original.ContainsItem("hero-walk"));

            CatalogSnapshot demoted = original.WithUpdatedItem(
                TestData.Item(
                    "hero-walk",
                    "Hero Walk",
                    "mp4",
                    tags: new[] { "Video" },
                    folders: new[] { "water" },
                    lastModified: 1200));
            Assert.NotSame(original, demoted);
            Assert.Equal(7, demoted.TotalCount);
            Assert.Equal(5, demoted.ImportableCount);
            Assert.Equal(2, demoted.NonImportableCount);
            Assert.False(demoted.ExtensionCounts.ContainsKey("mp4"));
            Assert.Equal(1, demoted.ExtensionCounts["png"]);
            Assert.DoesNotContain("hero-walk", TestData.Ids(new CatalogQueryEngine(demoted).Execute(new CatalogQuery()).Items));
            Assert.True(demoted.ContainsItem("hero-walk"));
            Assert.Equal(2, new CatalogQueryEngine(demoted).Execute(new CatalogQuery()).FacetCounts["water"]);
            Assert.Equal(2, original.ExtensionCounts["png"]);
        }

        [Fact]
        public void EmptyLibrary_ReturnsEmptyResultsForEveryQueryShape()
        {
            var snapshots = new[]
            {
                new CatalogSnapshot(null, null),
                CatalogSnapshot.Create(new EagleLibraryData(), null),
                new CatalogSnapshot(null, Array.Empty<EagleItem>()),
                CatalogSnapshot.Create(TestData.Library("Empty", @"C:\Empty"), Array.Empty<EagleItem>())
            };

            foreach (CatalogSnapshot snapshot in snapshots)
            {
                Assert.Equal(0, snapshot.SourceItemCount);
                Assert.Equal(0, snapshot.TotalCount);
                Assert.Equal(0, snapshot.ImportableCount);
                Assert.Equal(0, snapshot.NonImportableCount);
                Assert.Equal(0, snapshot.SkippedItemCount);
                Assert.Equal(0, snapshot.FolderCount);
                Assert.Empty(snapshot.FolderRoots);
                Assert.Empty(snapshot.FoldersById);
                Assert.Empty(snapshot.Extensions);
                Assert.Empty(snapshot.ExtensionCounts);
                Assert.Empty(snapshot.Items);

                var engine = new CatalogQueryEngine(snapshot);
                Assert.Same(snapshot, engine.Snapshot);
                Assert.Empty(engine.Execute(null).Items);
                Assert.Empty(engine.Execute(new CatalogQuery()).Items);

                foreach (CatalogSortMode mode in Enum.GetValues(typeof(CatalogSortMode)))
                {
                    CatalogQueryResult result = engine.Execute(new CatalogQuery
                    {
                        Search = "hero",
                        FolderId = "missing",
                        Extension = "png",
                        SortMode = mode
                    });
                    Assert.Empty(result.Items);
                    Assert.Empty(result.Results);
                    Assert.Equal(0, result.TotalCount);
                    Assert.Equal(0, result.ResultCount);
                    Assert.Equal(0, result.FacetTotal);
                    Assert.Equal(0, result.FacetTotalCount);
                    Assert.Empty(result.FacetCounts);
                    Assert.Null(result.SelectedFolderId);
                }
            }

            Assert.Throws<ArgumentNullException>(() => new CatalogQueryEngine(null));
        }

        [Fact]
        public void SnapshotWithItemsButNoFolders_StillReturnsItemsAndIgnoresUnknownFolderIds()
        {
            var data = new EagleLibraryData { library = null, folders = null };
            var snapshot = new CatalogSnapshot(
                data,
                new[] { TestData.Item("solo", "Solo", "png", folders: new[] { "ghost" }) });

            Assert.Empty(snapshot.FolderRoots);
            Assert.Equal(1, snapshot.TotalCount);
            Assert.Equal(1, snapshot.ImportableCount);
            Assert.Equal(string.Empty, snapshot.LibraryName);
            Assert.Equal(string.Empty, snapshot.LibraryPath);
            Assert.Matches("^[0-9a-f]{64}$", snapshot.LibraryKey);

            CatalogQueryResult result = new CatalogQueryEngine(snapshot).Execute(
                new CatalogQuery { FolderId = "ghost" });
            Assert.Null(result.SelectedFolderId);
            Assert.Equal(1, result.TotalCount);
            Assert.Equal(1, result.FacetTotal);
            Assert.Empty(result.FacetCounts);
            Assert.Equal(new[] { "solo" }, TestData.Ids(result.Items));
        }
    }

    internal static class SnapshotTestExtensions
    {
        public static int ExecuteCount(this CatalogSnapshot snapshot, string search)
        {
            return new CatalogQueryEngine(snapshot).Execute(new CatalogQuery(search)).TotalCount;
        }
    }
}
