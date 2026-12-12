using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using VariantGroupEditor.Core;

namespace CategoryEditor.Core
{
    /// <summary>What the editor knows about one item of a category.</summary>
    public sealed class ItemInfo
    {
        public string Id = "";
        public string Name = "";
        public string Size = "";
        /// <summary>The source that defines the block, null when none of the loaded ones does.</summary>
        public ModSource DefinedBy;
        /// <summary>The block itself, null when none of the loaded sources has it.</summary>
        public BlockInfo Block;
    }

    /// <summary>
    /// The game and the mods that are looked at together, the menu they make, and every
    /// change to it. A change is made in the text of the mods' files in memory and the menu
    /// is put together again from that, so what the window shows is what the files say.
    /// Nothing is written before <see cref="Save"/>.
    /// </summary>
    /// <summary>One file a category comes from.</summary>
    public sealed class FileRef
    {
        public ModSource Source;
        /// <summary>The file on the disk: the .sbc, or a packed mod's one file.</summary>
        public string OnDisk;
        /// <summary>The entry inside a packed mod's file, else null.</summary>
        public string Inside;
        /// <summary>What a list shows and what is copied.</summary>
        public string Text { get { return Inside != null ? OnDisk + " (packed): " + Inside : OnDisk; } }
    }

    public sealed class Workspace
    {
        public ModSource Game;

        /// <summary>The mods, in the order the game loads them.</summary>
        public readonly List<ModSource> Mods = new List<ModSource>();

        public List<MenuCategory> Menu = new List<MenuCategory>();

        /// <summary>What was changed since the last save, one line each, for the question before saving.</summary>
        public readonly List<string> Log = new List<string>();

        /// <summary>Categories that were changed since the last save, by name, with a word on how.</summary>
        public readonly Dictionary<string, string> Notes = new Dictionary<string, string>(StringComparer.Ordinal);

        readonly Dictionary<BlockCatalog, Dictionary<string, BlockInfo>> bySubtype = new Dictionary<BlockCatalog, Dictionary<string, BlockInfo>>();

        public Workspace(ModSource game, IEnumerable<ModSource> mods)
        {
            Game = game;
            if (mods != null) Mods.AddRange(mods);
            Rebuild();
        }

        public IEnumerable<ModSource> Sources()
        {
            if (Game != null) yield return Game;
            foreach (ModSource mod in Mods) yield return mod;
        }

        public void Rebuild()
        {
            Menu = MenuBuilder.Build(Sources());
        }

        public MenuCategory Find(string name) { return MenuBuilder.Find(Menu, name); }

        /// <summary>
        /// Every file a category comes from, each once, in the order the game reads them:
        /// the first decides the text and the flags, the others add their blocks.
        /// </summary>
        public static List<FileRef> FilesOf(MenuCategory c)
        {
            List<FileRef> files = new List<FileRef>();
            if (c == null) return files;
            foreach (MenuPart p in c.Parts)
            {
                FileRef f = new FileRef();
                f.Source = p.Source;
                // A packed Workshop mod is one file on the disk, its .sbc is an entry inside.
                f.OnDisk = p.Source.Packed ?? p.File.Path;
                f.Inside = p.Source.Packed != null ? p.File.Path : null;
                bool known = false;
                foreach (FileRef other in files) if (other.Text == f.Text) known = true;
                if (!known) files.Add(f);
            }
            return files;
        }

        // ---------------------------------------------------------------- names

        /// <summary>A text key looked up in the game's texts. A text that is no key is itself.</summary>
        public string Text(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            string value;
            if (Game != null && Game.Catalog.Texts.TryGetValue(key, out value)) return value;
            return key;
        }

        /// <summary>What the menu shows for a category, without the blanks that indent it.</summary>
        public string Shown(MenuCategory c)
        {
            string text = Text(c.DisplayName).Trim();
            if (text.Length == 0) return c.Fixed ? "All Blocks" : "(no text)";
            return c.Fixed && text == c.DisplayName ? "All Blocks" : text;
        }

        /// <summary>
        /// The blanks in front of a category's text, which are what indents its line in the
        /// menu: the text's own, or those of the game's text when it is a key. Empty for a
        /// line that is not indented.
        /// </summary>
        public string IndentOf(MenuCategory c)
        {
            if (c == null || c.Fixed) return "";
            string name = c.DisplayName ?? "";
            string raw;
            if (Game != null)
            {
                // The catalog fills the list of indented texts when it is first read.
                BlockCatalog texts = Game.Catalog;
                if (Game.Indented.TryGetValue(name, out raw)) return Indent.Of(raw);
                if (texts.Texts.ContainsKey(name)) return "";
            }
            return Indent.Of(name);
        }

