using System;
using System.Collections.Generic;
using System.IO;

namespace MyUsage
{
    // Kept as "name=value" lines in settings.txt next to the history.
    public static class Settings
    {
        static string FilePath { get { return Path.Combine(Paths.DataDir, "settings.txt"); } }

        public static void Load(View v)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            if (File.Exists(FilePath))
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    string[] p = line.Split('=');
                    if (p.Length == 2) d[p[0]] = p[1];
                }
            // the two files are how earlier versions saved the sliders
            v.Transparency = Percent(d, "card", Old("transparency.txt", v.Transparency));
            v.StripTransparency = Percent(d, "strip", Old("strip-transparency.txt", v.Transparency));
            v.ShowTokenTypes = On(d, "tokenTypes");
            v.ShowActivity = On(d, "activity");
            v.ShowModels = On(d, "models");
            v.ShowProjects = On(d, "projects");
            v.ShowAverages = On(d, "averages");
        }

        public static void Save(View v)
        {
            File.WriteAllLines(FilePath, new string[] {
                "card=" + v.Transparency, "strip=" + v.StripTransparency,
                "tokenTypes=" + v.ShowTokenTypes, "activity=" + v.ShowActivity,
                "models=" + v.ShowModels, "projects=" + v.ShowProjects, "averages=" + v.ShowAverages });
        }

        static bool On(Dictionary<string, string> d, string key) { return d.ContainsKey(key) && d[key] == "True"; }

        static int Percent(Dictionary<string, string> d, string key, int otherwise)
        {
            int n;
            if (d.ContainsKey(key) && int.TryParse(d[key], out n)) return Math.Max(0, Math.Min(80, n));
            return otherwise;
        }

        static int Old(string name, int otherwise)
        {
            string path = Path.Combine(Paths.DataDir, name);
            int n;
            if (File.Exists(path) && int.TryParse(File.ReadAllText(path), out n)) return Math.Max(0, Math.Min(80, n));
            return otherwise;
        }
    }
}
