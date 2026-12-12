using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using VariantGroupEditor.Core;

namespace CategoryEditor.Core
{
    public enum SourceKind
    {
        /// <summary>The game's own Content folder: base game and DLC.</summary>
        Game,
        /// <summary>A mod in a folder of the player's own. The only kind that is ever written.</summary>
        Local,
        /// <summary>A mod Steam downloaded. Steam writes over it, so it is only read.</summary>
        Workshop,
        /// <summary>A mod a world names that is not on this computer.</summary>
        Missing
    }

    /// <summary>One definition file that holds categories, as it was read and as it is now.</summary>
    public sealed class CategoryFile
    {
        public ModSource Source;
        public string Path = "";

        /// <summary>The file's text when it was read. Null for a file that is not on the disk yet.</summary>
        public string OriginalText;

        public CategoryDocument Doc;

        public bool IsNew { get { return OriginalText == null; } }

        public bool Changed
        {
            get { return OriginalText == null || !string.Equals(OriginalText, Doc.Text, StringComparison.Ordinal); }
        }

        /// <summary>The path within the mod, for showing.</summary>
        public string Shown
        {
            get
            {
                string root = Source != null ? Source.Folder : "";
                if (root.Length > 0 && Path.StartsWith(root, StringComparison.OrdinalIgnoreCase) && Path.Length > root.Length)
                {
                    return Path.Substring(root.Length).TrimStart('\\', '/');
                }
                return Path;
            }
        }
    }

    /// <summary>
    /// The game or one mod: where it is, whether it may be changed, and its files that hold
    /// categories, in the order the game reads them.
    /// </summary>
    public sealed class ModSource
    {
        /// <summary>Files larger than this are not looked into (the game's particle list is 27 MB).</summary>
        public const long LargeFile = 8 * 1024 * 1024;

        public string Name = "";
        public string Folder = "";
        public SourceKind Kind = SourceKind.Local;

        /// <summary>The packed file of an old Workshop mod (a zip named ..._legacy.bin), when the mod is one.</summary>
        public string Packed;

        /// <summary>Not on the disk yet: a mod made for a new category.</summary>
        public bool IsNew;

        public readonly List<CategoryFile> Files = new List<CategoryFile>();
        public readonly List<string> Problems = new List<string>();
        BlockCatalog catalog;

        /// <summary>
        /// The texts of this source that start with blanks, by key and as written. Filled with
        /// the catalog. The catalog itself has every text without them.
        /// </summary>
        public readonly Dictionary<string, string> Indented = new Dictionary<string, string>(StringComparer.Ordinal);

        public bool Editable { get { return Kind == SourceKind.Local; } }

        public string KindText
        {
            get
            {
                return Kind == SourceKind.Game ? "Game" : Kind == SourceKind.Local ? "Local mod"
                     : Kind == SourceKind.Workshop ? "Workshop mod" : "Not on this computer";
            }
        }

        // ---------------------------------------------------------------- reading

        /// <summary>True for the game's Content folder: it has the game's own list of categories.</summary>
        public static bool LooksLikeContent(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return false;
            string data = Folders.Sub(folder, "Data");
            return data != null && Folders.FileIn(data, "BlockCategories.sbc") != null;
        }

        /// <summary>The game: the definition files directly in Content\Data.</summary>
        public static ModSource LoadGame(string contentFolder)
        {
            ModSource game = new ModSource();
            game.Name = "Game";
            game.Kind = SourceKind.Game;
            game.Folder = Trim(contentFolder ?? "");
            string data = Folders.Sub(game.Folder, "Data");
            if (data == null)
            {
                game.Problems.Add("There is no Data folder in " + contentFolder);
                return game;
            }
            game.ReadFiles(Folders.SbcFiles(data, false));
            return game;
        }

        /// <summary>A mod in a folder.</summary>
        public static ModSource LoadFolder(string folder, SourceKind kind, string name)
        {
            ModSource mod = new ModSource();
            mod.Folder = Trim(folder);
            mod.Name = string.IsNullOrEmpty(name) ? System.IO.Path.GetFileName(mod.Folder) : name;
            mod.Kind = kind;
            mod.Reload();
            return mod;
        }

