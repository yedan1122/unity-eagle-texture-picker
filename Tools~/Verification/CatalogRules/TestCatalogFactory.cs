using System;
using System.Collections.Generic;
using System.Linq;

namespace Yedan.EagleTexturePicker.CatalogRules
{
    internal static class TestData
    {
        public static EagleLibraryData Library(string name, string path, params EagleFolder[] folders)
        {
            return new EagleLibraryData
            {
                library = new EagleLibraryDescriptor { name = name, path = path },
                folders = folders
            };
        }

        public static EagleFolder Folder(string id, string name, params EagleFolder[] children)
        {
            return new EagleFolder
            {
                id = id,
                name = name,
                description = "description:" + name,
                tags = new[] { "folder-tag" },
                children = children
            };
        }

        public static EagleItem Item(
            string id,
            string name,
            string ext = "png",
            long size = 100,
            int width = 128,
            int height = 128,
            string annotation = null,
            string[] tags = null,
            string[] folders = null,
            long lastModified = 0,
            bool isDeleted = false,
            long modificationTime = 0,
            string url = null)
        {
            return new EagleItem
            {
                id = id,
                name = name,
                ext = ext,
                size = size,
                width = width,
                height = height,
                tags = tags,
                folders = folders,
                isDeleted = isDeleted,
                url = url,
                annotation = annotation,
                modificationTime = modificationTime,
                lastModified = lastModified
            };
        }

        public static string[] Ids(IEnumerable<EagleItem> items)
        {
            return items.Select(item => item.id).ToArray();
        }
    }

    /// <summary>
    /// Shared fixture: 7 active rows (6 importable, 1 mp4), plus 4 rows that
    /// must be skipped (null, deleted, duplicate id, empty id).
    /// </summary>
    internal sealed class SampleCatalog
    {
        public SampleCatalog()
        {
            Library = TestData.Library(
                "VFX Library",
                @"Q:\Eagle\VfxLibrary\",
                TestData.Folder(
                    "fx",
                    "特效纹理素材",
                    TestData.Folder(
                        "seq",
                        "序列帧",
                        TestData.Folder("water", "水与流体"),
                        TestData.Folder("fire", "火焰")),
                    TestData.Folder("ui", "界面")),
                TestData.Folder(
                    "concept",
                    "概念图",
                    TestData.Folder("sketch", "草图")));

            Items = new[]
            {
                TestData.Item(
                    "hero-walk",
                    "Hero Walk",
                    "PNG",
                    size: 1000,
                    width: 256,
                    height: 256,
                    annotation: "armor loop",
                    tags: new[] { "Character", "Walk" },
                    folders: new[] { "water" },
                    lastModified: 500,
                    modificationTime: 101,
                    url: "https://example.test/hero-walk"),
                TestData.Item(
                    "hero-run",
                    "Hero Run",
                    ".JPG",
                    size: 2000,
                    width: 128,
                    height: 256,
                    annotation: "fast dash",
                    tags: new[] { "Character", "Run" },
                    folders: new[] { "seq" },
                    lastModified: 400),
                TestData.Item(
                    "fire-loop",
                    "Fire Loop",
                    " tga ",
                    size: 3000,
                    width: 512,
                    height: 512,
                    annotation: "seamless fire",
                    tags: new[] { "VFX", "火焰" },
                    folders: new[] { "water", "seq" },
                    lastModified: 300),
                TestData.Item(
                    "ui-button",
                    "UI Button",
                    "png",
                    size: 500,
                    width: 64,
                    height: 64,
                    annotation: "rounded corners",
                    tags: new[] { "Interface" },
                    folders: new[] { "ui" },
                    lastModified: 600),
                TestData.Item(
                    "concept-hero",
                    "Concept Hero",
                    "psd",
                    size: 5000,
                    width: 1024,
                    height: 1024,
                    annotation: "early hero sketch",
                    tags: new[] { "Concept", "Hero" },
                    folders: new[] { "sketch" },
                    lastModified: 200),
                TestData.Item(
                    "asset-0042",
                    "Alien Planet",
                    "bmp",
                    size: 750,
                    width: 100,
                    height: 100,
                    folders: new[] { "water" },
                    lastModified: 350),
                TestData.Item(
                    "trailer",
                    "Hero Trailer",
                    "mp4",
                    size: 9999,
                    width: 1920,
                    height: 1080,
                    annotation: "hero video",
                    tags: new[] { "Hero" },
                    folders: new[] { "seq" },
                    lastModified: 900),
                null,
                TestData.Item(
                    "deleted-hero",
                    "Deleted Hero",
                    "png",
                    folders: new[] { "water" },
                    lastModified: 999,
                    isDeleted: true),
                TestData.Item(
                    "hero-walk",
                    "Duplicate Hero Walk",
                    "bmp",
                    folders: new[] { "ui" },
                    lastModified: 888),
                TestData.Item(
                    "",
                    "No Id",
                    "png",
                    folders: new[] { "water" },
                    lastModified: 777)
            };

            Snapshot = CatalogSnapshot.Create(Library, Items);
            Engine = new CatalogQueryEngine(Snapshot);
        }

        public EagleLibraryData Library { get; }

        public EagleItem[] Items { get; }

        public CatalogSnapshot Snapshot { get; }

        public CatalogQueryEngine Engine { get; }
    }
}