        public bool IsIndented(MenuCategory c) { return IndentOf(c).Length > 0; }

        /// <summary>A category's line as the menu has it: indent and text.</summary>
        public string Line(MenuCategory c) { return IndentOf(c) + Shown(c); }

        /// <summary>Name, size and origin of an item. The mods that list it are asked first, then the game, then the rest.</summary>
        public ItemInfo Describe(string item, MenuCategory c)
        {
            ItemInfo info = new ItemInfo();
            info.Id = item;
            List<ModSource> order = new List<ModSource>();
            List<ModSource> by;
            if (c != null && c.ListedBy.TryGetValue(item, out by)) order.AddRange(by);
            if (Game != null && !order.Contains(Game)) order.Add(Game);
            foreach (ModSource mod in Mods) if (!order.Contains(mod)) order.Add(mod);

            foreach (ModSource source in order)
            {
                BlockInfo block = Lookup(source.Catalog, item);
                if (block == null) continue;
                info.DefinedBy = source;
                info.Block = block;
                info.Size = block.CubeSize;
                string name = block.DisplayName;
                string value;
                if (source.Catalog.Texts.TryGetValue(name, out value)) name = value;
                else name = Text(name);
                info.Name = name;
                return info;
            }
            return info;
        }

        /// <summary>A block by a category's item: "Type/Subtype", or the subtype alone (MyGuiBlockCategoryDefinition.HasItem).</summary>
        BlockInfo Lookup(BlockCatalog catalog, string item)
        {
            BlockId id;
            if (BlockId.TryParse(item, out id)) return catalog.Get(id);
            Dictionary<string, BlockInfo> index;
            if (!bySubtype.TryGetValue(catalog, out index))
            {
                index = new Dictionary<string, BlockInfo>(StringComparer.Ordinal);
                foreach (BlockInfo b in catalog.InOrder)
                {
                    if (!index.ContainsKey(b.Id.Subtype)) index[b.Id.Subtype] = b;
                }
                bySubtype[catalog] = index;
            }
            BlockInfo found;
            return index.TryGetValue(item, out found) ? found : null;
        }

        HashSet<string> TakenNames()
        {
            HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ModSource source in Sources())
            {
                foreach (CategoryFile file in source.Files)
                {
                    foreach (CategoryEntry entry in file.Doc.Categories) taken.Add(entry.Name);
                }
            }
            return taken;
        }

        // ---------------------------------------------------------------- changes

        delegate string Change(CategoryDocument doc, CategoryEntry entry, Expected expected);

        /// <summary>
        /// Changes every part of a category, in all its files at once or not at all. Each file's
        /// new text is checked: still XML, and every category reads back as expected. Null, or
        /// what went wrong.
        /// </summary>
        string ChangeParts(MenuCategory c, Change change, bool remove)
        {
            foreach (MenuPart p in c.Parts)
            {
                if (!p.Source.Editable) return p.Source.Name + " is not a local mod, so it is not changed.";
            }
            Dictionary<CategoryFile, List<int>> perFile = new Dictionary<CategoryFile, List<int>>();
            List<CategoryFile> order = new List<CategoryFile>();
            foreach (MenuPart p in c.Parts)
            {
                List<int> list;
                if (!perFile.TryGetValue(p.File, out list))
                {
                    list = new List<int>();
                    perFile[p.File] = list;
                    order.Add(p.File);
                }
                list.Add(p.Index);
            }

            Dictionary<CategoryFile, CategoryDocument> made = new Dictionary<CategoryFile, CategoryDocument>();
            foreach (CategoryFile file in order)
            {
                List<int> indices = perFile[file];
                // From the last to the first, so the numbers of the others stay right when one goes.
                indices.Sort();
                indices.Reverse();
                CategoryDocument doc = file.Doc;
                List<Expected> expected = doc.AsExpected();
                foreach (int index in indices)
                {
                    string text = change(doc, doc.Categories[index], expected[index]);
                    if (remove) expected.RemoveAt(index);
                    CategoryDocument next = CategoryDocument.Parse(text);
                    next.Path = doc.Path;
                    next.Encoding = doc.Encoding;
                    doc = next;
                    string problem = CategoryDocument.Check(text, expected);
                    if (problem != null) return problem + "\n" + file.Path + "\nNothing was changed.";
                }
                made[file] = doc;
            }
            foreach (CategoryFile file in order) file.Doc = made[file];
            return null;
        }

