using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace PhoenixTool
{
    /// <summary>
    /// Test Point Library — proprietary database.
    /// Each entry: device, mode achieved (BROM/EDL/Download),
    /// which points to short, board image reference, difficulty, notes.
    /// Operator short-circuits the test points while connecting USB.
    /// </summary>
    public class TestPointLibrary
    {
        public List<TestPoint> All = new List<TestPoint>();

        public class TestPoint
        {
            public string Brand;
            public string Model;
            public string Cpu;                 // mt6765, sm8150, exynos9611...
            public string Mode;                // "BROM", "EDL", "DOWNLOAD"
            public string PointA;              // "KCOL0 test pad"
            public string PointB;              // "GND"
            public string BoardImage;          // embedded resource image name
            public int ImageX, ImageY;        // marker location on image
            public Difficulty Level;          // for operator guidance
            public string Notes;
        }

        public enum Difficulty { Easy, Medium, Hard, Expert }

        public TestPointLibrary()
        {
            LoadEmbeddedDatabase();
        }

        // -------------------------------------------------------
        // Search — fuzzy by model or CPU
        // -------------------------------------------------------
        public List<TestPoint> FindFor(string modelOrCpuOrBrand)
        {
            string q = modelOrCpuOrBrand.ToLower().Trim();
            return All.FindAll(tp =>
                (tp.Brand ?? "").ToLower().Contains(q) ||
                (tp.Model ?? "").ToLower().Contains(q) ||
                (tp.Cpu ?? "").ToLower().Contains(q));
        }

        public TestPoint FindExact(string brand, string model, string mode)
        {
            return All.Find(tp =>
                tp.Brand.Equals(brand, StringComparison.OrdinalIgnoreCase) &&
                tp.Model.Equals(model, StringComparison.OrdinalIgnoreCase) &&
                tp.Mode.Equals(mode, StringComparison.OrdinalIgnoreCase));
        }

        // -------------------------------------------------------
        // Auto-suggest: given a connected device (from our ADB bridge
        // or preloader detection), suggest the right test points
        // -------------------------------------------------------
        public List<TestPoint> SuggestForDevice(string detectedModel)
        {
            var results = FindFor(detectedModel);
            // Prefer BROM first (most useful for MTK), then EDL
            results.Sort((a, b) => Rank(a) - Rank(b));
            return results;
        }

        private int Rank(TestPoint tp) =>
            (tp.Mode == "BROM" ? 0 : tp.Mode == "EDL" ? 1 : 2) * 10 + (int)tp.Level;

        // -------------------------------------------------------
        // Load the database from an embedded XML resource
        // (ships inside the .exe — no download needed)
        // -------------------------------------------------------
        private void LoadEmbeddedDatabase()
        {
            string xml = EmbeddedResources.ReadString("Data.testpoints.xml");
            var doc = new XmlDocument();
            doc.LoadXml(xml);
            foreach (XmlNode n in doc.SelectNodes("//testpoint"))
            {
                All.Add(new TestPoint
                {
                    Brand = n["brand"]?.InnerText,
                    Model = n["model"]?.InnerText,
                    Cpu = n["cpu"]?.InnerText,
                    Mode = n["mode"]?.InnerText,
                    PointA = n["pointA"]?.InnerText,
                    PointB = n["pointB"]?.InnerText,
                    BoardImage = n["image"]?.InnerText,
                    ImageX = int.Parse(n["imgX"]?.InnerText ?? "0"),
                    ImageY = int.Parse(n["imgY"]?.InnerText ?? "0"),
                    Level = (Difficulty)Enum.Parse(typeof(Difficulty), n["level"]?.InnerText ?? "Medium"),
                    Notes = n["notes"]?.InnerText
                });
            }
        }
    }

    internal static class EmbeddedResources
    {
        public static string ReadString(string name)
        {
            var asm = System.Reflection.Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream("PhoenixTool." + name))
            using (var r = new StreamReader(s)) return r.ReadToEnd();
        }
    }
}