        /// <summary>An old Workshop mod that Steam keeps as one packed file. It is read, never written.</summary>
        public static ModSource LoadPacked(string file, string name)
        {
            ModSource mod = new ModSource();
            mod.Packed = file;
            mod.Folder = Trim(System.IO.Path.GetDirectoryName(file) ?? "");
            mod.Name = string.IsNullOrEmpty(name) ? System.IO.Path.GetFileName(mod.Folder) : name;
            mod.Kind = SourceKind.Workshop;
            mod.Reload();
            return mod;
        }

        public static ModSource NotFound(string name, string where)
        {
            ModSource mod = new ModSource();
            mod.Name = name;
            mod.Folder = where ?? "";
            mod.Kind = SourceKind.Missing;
            return mod;
        }

        static string Trim(string folder)
        {
            return folder.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
        }

        /// <summary>Reads the files again, dropping every change that was not saved.</summary>
        public void Reload()
        {
            if (Kind == SourceKind.Game)
            {
                ModSource fresh = LoadGame(Folder);
                Files.Clear();
                Problems.Clear();
                foreach (CategoryFile f in fresh.Files) { f.Source = this; Files.Add(f); }
                Problems.AddRange(fresh.Problems);
                return;
            }
            Files.Clear();
            Problems.Clear();
            catalog = null;
            if (IsNew || Kind == SourceKind.Missing) return;
            if (Packed != null)
            {
                ReadPacked(false);
                return;
            }
            string data = Folders.Sub(Folder, "Data");
            if (data != null) ReadFiles(Folders.SbcFiles(data, true));
        }

        void ReadFiles(List<string> files)
        {
            // The game sorts a mod's files by their whole path before it reads them.
            files.Sort(NameOrder.CompareNames);
            foreach (string file in files)
            {
                try
                {
                    if (new FileInfo(file).Length > LargeFile) continue;
                    AddFile(file, File.ReadAllBytes(file));
                }
                catch (IOException e) { Problems.Add(file + ": " + e.Message); }
                catch (UnauthorizedAccessException e) { Problems.Add(file + ": " + e.Message); }
            }
        }

        void AddFile(string path, byte[] bytes)
        {
            CategoryDocument doc = CategoryDocument.FromBytes(bytes);
            if (!CategoryDocument.MayHold(doc.Text)) return;
            if (doc.Categories.Count == 0 && !doc.HasSection) return;
            doc.Path = path;
            CategoryFile file = new CategoryFile();
            file.Source = this;
            file.Path = path;
            file.OriginalText = doc.Text;
            file.Doc = doc;
            Files.Add(file);
            if (doc.Unreadable != null && doc.Categories.Count > 0)
            {
                Problems.Add(file.Shown + ": the game cannot read this file, " + doc.Unreadable);
            }
        }