        void Note(string name, string word)
        {
            string have;
            if (Notes.TryGetValue(name, out have) && have.Length > 0)
            {
                if ((", " + have + ",").IndexOf(", " + word + ",", StringComparison.Ordinal) >= 0) return;
                Notes[name] = have + ", " + word;
            }
            else
            {
                Notes[name] = word;
            }
        }

        void MoveNote(string from, string to)
        {
            string have;
            if (from != to && Notes.TryGetValue(from, out have))
            {
                Notes.Remove(from);
                Notes[to] = have;
            }
        }

        string NotEditable(MenuCategory c)
        {
            if (c == null) return "The category is not there any more.";
            if (c.Fixed) return "\"" + Shown(c) + "\" is the menu's own first line, with all blocks.";
            if (c.FromGame) return "This is a category of the game. Those are not changed.";
            foreach (MenuPart p in c.Parts)
            {
                if (!p.Source.Editable)
                {
                    return "This category comes from " + p.Source.Name + ", which is not a local mod. Only mods in your own mod folders are changed.";
                }
            }
            return null;
        }

        /// <summary>Gives a category another text for the menu to show. Null, or what went wrong.</summary>
        public string Rename(string name, string shown)
        {
            MenuCategory c = Find(name);
            string no = NotEditable(c);
            if (no != null) return no;
            shown = (shown ?? "").Trim();
            if (shown.Length == 0) return "The category needs a text to show.";
            string old = Shown(c);
            // The line stays indented, or not, as it was.
            string text = IndentOf(c) + shown;
            if (text == c.DisplayName) return null;
            string problem = SetText(c, text);
            if (problem != null) return problem;
            Rebuild();
            Note(name, "renamed");
            Log.Add("Renamed \"" + old + "\" to \"" + shown + "\"");
            return null;
        }

        /// <summary>Writes a category's text, blanks in front included, into every part of it.</summary>
        string SetText(MenuCategory c, string text)
        {
            return ChangeParts(c, delegate(CategoryDocument doc, CategoryEntry e, Expected x)
            {
                x.DisplayName = text;
                return doc.WithDisplayName(e, text);
            }, false);
        }

        /// <summary>
        /// Indents a category's line in the menu, or takes the indent off: its text gets the
        /// game's three blanks in front, or loses the blanks it has. A text that was a key of
        /// the game's texts becomes the text itself. Null, or what went wrong.
        /// </summary>
        public string SetIndented(string name, bool indented)
        {
            MenuCategory c = Find(name);
            string no = NotEditable(c);
            if (no != null) return no;
            if (IsIndented(c) == indented) return null;
            string shown = Shown(c);
            string problem = SetText(c, (indented ? Indent.Game : "") + shown);
            if (problem != null) return problem;
            Rebuild();
            Note(name, indented ? "indented" : "indent taken off");
            Log.Add(indented ? "Indented \"" + shown + "\"" : "Took the indent off \"" + shown + "\"");
            return null;
        }

        /// <summary>
        /// Puts a category in front of line <paramref name="before"/> of the menu (the menu's
        /// length: at the end), by giving it a name that sorts there. Null, or what went
        /// wrong. <paramref name="newName"/> is the category's name afterwards.
        /// </summary>
        public string Move(string name, int before, out string newName)
        {
            newName = name;
            MenuCategory c = Find(name);
            string no = NotEditable(c);
            if (no != null) return no;

            string prev, next;
            MenuBuilder.Neighbours(Menu, name, before, out prev, out next);
            if (NameOrder.ForcedRank(name) < 0 && NameMaker.Fits(prev, name, next)) return null;

            HashSet<string> taken = TakenNames();
            string made = NameMaker.Between(prev, next, NameMaker.Tag(Shown(c)), taken);
            if (made == null)
            {
                return "There is no name that sorts between these two categories, so nothing can be put there.";
            }
            string problem = ChangeParts(c, delegate(CategoryDocument doc, CategoryEntry e, Expected x)
            {
                x.Name = made;
                return doc.WithName(e, made);
            }, false);
            if (problem != null) return problem;
            string shown = Shown(c);
            Rebuild();
            MoveNote(name, made);
            Note(made, "moved");
            Log.Add("Moved \"" + shown + "\" " + Place(prev, next));
            newName = made;
            return null;
        }

