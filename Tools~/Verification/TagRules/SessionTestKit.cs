using System;
using System.Threading.Tasks;
using Xunit;
using Yedan.EagleTexturePicker;

namespace EagleTexturePicker.TagCoreTests
{
    internal static class SessionTestKit
    {
        public const string LibA = "library-A";
        public const string LibB = "library-B";
        public const string ItemId = "item-1";
        public const string OtherItemId = "item-2";

        public static EagleItem Item(params string[] tags)
        {
            return Item(ItemId, 100L, tags);
        }

        public static EagleItem Item(string itemId, long lastModified, params string[] tags)
        {
            return new EagleItem
            {
                id = itemId,
                name = "Texture " + itemId,
                ext = "png",
                size = 1024,
                width = 512,
                height = 512,
                tags = tags == null ? new string[0] : (string[])tags.Clone(),
                folders = new[] { "folder-1" },
                isDeleted = false,
                url = "http://example.invalid/" + itemId,
                annotation = "original",
                modificationTime = 50L,
                lastModified = lastModified
            };
        }

        public static FakeTagGateway GatewayWith(EagleItem item, string libraryKey = LibA)
        {
            var gateway = new FakeTagGateway();
            gateway.ActiveLibraryKey = libraryKey;
            if (item != null)
                gateway.Put(item);
            return gateway;
        }

        public static FakeTagGateway GatewayWithItems(params EagleItem[] items)
        {
            var gateway = new FakeTagGateway();
            gateway.ActiveLibraryKey = LibA;
            foreach (EagleItem item in items)
                gateway.Put(item);
            return gateway;
        }

        public static async Task<TagEditSession> BeginAsync(
            FakeTagGateway gateway,
            EagleItem cached,
            string libraryKey = LibA)
        {
            var session = new TagEditSession(gateway);
            TagBeginResult result = await session.BeginEditingAsync(cached.id, cached, libraryKey);
            Assert.Equal(TagBeginOutcome.Editing, result.Outcome);
            Assert.Equal(TagEditState.Editing, session.State);
            return session;
        }
    }
}
