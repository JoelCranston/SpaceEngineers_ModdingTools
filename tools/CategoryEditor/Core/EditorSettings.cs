using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using VariantGroupEditor.Core;

namespace CategoryEditor.Core
{
    /// <summary>What the editor remembers between runs: where the game is, where the mods are and what was looked at last.</summary>
    public sealed class EditorSettings
    {
        /// <summary>The view of all local mods, as against a world's folder.</summary>
        public const string LocalView = "";

        public string GameContent = "";
        public readonly List<string> ModFolders = new List<string>();

        /// <summary>The folder of the world that was looked at last, or <see cref="LocalView"/>.</summary>
        public string View = LocalView;

        /// <summary>True when nothing was remembered yet: the program runs for the first time. Not written.</summary>
        public bool Fresh;

        public static EditorSettings Parse(string text)
        {
            EditorSettings s = new EditorSettings();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0 || line.StartsWith(";", StringComparison.Ordinal)) continue;
                string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                if (value.Length == 0) continue;
                if (string.Equals(key, "Game", StringComparison.OrdinalIgnoreCase)) s.GameContent = value;
                else if (string.Equals(key, "Mods", StringComparison.OrdinalIgnoreCase)) s.AddModFolder(value);
                else if (string.Equals(key, "View", StringComparison.OrdinalIgnoreCase)) s.View = value;
            }
            return s;
        }

        public string Write()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("; Category Editor\r\n");
            sb.Append("Game=").Append(GameContent).Append("\r\n");
            foreach (string folder in ModFolders) sb.Append("Mods=").Append(folder).Append("\r\n");
            sb.Append("View=").Append(View).Append("\r\n");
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
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CategoryEditor");
            }
        }

        public static string BackupFolder { get { return Path.Combine(Folder, "Backups"); } }

        static string FilePath { get { return Path.Combine(Folder, "settings.txt"); } }

        /// <summary>
        /// The settings of the last run. On the first run the game folder and the mod folders
        /// are taken over from the Variant Group Editor, when that one was used before.
        /// </summary>
        public static EditorSettings Load()
        {
            try
            {
                if (File.Exists(FilePath)) return Parse(File.ReadAllText(FilePath));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            EditorSettings s = new EditorSettings();
            s.Fresh = true;
            Settings other = Settings.Load();
            s.GameContent = other.GameContent;
            foreach (string folder in other.ModFolders) s.AddModFolder(folder);
            return s;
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
}