        string Place(string prev, string next)
        {
            MenuCategory p = prev != null ? Find(prev) : null;
            if (p != null) return "behind \"" + Shown(p) + "\"";
            MenuCategory n = next != null ? Find(next) : null;
            if (n != null) return "in front of \"" + Shown(n) + "\"";
            return "";
        }

        /// <summary>One line up (-1) or down (1), to the top (-2) or to the bottom (2).</summary>
        public string MoveBy(string name, int step, out string newName)
        {
            newName = name;
            int at = MenuBuilder.IndexOf(Menu, name);
            if (at < 0) return "The category is not there any more.";
            int before = step == -2 ? 0 : step == 2 ? Menu.Count : step < 0 ? at - 1 : at + 2;
            if (before < 0) before = 0;
            if (before > Menu.Count) before = Menu.Count;
            return Move(name, before, out newName);
        }

        /// <summary>
        /// Puts a category's blocks into another category: its parts take the other's name and
        /// text, so the game adds their blocks to that one. Null, or what went wrong.
        /// </summary>
        public string MergeInto(string name, string target)
        {
            MenuCategory c = Find(name);
            string no = NotEditable(c);
            if (no != null) return no;
            MenuCategory t = Find(target);
            if (t == null || t.Fixed || t == c) return "Pick another category to put the blocks into.";
            string targetName = t.Name, targetText = t.DisplayName;
            string shown = Shown(c), into = Shown(t);
            string problem = ChangeParts(c, delegate(CategoryDocument doc, CategoryEntry e, Expected x)
            {
                x.Name = targetName;
                string text = doc.WithName(e, targetName);
                if (e.DisplayName == targetText) return text;
                // The name is set first: its place in the text is in front of or behind the display name's, so read again.
                CategoryDocument again = CategoryDocument.Parse(text);
                int index = doc.Categories.IndexOf(e);
                x.DisplayName = targetText;
                return again.WithDisplayName(again.Categories[index], targetText);
            }, false);
            if (problem != null) return problem;
            Rebuild();
            Notes.Remove(name);
            if (!t.FromGame) Note(targetName, "blocks added");
            Log.Add("Put the blocks of \"" + shown + "\" into \"" + into + "\"");
            return null;
        }

        /// <summary>Takes a category out of every mod that has it. Null, or what went wrong.</summary>
        public string Remove(string name)
        {
            MenuCategory c = Find(name);
            string no = NotEditable(c);
            if (no != null) return no;
            string shown = Shown(c);
            string problem = ChangeParts(c, delegate(CategoryDocument doc, CategoryEntry e, Expected x)
            {
                return doc.Without(e);
            }, true);
            if (problem != null) return problem;
            Rebuild();
            Notes.Remove(name);
            Log.Add("Deleted \"" + shown + "\"");
            return null;
        }

        /// <summary>
        /// Makes a category in a local mod, in front of line <paramref name="before"/> of the
        /// menu. Null, or what went wrong. The game hides a category until it has a block.
        /// </summary>
        public string Create(ModSource mod, string shown, int before, out string newName)
        {
            return Create(mod, shown, false, before, out newName);
        }

        /// <summary>The same, with the new line indented like the game's sub-categories when <paramref name="indented"/> is set.</summary>
        public string Create(ModSource mod, string shown, bool indented, int before, out string newName)
        {
            newName = null;
            shown = (shown ?? "").Trim();
            if (shown.Length == 0) return "The category needs a text to show.";
            if (mod == null || !mod.Editable) return "Pick a local mod to put the category into.";

            string prev, next;
            MenuBuilder.Neighbours(Menu, null, before, out prev, out next);
            string name = NameMaker.Between(prev, next, NameMaker.Tag(shown), TakenNames());
            if (name == null) return "There is no name that sorts between these two categories. Make the category elsewhere and move it.";

            string made = AddPart(mod, name, (indented ? Indent.Game : "") + shown, new string[0]);
            if (made != null) return made;
            if (!Mods.Contains(mod)) Mods.Add(mod);
            Rebuild();
            Note(name, "new");
            Log.Add("New category \"" + shown + "\" in " + mod.Name);
            newName = name;
            return null;
        }

