using System;
using System.Collections.Generic;
using System.IO;

namespace VariantGroupEditor.Core
{
    /// <summary>One variant group of one mod, with the file it is in.</summary>
    public sealed class ModGroup
    {
        public ModData Mod;
        public SbcDocument File;
        public SbcGroup Group;
    }

    /// <summary>A mod folder: its definition files that hold variant groups, and its blocks.</summary>
    public sealed class ModData
    {
        public string Name = "";
        public string Folder = "";
        public string DataFolder = "";
        public readonly List<SbcDocument> Files = new List<SbcDocument>();
        public readonly List<string> Problems = new List<string>();
        BlockCatalog catalog;

        public static bool LooksLikeMod(string folder)
        {
            return Folders.Sub(folder, "Data") != null;
        }

        /// <summary>
        /// The mods in a folder. The folder may be one mod (it has a Data folder) or a folder
        /// of mods, like the game's own Mods folder.
        /// </summary>
        public static List<ModData> Scan(string folder)
        {
            List<ModData> mods = new List<ModData>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return mods;
            if (LooksLikeMod(folder))
            {
                mods.Add(Load(folder));
                return mods;
            }
            string[] dirs;
            try { dirs = Directory.GetDirectories(folder); }
            catch (IOException) { return mods; }
            catch (UnauthorizedAccessException) { return mods; }
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            foreach (string dir in dirs)
            {
                if (LooksLikeMod(dir)) mods.Add(Load(dir));
            }
            return mods;
        }

        public static ModData Load(string folder)
        {
            ModData mod = new ModData();
            mod.Folder = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            mod.Name = Path.GetFileName(mod.Folder);
            mod.Reload();
            return mod;
        }

        /// <summary>Reads the mod's files again, after a change or when asked to.</summary>
        public void Reload()
        {
            Files.Clear();
            Problems.Clear();
            catalog = null;
            DataFolder = Folders.Sub(Folder, "Data") ?? "";
            if (DataFolder.Length == 0) return;
            foreach (string file in Folders.SbcFiles(DataFolder, true))
            {
                try
                {
                    SbcDocument doc = SbcDocument.Load(file);
                    if (doc.Groups.Count > 0 || doc.HasSection) Files.Add(doc);
                }
                catch (IOException e) { Problems.Add(file + ": " + e.Message); }
                catch (UnauthorizedAccessException e) { Problems.Add(file + ": " + e.Message); }
            }
        }

        public List<ModGroup> Groups()
        {
            List<ModGroup> all = new List<ModGroup>();
            foreach (SbcDocument file in Files)
            {
                foreach (SbcGroup g in file.Groups)
                {
                    ModGroup mg = new ModGroup();
                    mg.Mod = this;
                    mg.File = file;
                    mg.Group = g;
                    all.Add(mg);
                }
            }
            return all;
        }

        public ModGroup Find(string subtype)
        {
            // The game takes the group of the file it reads last. Which that is is not known
            // here, so the last one found is taken.
            ModGroup found = null;
            foreach (ModGroup mg in Groups())
            {
                if (string.Equals(mg.Group.Subtype, subtype, StringComparison.Ordinal)) found = mg;
            }
            return found;
        }

        /// <summary>The mod's own block definitions and texts, read when first asked for.</summary>
        public BlockCatalog Catalog
        {
            get
            {
                if (catalog != null) return catalog;
                catalog = new BlockCatalog();
                if (DataFolder.Length == 0) return catalog;
                foreach (string file in Folders.SbcFiles(DataFolder, true))
                {
                    try { catalog.AddDefinitions(File.ReadAllText(file), file); }
                    catch (IOException e) { catalog.Problems.Add(file + ": " + e.Message); }
                    catch (UnauthorizedAccessException e) { catalog.Problems.Add(file + ": " + e.Message); }
                }
                string texts = Folders.FileIn(Folders.Sub(DataFolder, "Localization"), "MyTexts.resx");
                if (texts != null)
                {
                    try { catalog.AddTexts(File.ReadAllText(texts), texts); }
                    catch (IOException e) { catalog.Problems.Add(texts + ": " + e.Message); }
                }
                return catalog;
            }
        }

        /// <summary>The file a new group goes into: the first one that has a list of groups, else a new file.</summary>
        public string FileForNewGroup()
        {
            foreach (SbcDocument file in Files)
            {
                if (file.HasSection) return file.Path;
            }
            return Path.Combine(DataFolder.Length > 0 ? DataFolder : Path.Combine(Folder, "Data"), "BlockVariantGroups.sbc");
        }
    }
}
