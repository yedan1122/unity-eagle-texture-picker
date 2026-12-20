using System;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    [Serializable]
    internal sealed class PickerPreferencesData
    {
        public int schemaVersion = 3;
        public bool migratedFromLegacy;
        public float leftRailWidth = 160f;
        public float rightRailWidth = 320f;
        public int density = 1;
        public int densityRevision;
        public int previewChannel = 0;
        public int previewBackground = 0;
        public bool showTransparency = true;
        public bool syncCompareZoom = true;
        public bool compareMode;
        public string endpoint = EagleGateway.DefaultEndpoint;
        // Eagle canvas display options (native default: all metadata ON,
        // subfolder contents OFF, both rails ON).
        public bool displayDefaultsInitialized;
        public bool showNames = true;
        public bool showDimensions = true;
        public bool showExtensions = true;
        public bool showExtensionBadge = true;
        public bool showAnnotationCount = true;
        public bool showSubfolderContents;
        public bool showLeftSidebar = true;
        public bool showInspector = true;
        public bool sortDescending;
        public bool qualityDefaultsInitialized;
        public bool thumbnailQuality = true;
    }

    /// <summary>
    /// Machine-local view preferences. The legacy EagleTexturePicker.View.* keys
    /// are only read during first migration and are deliberately left in place.
    /// </summary>
    internal sealed class PickerPreferencesStore
    {
        public const int CurrentSchemaVersion = 3;
        public const string PreferencesKey = "EagleTexturePicker.Preferences.v3";
        public const string LegacyV2PreferencesKey = "EagleTexturePicker.Preferences.v2";
        public const float DefaultLeftWidth = 160f;
        public const float DefaultRightWidth = 320f;
        public const float MinLeftWidth = 120f;
        public const float MaxLeftWidth = 260f;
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

            // One-time migration from the v2 three-column layout. The old key
            // and its JSON stay in place. Right-rail width is retained only as
            // dormant legacy data; the v2 minimal shell never displays it.
            string legacyV2Json = EditorPrefs.GetString(LegacyV2PreferencesKey, string.Empty);
            if (!string.IsNullOrEmpty(legacyV2Json))
            {
                try
                {
                    PickerPreferencesData legacy = JsonUtility.FromJson<PickerPreferencesData>(legacyV2Json);
                    if (legacy != null && legacy.schemaVersion == 2)
                    {
                        if (Mathf.Approximately(legacy.leftRailWidth, 200f))
                            legacy.leftRailWidth = DefaultLeftWidth;
                        legacy.schemaVersion = CurrentSchemaVersion;
                        legacy.migratedFromLegacy = true;
                        Data = Sanitize(legacy);
                        LastNotice = "已将旧版三栏视图偏好迁移为极简布局；旧偏好键保留未删除。";
                        Save();
                        return;
                    }
                }
                catch (Exception exception)
                {
                    LastNotice = "旧视图偏好无法解析，已使用默认值；原偏好键保留未覆盖。原因：" + exception.Message;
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
            if (data.densityRevision < PickerDensityScale.CurrentRevision)
            {
                // v0.6.0 stored 0/1/2 for 96/126/168 px. Keep the same visual
                // density when the scale grows to seven stops.
                data.density = PickerDensityScale.FromLegacy(data.density);
                data.densityRevision = PickerDensityScale.CurrentRevision;
            }
            data.density = PickerDensityScale.Clamp(data.density);
            data.previewChannel = Mathf.Clamp(data.previewChannel, 0, 5);
            data.previewBackground = Mathf.Clamp(data.previewBackground, 0, 3);
            data.endpoint = EagleGateway.NormalizeEndpoint(data.endpoint);
            if (!data.displayDefaultsInitialized)
            {
                data.showNames = true;
                data.showDimensions = true;
                data.showExtensions = true;
                data.showExtensionBadge = true;
                data.showAnnotationCount = true;
                data.showSubfolderContents = false;
                data.showLeftSidebar = true;
                data.showInspector = true;
                data.displayDefaultsInitialized = true;
            }
            if (!data.qualityDefaultsInitialized)
            {
                data.thumbnailQuality = true;
                data.qualityDefaultsInitialized = true;
            }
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
                Debug.LogWarning("[Eagle Texture Bridge] " + LastNotice);
            }
        }

        public void ResetView()
        {
            Data.leftRailWidth = DefaultLeftWidth;
            Data.rightRailWidth = DefaultRightWidth;
            Data.density = PickerDensityScale.DefaultIndex;
            Data.densityRevision = PickerDensityScale.CurrentRevision;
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