        /// <summary>
        /// Writes one more category into a local mod: a new one, or a mod's share in a category
        /// that exists (same name, so the game adds its blocks to that one). Null, or what
        /// went wrong.
        /// </summary>
        string AddPart(ModSource mod, string name, string written, IList<string> items)
        {
            if (mod == null || !mod.Editable) return "Pick a local mod to write into.";
            bool hadFile = false;
            foreach (CategoryFile f in mod.Files) if (f.Doc.HasSection && f.Doc.Unreadable == null) hadFile = true;
            CategoryFile file = mod.FileForNewCategory();
            try
            {
                List<Expected> expected = file.Doc.AsExpected();
                expected.Add(new Expected(name, written, items));
                string text = file.Doc.WithNewCategory(CategoryDocument.CategoryLines(name, written, items));
                string problem = CategoryDocument.Check(text, expected);
                if (problem != null)
                {
                    if (!hadFile) mod.Files.Remove(file);
                    return problem + "\nNothing was changed.";
                }
                CategoryDocument doc = CategoryDocument.Parse(text);
                doc.Path = file.Path;
                doc.Encoding = file.Doc.Encoding;
                file.Doc = doc;
            }
            catch (InvalidDataException e)
            {
                if (!hadFile) mod.Files.Remove(file);
                return e.Message;
            }
            if (!Mods.Contains(mod)) Mods.Add(mod);
            return null;
        }

        // ---------------------------------------------------------------- blocks, in any category

        /// <summary>
        /// The mod a block's line is written into. A block of one of the player's own mods is
        /// listed in that mod, so the line travels with the block. Any other block (the game's,
        /// a Workshop mod's) goes into <paramref name="other"/> when one is given, or else
        /// into the category's first local share. Null when there is no such mod.
        /// </summary>
        public ModSource HomeOf(string item, MenuCategory c, ModSource other)
        {
            ItemInfo info = Describe(item, c);
            if (info.DefinedBy != null && info.DefinedBy.Editable) return info.DefinedBy;
            if (other != null) return other.Editable ? other : null;
            if (c != null)
            {
                foreach (MenuPart p in c.Parts) if (p.Source.Editable) return p.Source;
            }
            return null;
        }

        /// <summary>Whether adding these blocks to a category needs a mod picked for those that are not from a local mod.</summary>
        public bool NeedsMod(MenuCategory c, IList<string> items)
        {
            foreach (string item in items)
            {
                if (c != null && c.ListedBy.ContainsKey(item)) continue;
                if (HomeOf(item, c, null) == null) return true;
            }
            return false;
        }

        /// <summary>
        /// Adds blocks to any category, the game's and a Workshop mod's too: nothing of those
        /// is changed, a local mod gets a category of the same name, which is how the game
        /// lets a mod add to a category. Each block goes where <see cref="HomeOf"/> says.
        /// All of it or nothing. Null, or what went wrong.
        /// </summary>
        public string AddBlocks(string name, IList<string> items, ModSource other)
        {
            MenuCategory c = Find(name);
            if (c == null) return "The category is not there any more.";
            if (c.Fixed) return "\"" + Shown(c) + "\" is the menu's own first line, with all blocks.";
            List<ModSource> homes = new List<ModSource>();
            Dictionary<ModSource, List<string>> perHome = new Dictionary<ModSource, List<string>>();
            int count = 0;
            foreach (string item in items)
            {
                if (c.ListedBy.ContainsKey(item)) continue;
                ModSource home = HomeOf(item, c, other);
                if (home == null) return "Pick a mod of your own to write these blocks into: they are not blocks of a local mod.";
                List<string> list;
                if (!perHome.TryGetValue(home, out list))
                {
                    list = new List<string>();
                    perHome[home] = list;
                    homes.Add(home);
                }
                if (!list.Contains(item)) { list.Add(item); count++; }
            }
            if (count == 0) return null;

            string written = c.First != null ? c.First.DisplayName : c.DisplayName;
            Kept kept = Keep(other);
            foreach (ModSource home in homes)
            {
                List<string> add = perHome[home];
                MenuPart part = null;
                foreach (MenuPart p in c.Parts) if (p.Source == home) { part = p; break; }
                string problem;
                if (part != null)
                {
                    MenuCategory one = new MenuCategory();
                    one.Name = c.Name;
                    one.Parts.Add(part);
                    problem = ChangeParts(one, delegate(CategoryDocument doc, CategoryEntry e, Expected x)
                    {
                        x.Items.AddRange(add);
                        return doc.WithItems(e, x.Items);
                    }, false);
                }
                else problem = AddPart(home, c.Name, written, add);
                if (problem != null)
                {
                    Restore(kept);
                    return problem;
                }
            }
            string shown = Shown(c);
            Rebuild();
            Note(name, "blocks changed");
            List<string> names = new List<string>();
            foreach (ModSource home in homes) names.Add(home.Name);
            Log.Add((count == 1 ? "Added a block to \"" : "Added " + count + " blocks to \"") + shown + "\" (in " + string.Join(", ", names.ToArray()) + ")");
            return null;
        }

