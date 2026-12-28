using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MyUsage
{
    // Connects Claude Code to this app in two ways, which write the same limits.json:
    //  - a mod in Claude Code's skills folder: works in the desktop app and in a terminal;
    //  - a status line in settings.json: for versions that don't run mods. Added only if there is none yet.
    public static class Connect
    {
        // resource name, place inside the mod's folder
        static readonly string[,] ModFiles = {
            { "mod.plugin.json", ".claude-plugin\\plugin.json" },
            { "mod.hooks.json", "hooks\\hooks.json" },
            { "mod.register.ts", "hooks\\register.ts" } };

        static string ModDir { get { return Path.Combine(Path.Combine(Paths.ClaudeDir, "skills"), "myusage"); } }
        static string ModPath(int i) { return Path.Combine(ModDir, ModFiles[i, 1]); }

        static string Settings { get { return Path.Combine(Paths.ClaudeDir, "settings.json"); } }
        static string Added { get { return Path.Combine(Paths.DataDir, "added-to-settings.txt"); } }

        public static bool IsConnected() { return File.Exists(ModPath(0)) || HasStatusLine(); }

        public static string Add(string statusExe)
        {
            if (!Directory.Exists(Paths.ClaudeDir))
                return "Claude Code was not found on this PC (no " + Paths.ClaudeDir + "). Install it, run it once, then connect.";
            WriteMod();
            string note = AddStatusLine(statusExe);
            return "Connected. Restart any Claude Code sessions that are open now. The limits appear after Claude's next reply."
                + (note == null ? "" : "\n\n" + note);
        }

        // After an update of this app, brings an installed mod up to date as well.
        public static void Refresh()
        {
            if (File.Exists(ModPath(0))) WriteMod();
        }

        public static string Remove()
        {
            for (int i = 0; i < ModFiles.GetLength(0); i++)
                if (File.Exists(ModPath(i))) File.Delete(ModPath(i));
            // only folders that are empty now: anything else in there is not ours
            foreach (string d in new string[] { Path.Combine(ModDir, ".claude-plugin"), Path.Combine(ModDir, "hooks"), ModDir })
                if (Directory.Exists(d) && Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d);
            RemoveStatusLine();
            return "Disconnected.";
        }

        static void WriteMod()
        {
            for (int i = 0; i < ModFiles.GetLength(0); i++)
            {
                string text;
                using (StreamReader r = new StreamReader(typeof(Connect).Assembly.GetManifestResourceStream(ModFiles[i, 0]), Encoding.UTF8))
                    text = r.ReadToEnd();
                string path = ModPath(i);
                if (File.Exists(path) && File.ReadAllText(path) == text) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                Json.WriteAtomic(path, text);
            }
        }

        static bool HasStatusLine()
        {
            return File.Exists(Added) && File.Exists(Settings) && File.ReadAllText(Settings).Contains(File.ReadAllText(Added));
        }

        // Returns what the user should know, or null.
        static string AddStatusLine(string statusExe)
        {
            if (HasStatusLine()) return null;
            const string unreadable = "Claude Code's settings.json could not be read, so no status line was added.";
            string text = File.Exists(Settings) ? File.ReadAllText(Settings) : "{}";
            if (text.Trim().Length == 0) text = "{}";
            object root;
            try { root = Json.New().DeserializeObject(text); }
            catch (Exception) { return unreadable; }
            if (Json.Get(root, "statusLine") != null) return "Your own status line was left as it is.";

            string target = Path.Combine(Paths.DataDir, "MyUsageStatus.exe");
            File.Copy(statusExe, target, true);
            string block = "\n  \"statusLine\": { \"type\": \"command\", \"command\": " + Json.New().Serialize(Command(target)) + " }";
            int brace = text.IndexOf('{');
            if (brace < 0) return unreadable;
            bool empty = text.Substring(brace + 1).TrimStart().StartsWith("}");
            block += empty ? "\n" : ",";
            string result = text.Insert(brace + 1, block);
            Json.New().DeserializeObject(result); // throws rather than saving a broken file
            if (File.Exists(Settings)) File.Copy(Settings, Settings + ".before-myusage", true);
            Json.WriteAtomic(Settings, result);
            File.WriteAllText(Added, block);
            return null;
        }

        static void RemoveStatusLine()
        {
            if (!HasStatusLine()) return;
            Json.WriteAtomic(Settings, File.ReadAllText(Settings).Replace(File.ReadAllText(Added), ""));
            File.Delete(Added);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern uint GetShortPathName(string longPath, StringBuilder shortPath, uint size);

        // Claude Code uses Git Bash when present, otherwise PowerShell. Forward slashes work in both.
        static string Command(string exe)
        {
            if (exe.IndexOf(' ') >= 0 && Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                StringBuilder b = new StringBuilder(1000);
                if (GetShortPathName(exe, b, 1000) > 0 && b.ToString().IndexOf(' ') < 0) exe = b.ToString();
            }
            string p = exe.Replace('\\', '/');
            if (p.IndexOf(' ') < 0) return p;
            return HasGitBash() ? "\"" + p + "\"" : "& \"" + p + "\"";
        }

        static bool HasGitBash()
        {
            if (!String.IsNullOrEmpty(Environment.GetEnvironmentVariable("CLAUDE_CODE_GIT_BASH_PATH"))) return true;
            string[] roots = {
                Environment.GetEnvironmentVariable("ProgramFiles"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs") };
            foreach (string r in roots)
                if (r != null && File.Exists(Path.Combine(r, Path.Combine("Git", Path.Combine("bin", "bash.exe"))))) return true;
            return false;
        }
    }
}
