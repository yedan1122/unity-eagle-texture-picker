using System;
using System.Collections.Generic;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Pure tag helpers shared by the editor window, the tag edit session and the
    /// .NET verification project. No Unity API is used here.
    /// </summary>
    internal static class TagRules
    {
        /// <summary>
        /// Trims each tag, drops null/empty entries and removes case-insensitive
        /// duplicates while keeping the first spelling and the original order.
        /// This is the exact normalization used by the v0.5 window before saving.
        /// </summary>
        public static string[] Normalize(IEnumerable<string> tags)
        {
            if (tags == null)
                return Array.Empty<string>();

            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in tags)
            {
                if (raw == null)
                    continue;
                string trimmed = raw.Trim();
                if (trimmed.Length == 0)
                    continue;
                if (seen.Add(trimmed))
                    result.Add(trimmed);
            }
            return result.ToArray();
        }

        /// <summary>
        /// Returns a normalized, independent copy. Safe to keep as a snapshot.
        /// </summary>
        public static string[] Clone(IEnumerable<string> tags)
        {
            return Normalize(tags);
        }

        /// <summary>
        /// Alias with an explicit snapshot name for callers that store undo/baseline data.
        /// </summary>
        public static string[] Snapshot(IEnumerable<string> tags)
        {
            return Normalize(tags);
        }

        /// <summary>
        /// True when both tag lists describe the same set, ignoring order, duplicate
        /// entries, surrounding whitespace and letter case.
        /// </summary>
        public static bool AreEquivalent(IEnumerable<string> left, IEnumerable<string> right)
        {
            string[] a = Normalize(left);
            string[] b = Normalize(right);
            if (a.Length != b.Length)
                return false;

            var set = new HashSet<string>(a, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < b.Length; i++)
            {
                if (!set.Contains(b[i]))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Backwards-friendly alias used by the existing window and tests.
        /// </summary>
        public static bool TagsEqual(IEnumerable<string> left, IEnumerable<string> right)
        {
            return AreEquivalent(left, right);
        }

        /// <summary>
        /// Case-insensitive membership test after normalization.
        /// </summary>
        public static bool Contains(IEnumerable<string> tags, string rawTag)
        {
            string candidate = NormalizeOne(rawTag);
            if (candidate == null)
                return false;

            foreach (string tag in Normalize(tags))
            {
                if (string.Equals(tag, candidate, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Tries to add one tag. Returns false for blank input or an existing tag
        /// (case-insensitive); <paramref name="updated"/> always receives a normalized
        /// independent copy, unchanged on failure.
        /// </summary>
        public static bool TryAdd(IEnumerable<string> tags, string rawTag, out string[] updated)
        {
            string[] existing = Normalize(tags);
            string candidate = NormalizeOne(rawTag);
            if (candidate == null)
            {
                updated = existing;
                return false;
            }

            for (int i = 0; i < existing.Length; i++)
            {
                if (string.Equals(existing[i], candidate, StringComparison.OrdinalIgnoreCase))
                {
                    updated = existing;
                    return false;
                }
            }

            var result = new string[existing.Length + 1];
            Array.Copy(existing, result, existing.Length);
            result[existing.Length] = candidate;
            updated = result;
            return true;
        }

        /// <summary>
        /// Returns a normalized copy with the tag appended when valid and not already
        /// present (case-insensitive). Blank or duplicate input returns an unchanged copy.
        /// </summary>
        public static string[] Add(IEnumerable<string> tags, string rawTag)
        {
            string[] updated;
            TryAdd(tags, rawTag, out updated);
            return updated;
        }

        /// <summary>
        /// Returns a normalized copy with every case-insensitive occurrence of the tag
        /// removed. Blank input or an absent tag leaves the normalized copy unchanged.
        /// </summary>
        public static string[] Remove(IEnumerable<string> tags, string rawTag)
        {
            string[] existing = Normalize(tags);
            string candidate = NormalizeOne(rawTag);
            if (candidate == null)
                return existing;

            var result = new List<string>(existing.Length);
            for (int i = 0; i < existing.Length; i++)
            {
                if (!string.Equals(existing[i], candidate, StringComparison.OrdinalIgnoreCase))
                    result.Add(existing[i]);
            }
            return result.ToArray();
        }

        /// <summary>
        /// Formats normalized tags for display. Defaults to the v0.5 Chinese separator.
        /// </summary>
        public static string Format(IEnumerable<string> tags, string separator = "、")
        {
            return string.Join(separator ?? string.Empty, Normalize(tags));
        }

        /// <summary>
        /// Creates an independent copy of item metadata and normalized tag snapshots.
        /// Folders keep their original spelling while the array itself is cloned.
        /// </summary>
        public static EagleItem CloneItem(EagleItem source)
        {
            if (source == null)
                return null;

            return new EagleItem
            {
                id = source.id,
                name = source.name,
                ext = source.ext,
                size = source.size,
                width = source.width,
                height = source.height,
                tags = Clone(source.tags),
                folders = source.folders == null ? Array.Empty<string>() : (string[])source.folders.Clone(),
                isDeleted = source.isDeleted,
                url = source.url,
                annotation = source.annotation,
                modificationTime = source.modificationTime,
                lastModified = source.lastModified
            };
        }

        private static string NormalizeOne(string rawTag)
        {
            if (rawTag == null)
                return null;
            string trimmed = rawTag.Trim();
            return trimmed.Length == 0 ? null : trimmed;
        }
    }
}