        /// <summary>
        /// Takes blocks out of any category, as far as local mods list them. A line of the
        /// game or of a Workshop mod stays: <paramref name="stay"/> says how many of the asked
        /// blocks are still in the category because of that. A local mod's share in a
        /// category of the game or of a Workshop mod goes when it lists nothing any more.
        /// </summary>
        public string RemoveBlocks(string name, IList<string> items, out int stay)
        {
            stay = 0;
            MenuCategory c = Find(name);
            if (c == null) return "The category is not there any more.";
            if (c.Fixed) return "\"" + Shown(c) + "\" is the menu's own first line, with all blocks.";
            if (c.Editable) return RemoveItems(name, items);

            MenuCategory local = new MenuCategory();
            local.Name = c.Name;
            foreach (MenuPart p in c.Parts) if (p.Source.Editable) local.Parts.Add(p);
            int gone = 0;
            foreach (string item in items)
            {
                List<ModSource> by;
                if (!c.ListedBy.TryGetValue(item, out by)) continue;
                bool mine = false, others = false;
                foreach (ModSource source in by) { if (source.Editable) mine = true; else others = true; }
                if (others) stay++;
                if (mine) gone++;
            }
            if (gone == 0) return null;
            Kept kept = Keep(null);
            string problem = ChangeParts(local, delegate(CategoryDocument doc, CategoryEntry e, Expected x)
            {
                x.Items.RemoveAll(delegate(string id) { return items.Contains(id); });
                return doc.WithItems(e, x.Items);
            }, false);
            if (problem == null)
            {
                Rebuild();
                c = Find(name);
                MenuCategory empty = new MenuCategory();
                empty.Name = name;
                if (c != null) foreach (MenuPart p in c.Parts) if (p.Source.Editable && p.Entry.Items.Count == 0) empty.Parts.Add(p);
                if (empty.Parts.Count > 0)
                {
                    problem = ChangeParts(empty, delegate(CategoryDocument doc, CategoryEntry e, Expected x) { return doc.Without(e); }, true);
                }
            }
            if (problem != null)
            {
                Restore(kept);
                Rebuild();
                return problem;
            }
            Rebuild();
            c = Find(name);
            Note(name, "blocks changed");
            Log.Add((gone == 1 ? "Took a block out of \"" : "Took " + gone + " blocks out of \"") + (c != null ? Shown(c) : name) + "\"");
            return null;
        }

        /// <summary>
        /// Makes a category from blocks: each block is listed in the mod it is from, the rest
        /// in <paramref name="other"/> (see <see cref="HomeOf"/>), so the category is shared by
        /// those mods. All of it or nothing. Null, or what went wrong.
        /// </summary>
        public string CreateFrom(IList<string> items, ModSource other, string shown, bool indented, int before, out string newName)
        {
            newName = null;
            if (items == null || items.Count == 0) return "Select the blocks for the new category first.";
            ModSource first = null;
            foreach (string item in items)
            {
                ModSource home = HomeOf(item, null, other);
                if (home == null) return "Pick a mod of your own to write these blocks into: they are not blocks of a local mod.";
                if (first == null) first = home;
            }
            Kept kept = Keep(other);
            string name;
            string problem = Create(first, shown, indented, before, out name);
            if (problem == null) problem = AddBlocks(name, items, other);
            if (problem != null)
            {
                Restore(kept);
                Rebuild();
                return problem;
            }
            newName = name;
            return null;
        }

        /// <summary>The mods a new category from these blocks is written into.</summary>
        public List<ModSource> HomesOf(IList<string> items, ModSource other)
        {
            List<ModSource> homes = new List<ModSource>();
            foreach (string item in items)
            {
                ModSource home = HomeOf(item, null, other);
                if (home != null && !homes.Contains(home)) homes.Add(home);
            }
            return homes;
        }

        // ---------------------------------------------------------------- all or nothing

