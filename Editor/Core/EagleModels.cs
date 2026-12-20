using System;

namespace Yedan.EagleTexturePicker
{
    [Serializable]
    internal sealed class EaglePaletteColor
    {
        public int[] color;
        public float ratio;
    }

    [Serializable]
    internal sealed class EagleItem
    {
        public string id;
        public string name;
        public string ext;
        public long size;
        public int width;
        public int height;
        public string[] tags;
        public string[] folders;
        public bool isDeleted;
        public string url;
        public string annotation;
        public long modificationTime;
        public long lastModified;
        public int rating;
        public EaglePaletteColor[] palettes;
    }

    [Serializable]
    internal sealed class EagleItemListResponse
    {
        public string status;
        public string message;
        public EagleItem[] data;
    }

    [Serializable]
    internal sealed class EagleItemResponse
    {
        public string status;
        public string message;
        public EagleItem data;
    }

    [Serializable]
    internal sealed class EagleFolder
    {
        public string id;
        public string name;
        public string description;
        public string[] tags;
        public EagleFolder[] children;
    }

    [Serializable]
    internal sealed class EagleLibraryDescriptor
    {
        public string path;
        public string name;
    }

    [Serializable]
    internal sealed class EagleLibraryData
    {
        public EagleFolder[] folders;
        public EagleLibraryDescriptor library;
    }

    [Serializable]
    internal sealed class EagleLibraryResponse
    {
        public string status;
        public string message;
        public EagleLibraryData data;
    }

    [Serializable]
    internal sealed class EagleFolderListResponse
    {
        public string status;
        public string message;
        public EagleFolder[] data;
    }

    [Serializable]
    internal sealed class EagleStringResponse
    {
        public string status;
        public string message;
        public string data;
    }
}
