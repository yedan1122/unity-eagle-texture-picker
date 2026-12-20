using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Small JSON reader used for EAGLE's responses. Eagle returns nested arrays
    /// for folders and a large array of items with fields we don't need
    /// (palettes, etc). Parsing to our own objects avoids Unity serializer shape
    /// assumptions and lets us skip those unused arrays.
    /// </summary>
    internal static class MiniJson
    {
        public static object Parse(string json, HashSet<string> skipKeys = null)
        {
            if (json == null)
                throw new FormatException("JSON 为空。");
            int index = json.Length > 0 && json[0] == '\uFEFF' ? 1 : 0;
            object value = ParseValue(json, ref index, skipKeys);
            SkipWhitespace(json, ref index);
            if (index < json.Length)
                throw new FormatException("JSON 末尾有多余内容。");
            return value;
        }

        private static object ParseValue(string json, ref int index, HashSet<string> skipKeys)
        {
            SkipWhitespace(json, ref index);
            if (index >= json.Length)
                throw new FormatException("JSON 意外结束。");

            char c = json[index];
            switch (c)
            {
                case '{':
                    return ParseObject(json, ref index, skipKeys);
                case '[':
                    return ParseArray(json, ref index, skipKeys);
                case '"':
                    return ParseString(json, ref index);
                case 't':
                    ReadLiteral(json, ref index, "true");
                    return true;
                case 'f':
                    ReadLiteral(json, ref index, "false");
                    return false;
                case 'n':
                    ReadLiteral(json, ref index, "null");
                    return null;
                default:
                    if (c == '-' || (c >= '0' && c <= '9'))
                        return ParseNumber(json, ref index);
                    throw new FormatException("JSON 值格式无效。");
            }
        }

        private static Dictionary<string, object> ParseObject(string json, ref int index, HashSet<string> skipKeys)
        {
            index++;
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            SkipWhitespace(json, ref index);
            if (index < json.Length && json[index] == '}')
            {
                index++;
                return result;
            }

            while (true)
            {
                SkipWhitespace(json, ref index);
                if (index >= json.Length || json[index] != '"')
                    throw new FormatException("JSON 对象键格式无效。");
                string key = ParseString(json, ref index);

                SkipWhitespace(json, ref index);
                if (index >= json.Length || json[index] != ':')
                    throw new FormatException("JSON 对象缺少冒号。");
                index++;
                SkipWhitespace(json, ref index);

                if (skipKeys != null && skipKeys.Contains(key))
                    SkipValue(json, ref index);
                else
                    result[key] = ParseValue(json, ref index, skipKeys);

                SkipWhitespace(json, ref index);
                if (index >= json.Length)
                    throw new FormatException("JSON 对象未闭合。");

                char next = json[index++];
                if (next == '}')
                    return result;
                if (next != ',')
                    throw new FormatException("JSON 对象分隔符无效。");
            }
        }

        private static List<object> ParseArray(string json, ref int index, HashSet<string> skipKeys)
        {
            index++;
            var result = new List<object>();
            SkipWhitespace(json, ref index);
            if (index < json.Length && json[index] == ']')
            {
                index++;
                return result;
            }

            while (true)
            {
                result.Add(ParseValue(json, ref index, skipKeys));
                SkipWhitespace(json, ref index);
                if (index >= json.Length)
                    throw new FormatException("JSON 数组未闭合。");

                char next = json[index++];
                if (next == ']')
                    return result;
                if (next != ',')
                    throw new FormatException("JSON 数组分隔符无效。");
            }
        }

        private static string ParseString(string json, ref int index)
        {
            if (index >= json.Length || json[index] != '"')
                throw new FormatException("JSON 字符串格式无效。");
            index++;

            var builder = new StringBuilder();
            while (index < json.Length)
            {
                char c = json[index++];
                if (c == '"')
                    return builder.ToString();

                if (c != '\\')
                {
                    builder.Append(c);
                    continue;
                }

                if (index >= json.Length)
                    throw new FormatException("JSON 转义符未完成。");

                char escape = json[index++];
                switch (escape)
                {
                    case '"': builder.Append('"'); break;
                    case '\\': builder.Append('\\'); break;
                    case '/': builder.Append('/'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'u':
                        if (index + 4 > json.Length)
                            throw new FormatException("JSON Unicode 转义未完成。");
                        int code = 0;
                        for (int i = 0; i < 4; i++)
                        {
                            int hex = HexValue(json[index++]);
                            if (hex < 0)
                                throw new FormatException("JSON Unicode 转义无效。");
                            code = (code << 4) | hex;
                        }
                        builder.Append((char)code);
                        break;
                    default:
                        throw new FormatException("JSON 转义符无效。");
                }
            }

            throw new FormatException("JSON 字符串未闭合。");
        }

        private static object ParseNumber(string json, ref int index)
        {
            int start = index;
            if (json[index] == '-')
                index++;

            while (index < json.Length && json[index] >= '0' && json[index] <= '9')
                index++;
            if (index < json.Length && json[index] == '.')
            {
                index++;
                while (index < json.Length && json[index] >= '0' && json[index] <= '9')
                    index++;
            }
            if (index < json.Length && (json[index] == 'e' || json[index] == 'E'))
            {
                index++;
                if (index < json.Length && (json[index] == '+' || json[index] == '-'))
                    index++;
                while (index < json.Length && json[index] >= '0' && json[index] <= '9')
                    index++;
            }

            string token = json.Substring(start, index - start);
            long integer;
            if (long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out integer))
                return integer;

            double number;
            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                return number;
            throw new FormatException("JSON 数字格式无效：" + token);
        }

        private static void ReadLiteral(string json, ref int index, string literal)
        {
            if (index + literal.Length > json.Length ||
                string.CompareOrdinal(json, index, literal, 0, literal.Length) != 0)
            {
                throw new FormatException("JSON 字面量格式无效。");
            }
            index += literal.Length;
        }

        private static void SkipValue(string json, ref int index)
        {
            SkipWhitespace(json, ref index);
            if (index >= json.Length)
                throw new FormatException("JSON 意外结束。");

            char c = json[index];
            if (c == '"')
            {
                SkipString(json, ref index);
                return;
            }
            if (c == '{' || c == '[')
            {
                int depth = 0;
                while (index < json.Length)
                {
                    c = json[index];
                    if (c == '"')
                    {
                        SkipString(json, ref index);
                        continue;
                    }
                    index++;
                    if (c == '{' || c == '[')
                        depth++;
                    else if (c == '}' || c == ']')
                    {
                        depth--;
                        if (depth == 0)
                            return;
                    }
                }
                throw new FormatException("JSON 容器未闭合。");
            }

            while (index < json.Length)
            {
                c = json[index];
                if (char.IsWhiteSpace(c) || c == ',' || c == '}' || c == ']')
                    return;
                index++;
            }
        }

        private static void SkipString(string json, ref int index)
        {
            index++;
            while (index < json.Length)
            {
                char c = json[index++];
                if (c == '\\')
                {
                    if (index < json.Length)
                        index++;
                }
                else if (c == '"')
                {
                    return;
                }
            }
            throw new FormatException("JSON 字符串未闭合。");
        }

        private static void SkipWhitespace(string json, ref int index)
        {
            while (index < json.Length && char.IsWhiteSpace(json[index]))
                index++;
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }
    }

    internal static class EagleJson
    {
        // Palette metadata is required by the real color filter. Keeping it
        // means item/list and item/info both carry colors used by the query
        // engine; rating is a scalar and was never skipped.
        private static readonly HashSet<string> ItemSkipKeys =
            new HashSet<string>(StringComparer.Ordinal);

        public static EagleLibraryResponse ParseLibraryResponse(string json)
        {
            Dictionary<string, object> root = AsObject(MiniJson.Parse(json));
            var response = new EagleLibraryResponse
            {
                status = GetString(root, "status"),
                message = GetString(root, "message")
            };

            Dictionary<string, object> data = GetObject(root, "data");
            if (data == null)
                return response;

            response.data = new EagleLibraryData();
            Dictionary<string, object> library = GetObject(data, "library");
            if (library != null)
            {
                response.data.library = new EagleLibraryDescriptor
                {
                    path = GetString(library, "path"),
                    name = GetString(library, "name")
                };
            }

            List<object> folders = GetArray(data, "folders");
            if (folders != null)
            {
                response.data.folders = new EagleFolder[folders.Count];
                for (int i = 0; i < folders.Count; i++)
                    response.data.folders[i] = ParseFolder(folders[i]);
            }

            return response;
        }

        public static EagleItemListResponse ParseItemListResponse(string json)
        {
            Dictionary<string, object> root = AsObject(MiniJson.Parse(json, ItemSkipKeys));
            var response = new EagleItemListResponse
            {
                status = GetString(root, "status"),
                message = GetString(root, "message")
            };

            List<object> data = GetArray(root, "data");
            if (data == null)
                return response;

            response.data = new EagleItem[data.Count];
            for (int i = 0; i < data.Count; i++)
            {
                Dictionary<string, object> itemObject = data[i] as Dictionary<string, object>;
                if (itemObject == null)
                    continue;
                response.data[i] = ParseItem(itemObject);
            }
            return response;
        }

        public static EagleItemResponse ParseItemResponse(string json)
        {
            Dictionary<string, object> root = AsObject(MiniJson.Parse(json, ItemSkipKeys));
            var response = new EagleItemResponse
            {
                status = GetString(root, "status"),
                message = GetString(root, "message")
            };

            Dictionary<string, object> data = GetObject(root, "data");
            if (data != null)
                response.data = ParseItem(data);
            return response;
        }

        /// <summary>
        /// Parses /api/folder/list. Unlike library/info this endpoint is the
        /// Eagle folder tree itself: data is an array of folder nodes, with
        /// nested children. A successful empty array is authoritative too.
        /// </summary>
        public static EagleFolderListResponse ParseFolderListResponse(string json)
        {
            Dictionary<string, object> root = AsObject(MiniJson.Parse(json));
            var response = new EagleFolderListResponse
            {
                status = GetString(root, "status"),
                message = GetString(root, "message")
            };
            List<object> data = GetArray(root, "data");
            if (data == null)
                return response;
            response.data = new EagleFolder[data.Count];
            for (int i = 0; i < data.Count; i++)
                response.data[i] = ParseFolder(data[i]);
            return response;
        }

        public static EagleStringResponse ParseStringResponse(string json)
        {
            Dictionary<string, object> root = AsObject(MiniJson.Parse(json));
            return new EagleStringResponse
            {
                status = GetString(root, "status"),
                message = GetString(root, "message"),
                data = GetString(root, "data")
            };
        }

        private static EagleFolder ParseFolder(object value)
        {
            Dictionary<string, object> folderObject = value as Dictionary<string, object>;
            if (folderObject == null)
                return null;

            var folder = new EagleFolder
            {
                id = GetString(folderObject, "id"),
                name = GetString(folderObject, "name"),
                description = GetString(folderObject, "description"),
                tags = GetStringArray(folderObject, "tags")
            };
            List<object> children = GetArray(folderObject, "children");
            if (children != null)
            {
                folder.children = new EagleFolder[children.Count];
                for (int i = 0; i < children.Count; i++)
                    folder.children[i] = ParseFolder(children[i]);
            }
            return folder;
        }

        private static EagleItem ParseItem(Dictionary<string, object> source)
        {
            return new EagleItem
            {
                id = GetString(source, "id"),
                name = GetString(source, "name"),
                ext = GetString(source, "ext"),
                size = GetLong(source, "size"),
                width = (int)GetLong(source, "width"),
                height = (int)GetLong(source, "height"),
                tags = GetStringArray(source, "tags"),
                folders = GetStringArray(source, "folders"),
                isDeleted = GetBool(source, "isDeleted"),
                url = GetString(source, "url"),
                annotation = GetString(source, "annotation"),
                modificationTime = GetLong(source, "modificationTime"),
                lastModified = GetLong(source, "lastModified"),
                rating = (int)Math.Max(0L, Math.Min(5L, GetLong(source, "rating"))),
                palettes = ParsePalettes(source)
            };
        }

        private static EaglePaletteColor[] ParsePalettes(Dictionary<string, object> source)
        {
            List<object> list = GetArray(source, "palettes");
            if (list == null || list.Count == 0)
                return null;
            var result = new List<EaglePaletteColor>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                var obj = list[i] as Dictionary<string, object>;
                List<object> channels = obj != null ? GetArray(obj, "color") : null;
                if (channels == null || channels.Count < 3)
                    continue;
                object ratioValue = Get(obj, "ratio");
                float ratio = ratioValue is double ? (float)(double)ratioValue :
                    (ratioValue is long ? (float)(long)ratioValue : 0f);
                var rgb = new int[3];
                for (int c = 0; c < 3; c++)
                {
                    object channel = channels[c];
                    long raw = channel is double ? (long)(double)channel :
                        (channel is long ? (long)channel : 0L);
                    rgb[c] = (int)Math.Max(0L, Math.Min(255L, raw));
                }
                result.Add(new EaglePaletteColor
                {
                    color = rgb,
                    ratio = ratio
                });
            }
            return result.Count == 0 ? null : result.ToArray();
        }

        private static Dictionary<string, object> AsObject(object value)
        {
            Dictionary<string, object> result = value as Dictionary<string, object>;
            if (result == null)
                throw new FormatException("JSON 根节点不是对象。");
            return result;
        }

        private static object Get(Dictionary<string, object> source, string key)
        {
            object value;
            return source != null && source.TryGetValue(key, out value) ? value : null;
        }

        private static Dictionary<string, object> GetObject(Dictionary<string, object> source, string key)
        {
            return Get(source, key) as Dictionary<string, object>;
        }

        private static List<object> GetArray(Dictionary<string, object> source, string key)
        {
            return Get(source, key) as List<object>;
        }

        private static string GetString(Dictionary<string, object> source, string key)
        {
            object value = Get(source, key);
            return value as string;
        }

        private static bool GetBool(Dictionary<string, object> source, string key)
        {
            object value = Get(source, key);
            return value is bool && (bool)value;
        }

        private static long GetLong(Dictionary<string, object> source, string key)
        {
            object value = Get(source, key);
            if (value is long)
                return (long)value;
            if (value is double)
                return (long)(double)value;
            return 0L;
        }

        private static string[] GetStringArray(Dictionary<string, object> source, string key)
        {
            List<object> list = GetArray(source, key);
            if (list == null)
                return null;

            var result = new string[list.Count];
            int count = 0;
            for (int i = 0; i < list.Count; i++)
            {
                string text = list[i] as string;
                if (text != null)
                    result[count++] = text;
            }
            if (count != result.Length)
                Array.Resize(ref result, count);
            return result;
        }
    }
}