        sealed class Kept
        {
            public List<ModSource> Mods;
            public readonly Dictionary<ModSource, List<CategoryFile>> Files = new Dictionary<ModSource, List<CategoryFile>>();
            public readonly Dictionary<CategoryFile, CategoryDocument> Docs = new Dictionary<CategoryFile, CategoryDocument>();
            public List<string> Log;
            public Dictionary<string, string> Notes;
        }

        /// <summary>What a change of several steps goes back to when a later step fails.</summary>
        Kept Keep(ModSource other)
        {
            Kept k = new Kept();
            k.Mods = new List<ModSource>(Mods);
            List<ModSource> all = new List<ModSource>(Sources());
            // A mod that is not in the view yet may get a file too.
            if (other != null && !all.Contains(other)) all.Add(other);
            foreach (ModSource mod in all)
            {
                k.Files[mod] = new List<CategoryFile>(mod.Files);
                foreach (CategoryFile file in mod.Files) k.Docs[file] = file.Doc;
            }
            k.Log = new List<string>(Log);
            k.Notes = new Dictionary<string, string>(Notes, StringComparer.Ordinal);
            return k;
        }

        void Restore(Kept k)
        {
            Mods.Clear();
            Mods.AddRange(k.Mods);
            foreach (KeyValuePair<ModSource, List<CategoryFile>> pair in k.Files)
            {
                pair.Key.Files.Clear();
                pair.Key.Files.AddRange(pair.Value);
            }
            foreach (KeyValuePair<CategoryFile, CategoryDocument> pair in k.Docs) pair.Key.Doc = pair.Value;
            Log.Clear();
            Log.AddRange(k.Log);
            Notes.Clear();
            foreach (KeyValuePair<string, string> pair in k.Notes) Notes[pair.Key] = pair.Value;
            Rebuild();
        }

        // ---------------------------------------------------------------- the game's order of blocks

        Dictionary<string, int> pairRanks;

        /// <summary>
        /// Where the game puts a block among the others when a category is clicked
        /// (AddCubeDefinitionsToBlocks): not by the category's list, but in the order the
        /// blocks were loaded. Pairs of names with a large block first, in the order of the
        /// large blocks (the game's files, then the mods as they load, each file top to
        /// bottom), then the names that only have a small block. A large and a small block of
        /// one name share a place. int.MaxValue for an item without a block.
        /// </summary>
        public int DisplayRank(string item, MenuCategory c)
        {
            if (pairRanks == null)
            {
                pairRanks = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (string size in new[] { "Large", "Small" })
                {
                    HashSet<BlockId> seen = new HashSet<BlockId>();
                    foreach (ModSource source in Sources())
                    {
                        foreach (BlockInfo b in source.Catalog.InOrder)
                        {
                            if (!string.Equals(b.CubeSize, size, StringComparison.OrdinalIgnoreCase)) continue;
                            // A mod's own version of a block keeps the place of the first one.
                            if (!seen.Add(b.Id)) continue;
                            if (!pairRanks.ContainsKey(b.PairName)) pairRanks[b.PairName] = pairRanks.Count;
                        }
                    }
                }
            }
            ItemInfo info = Describe(item, c);
            int rank;
            if (info.Block != null && pairRanks.TryGetValue(info.Block.PairName, out rank)) return rank;
            return int.MaxValue;
        }

        /// <summary>Adds items to a category: to its first part. Items it has already are skipped. Null, or what went wrong.</summary>
        public string AddItems(string name, IList<string> items)
        {
            MenuCategory c = Find(name);
            string no = NotEditable(c);
            if (no != null) return no;
            List<string> add = new List<string>();
            foreach (string item in items)
            {
                if (!c.ListedBy.ContainsKey(item) && !add.Contains(item)) add.Add(item);
            }
            if (add.Count == 0) return null;

            MenuPart part = c.Parts[0];
            MenuCategory one = new MenuCategory();
            one.Name = c.Name;
            one.Parts.Add(part);
            string problem = ChangeParts(one, delegate(CategoryDocument doc, CategoryEntry e, Expected x)
            {
                x.Items.AddRange(add);
                return doc.WithItems(e, x.Items);
            }, false);
            if (problem != null) return problem;
            string shown = Shown(c);
            Rebuild();
            Note(name, "blocks changed");
            Log.Add(add.Count == 1 ? "Added a block to \"" + shown + "\"" : "Added " + add.Count + " blocks to \"" + shown + "\"");
            return null;
        }

