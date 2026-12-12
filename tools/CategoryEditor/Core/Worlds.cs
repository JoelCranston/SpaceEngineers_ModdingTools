using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using VariantGroupEditor.Core;

namespace CategoryEditor.Core
{
    /// <summary>One mod of a world's list.</summary>
    public sealed class WorldMod
    {
        /// <summary>The folder's name for a local mod, "123456.sbm" for one from the Workshop.</summary>
        public string Name = "";
        /// <summary>The Workshop number, 0 for a local mod.</summary>
        public ulong Id;
        public string FriendlyName = "";
    }

    /// <summary>A saved world: its name and its mods, in the order the game loads them.</summary>
    public sealed class WorldInfo
    {
        public string Name = "";
        public string Folder = "";
        public DateTime Saved;
        public readonly List<WorldMod> Mods = new List<WorldMod>();
    }

    /// <summary>Reads the mod lists of saved worlds (Sandbox_config.sbc in each world's folder).</summary>
    public static class Worlds
    {
        public const string ConfigFile = "Sandbox_config.sbc";

        static readonly RegexOptions Opt = RegexOptions.Singleline | RegexOptions.CultureInvariant;
        static readonly Regex ModsList = new Regex(@"<Mods\s*>(.*?)</Mods\s*>", Opt);
        static readonly Regex ModItem = new Regex(@"<ModItem(?=[\s/>])([^>]*)>(.*?)</ModItem\s*>", Opt);
        static readonly Regex Friendly = new Regex(@"FriendlyName\s*=\s*""([^""]*)""", Opt);

        /// <summary>The mods a world's configuration names, in the file's order, which is the order the game loads them in.</summary>
        public static List<WorldMod> ReadMods(string configText)
        {
            List<WorldMod> mods = new List<WorldMod>();
            Match list = ModsList.Match(configText ?? "");
            if (!list.Success) return mods;
            foreach (Match m in ModItem.Matches(list.Groups[1].Value))
            {
                WorldMod mod = new WorldMod();
                Match f = Friendly.Match(m.Groups[1].Value);
                if (f.Success) mod.FriendlyName = SbcDocument.Unescape(f.Groups[1].Value);
                mod.Name = Element(m.Groups[2].Value, "Name") ?? "";
                string id = Element(m.Groups[2].Value, "PublishedFileId");
                ulong number;
                if (id != null && ulong.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out number)) mod.Id = number;
                if (mod.Name.Length > 0 || mod.Id != 0) mods.Add(mod);
            }
            return mods;
        }

        public static string SessionName(string configText)
        {
            return Element(configText ?? "", "SessionName");
        }

        static string Element(string text, string name)
        {
            Match m = new Regex("<" + name + @"\s*>(.*?)</" + name + @"\s*>", Opt).Match(text);
            return m.Success ? SbcDocument.Unescape(m.Groups[1].Value.Trim()) : null;
        }

        /// <summary>One world, from its folder. Null when the folder has no configuration file.</summary>
        public static WorldInfo Read(string worldFolder)
        {
            try
            {
                string file = Folders.FileIn(worldFolder, ConfigFile);
                if (file == null) return null;
                string text = File.ReadAllText(file);
                WorldInfo world = new WorldInfo();
                world.Folder = worldFolder.TrimEnd('\\', '/');
                world.Name = SessionName(text) ?? Path.GetFileName(world.Folder);
                world.Saved = File.GetLastWriteTime(file);
                world.Mods.AddRange(ReadMods(text));
                return world;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>
        /// The worlds below the game's Saves folder (one folder per player, a folder per world
        /// in it), the one saved last first. Backups of a world are not listed.
        /// </summary>
        public static List<WorldInfo> Find(string savesFolder)
        {
            List<WorldInfo> worlds = new List<WorldInfo>();
            if (string.IsNullOrEmpty(savesFolder) || !Directory.Exists(savesFolder)) return worlds;
            try
            {
                foreach (string player in Directory.GetDirectories(savesFolder))
                {
                    string[] folders;
                    try { folders = Directory.GetDirectories(player); }
                    catch (IOException) { continue; }
                    catch (UnauthorizedAccessException) { continue; }
                    foreach (string folder in folders)
                    {
                        WorldInfo world = Read(folder);
                        if (world != null) worlds.Add(world);
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            worlds.Sort(delegate(WorldInfo a, WorldInfo b)
            {
                int c = b.Saved.CompareTo(a.Saved);
                return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return worlds;
        }
    }
}
