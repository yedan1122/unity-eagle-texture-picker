namespace UnityEditor.PackageManager
{
    public enum PackageSource
    {
        Unknown,
        Registry,
        Embedded,
        Local,
        Git,
        BuiltIn,
        LocalTarball
    }

    public class PackageInfo
    {
        public string name;
        public string version;
        public PackageSource source;

        public static PackageInfo[] GetAllRegisteredPackages()
        {
            return new PackageInfo[0];
        }
    }
}
