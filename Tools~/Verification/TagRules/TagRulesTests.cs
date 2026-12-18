using System;
using System.Collections.Generic;
using Xunit;
using Yedan.EagleTexturePicker;

namespace EagleTexturePicker.TagCoreTests
{
    public sealed class TagRulesTests
    {
        [Fact]
        public void Normalize_NullOrEmpty_ReturnsEmptyArray()
        {
            Assert.Empty(TagRules.Normalize(null));
            Assert.Empty(TagRules.Normalize(Array.Empty<string>()));
            Assert.Empty(TagRules.Normalize(new string[] { null, "", "   ", "\t" }));
        }

        [Fact]
        public void Normalize_TrimsDropsEmptyAndDeduplicatesCaseInsensitively_PreservingFirstSpellingAndOrder()
        {
            string[] input =
            {
                "  Metal ", "metal", "", "  ", null, "Rough", "ROUGH ", " Glass ", "metal"
            };

            string[] normalized = TagRules.Normalize(input);

            Assert.Equal(new[] { "Metal", "Rough", "Glass" }, normalized);
            // The input is never modified in place.
            Assert.Equal("  Metal ", input[0]);
        }

        [Fact]
        public void AreEquivalent_IgnoresOrderCaseWhitespaceAndDuplicates()
        {
            Assert.True(TagRules.AreEquivalent(
                new[] { "Metal", "Rough", "glass" },
                new[] { " GLASS ", "metal", "rough", "Metal" }));
            Assert.True(TagRules.TagsEqual(null, Array.Empty<string>()));
            Assert.False(TagRules.AreEquivalent(new[] { "Metal" }, new[] { "Metal", "Rough" }));
            Assert.False(TagRules.AreEquivalent(new[] { "Metal" }, new[] { "Gloss" }));
        }

        [Fact]
        public void AddRemoveContains_AreCaseInsensitiveAndReturnIndependentNormalizedCopies()
        {
            string[] original = { "Metal", " Rough " };
            string[] added;

            Assert.True(TagRules.TryAdd(original, "  Glass  ", out added));
            Assert.Equal(new[] { "Metal", "Rough", "Glass" }, added);
            Assert.Equal(new[] { "Metal", " Rough " }, original);

            Assert.False(TagRules.TryAdd(original, " metal ", out string[] duplicate));
            Assert.Equal(new[] { "Metal", "Rough" }, duplicate);
            Assert.False(TagRules.TryAdd(original, "   ", out string[] blank));
            Assert.Equal(new[] { "Metal", "Rough" }, blank);

            Assert.Equal(new[] { "Metal", "Rough", "Glass" }, TagRules.Add(original, "Glass"));
            Assert.Equal(new[] { "Metal", "Rough" }, TagRules.Add(original, "metal"));
            Assert.Equal(new[] { "Metal", "Rough" }, TagRules.Add(original, null));

            Assert.True(TagRules.Contains(original, "  ROUGH "));
            Assert.False(TagRules.Contains(original, "Glass"));
            Assert.False(TagRules.Contains(original, " "));

            string[] removed = TagRules.Remove(added, "glass");
            Assert.Equal(new[] { "Metal", "Rough" }, removed);
            Assert.Equal(new[] { "Metal", "Rough", "Glass" }, added);
            Assert.Equal(new[] { "Metal", "Rough" }, TagRules.Remove(original, "missing"));
            Assert.Equal(new[] { "Metal", "Rough" }, TagRules.Remove(original, null));
        }

        [Fact]
        public void Format_UsesChineseSeparatorByDefault_AndSupportsCustomSeparator()
        {
            Assert.Equal("Metal、Rough、Glass", TagRules.Format(new[] { " Metal ", "Rough", "metal", "", "Glass" }));
            Assert.Equal("Metal | Glass", TagRules.Format(new[] { "Metal", "Glass" }, " | "));
            Assert.Equal(string.Empty, TagRules.Format(null));
            Assert.Equal(string.Empty, TagRules.Format(new[] { " ", null }));
        }

        [Fact]
        public void CloneAndCloneItem_CreateIndependentNormalizedSnapshots()
        {
            string[] source = { " A ", "b", "a" };
            string[] cloned = TagRules.Snapshot(source);
            Assert.Equal(new[] { "A", "b" }, cloned);
            cloned[0] = "changed";
            Assert.Equal(" A ", source[0]);

            EagleItem item = new EagleItem
            {
                id = "item-1",
                name = "Metal Plate",
                ext = "png",
                size = 42,
                width = 64,
                height = 32,
                tags = new[] { " A ", "b", "a" },
                folders = new[] { "folder-1" },
                isDeleted = false,
                url = "http://example.invalid/item-1",
                annotation = "note",
                modificationTime = 11,
                lastModified = 22
            };

            EagleItem copy = TagRules.CloneItem(item);
            Assert.NotSame(item, copy);
            Assert.Equal("item-1", copy.id);
            Assert.Equal("Metal Plate", copy.name);
            Assert.Equal("png", copy.ext);
            Assert.Equal(42, copy.size);
            Assert.Equal(64, copy.width);
            Assert.Equal(32, copy.height);
            Assert.Equal(new[] { "A", "b" }, copy.tags);
            Assert.Equal(new[] { "folder-1" }, copy.folders);
            Assert.Equal("http://example.invalid/item-1", copy.url);
            Assert.Equal("note", copy.annotation);
            Assert.Equal(11, copy.modificationTime);
            Assert.Equal(22, copy.lastModified);

            copy.tags[0] = "changed";
            copy.folders[0] = "changed";
            copy.name = "changed";
            Assert.Equal(new[] { " A ", "b", "a" }, item.tags);
            Assert.Equal(new[] { "folder-1" }, item.folders);
            Assert.Equal("Metal Plate", item.name);
            Assert.Null(TagRules.CloneItem(null));
        }
    }
}
