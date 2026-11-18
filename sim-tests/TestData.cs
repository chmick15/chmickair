using System.IO;

namespace ChMickair.Sim.Tests
{
    /// Région de test partagée (chargée une seule fois).
    public static class TestData
    {
        static RegionData _region;
        public static string RegionDir
        {
            get
            {
                var d = new DirectoryInfo(TestContext_Dir());
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "unity"))) d = d.Parent;
                return Path.Combine(d.FullName, "unity/ChMickair/Assets/StreamingAssets/Regions/vallee_mickair");
            }
        }
        static string TestContext_Dir() => System.AppContext.BaseDirectory;
        public static RegionData Region => _region ??= RegionData.Load(RegionDir);
    }
}
