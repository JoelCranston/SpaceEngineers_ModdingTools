using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace VariantGroupEditor.Core
{
    /// <summary>What the editor remembers between runs: where the game is and where the mods are.</summary>
    public sealed class Settings
    {
        public string GameContent = "";
        public readonly List<string> ModFolders = new List<string>();

        public static Settings Parse(string text)
        {
            Settings s = new Settings();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0 || line.StartsWith(";", StringComparison.Ordinal)) continue;
                string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                if (value.Length == 0) continue;
                if (string.Equals(key, "Game", StringComparison.OrdinalIgnoreCase)) s.GameContent = value;
                else if (string.Equals(key, "Mods", StringComparison.OrdinalIgnoreCase)) s.AddModFolder(value);
            }
            return s;
        }

        public string Write()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("; Variant Group Editor\r\n");
            sb.Append("Game=").Append(GameContent).Append("\r\n");
            foreach (string folder in ModFolders) sb.Append("Mods=").Append(folder).Append("\r\n");
            return sb.ToString();
        }

        public bool AddModFolder(string folder)
        {
            folder = (folder ?? "").Trim().TrimEnd('\\', '/');
            if (folder.Length == 0) return false;
            foreach (string have in ModFolders)
            {
                if (string.Equals(have, folder, StringComparison.OrdinalIgnoreCase)) return false;
            }
            ModFolders.Add(folder);
            return true;
        }

        public static string Folder
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VariantGroupEditor");
            }
        }

        public static string BackupFolder { get { return Path.Combine(Folder, "Backups"); } }

        static string FilePath { get { return Path.Combine(Folder, "settings.txt"); } }

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath)) return Parse(File.ReadAllText(FilePath));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new Settings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath, Write());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Finds the game through Steam's list of library folders.</summary>
    public static class SteamFinder
    {
        const string Within = @"steamapps\common\SpaceEngineers\Content";

        /// <summary>The library folders named in Steam's libraryfolders.vdf.</summary>
        public static List<string> Libraries(string vdf)
        {
            List<string> found = new List<string>();
            foreach (Match m in Regex.Matches(vdf ?? "", "\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase))
            {
                string path = m.Groups[1].Value.Replace("\\\\", "\\");
                if (path.Length > 0 && !found.Contains(path)) found.Add(path);
            }
            return found;
        }

        /// <summary>Folders where the game's Content could be, likeliest first.</summary>
        public static List<string> Candidates(string steamFolder, string vdf)
        {
            List<string> all = new List<string>();
            foreach (string lib in Libraries(vdf)) Add(all, lib);
            if (!string.IsNullOrEmpty(steamFolder)) Add(all, steamFolder.Replace('/', '\\'));
            Add(all, @"C:\Program Files (x86)\Steam");
            Add(all, @"C:\Steam");
            Add(all, @"C:\SteamLibrary");
            Add(all, @"D:\SteamLibrary");
            Add(all, @"D:\Steam");
            return all;
        }

        static void Add(List<string> all, string library)
        {
            string path = library.TrimEnd('\\', '/') + "\\" + Within;
            foreach (string have in all)
            {
                if (string.Equals(have, path, StringComparison.OrdinalIgnoreCase)) return;
            }
            all.Add(path);
        }
    }
}
