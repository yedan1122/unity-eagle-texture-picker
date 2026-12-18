using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Yedan.EagleTexturePicker;

namespace EagleTexturePicker.TagCoreTests
{
    /// <summary>
    /// Scriptable in-memory EAGLE gateway. Every call is logged and each operation can
    /// be overridden with a call-index-aware handler so tests can inject races,
    /// timestamp changes, readback mismatches and failures deterministically.
    /// </summary>
    internal sealed class FakeTagGateway : ITagGateway
    {
        private readonly Dictionary<string, EagleItem> _store =
            new Dictionary<string, EagleItem>(StringComparer.Ordinal);

        public string ActiveLibraryKey = "library-A";
        public readonly List<string> Calls = new List<string>();
        public readonly List<PostedWrite> Writes = new List<PostedWrite>();

        public int KeyCallCount;
        public int GetCallCount;
        public int UpdateCallCount;

        public Func<int, CancellationToken, Task<string>> GetActiveLibraryKeyHandler;
        public Func<int, string, CancellationToken, Task<EagleItem>> GetItemHandler;
        public Func<int, string, string[], CancellationToken, Task<EagleItem>> UpdateItemTagsHandler;

        public void Put(EagleItem item)
        {
            _store[item.id] = TagRules.CloneItem(item);
        }

        public EagleItem Peek(string itemId)
        {
            EagleItem item;
            return _store.TryGetValue(itemId, out item) ? TagRules.CloneItem(item) : null;
        }

        public EagleItem ReadStored(string itemId)
        {
            return Peek(itemId);
        }

        public EagleItem ApplyStoredUpdate(string itemId, string[] tags, long? newLastModified = null)
        {
            EagleItem item;
            if (!_store.TryGetValue(itemId, out item))
                throw new InvalidOperationException("Fake item not found: " + itemId);

            item.tags = TagRules.Clone(tags);
            item.lastModified = newLastModified.HasValue ? newLastModified.Value : item.lastModified + 1;
            return TagRules.CloneItem(item);
        }

        public Task<string> GetActiveLibraryKeyAsync(CancellationToken cancellationToken)
        {
            KeyCallCount++;
            int call = KeyCallCount;
            Calls.Add("key:" + ActiveLibraryKey);
            if (GetActiveLibraryKeyHandler != null)
                return GetActiveLibraryKeyHandler(call, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ActiveLibraryKey);
        }

        public Task<EagleItem> GetItemAsync(string itemId, CancellationToken cancellationToken)
        {
            GetCallCount++;
            int call = GetCallCount;
            Calls.Add("get:" + itemId);
            if (GetItemHandler != null)
                return GetItemHandler(call, itemId, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Peek(itemId));
        }

        public Task<EagleItem> UpdateItemTagsAsync(
            string itemId, string[] normalizedTags, CancellationToken cancellationToken)
        {
            UpdateCallCount++;
            int call = UpdateCallCount;
            string[] payload = TagRules.Clone(normalizedTags);
            Writes.Add(new PostedWrite(itemId, payload));
            Calls.Add("post:" + itemId + "=[" + string.Join(",", payload) + "]");
            if (UpdateItemTagsHandler != null)
                return UpdateItemTagsHandler(call, itemId, payload, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ApplyStoredUpdate(itemId, payload));
        }

        internal sealed class PostedWrite
        {
            public string ItemId { get; private set; }
            public string[] Tags { get; private set; }

            public PostedWrite(string itemId, string[] tags)
            {
                ItemId = itemId;
                Tags = TagRules.Clone(tags);
            }
        }
    }
}
