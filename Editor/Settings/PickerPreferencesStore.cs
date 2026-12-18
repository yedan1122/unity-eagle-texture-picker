using System;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    [Serializable]
    internal sealed class PickerPreferencesData
    {
        public int schemaVersion = 2;
        public bool migratedFromLegacy;
        public float leftRailWidth = 200f;
        public float rightRailWidth = 320f;
        public int density = 1;
        public int previewChannel = 0;
        public int previewBackground = 0;
        public bool showTransparency = true;
        public bool syncCompareZoom = true;
        public bool compareMode;
        public string endpoint = EagleGateway.DefaultEndpoint;
    }

    /// <summary>
    /// Machine-local view preferences. The legacy EagleTexturePicker.View.* keys
    /// are only read during first migration and are deliberately left in place.
    /// </summary>
    internal sealed class PickerPreferencesStore
    {
        public const int CurrentSchemaVersion = 2;
        public const string PreferencesKey = "EagleTexturePicker.Preferences.v2";
        public const float DefaultLeftWidth = 200f;
        public const float DefaultRightWidth = 320f;
        public const float MinLeftWidth = 176f;
        public const float MaxLeftWidth = 280f;
        public const float MinRightWidth = 280f;
        public const float MaxRightWidth = 420f;

        private const string LegacyShowColorKey = "EagleTexturePicker.View.ShowColor";
        private const string LegacyShowTransparencyKey = "EagleTexturePicker.View.ShowTransparency";
        private const string LegacyThumbnailSizeKey = "EagleTexturePicker.View.ThumbnailSize";
        private const string LegacyCategoryWidthKey = "EagleTexturePicker.View.CategoryWidth";
        private const string LegacyDetailWidthKey = "EagleTexturePicker.View.DetailWidth";

        public PickerPreferencesData Data { get; private set; }
        public string LastNotice { get; private set; }

        public PickerPreferencesStore()
        {
            Load();
        }

        private void Load()
        {
            LastNotice = null;
            string json = EditorPrefs.GetString(PreferencesKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    PickerPreferencesData loaded = JsonUtility.FromJson<PickerPreferencesData>(json);
                    if (loaded != null && loaded.schemaVersion == CurrentSchemaVersion)
                    {
                        Data = Sanitize(loaded);
                        return;
                    }
                    LastNotice = "视图偏好版本无法识别，已使用默认值；原值保留未覆盖。";
                }
                catch (Exception exception)
                {
                    LastNotice = "视图偏好无法解析，已使用默认值；原值保留未覆盖。原因：" + exception.Message;
                }
            }

            Data = new PickerPreferencesData();
            bool migrated = false;
            string endpoint = EditorPrefs.GetString(EagleGateway.LegacyEndpointPrefKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(endpoint))
            {
                Data.endpoint = EagleGateway.NormalizeEndpoint(endpoint);
                migrated = true;
            }
            if (EditorPrefs.HasKey(LegacyShowColorKey))
            {
                bool showColor = EditorPrefs.GetBool(LegacyShowColorKey, true);
                Data.previewChannel = showColor ? 0 : 5; // RGB / Luminance
                migrated = true;
            }
            if (EditorPrefs.HasKey(LegacyShowTransparencyKey))
            {
                Data.showTransparency = EditorPrefs.GetBool(LegacyShowTransparencyKey, true);
                migrated = true;
            }
            if (EditorPrefs.HasKey(LegacyThumbnailSizeKey))
            {
                Data.density = Mathf.Clamp(EditorPrefs.GetInt(LegacyThumbnailSizeKey, 1), 0, 2);
                migrated = true;
            }
            if (EditorPrefs.HasKey(LegacyCategoryWidthKey))
            {
                Data.leftRailWidth = Mathf.Clamp(
                    EditorPrefs.GetFloat(LegacyCategoryWidthKey, DefaultLeftWidth),
                    MinLeftWidth, MaxLeftWidth);
                migrated = true;
            }
            if (EditorPrefs.HasKey(LegacyDetailWidthKey))
            {
                Data.rightRailWidth = Mathf.Clamp(
                    EditorPrefs.GetFloat(LegacyDetailWidthKey, DefaultRightWidth),
                    MinRightWidth, MaxRightWidth);
                migrated = true;
            }
            Data.migratedFromLegacy = migrated;
            Data = Sanitize(Data);
            if (migrated)
                Save();
        }

        private static PickerPreferencesData Sanitize(PickerPreferencesData data)
        {
            data.schemaVersion = CurrentSchemaVersion;
            data.leftRailWidth = Mathf.Clamp(
                data.leftRailWidth > 0f ? data.leftRailWidth : DefaultLeftWidth,
                MinLeftWidth, MaxLeftWidth);
            data.rightRailWidth = Mathf.Clamp(
                data.rightRailWidth > 0f ? data.rightRailWidth : DefaultRightWidth,
                MinRightWidth, MaxRightWidth);
            data.density = Mathf.Clamp(data.density, 0, 2);
            data.previewChannel = Mathf.Clamp(data.previewChannel, 0, 5);
            data.previewBackground = Mathf.Clamp(data.previewBackground, 0, 3);
            data.endpoint = EagleGateway.NormalizeEndpoint(data.endpoint);
            return data;
        }

        public void Save()
        {
            try
            {
                EditorPrefs.SetString(PreferencesKey, JsonUtility.ToJson(Data, false));
            }
            catch (Exception exception)
            {
                LastNotice = "保存视图偏好失败：" + exception.Message;
                Debug.LogWarning("[EAGLE 纹理工作台] " + LastNotice);
            }
        }

        public void ResetView()
        {
            Data.leftRailWidth = DefaultLeftWidth;
            Data.rightRailWidth = DefaultRightWidth;
            Data.density = 1;
            Data.previewChannel = 0;
            Data.previewBackground = 0;
            Data.showTransparency = true;
            Data.syncCompareZoom = true;
            Data.compareMode = false;
            Save();
        }

        public void ResetLeftWidth()
        {
            Data.leftRailWidth = DefaultLeftWidth;
            Save();
        }

        public void ResetRightWidth()
        {
            Data.rightRailWidth = DefaultRightWidth;
            Save();
        }
    }
}