        /// <summary>Goes through the definition files of a packed mod. With a catalog, their blocks are read too.</summary>
        void ReadPacked(bool blocks)
        {
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(Packed))
                {
                    List<ZipArchiveEntry> entries = new List<ZipArchiveEntry>();
                    foreach (ZipArchiveEntry e in zip.Entries)
                    {
                        string name = e.FullName.Replace('/', '\\');
                        if (!name.StartsWith("Data\\", StringComparison.OrdinalIgnoreCase)) continue;
                        if (e.Length > LargeFile) continue;
                        if (name.EndsWith(".sbc", StringComparison.OrdinalIgnoreCase)
                            || (blocks && name.EndsWith("\\Localization\\MyTexts.resx", StringComparison.OrdinalIgnoreCase)))
                        {
                            entries.Add(e);
                        }
                    }
                    entries.Sort(delegate(ZipArchiveEntry a, ZipArchiveEntry b) { return NameOrder.CompareNames(a.FullName, b.FullName); });
                    foreach (ZipArchiveEntry e in entries)
                    {
                        byte[] bytes;
                        using (Stream s = e.Open())
                        using (MemoryStream copy = new MemoryStream())
                        {
                            s.CopyTo(copy);
                            bytes = copy.ToArray();
                        }
                        string name = e.FullName.Replace('/', '\\');
                        string path = System.IO.Path.Combine(Folder, name);
                        if (!blocks)
                        {
                            AddFile(path, bytes);
                            continue;
                        }
                        System.Text.Encoding encoding;
                        string text = SbcDocument.Decode(bytes, out encoding);
                        if (name.EndsWith(".resx", StringComparison.OrdinalIgnoreCase)) catalog.AddTexts(text, path);
                        else catalog.AddDefinitions(text, path);
                    }
                }
            }
            catch (IOException e) { Problems.Add(Packed + ": " + e.Message); }
            catch (InvalidDataException e) { Problems.Add(Packed + ": " + e.Message); }
            catch (UnauthorizedAccessException e) { Problems.Add(Packed + ": " + e.Message); }
        }

        /// <summary>The blocks this source defines and its texts, read when first asked for.</summary>
        public BlockCatalog Catalog
        {
            get
            {
                if (catalog != null) return catalog;
                catalog = new BlockCatalog();
                if (IsNew || Kind == SourceKind.Missing) return catalog;
                if (Packed != null)
                {
                    ReadPacked(true);
                    return catalog;
                }
                string data = Folders.Sub(Folder, "Data");
                if (data == null) return catalog;

                List<string> files = Folders.SbcFiles(data, Kind != SourceKind.Game);
                if (Kind == SourceKind.Game)
                {
                    string cubes = Folders.Sub(data, "CubeBlocks");
                    if (cubes != null) files.AddRange(Folders.SbcFiles(cubes, true));
                }
                // In the game's order of files, by whole path: the order blocks are loaded in is
                // the order the menu shows them in (Workspace.DisplayRank).
                files.Sort(NameOrder.CompareNames);
                foreach (string file in files)
                {
                    try
                    {
                        if (new FileInfo(file).Length > LargeFile) continue;
                        catalog.AddDefinitions(File.ReadAllText(file), file);
                    }
                    catch (IOException e) { catalog.Problems.Add(file + ": " + e.Message); }
                    catch (UnauthorizedAccessException e) { catalog.Problems.Add(file + ": " + e.Message); }
                }
                string texts = Folders.FileIn(Folders.Sub(data, "Localization"), "MyTexts.resx");
                if (texts != null)
                {
                    try
                    {
                        string all = File.ReadAllText(texts);
                        catalog.AddTexts(all, texts);
                        foreach (KeyValuePair<string, string> pair in Indent.ReadTexts(all)) Indented[pair.Key] = pair.Value;
                    }
                    catch (IOException e) { catalog.Problems.Add(texts + ": " + e.Message); }
                    catch (UnauthorizedAccessException e) { catalog.Problems.Add(texts + ": " + e.Message); }
                }
                return catalog;
            }
        }

        /// <summary>The file a new category goes into: the first one that has a list of categories, else a new file.</summary>
        public CategoryFile FileForNewCategory()
        {
            foreach (CategoryFile file in Files)
            {
                if (file.Doc.HasSection && file.Doc.Unreadable == null) return file;
            }
            string data = Folders.Sub(Folder, "Data") ?? System.IO.Path.Combine(Folder, "Data");
            string path = System.IO.Path.Combine(data, "BlockCategories.sbc");
            int n = 1;
            while (File.Exists(path) || Has(path))
            {
                n++;
                path = System.IO.Path.Combine(data, "BlockCategories" + n + ".sbc");
            }
            CategoryFile made = new CategoryFile();
            made.Source = this;
            made.Path = path;
            made.OriginalText = null;
            made.Doc = CategoryDocument.Parse(CategoryDocument.NewFileText());
            made.Doc.Path = path;
            Files.Add(made);
            return made;
        }

        bool Has(string path)
        {
            foreach (CategoryFile f in Files)
            {
                if (string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }

    /// <summary>Finds mods on the disk.</summary>
    public static class ModFinder
    {
        public static bool LooksLikeMod(string folder)
        {
            return Folders.Sub(folder, "Data") != null;
        }

        /// <summary>True for a folder below Steam's Workshop downloads. Those are never written.</summary>
        public static bool IsWorkshopPath(string folder)
        {
            string f = (folder ?? "").Replace('/', '\\').ToLowerInvariant();
            return f.IndexOf("\\workshop\\content\\", StringComparison.Ordinal) >= 0;
        }

        /// <summary>
        /// The mods in a folder, by name. The folder may be one mod (it has a Data folder) or a
        /// folder of mods, like the game's own Mods folder.
        /// </summary>
        public static List<ModSource> Scan(string folder)
        {
            List<ModSource> mods = new List<ModSource>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return mods;
            SourceKind kind = IsWorkshopPath(folder) ? SourceKind.Workshop : SourceKind.Local;
            if (LooksLikeMod(folder))
            {
                mods.Add(ModSource.LoadFolder(folder, kind, null));
                return mods;
            }
            string[] dirs;
            try { dirs = Directory.GetDirectories(folder); }
            catch (IOException) { return mods; }
            catch (UnauthorizedAccessException) { return mods; }
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            foreach (string dir in dirs)
            {
                if (LooksLikeMod(dir)) mods.Add(ModSource.LoadFolder(dir, kind, null));
            }
            return mods;
        }

        /// <summary>Where Steam keeps the game's Workshop mods, worked out from the game's Content folder. Null when it is not there.</summary>
        public static string WorkshopFolder(string contentFolder)
        {
            try
            {
                // ...\steamapps\common\SpaceEngineers\Content  ->  ...\steamapps\workshop\content\244850
                string game = Path.GetDirectoryName((contentFolder ?? "").TrimEnd('\\', '/'));
                string common = game != null ? Path.GetDirectoryName(game) : null;
                string steamapps = common != null ? Path.GetDirectoryName(common) : null;
                if (steamapps == null) return null;
                string folder = Path.Combine(Path.Combine(Path.Combine(steamapps, "workshop"), "content"), "244850");
                return Directory.Exists(folder) ? folder : null;
            }
            catch (ArgumentException) { return null; }
        }

        /// <summary>
        /// The mod a world names. A mod without a Workshop number is looked for by its folder
        /// name in the folders of local mods, one with a number in Steam's Workshop folder.
        /// </summary>
        public static ModSource Find(WorldMod wanted, IList<string> localFolders, string workshopFolder)
        {
            string shown = string.IsNullOrEmpty(wanted.FriendlyName) ? wanted.Name : wanted.FriendlyName;
            if (wanted.Id == 0)
            {
                foreach (string folder in localFolders)
                {
                    if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                    // The folder may be the mod itself.
                    if (LooksLikeMod(folder) && string.Equals(Path.GetFileName(folder.TrimEnd('\\', '/')), wanted.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        return ModSource.LoadFolder(folder, IsWorkshopPath(folder) ? SourceKind.Workshop : SourceKind.Local, wanted.Name);
                    }
                    string dir = Folders.Sub(folder, wanted.Name);
                    if (dir != null && LooksLikeMod(dir))
                    {
                        return ModSource.LoadFolder(dir, IsWorkshopPath(dir) ? SourceKind.Workshop : SourceKind.Local, wanted.Name);
                    }
                }
                return ModSource.NotFound(wanted.Name, "");
            }

            string id = wanted.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string place = workshopFolder != null ? Path.Combine(workshopFolder, id) : null;
            if (place == null || !Directory.Exists(place)) return ModSource.NotFound(shown, place);
            if (LooksLikeMod(place)) return ModSource.LoadFolder(place, SourceKind.Workshop, shown);
            try
            {
                foreach (string file in Directory.GetFiles(place))
                {
                    if (file.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".sbm", StringComparison.OrdinalIgnoreCase))
                    {
                        return ModSource.LoadPacked(file, shown);
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            // A mod without definitions, like a script mod: nothing to read, but it is there.
            return ModSource.LoadFolder(place, SourceKind.Workshop, shown);
        }
    }
}