        /// <summary>Takes items out of a category: out of every part that lists them. Null, or what went wrong.</summary>
        public string RemoveItems(string name, IList<string> items)
        {
            MenuCategory c = Find(name);
            string no = NotEditable(c);
            if (no != null) return no;
            int gone = 0;
            foreach (string item in items) if (c.ListedBy.ContainsKey(item)) gone++;
            if (gone == 0) return null;
            string problem = ChangeParts(c, delegate(CategoryDocument doc, CategoryEntry e, Expected x)
            {
                x.Items.RemoveAll(delegate(string id) { return items.Contains(id); });
                return doc.WithItems(e, x.Items);
            }, false);
            if (problem != null) return problem;
            string shown = Shown(c);
            Rebuild();
            Note(name, "blocks changed");
            Log.Add(gone == 1 ? "Took a block out of \"" + shown + "\"" : "Took " + gone + " blocks out of \"" + shown + "\"");
            return null;
        }

        // ---------------------------------------------------------------- saving

        public List<CategoryFile> ChangedFiles()
        {
            List<CategoryFile> changed = new List<CategoryFile>();
            foreach (ModSource mod in Mods)
            {
                foreach (CategoryFile file in mod.Files)
                {
                    if (file.Changed) changed.Add(file);
                }
            }
            return changed;
        }

        public bool Changed { get { return ChangedFiles().Count > 0; } }

        /// <summary>Drops every change that was not saved.</summary>
        public void UndoAll()
        {
            for (int i = Mods.Count - 1; i >= 0; i--)
            {
                ModSource mod = Mods[i];
                if (mod.IsNew)
                {
                    Mods.RemoveAt(i);
                    continue;
                }
                for (int f = mod.Files.Count - 1; f >= 0; f--)
                {
                    CategoryFile file = mod.Files[f];
                    if (file.IsNew)
                    {
                        mod.Files.RemoveAt(f);
                    }
                    else if (file.Changed)
                    {
                        CategoryDocument doc = CategoryDocument.Parse(file.OriginalText);
                        doc.Path = file.Path;
                        doc.Encoding = file.Doc.Encoding;
                        file.Doc = doc;
                    }
                }
            }
            Log.Clear();
            Notes.Clear();
            Rebuild();
        }

        /// <summary>
        /// Writes every changed file, after a copy of each was put into the backup folder.
        /// Only files of local mods are ever written. Nothing is written when one of the files
        /// changed on the disk since it was read. Null, or what went wrong.
        /// </summary>
        public string Save(string backupFolder, DateTime now)
        {
            List<CategoryFile> changed = ChangedFiles();
            try
            {
                foreach (CategoryFile file in changed)
                {
                    if (!file.Source.Editable) return file.Source.Name + " is not a local mod. Nothing was written.";
                    if (ModFinder.IsWorkshopPath(file.Path)) return file.Path + " is in Steam's Workshop folder. Nothing was written.";
                    string xml = SbcDocument.XmlProblem(file.Doc.Text);
                    if (xml != null) return "The changed file would not be valid XML: " + xml + "\n" + file.Path + "\nNothing was written.";
                    if (file.IsNew)
                    {
                        if (File.Exists(file.Path)) return "There is a file of this name now. Scan again first.\n" + file.Path;
                        continue;
                    }
                    if (!File.Exists(file.Path)) return "The file is gone. Scan again first.\n" + file.Path;
                    CategoryDocument onDisk = CategoryDocument.Load(file.Path);
                    if (!string.Equals(onDisk.Text, file.OriginalText, StringComparison.Ordinal))
                    {
                        return "The file changed since it was read. Scan again first.\n" + file.Path + "\nNothing was written.";
                    }
                }
                foreach (CategoryFile file in changed)
                {
                    if (file.IsNew)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(file.Path));
                    }
                    else
                    {
                        string to = Saver.BackupPath(backupFolder, file.Source.Folder, file.Path, now);
                        Directory.CreateDirectory(Path.GetDirectoryName(to));
                        int n = 1;
                        string free = to;
                        while (File.Exists(free)) free = to + " (" + (++n).ToString(CultureInfo.InvariantCulture) + ")";
                        File.Copy(file.Path, free);
                    }
                    File.WriteAllBytes(file.Path, file.Doc.Encode(file.Doc.Text));
                    file.OriginalText = file.Doc.Text;
                    file.Source.IsNew = false;
                }
            }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
            Log.Clear();
            Notes.Clear();
            return null;
        }
    }
}
