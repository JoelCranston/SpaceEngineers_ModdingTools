using System;
using System.Collections.Generic;
using VariantGroupEditor.Core;

namespace CategoryEditor.Core
{
    /// <summary>One &lt;Category&gt; with where it stands: its file and its number in that file.</summary>
    public sealed class MenuPart
    {
        public CategoryFile File;
        public int Index;
        public CategoryEntry Entry { get { return File.Doc.Categories[Index]; } }
        public ModSource Source { get { return File.Source; } }
    }

    /// <summary>
    /// One line of the build menu (G): all categories of one name, from the game and from
    /// every mod, put together the way the game does it.
    /// </summary>
    public sealed class MenuCategory
    {
        public string Name = "";

        /// <summary>The menu's own first line, "All Blocks". It is no category of any file.</summary>
        public bool Fixed;

        /// <summary>In the order the game loads them. The first one decides what the menu shows and how the category behaves.</summary>
        public readonly List<MenuPart> Parts = new List<MenuPart>();

        /// <summary>The items of all parts, each once, in the order they are first listed.</summary>
        public readonly List<string> Items = new List<string>();

        /// <summary>Which mods list an item.</summary>
        public readonly Dictionary<string, List<ModSource>> ListedBy = new Dictionary<string, List<ModSource>>(StringComparer.Ordinal);

        public CategoryEntry First { get { return Parts.Count > 0 ? Parts[0].Entry : null; } }

        /// <summary>The game has a category of this name: base game or DLC.</summary>
        public bool FromGame
        {
            get
            {
                if (Fixed) return true;
                foreach (MenuPart p in Parts) if (p.Source.Kind == SourceKind.Game) return true;
                return false;
            }
        }

        /// <summary>Every part is in a local mod, so the category can be moved, renamed and taken out.</summary>
        public bool Editable
        {
            get
            {
                if (Fixed || Parts.Count == 0) return false;
                foreach (MenuPart p in Parts) if (!p.Source.Editable) return false;
                return true;
            }
        }

        /// <summary>The sources that have this category, each once, in load order.</summary>
        public List<ModSource> Sources()
        {
            List<ModSource> all = new List<ModSource>();
            foreach (MenuPart p in Parts) if (!all.Contains(p.Source)) all.Add(p.Source);
            return all;
        }

        /// <summary>The text the menu shows, as the first part writes it: a key of the game's texts or plain text.</summary>
        public string DisplayName { get { return Fixed ? "DisplayName_Category_AllBlocks" : (First != null ? First.DisplayName : ""); } }

        /// <summary>
        /// Why the menu of a player on foot does not list this category, or null when it does
        /// (MyGuiScreenToolbarConfigBase.RecreateBlockCategories).
        /// </summary>
        public string Hidden
        {
            get
            {
                if (Fixed) return null;
                CategoryEntry c = First;
                if (c == null) return "No category";
                if (!c.IsBlockCategory) return c.IsShipCategory ? "Not in the build menu: only in a ship's toolbar menu" : "Not in the build menu";
                if (Name == "VoxelHands") return "Only where voxel hands are allowed";
                if (Items.Count == 0 && !c.IsAnimationCategory && !c.IsToolCategory) return "Hidden by the game: it has no blocks";
                if (!c.ShowInCreative) return "Not shown in creative mode";
                if (!c.AvailableInSurvival) return "In survival for admins only";
                return null;
            }
        }
    }

    /// <summary>Puts the categories of the game and the mods together into the build menu.</summary>
    public static class MenuBuilder
    {
        /// <summary>
        /// The menu for these sources, in load order: the game first, then the mods in the
        /// order of the world's list. A category that is not public and a file the game
        /// cannot read are left out, as the game leaves them out.
        ///
        /// MyDefinitionManager.DefinitionSet.OverrideBy: the first category of a name is kept
        /// as it is, every later one of that name only adds its items to it.
        /// </summary>
        public static List<MenuCategory> Build(IEnumerable<ModSource> sources)
        {
            Dictionary<string, MenuCategory> byName = new Dictionary<string, MenuCategory>(StringComparer.Ordinal);
            List<MenuCategory> menu = new List<MenuCategory>();
            foreach (ModSource source in sources)
            {
                foreach (CategoryFile file in source.Files)
                {
                    if (file.Doc.Unreadable != null) continue;
                    for (int i = 0; i < file.Doc.Categories.Count; i++)
                    {
                        CategoryEntry entry = file.Doc.Categories[i];
                        if (!entry.Public) continue;
                        MenuCategory c;
                        if (!byName.TryGetValue(entry.Name, out c))
                        {
                            c = new MenuCategory();
                            c.Name = entry.Name;
                            byName[entry.Name] = c;
                            menu.Add(c);
                        }
                        MenuPart part = new MenuPart();
                        part.File = file;
                        part.Index = i;
                        c.Parts.Add(part);
                        foreach (string item in entry.Items)
                        {
                            List<ModSource> by;
                            if (!c.ListedBy.TryGetValue(item, out by))
                            {
                                by = new List<ModSource>();
                                c.ListedBy[item] = by;
                                c.Items.Add(item);
                            }
                            if (!by.Contains(source)) by.Add(source);
                        }
                    }
                }
            }

            // List.Sort is not stable, and two names can be equal for the game's comparison only
            // if they are the same, so the order is complete.
            menu.Sort(delegate(MenuCategory a, MenuCategory b) { return NameOrder.Compare(a.Name, b.Name); });

            MenuCategory all = new MenuCategory();
            all.Fixed = true;
            menu.Insert(0, all);
            return menu;
        }

        public static MenuCategory Find(IList<MenuCategory> menu, string name)
        {
            foreach (MenuCategory c in menu)
            {
                if (!c.Fixed && string.Equals(c.Name, name, StringComparison.Ordinal)) return c;
            }
            return null;
        }

        public static int IndexOf(IList<MenuCategory> menu, string name)
        {
            for (int i = 0; i < menu.Count; i++)
            {
                if (!menu[i].Fixed && string.Equals(menu[i].Name, name, StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        /// <summary>True for a line whose place the menu fixes itself, whatever its name sorts as.</summary>
        public static bool Pinned(MenuCategory c)
        {
            return c.Fixed || NameOrder.ForcedRank(c.Name) >= 0;
        }

        /// <summary>
        /// The names a category must sort between to stand in front of line
        /// <paramref name="before"/> of the menu (the menu's length: at the end). The category
        /// itself is not counted as a neighbour. Lines the menu pins to its top cannot have
        /// anything put between them: a place among them means behind them.
        /// </summary>
        public static void Neighbours(IList<MenuCategory> menu, string moving, int before, out string prev, out string next)
        {
            List<MenuCategory> others = new List<MenuCategory>();
            int at = 0;
            for (int i = 0; i < menu.Count; i++)
            {
                if (!menu[i].Fixed && string.Equals(menu[i].Name, moving, StringComparison.Ordinal)) continue;
                if (i < before) at++;
                others.Add(menu[i]);
            }
            while (at < others.Count && Pinned(others[at])) at++;
            prev = at > 0 && !Pinned(others[at - 1]) ? others[at - 1].Name : null;
            next = at < others.Count ? others[at].Name : null;
        }
    }
}
