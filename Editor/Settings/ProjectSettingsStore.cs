using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    [Serializable]
    internal sealed class ProjectSettingsData
    {
        public int schemaVersion = 2;
        public string importFolder = PickerPathRules.DefaultImportFolder;
        public bool migratedFromLegacy;
    }

    /// <summary>
    /// Project-scoped settings that are safe to keep in ProjectSettings/ rather
    /// than the machine-wide EditorPrefs. Legacy values are read but never deleted.
    /// </summary>
    internal sealed class ProjectSettingsStore
    {
        public const int CurrentSchemaVersion = 2;
        public const string FileName = "EagleTexturePickerSettings.json";
        public const string LegacyImportFolderKey = "EagleTexturePicker.ImportFolder";

        private readonly string _path;
        private ProjectSettingsData _data;

        public ProjectSettingsStore(string projectRoot)
        {
            _path = Path.Combine(projectRoot, "ProjectSettings", FileName);
            Load();
        }

        public ProjectSettingsData Data
        {
            get { return _data; }
        }

        public string ImportFolder
        {
            get { return _data.importFolder; }
        }

        public string LastNotice { get; private set; }

        public static ProjectSettingsStore ForCurrentProject()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new ProjectSettingsStore(root);
        }

        private void Load()
        {
            _data = null;
            LastNotice = null;
            try
            {
                if (File.Exists(_path))
                {
                    ProjectSettingsData loaded =
                        JsonUtility.FromJson<ProjectSettingsData>(File.ReadAllText(_path, Encoding.UTF8));
                    if (loaded != null && loaded.schemaVersion == CurrentSchemaVersion)
                    {
                        loaded.importFolder = PickerPathRules.NormalizeImportFolder(loaded.importFolder);
                        _data = loaded;
                        return;
                    }
                    LastNotice = "项目设置文件版本不受支持，已使用可解释的默认值；原文件保留未覆盖。";
                    _data = new ProjectSettingsData();
                    return;
                }
            }
            catch (Exception exception)
            {
                LastNotice = "读取项目设置失败，已使用默认导入目录；原文件保留。原因：" + exception.Message;
                _data = new ProjectSettingsData();
                return;
            }

            _data = new ProjectSettingsData();
            if (EditorPrefs.HasKey(LegacyImportFolderKey))
            {
                string legacy = EditorPrefs.GetString(LegacyImportFolderKey, string.Empty);
                try
                {
                    _data.importFolder = PickerPathRules.NormalizeImportFolder(legacy);
                    _data.migratedFromLegacy = true;
                    LastNotice = "已从旧版设置迁移导入目录到当前项目：" + _data.importFolder +
                                 "。旧 EditorPrefs 值保留未删除。";
                }
                catch (ArgumentException)
                {
                    _data.importFolder = PickerPathRules.DefaultImportFolder;
                    _data.migratedFromLegacy = true;
                    LastNotice = "旧版导入目录不在 Assets/ 下，当前项目改用默认目录 " +
                                 PickerPathRules.DefaultImportFolder + "；旧值保留未删除。";
                }
                TrySave();
            }
        }

        public void SetImportFolder(string folder)
        {
            string normalized = PickerPathRules.NormalizeImportFolder(folder);
            if (string.Equals(_data.importFolder, normalized, StringComparison.Ordinal))
                return;
            _data.importFolder = normalized;
            TrySave();
        }

        public bool TrySave()
        {
            try
            {
                string directory = Path.GetDirectoryName(_path);
                if (!Directory.Exists(directory))
                    Directory.CreateDirectory(directory);
                string temp = _path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(_data, true), new UTF8Encoding(false));
                if (File.Exists(_path))
                    File.Replace(temp, _path, null);
                else
                    File.Move(temp, _path);
                return true;
            }
            catch (Exception exception)
            {
                LastNotice = "保存项目设置失败：" + exception.Message;
                Debug.LogWarning("[Eagle Texture Bridge] " + LastNotice);
                return false;
            }
        }
    }
}
