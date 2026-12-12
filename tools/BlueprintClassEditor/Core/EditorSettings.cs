using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using VariantGroupEditor.Core;

namespace BlueprintClassEditor.Core
{
    /// <summary>
    /// What the editor remembers between runs: where the game is and where the mods are.
    /// The file reads like the Variant Group Editor's, and on the first run that
    /// program's folders are taken over, so they need not be set twice.
    /// </summary>
    public sealed class EditorSettings
    {
        public string GameContent = "";
        public readonly List<string> ModFolders = new List<string>();

        public static EditorSettings Parse(string text)
        {
            return From(Settings.Parse(text));
        }

        static EditorSettings From(Settings other)
        {
            EditorSettings s = new EditorSettings();
            s.GameContent = other.GameContent;
            foreach (string folder in other.ModFolders) s.AddModFolder(folder);
            return s;
        }

        public string Write()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("; Blueprint Class Editor\r\n");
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
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BlueprintClassEditor");
            }
        }

        public static string BackupFolder { get { return Path.Combine(Folder, "Backups"); } }

        static string FilePath { get { return Path.Combine(Folder, "settings.txt"); } }

        public static EditorSettings Load()
        {
            try
            {
                if (File.Exists(FilePath)) return Parse(File.ReadAllText(FilePath));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            // Nothing remembered yet: start with what the Variant Group Editor knows.
            return From(Settings.Load());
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
