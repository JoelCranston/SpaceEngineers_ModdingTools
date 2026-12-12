// Offline checks for the Category Editor: reading block categories out of definition
// files, putting the build menu together as the game does, moving, renaming, making and
// deleting categories in the text of the files, saving.
//
//   dotnet run --project tools/CategoryCheck
//   dotnet run --project tools/CategoryCheck -- real <game Content folder> [<mods folder> [<world folder>]]
//
// The second form reads the game's real files (and mods, and a world's mod list) and
// tries every category. Exit code 1 when a check fails.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using CategoryEditor.Core;
using VariantGroupEditor.Core;

namespace CategoryCheck
{
    static class Program
    {
        static int failures;
        static int checks;

        static int Main(string[] args)
        {
            TestRead();
            TestOddFiles();
            TestOrder();
            TestBetween();
            TestMenu();
            TestNeighbours();
            TestRename();
            TestMove();
            TestMergeInto();
            TestRemove();
            TestCreate();
            TestIndent();
            TestFiles();
            TestAnyCategory();
            TestDisplayOrder();
            TestItems();
            TestReadOnly();
            TestUndo();
            TestSave();
            TestWorlds();
            TestPacked();
            TestSettings();
            if (args.Length >= 2 && args[0] == "real")
            {
                Real(args[1], args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null, args.Length > 4 ? args[4] : null);
            }
            Console.WriteLine(checks + " checks, " + failures + " failed");
            return failures == 0 ? 0 : 1;
        }

        static void Check(bool ok, string what)
        {
            checks++;
            if (ok) return;
            failures++;
            Console.WriteLine("FAILED: " + what);
        }

        static void Same(string actual, string expected, string what)
        {
            Check(actual == expected, what + "\n  got      " + Show(actual) + "\n  expected " + Show(expected));
        }

        static string Show(string text)
        {
            return text == null ? "null" : "\"" + text.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"";
        }

        // ---------------------------------------------------------------- made-up files

        const string Head =
            "<?xml version=\"1.0\"  encoding=\"utf-8\"?>\r\n" +
            "<Definitions xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n";

        // The game's file, cut down: the lines the checks need, in the file's own order.
        static string GameText()
        {
            StringBuilder sb = new StringBuilder(Head);
            sb.Append("  <CategoryClasses>\r\n");
            sb.Append(Cat("Section0_Position1_CharacterItems", "DisplayName_Category_CharacterItems", "<IsToolCategory>true</IsToolCategory>", "PhysicalGunObject/Welder"));
            sb.Append(Cat("Section0_Position3_CharacterFood", "DisplayName_Category_FoodItems", "<IsToolCategory>true</IsToolCategory>", "ConsumableItem/Apple"));
            sb.Append(Cat("Section0_Position3A_CharacterSeeds", "DisplayName_Category_Seeds", "<IsToolCategory>true</IsToolCategory>", "SeedItem/Wheat"));
            sb.Append(Cat("VoxelHands", "DisplayName_Category_VoxelHands", "<AvailableInSurvival>false</AvailableInSurvival>", "VoxelHand/Box"));
            sb.Append(Cat("Section1_Position1_LargeBlocks", "DisplayName_Category_LargeBlocks", "<StrictSearch>true</StrictSearch>", "CubeBlock/LargeBlockArmorBlock", "Reactor/LargeBlockSmallGenerator"));
            sb.Append(Cat("Section1_Position2_Nonarmor", "DisplayName_Category_Nonarmor", "", "Reactor/LargeBlockSmallGenerator"));
            sb.Append(Cat("Section1_Position3_Power", "DisplayName_Category_Power", "", "Reactor/LargeBlockSmallGenerator"));
            sb.Append(Cat("Section1_Position3_Production", "DisplayName_Category_Production", "", "Refinery/LargeRefinery"));
            sb.Append(Cat("ShipTools", "DisplayName_Category_ShipTools", "<IsShipCategory>true</IsShipCategory><IsBlockCategory>false</IsBlockCategory>", "Drill"));
            sb.Append(Cat("Section2_DLC", "DisplayName_Category_DLCBlocks", "", "CubeBlock/Corridor"));
            sb.Append(Cat("Section2_DLC_Automatons", "DisplayName_Category_DLC_Automatons", "<DLC>Automatons</DLC>", "CubeBlock/Pipe"));
            sb.Append(Cat("Section2_DLC_Signal", "DisplayName_Category_DLC_Signal", "<DLC>Signal</DLC>", "CubeBlock/Corridor"));
            sb.Append("  </CategoryClasses>\r\n</Definitions>\r\n");
            return sb.ToString();
        }

        static string Cat(string name, string display, string extra, params string[] items)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("    <Category xsi:type=\"MyObjectBuilder_GuiBlockCategoryDefinition\">\r\n");
            sb.Append("      <Id>\r\n        <TypeId>GuiBlockCategoryDefinition</TypeId>\r\n        <SubtypeId />\r\n      </Id>\r\n");
            sb.Append("      <DisplayName>").Append(display).Append("</DisplayName>\r\n");
            sb.Append("      <Name>").Append(name).Append("</Name>\r\n");
            if (extra.Length > 0) sb.Append("      ").Append(extra).Append("\r\n");
            sb.Append("      <ItemIds>\r\n");
            foreach (string item in items) sb.Append("        <string>").Append(item).Append("</string>\r\n");
            sb.Append("      </ItemIds>\r\n    </Category>\r\n");
            return sb.ToString();
        }

        // A mod's file the way they are found: tabs and blanks mixed, comments, blank lines.
        const string Digi = Head +
            "  <CategoryClasses>\r\n" +
            "    <Category xsi:type=\"MyObjectBuilder_GuiBlockCategoryDefinition\">\r\n" +
            "\t<Id>\r\n" +
            "        <TypeId>GuiBlockCategoryDefinition</TypeId>\r\n" +
            "        <SubtypeId/>\r\n" +
            "      </Id>\r\n" +
            "      <DisplayName>+ Digi</DisplayName>\r\n" +
            "      <Name>z-mod-digi</Name>\r\n" +
            "      <ItemIds>\r\n" +
            "        <!-- the panels -->\r\n" +
            "        <string>ElectronicsPanel</string>\r\n" +
            "        <string>MotorStator/ElectronicsPanel4x4</string>\r\n" +
            "\r\n" +
            "      </ItemIds>\r\n" +
            "    </Category>\r\n" +
            "    <!-- <Category><Name>Hidden</Name></Category> -->\r\n" +
            "    <Category xsi:type=\"MyObjectBuilder_GuiBlockCategoryDefinition\">\r\n" +
            "      <Id>\r\n" +
            "        <TypeId>GuiBlockCategoryDefinition</TypeId>\r\n" +
            "        <SubtypeId/>\r\n" +
            "      </Id>\r\n" +
            "      <DisplayName>DisplayName_Category_LargeBlocks</DisplayName>\r\n" +
            "      <Name>Section1_Position1_LargeBlocks</Name>\r\n" +
            "      <ItemIds>\r\n" +
            "        <string>MotorStator/ElectronicsPanel</string>\r\n" +
            "      </ItemIds>\r\n" +
            "    </Category>\r\n" +
            "  </CategoryClasses>\r\n" +
            "</Definitions>\r\n";

        static string ModText(params string[] categories)
        {
            StringBuilder sb = new StringBuilder(Head);
            sb.Append("  <CategoryClasses>\r\n");
            foreach (string c in categories) sb.Append(c);
            sb.Append("  </CategoryClasses>\r\n</Definitions>\r\n");
            return sb.ToString();
        }

        static ModSource Source(string name, SourceKind kind, params string[] texts)
        {
            ModSource s = new ModSource();
            s.Name = name;
            s.Kind = kind;
            s.Folder = kind == SourceKind.Workshop ? "C:\\Steam\\steamapps\\workshop\\content\\244850\\" + name : "C:\\Mods\\" + name;
            for (int i = 0; i < texts.Length; i++)
            {
                CategoryFile f = new CategoryFile();
                f.Source = s;
                f.Path = s.Folder + "\\Data\\File" + (i + 1) + ".sbc";
                f.OriginalText = texts[i];
                f.Doc = CategoryDocument.Parse(texts[i]);
                f.Doc.Path = f.Path;
                s.Files.Add(f);
            }
            return s;
        }

        static Workspace Space(params ModSource[] mods)
        {
            return new Workspace(Source("Game", SourceKind.Game, GameText()), mods);
        }

        static string Names(Workspace w)
        {
            StringBuilder sb = new StringBuilder();
            foreach (MenuCategory c in w.Menu) sb.Append(sb.Length > 0 ? " " : "").Append(c.Fixed ? "*" : c.Name);
            return sb.ToString();
        }

        static string Order(Workspace w, params string[] names)
        {
            // The places of these names in the menu, as "a < b < c" in menu order.
            List<string> found = new List<string>();
            foreach (MenuCategory c in w.Menu)
            {
                if (!c.Fixed && Array.IndexOf(names, c.Name) >= 0) found.Add(c.Name);
            }
            return string.Join(" < ", found.ToArray());
        }

        // ---------------------------------------------------------------- reading

        static void TestRead()
        {
            CategoryDocument doc = CategoryDocument.Parse(Digi);
            Check(doc.HasSection, "the list of categories is found");
            Check(doc.Unreadable == null, "a good file is readable");
            Check(doc.Categories.Count == 2, "two categories, the one in a comment is not counted: " + doc.Categories.Count);
            CategoryEntry c = doc.Categories[0];
            Same(c.Name, "z-mod-digi", "the name");
            Same(c.DisplayName, "+ Digi", "the display name");
            Same(string.Join("|", c.Items.ToArray()), "ElectronicsPanel|MotorStator/ElectronicsPanel4x4", "the items");
            Same(c.XsiType, CategoryEntry.GameType, "the type");
            Check(c.Public && c.IsBlockCategory && c.SearchBlocks && c.ShowInCreative && c.AvailableInSurvival, "what a category is unless it says otherwise");
            Check(!c.IsShipCategory && !c.IsToolCategory && !c.IsAnimationCategory && !c.StrictSearch, "what a category is not unless it says so");
            Same(doc.NewLine, "\r\n", "Windows line ends are seen");

            CategoryDocument game = CategoryDocument.Parse(GameText());
            CategoryEntry tools = game.Categories[8];
            Same(tools.Name, "ShipTools", "the ninth category of the made-up game file");
            Check(tools.IsShipCategory && !tools.IsBlockCategory, "flags are read");
            Check(game.Categories[0].IsToolCategory, "tool category");
            Check(!game.Categories[3].AvailableInSurvival, "not in survival");
            Same(game.Categories[10].Dlc, "Automatons", "the DLC");
            Check(game.Categories[4].StrictSearch, "strict search");

            // An item named like the category's own elements does not confuse the reading.
            string odd = ModText("    <Category>\r\n      <ItemIds>\r\n        <string>A/B</string>\r\n      </ItemIds>\r\n      <Name>Late</Name>\r\n      <DisplayName>A &amp; B</DisplayName>\r\n    </Category>\r\n");
            CategoryDocument d = CategoryDocument.Parse(odd);
            Same(d.Categories[0].Name, "Late", "a name behind the list");
            Same(d.Categories[0].DisplayName, "A & B", "an escaped sign in the text");
            Check(d.Categories[0].XsiType == null && d.Unreadable == null, "no type given is fine for the game");

            Check(CategoryDocument.MayHold(Digi) && !CategoryDocument.MayHold("<Definitions><CubeBlocks /></Definitions>"), "which files are worth reading");
        }

        static void TestOddFiles()
        {
            // The typing mistake of a real Workshop mod: the game cannot read such a file at all.
            string typo = ModText(Cat("Section1_Position3_Power", "DisplayName_Category_Power", "", "BatteryBlock/Core")
                .Replace("GuiBlockCategoryDefinition\">", "GuiBlockGategoryDefinition\">"));
            CategoryDocument doc = CategoryDocument.Parse(typo);
            Check(doc.Unreadable != null && doc.Unreadable.IndexOf("GuiBlockGategoryDefinition", StringComparison.Ordinal) >= 0, "an unknown type is reported: " + doc.Unreadable);

            CategoryDocument broken = CategoryDocument.Parse(Digi.Replace("</Definitions>", ""));
            Check(broken.Unreadable != null, "broken XML is reported");

            Workspace w = Space(Source("Typo", SourceKind.Workshop, typo));
            Check(w.Find("Section1_Position3_Power").Items.Count == 1, "the blocks of a file the game cannot read are not counted");

            // Empty lists, in both forms, and no list.
            string empty = ModText(
                "    <Category>\r\n      <Name>A</Name>\r\n      <ItemIds />\r\n    </Category>\r\n",
                "    <Category>\r\n      <Name>B</Name>\r\n      <ItemIds>\r\n        <!--<string>X/Y</string>-->\r\n      </ItemIds>\r\n    </Category>\r\n",
                "    <Category>\r\n      <Name>C</Name>\r\n    </Category>\r\n");
            CategoryDocument e = CategoryDocument.Parse(empty);
            Check(e.Categories.Count == 3 && e.Categories[0].Items.Count == 0 && e.Categories[1].Items.Count == 0 && e.Categories[2].Items.Count == 0, "empty lists");
            for (int i = 0; i < 3; i++)
            {
                string text = e.WithItems(e.Categories[i], new[] { "X/Y", "Z" });
                CategoryDocument again = CategoryDocument.Parse(text);
                Check(SbcDocument.XmlProblem(text) == null, "still XML after filling empty list " + i);
                Same(string.Join("|", again.Categories[i].Items.ToArray()), "X/Y|Z", "items put into empty list " + i);
                Check(again.Categories.Count == 3, "three categories still, list " + i);
            }
            Check(e.WithItems(e.Categories[1], new[] { "X/Y" }).IndexOf("<!--<string>X/Y</string>-->", StringComparison.Ordinal) >= 0, "a comment in an empty list stays");

            // Unix line ends and tabs.
            string unix = "<Definitions>\n\t<CategoryClasses>\n\t\t<Category>\n\t\t\t<Name>U</Name>\n\t\t\t<ItemIds>\n\t\t\t\t<string>A/B</string>\n\t\t\t</ItemIds>\n\t\t</Category>\n\t</CategoryClasses>\n</Definitions>\n";
            CategoryDocument u = CategoryDocument.Parse(unix);
            Same(u.NewLine, "\n", "Unix line ends are seen");
            Same(u.WithItems(u.Categories[0], new[] { "A/B", "C/D" }),
                unix.Replace("<string>A/B</string>\n", "<string>A/B</string>\n\t\t\t\t<string>C/D</string>\n"), "a new item takes the indent and the line end of the file");
            string added = u.WithNewCategory(CategoryDocument.CategoryLines("N", "New one", new[] { "E/F" }));
            Check(added.IndexOf("\r", StringComparison.Ordinal) < 0, "a new category takes the file's line ends");
            Check(added.IndexOf("\n\t\t<Category xsi:type", StringComparison.Ordinal) > 0 && added.IndexOf("\n\t\t\t<Name>N</Name>\n", StringComparison.Ordinal) > 0
                && added.IndexOf("\n\t\t\t\t<string>E/F</string>\n", StringComparison.Ordinal) > 0, "a new category takes the file's indent:\n" + added);
            Same(u.WithDisplayName(u.Categories[0], "Shown"), unix.Replace("<Name>U</Name>\n", "<DisplayName>Shown</DisplayName>\n\t\t\t<Name>U</Name>\n"),
                "a display name is put in where there was none");
        }

        // ---------------------------------------------------------------- order

        static void TestOrder()
        {
            Check(NameOrder.CompareNames("Section0_Position3_CharacterFood", "Section0_Position3A_CharacterSeeds") < 0, "\"_\" sorts in front of a letter: Food, then Seeds");
            Check(NameOrder.CompareNames("Section1_Position1_LargeBlocks", "Section1_Position1_SmallBlocks") < 0, "Large Blocks, then Small Blocks");
            Check(NameOrder.CompareNames("Section2_DLC", "Section2_DLC_Automatons") < 0, "a name sorts in front of a longer one that starts with it");
            Check(NameOrder.CompareNames("Section2_DLC_Signal", "ShipTools") < 0 && NameOrder.CompareNames("ShipTools", "VoxelHands") < 0, "Section, Ship, Voxel");
            Check(NameOrder.CompareNames("section1", "Section1") < 0 && NameOrder.CompareNames("Section1", "section2") < 0, "small letters first, but only between otherwise equal names");
            Check(NameOrder.CompareNames("A_0", "A_A") < 0 && NameOrder.CompareNames("A_", "A_0") < 0 && NameOrder.CompareNames("A__", "A_0") < 0, "\"_\" in front of digits in front of letters");
            Check(NameOrder.CompareNames("HumanoidAirlocks", "Section0") < 0 && NameOrder.CompareNames("WindowBlocks", "z-mod-digi") < 0, "names of real mods");

            Check(NameOrder.Compare("Tools", "Aaa") < 0 && NameOrder.Compare("Weapons", "Tools") < 0 && NameOrder.Compare("Aaa", "Weapons") > 0, "the names the menu puts first");
            Check(NameOrder.ForcedRank("tools") < 0, "only in exactly that spelling");

            Same(NameMaker.Tag("- Passage Intersections (AVTech)"), "PassageIntersectionsAVTech", "a tag out of a display name");
            Same(NameMaker.Tag("+ Digi"), "Digi", "a short tag");
            Same(NameMaker.Tag("my cargo-stuff 2"), "MyCargoStuff2", "words start with a capital");
            Same(NameMaker.Tag("***"), "Category", "nothing to go by");
        }

        static void TestBetween()
        {
            string[] taken = { "Section1_Position3_Power", "Section1_Position3_Production", "Section2_DLC", "Section2_DLC_Automatons" };

            Same(NameMaker.Between("Section1_Position3_Power", "Section1_Position3_Production", "Cargo", taken), "Section1_Position3_Power_Cargo", "between Power and Production");
            Same(NameMaker.Between("Section2_DLC", "Section2_DLC_Automatons", "Zed", taken), "Section2_DLC__Zed", "between a name and a longer one that starts with it");
            Same(NameMaker.Between("Section2_DLC", "Section2_DLC_Automatons", "Aaa", taken), "Section2_DLC_Aaa", "the short way when the tag happens to sort there");
            Same(NameMaker.Between(null, "Section0_Position1_CharacterItems", "Cargo", taken), "Cargo", "the tag alone when it sorts there");
            Same(NameMaker.Between(null, "Section0_Position1_CharacterItems", "Zed", taken), "_Zed", "in front of the first name");
            Same(NameMaker.Between("VoxelHands", null, "Cargo", taken), "VoxelHands_Cargo", "behind the last name");
            Same(NameMaker.Between("VoxelHands", null, "Zed", taken), "Zed", "the tag alone behind the last name");
            Same(NameMaker.Between(null, null, "Zed", taken), "Zed", "no neighbours at all");
            Same(NameMaker.Between("A", "C", "B", new[] { "b" }), "A_B", "a name that is taken, also in another case, is not made again");
            Same(NameMaker.Between("Sa", "Tz", "Tools", null), "Sa_Tools", "never one of the names the menu treats in its own way");
            Same(NameMaker.Between(null, "_Zed", "Zed", null), "__Zed", "in front of a name that starts with \"_\"");
            Check(NameMaker.Between("A", "A_", "X", null) == null, "no room between a name and the same with \"_\"");

            // Every gap of the game's own menu takes a category, and the result sorts there.
            Workspace w = Space();
            List<string> names = new List<string>();
            foreach (MenuCategory c in w.Menu) if (!c.Fixed) names.Add(c.Name);
            int ok = 0, gaps = 0;
            for (int i = 0; i <= names.Count; i++)
            {
                // Nothing goes between the names the menu pins to its top.
                if (i < names.Count && NameOrder.ForcedRank(names[i]) >= 0) continue;
                gaps++;
                string prev = i > 0 && NameOrder.ForcedRank(names[i - 1]) < 0 ? names[i - 1] : null, next = i < names.Count ? names[i] : null;
                foreach (string tag in new[] { "Aaa", "Mmm", "Zzz", "0" })
                {
                    string made = NameMaker.Between(prev, next, tag, names);
                    if (made != null && NameMaker.Fits(prev, made, next) && !names.Contains(made)) ok++;
                    else Console.WriteLine("  no name between " + prev + " and " + next + " for " + tag + ": " + made);
                }
            }
            Check(ok == gaps * 4 && gaps == names.Count, "a name for every gap of the menu: " + ok + " of " + gaps * 4);
        }

        // ---------------------------------------------------------------- the menu

        static void TestMenu()
        {
            ModSource digi = Source("Digi", SourceKind.Workshop, Digi);
            ModSource other = Source("Other", SourceKind.Local, ModText(
                Cat("z-mod-digi", "Other name", "", "MotorStator/ElectronicsPanel4x4", "MotorAdvancedStator/AttachmentBase"),
                Cat("HumanoidAirlocks", "Double Door Airlocks", ""),
                Cat("Secret", "Not public", "<Public>false</Public>", "A/B"),
                Cat("WindowBlocks", "DisplayName_Category_WindowBlocks", "<IsShipCategory>true</IsShipCategory>", "Door/W")));
            Workspace w = Space(digi, other);

            Same(Names(w), "* ShipTools HumanoidAirlocks Section0_Position1_CharacterItems Section0_Position3_CharacterFood Section0_Position3A_CharacterSeeds "
                + "Section1_Position1_LargeBlocks Section1_Position2_Nonarmor Section1_Position3_Power Section1_Position3_Production "
                + "Section2_DLC Section2_DLC_Automatons Section2_DLC_Signal VoxelHands WindowBlocks z-mod-digi", "the menu's order, ship tools pinned to the top");

            MenuCategory z = w.Find("z-mod-digi");
            Check(z.Parts.Count == 2 && z.Parts[0].Source == digi, "two mods make one category, the first loaded comes first");
            Same(w.Shown(z), "+ Digi", "the first one's text is shown");
            Same(string.Join("|", z.Items.ToArray()), "ElectronicsPanel|MotorStator/ElectronicsPanel4x4|MotorAdvancedStator/AttachmentBase", "the items of both, each once");
            Check(z.ListedBy["MotorStator/ElectronicsPanel4x4"].Count == 2 && z.ListedBy["ElectronicsPanel"].Count == 1, "who lists what");
            Check(!z.FromGame && !z.Editable, "a category with a Workshop part is not changed");
            Check(z.Hidden == null, "it is shown");

            MenuCategory large = w.Find("Section1_Position1_LargeBlocks");
            Check(large.FromGame && !large.Editable && large.Parts.Count == 2 && large.Items.Count == 3, "a mod adds its block to a category of the game");
            Same(large.DisplayName, "DisplayName_Category_LargeBlocks", "the game's text key");

            Check(w.Find("Secret") == null, "a category that is not public is not loaded");
            Check(w.Find("HumanoidAirlocks").Hidden != null && w.Find("HumanoidAirlocks").Hidden.IndexOf("no blocks", StringComparison.Ordinal) >= 0, "a category without blocks is hidden");
            Check(w.Find("HumanoidAirlocks").Editable, "a category of a local mod alone can be changed");
            Check(w.Find("ShipTools").Hidden != null && w.Find("VoxelHands").Hidden != null, "ship tools and voxel hands are not in the build menu");
            Check(w.Find("WindowBlocks").Hidden == null, "a ship category that is a block category too is shown");
            Check(w.Find("Section0_Position1_CharacterItems").Hidden == null, "a tool category is shown");
            Check(w.Menu[0].Fixed && w.Shown(w.Menu[0]) == "All Blocks" && !w.Menu[0].Editable, "All Blocks is the first line");

            // Load order decides whose text is shown.
            Workspace turned = Space(other, digi);
            Same(turned.Shown(turned.Find("z-mod-digi")), "Other name", "the other way round the other mod's text is shown");

            // Names the menu puts in front.
            Workspace forced = Space(Source("F", SourceKind.Local, ModText(Cat("Tools", "My tools", "", "A/B"), Cat("Aaa", "First by name", "", "A/B"))));
            Same(Order(forced, "Tools", "Aaa", "Section0_Position1_CharacterItems"), "Tools < Aaa < Section0_Position1_CharacterItems", "\"Tools\" is in front of everything");
        }

        static void TestNeighbours()
        {
            Workspace w = Space(Source("F", SourceKind.Local, ModText(Cat("Tools", "My tools", "", "A/B"), Cat("Mine", "Mine", "", "A/B"))));
            // * ShipTools Tools Mine Section0_Position1_CharacterItems ...
            Same(Names(w).Substring(0, 56), "* ShipTools Tools Mine Section0_Position1_CharacterItems", "the start of the menu");
            string prev, next;
            MenuBuilder.Neighbours(w.Menu, "Mine", 0, out prev, out next);
            Check(prev == null && next == "Section0_Position1_CharacterItems", "the top means behind the pinned lines: " + prev + " / " + next);
            MenuBuilder.Neighbours(w.Menu, "Mine", 5, out prev, out next);
            Check(prev == "Section0_Position1_CharacterItems" && next == "Section0_Position3_CharacterFood", "one line down: " + prev + " / " + next);
            MenuBuilder.Neighbours(w.Menu, "Mine", w.Menu.Count, out prev, out next);
            Check(prev == "VoxelHands" && next == null, "the end: " + prev + " / " + next);
            MenuBuilder.Neighbours(w.Menu, "Mine", 3, out prev, out next);
            Check(prev == null && next == "Section0_Position1_CharacterItems", "where it is already: " + prev + " / " + next);
            MenuBuilder.Neighbours(w.Menu, null, 4, out prev, out next);
            Check(prev == "Mine" && next == "Section0_Position1_CharacterItems", "for a new category: " + prev + " / " + next);
        }

        // ---------------------------------------------------------------- changes

        static ModSource Local(string name)
        {
            return Source(name, SourceKind.Local, Digi.Replace("DisplayName_Category_LargeBlocks", "Large ones").Replace("Section1_Position1_LargeBlocks", "LargeBlocks"));
        }

        static void TestRename()
        {
            ModSource a = Local("A"), b = Source("B", SourceKind.Local, ModText(Cat("z-mod-digi", "+ Digi", "", "X/Y")));
            Workspace w = Space(a, b);
            string before = a.Files[0].Doc.Text;
            Same(w.Rename("z-mod-digi", "Digi's <blocks> & more"), null, "renaming works");
            Same(a.Files[0].Doc.Text, before.Replace("<DisplayName>+ Digi</DisplayName>", "<DisplayName>Digi's &lt;blocks&gt; &amp; more</DisplayName>"), "only the display name's line changes");
            Same(b.Files[0].Doc.Categories[0].DisplayName, "Digi's <blocks> & more", "the other mod's part is renamed with it");
            Same(w.Shown(w.Find("z-mod-digi")), "Digi's <blocks> & more", "the menu shows the new text");
            Check(w.Notes.ContainsKey("z-mod-digi") && w.Log.Count == 1, "the change is noted");
            Check(w.ChangedFiles().Count == 2, "two files are to be saved");
            Check(w.Rename("z-mod-digi", "  ") != null, "an empty text is refused");
            Check(w.Rename("Section1_Position3_Power", "Juice") != null, "a category of the game is not renamed");
            Check(w.Rename("Nope", "X") != null, "a category that is not there");
        }

        static void TestMove()
        {
            ModSource a = Local("A"), b = Source("B", SourceKind.Local, ModText(Cat("z-mod-digi", "+ Digi", "", "X/Y")));
            Workspace w = Space(a, b);
            string before = a.Files[0].Doc.Text;
            int power = MenuBuilder.IndexOf(w.Menu, "Section1_Position3_Production");
            string name;
            Same(w.Move("z-mod-digi", power, out name), null, "moving works");
            Same(name, "Section1_Position3_Power_Digi", "the new name sorts behind Power");
            Same(Order(w, "Section1_Position3_Power", name, "Section1_Position3_Production"), "Section1_Position3_Power < Section1_Position3_Power_Digi < Section1_Position3_Production", "it stands between Power and Production");
            Same(a.Files[0].Doc.Text, before.Replace("<Name>z-mod-digi</Name>", "<Name>Section1_Position3_Power_Digi</Name>"), "only the name's line changes");
            Same(b.Files[0].Doc.Categories[0].Name, name, "the other mod's part moves with it, or the category would fall apart");
            Check(w.Find("z-mod-digi") == null && w.Find(name).Parts.Count == 2, "one category still");
            Check(w.Notes.ContainsKey(name), "the note is under the new name");

            // Moving to where it is changes nothing.
            int at = MenuBuilder.IndexOf(w.Menu, name);
            string again;
            int log = w.Log.Count;
            Same(w.Move(name, at, out again), null, "moving to its own place");
            Check(again == name && w.Log.Count == log, "nothing happens");
            Same(w.Move(name, at + 1, out again), null, "moving to just behind itself");
            Check(again == name && w.Log.Count == log, "nothing happens either");

            // Up and down by one line, top and bottom.
            Same(w.MoveBy(name, -1, out name), null, "one up");
            Same(Order(w, "Section1_Position2_Nonarmor", name, "Section1_Position3_Power"), "Section1_Position2_Nonarmor < " + name + " < Section1_Position3_Power", "now in front of Power");
            Same(w.MoveBy(name, 1, out name), null, "one down");
            Same(Order(w, "Section1_Position3_Power", name, "Section1_Position3_Production"), "Section1_Position3_Power < " + name + " < Section1_Position3_Production", "behind Power again");
            Same(w.MoveBy(name, -2, out name), null, "to the top");
            Check(w.Menu[2].Name == name && w.Menu[1].Name == "ShipTools", "first behind All Blocks and what the menu pins there: " + Names(w));
            Same(w.MoveBy(name, 2, out name), null, "to the bottom");
            Check(w.Menu[w.Menu.Count - 1].Name == name, "last: " + Names(w));
            Same(w.MoveBy(name, 1, out again), null, "down from the last line");
            Check(again == name, "stays");

            // Between a DLC category and the next, whose name starts with the first one's.
            int auto = MenuBuilder.IndexOf(w.Menu, "Section2_DLC_Automatons");
            Same(w.Move(name, auto, out name), null, "between Section2_DLC and Section2_DLC_Automatons");
            Same(Order(w, "Section2_DLC", name, "Section2_DLC_Automatons"), "Section2_DLC < " + name + " < Section2_DLC_Automatons", "it stands there: " + name);

            // The second local category goes next to the first: names do not clash.
            string large;
            Same(w.Move("LargeBlocks", MenuBuilder.IndexOf(w.Menu, name), out large), null, "the second category in front of the first");
            Same(Order(w, "Section2_DLC", large, name), "Section2_DLC < " + large + " < " + name, "in front: " + large);

            string no;
            Check(w.Move("Section1_Position3_Power", 1, out no) != null, "a category of the game is not moved");
            Check(SbcDocument.XmlProblem(a.Files[0].Doc.Text) == null, "still XML after all that");

            // A category named like one the menu pins can be moved away from the top.
            Workspace f = Space(Source("F", SourceKind.Local, ModText(Cat("Tools", "My tools", "", "A/B"))));
            string moved;
            Same(f.Move("Tools", f.Menu.Count, out moved), null, "moving a pinned category");
            Same(moved, "VoxelHands_MyTools", "it gets a name that sorts");
        }

        static void TestMergeInto()
        {
            ModSource a = Local("A");
            Workspace w = Space(a);
            Same(w.MergeInto("LargeBlocks", "Section1_Position1_LargeBlocks"), null, "putting a mod's \"Large Blocks\" into the game's");
            CategoryEntry e = a.Files[0].Doc.Categories[1];
            Check(e.Name == "Section1_Position1_LargeBlocks" && e.DisplayName == "DisplayName_Category_LargeBlocks", "it takes the name and the text: " + e.Name + " / " + e.DisplayName);
            Check(w.Find("LargeBlocks") == null, "the category of its own is gone");
            MenuCategory large = w.Find("Section1_Position1_LargeBlocks");
            Check(large.Items.Contains("MotorStator/ElectronicsPanel") && large.Parts.Count == 2, "its block is in the game's category now");
            Check(w.MergeInto("z-mod-digi", "z-mod-digi") != null, "not into itself");
            Check(w.MergeInto("Section1_Position3_Power", "z-mod-digi") != null, "a category of the game is not put anywhere");
            Same(w.MergeInto("z-mod-digi", "Section1_Position3_Power"), null, "a second one");
            Check(SbcDocument.XmlProblem(a.Files[0].Doc.Text) == null && w.Find("Section1_Position3_Power").Items.Count == 3, "three blocks in Power");
        }

        static void TestRemove()
        {
            ModSource a = Local("A"), b = Source("B", SourceKind.Local, ModText(Cat("z-mod-digi", "+ Digi", "", "X/Y"), Cat("Keep", "Keep", "", "K/K"), Cat("z-mod-digi", "Twice", "", "X/Z")));
            Workspace w = Space(a, b);
            Same(w.Remove("z-mod-digi"), null, "deleting works");
            Check(w.Find("z-mod-digi") == null, "gone from the menu");
            Check(a.Files[0].Doc.Categories.Count == 1 && a.Files[0].Doc.Categories[0].Name == "LargeBlocks", "gone from the first mod, the other category stays");
            Check(a.Files[0].Doc.Text.IndexOf("<!-- <Category><Name>Hidden</Name></Category> -->", StringComparison.Ordinal) > 0, "the comment next to it stays");
            Check(b.Files[0].Doc.Categories.Count == 1 && b.Files[0].Doc.Categories[0].Name == "Keep", "both parts gone from the second mod");
            Same(b.Files[0].Doc.Text, ModText(Cat("Keep", "Keep", "", "K/K")), "the second mod's file is as if they had never been there");
            Same(w.Remove("Keep"), null, "the last category of a file");
            Same(b.Files[0].Doc.Text, ModText(), "leaves the empty list");
            Check(w.Remove("Section1_Position3_Power") != null, "a category of the game is not deleted");
        }

        static string Blocks(params string[] idSizePair)
        {
            // "Type/Subtype|Large|Pair name"
            StringBuilder sb = new StringBuilder(Head);
            sb.Append("  <CubeBlocks>\r\n");
            foreach (string one in idSizePair)
            {
                string[] p = one.Split('|');
                string[] id = p[0].Split('/');
                sb.Append("    <Definition>\r\n      <Id>\r\n        <TypeId>").Append(id[0]).Append("</TypeId>\r\n        <SubtypeId>").Append(id[1])
                  .Append("</SubtypeId>\r\n      </Id>\r\n      <DisplayName>").Append(p[2]).Append("</DisplayName>\r\n      <CubeSize>").Append(p[1])
                  .Append("</CubeSize>\r\n    </Definition>\r\n");
            }
            sb.Append("  </CubeBlocks>\r\n</Definitions>\r\n");
            return sb.ToString();
        }

        static void TestAnyCategory()
        {
            const string Power = "Section1_Position3_Power", Nonarmor = "Section1_Position2_Nonarmor";
            ModSource a = Source("A", SourceKind.Local, ModText(Cat(Power, "DisplayName_Category_Power", "", "Reactor/MineA")));
            ModSource b = Source("B", SourceKind.Local);
            ModSource shop = Source("Shop", SourceKind.Workshop, ModText(Cat("ShopCat", "Shop's", "", "Shop/One")));
            a.Catalog.AddDefinitions(Blocks("Reactor/MineA|Large|Mine A", "Reactor/MineA2|Large|Mine A2"), "a");
            b.Catalog.AddDefinitions(Blocks("Reactor/MineB|Large|Mine B"), "b");
            shop.Catalog.AddDefinitions(Blocks("Shop/One|Large|One", "Shop/Two|Large|Two"), "shop");
            Workspace w = Space(a, b, shop);
            string gameText = w.Game.Files[0].Doc.Text, shopText = shop.Files[0].Doc.Text;

            // Joel: blocks that are in "Power" also in "Non-Armor Blocks".
            Same(w.AddBlocks(Nonarmor, new[] { "Reactor/MineA", "Reactor/MineB", "Reactor/LargeBlockSmallGenerator" }, null), null, "blocks of two local mods go into a category of the game");
            Same(string.Join("|", w.Find(Nonarmor).Items.ToArray()), "Reactor/LargeBlockSmallGenerator|Reactor/MineA|Reactor/MineB", "the game's menu line has them, and what it had is not added twice");
            CategoryEntry inA = a.Files[0].Doc.Categories[1];
            Check(inA.Name == Nonarmor && inA.DisplayName == "DisplayName_Category_Nonarmor" && string.Join("|", inA.Items.ToArray()) == "Reactor/MineA", "mod A got a category of the game's name and text with its own block");
            Check(b.Files.Count == 1 && b.Files[0].IsNew && b.Files[0].Doc.Categories[0].Name == Nonarmor && b.Files[0].Doc.Categories[0].Items[0] == "Reactor/MineB", "mod B, which had no category file, got one with its block");
            Same(w.Game.Files[0].Doc.Text, gameText, "the game's file is as it was");
            Check(w.Notes.ContainsKey(Nonarmor), "the line is marked as not saved");

            Check(w.NeedsMod(w.Find("Section1_Position3_Production"), new[] { "Shop/Two" }), "a block of no local mod, into a category no local mod shares in, needs a mod picked");
            Check(!w.NeedsMod(w.Find(Nonarmor), new[] { "Shop/Two" }) && !w.NeedsMod(w.Find("Section1_Position3_Production"), new[] { "Reactor/MineB" }), "a local share or a local block needs none");
            Check(w.AddBlocks("Section1_Position3_Production", new[] { "Shop/Two" }, null) != null, "without one it is refused");
            Check(w.AddBlocks("Section1_Position3_Production", new[] { "Shop/Two" }, shop) != null, "a Workshop mod is never the one");
            Same(w.AddBlocks("Section1_Position3_Production", new[] { "Shop/Two" }, b), null, "with a local mod it goes there");
            Same(b.Files[0].Doc.Categories[1].Items[0], "Shop/Two", "into that mod");
            Same(w.AddBlocks(Nonarmor, new[] { "Shop/Two" }, null), null, "into a category with a local share no mod has to be named");
            Same(a.Files[0].Doc.Categories[1].Items[1], "Shop/Two", "it goes into the first local share");

            Same(w.AddBlocks("ShopCat", new[] { "Reactor/MineA2" }, null), null, "a local block goes into a Workshop mod's category too");
            Same(shop.Files[0].Doc.Text, shopText, "and the Workshop mod's file is as it was");
            Check(w.AddBlocks("Nothing", new[] { "X/Y" }, a) != null, "no category, no adding");

            // All or nothing: mod C's file cannot take a category.
            ModSource c = Source("C", SourceKind.Local, "<Definitions><CategoryClasses><Category></Definitions>");
            c.Catalog.AddDefinitions(Blocks("Reactor/MineC|Large|Mine C"), "c");
            Workspace broken = Space(a, c);
            string aText = a.Files[0].Doc.Text;
            int logs = broken.Log.Count;
            string refused = broken.AddBlocks("Section1_Position3_Production", new[] { "Reactor/MineA2", "Reactor/MineC" }, null);
            if (refused != null)
            {
                Same(a.Files[0].Doc.Text, aText, "when one mod's file cannot be changed, the other mod's is put back");
                Same(broken.Log.Count.ToString(), logs.ToString(), "and nothing is noted");
            }
            else Check(c.Files.Count == 2, "a mod with a broken file gets a new file for its share");

            int stay;
            Same(w.RemoveBlocks(Nonarmor, new[] { "Reactor/MineA", "Reactor/LargeBlockSmallGenerator", "Not/There" }, out stay), null, "taking blocks out of a category of the game");
            Same(stay.ToString(), "1", "the game's own block stays, and that is said");
            Same(string.Join("|", w.Find(Nonarmor).Items.ToArray()), "Reactor/LargeBlockSmallGenerator|Shop/Two|Reactor/MineB", "the local mod's line is gone");
            Same(w.RemoveBlocks(Nonarmor, new[] { "Shop/Two" }, out stay), null, "the last block of a mod's share");
            Check(a.Files[0].Doc.Categories.Count == 3 && a.Files[0].Doc.Categories[1].Name == "ShopCat", "takes the share out of the mod: an empty one is of no use");
            Same(w.Game.Files[0].Doc.Text, gameText, "the game's file is still as it was");
            Same(w.RemoveBlocks("ShopCat", new[] { "Shop/One" }, out stay), null, "a Workshop mod's own block");
            Check(stay == 1 && shop.Files[0].Doc.Text == shopText, "stays");

            // Joel: a new category from a group of blocks, written into the mods they are from.
            string name;
            Same(w.CreateFrom(new[] { "Reactor/MineA", "Reactor/MineB", "Reactor/MineA2" }, null, "Mine", true, w.Menu.Count, out name), null, "a new category from blocks of two mods");
            MenuCategory made = w.Find(name);
            Same(string.Join("|", made.Items.ToArray()), "Reactor/MineA|Reactor/MineA2|Reactor/MineB", "has the blocks");
            Check(made.Editable && made.Parts.Count == 2 && made.Parts[0].Source == a && made.Parts[1].Source == b, "and is shared by the two mods");
            Check(made.Parts[0].Entry.DisplayName == "   Mine" && made.Parts[1].Entry.DisplayName == "   Mine", "with the same text and indent in both");
            Check(w.CreateFrom(new[] { "Reactor/MineA", "Shop/One" }, null, "Mixed", false, w.Menu.Count, out name) != null && w.Find("Mixed") == null, "with a block of a Workshop mod a mod has to be picked");
            int menu = w.Menu.Count;
            Same(w.CreateFrom(new[] { "Reactor/MineA", "Shop/One" }, b, "Mixed", false, w.Menu.Count, out name), null, "with one picked");
            made = w.Find(name);
            Check(w.Menu.Count == menu + 1 && made.Parts.Count == 2 && made.Parts[1].Source == b && string.Join("|", made.Parts[1].Entry.Items.ToArray()) == "Shop/One", "the Workshop mod's block is listed in the picked mod");
            Check(made.Parts[0].Source == a && string.Join("|", made.Parts[0].Entry.Items.ToArray()) == "Reactor/MineA", "the local block in its own");
            Same(string.Join("|", Names(w.HomesOf(new[] { "Reactor/MineA", "Shop/One" }, b))), "A|B", "which mods a new category goes into can be asked beforehand");
            Check(w.CreateFrom(new string[0], a, "None", false, 0, out name) != null, "no blocks, no category");
            Same(shop.Files[0].Doc.Text, shopText, "the Workshop mod's file is as it was after all of this");
        }

        static string[] Names(List<ModSource> mods)
        {
            List<string> names = new List<string>();
            foreach (ModSource m in mods) names.Add(m.Name);
            return names.ToArray();
        }

        static void TestDisplayOrder()
        {
            ModSource game = Source("Game", SourceKind.Game, GameText());
            game.Catalog.AddDefinitions(Blocks("G/SmallOnly|Small|Small only", "G/ArmorL|Large|Armor", "G/ArmorS|Small|Armor", "G/Reactor|Large|Reactor"), "game");
            ModSource a = Source("A", SourceKind.Local);
            a.Catalog.AddDefinitions(Blocks("A/Tiny|Small|Tiny", "A/Big|Large|Big", "G/Reactor|Large|Reactor of A"), "a");
            Workspace w = new Workspace(game, new[] { a });
            int armorL = w.DisplayRank("G/ArmorL", null), armorS = w.DisplayRank("G/ArmorS", null), reactor = w.DisplayRank("G/Reactor", null);
            int big = w.DisplayRank("A/Big", null), smallOnly = w.DisplayRank("G/SmallOnly", null), tiny = w.DisplayRank("A/Tiny", null);
            Check(armorL == armorS, "the large and the small block of one name share a place");
            Check(armorL < reactor && reactor < big, "large blocks in the order they are loaded: the game's, then the mods'");
            Check(big < smallOnly && smallOnly < tiny, "names with only a small block come behind all of those, also the game's behind a mod's large block");
            Same(w.DisplayRank("No/Block", null).ToString(), int.MaxValue.ToString(), "an item without a block comes last");
            Same(w.DisplayRank("ArmorL", null).ToString(), armorL.ToString(), "an item that is a subtype alone has its block's place");
        }

        static void TestFiles()
        {
            // Five mods add to the game's category, one of them from two files.
            List<ModSource> mods = new List<ModSource>();
            for (int i = 1; i <= 4; i++) mods.Add(Source("M" + i, SourceKind.Workshop, ModText(Cat("Section1_Position1_LargeBlocks", "x", "", "X/Y" + i))));
            mods.Add(Source("Own", SourceKind.Local, ModText(Cat("Section1_Position1_LargeBlocks", "x", "", "X/A"), Cat("Section1_Position1_LargeBlocks", "x", "", "X/B")), ModText(Cat("Section1_Position1_LargeBlocks", "x", "", "X/C"))));
            Workspace w = Space(mods.ToArray());
            List<FileRef> files = Workspace.FilesOf(w.Find("Section1_Position1_LargeBlocks"));
            Same(files.Count.ToString(), "7", "every file of a category is listed, however many, each once");
            Check(files[0].Source.Kind == SourceKind.Game, "the game's file first, as the game reads them");
            Same(files[5].OnDisk, mods[4].Files[0].Path, "a file's full path");
            Check(files[5].Inside == null && files[5].Text == files[5].OnDisk, "a plain file is shown as its path");
            Same(Workspace.FilesOf(null).Count.ToString(), "0", "no category, no files");
        }

        static void TestIndent()
        {
            Same(Indent.Of("   Windows"), "   ", "three blanks in front are the indent");
            Same(Indent.Of("Large Blocks"), "", "a text without blanks in front has none");
            Same(Indent.Of("   "), "", "a text of blanks alone has none");
            Same(Indent.Of(null), "", "no text, no indent");
            Dictionary<string, string> texts = Indent.ReadTexts("<root>\r\n  <data name=\"DisplayName_Category_Windows\" xml:space=\"preserve\">\r\n    <value>   Windows</value>\r\n  </data>\r\n"
                + "  <data name=\"DisplayName_Category_LargeBlocks\" xml:space=\"preserve\"><value>Large Blocks</value></data>\r\n</root>");
            Same(texts.Count.ToString(), "1", "only the texts that start with blanks are kept");
            Same(texts["DisplayName_Category_Windows"], "   Windows", "with their blanks");

            ModSource a = Source("A", SourceKind.Local, ModText(
                Cat("z1", "DisplayName_Category_Windows", "", "X/Y"),
                Cat("z2", "   Plain", "", "X/Y"),
                Cat("z3", "Flat", "", "X/Y"),
                Cat("z4", "DisplayName_Category_LargeBlocks", "", "X/Y")));
            ModSource shop = Source("Shop", SourceKind.Workshop, ModText(Cat("z5", "   Shop's", "", "X/Y")));
            ModSource game = Source("Game", SourceKind.Game, GameText());
            game.Indented["DisplayName_Category_Windows"] = "   Windows";
            game.Catalog.Texts["DisplayName_Category_Windows"] = "Windows";
            game.Catalog.Texts["DisplayName_Category_LargeBlocks"] = "Large Blocks";
            Workspace w = new Workspace(game, new[] { a, shop });
            MenuCategory z1 = w.Find("z1"), z2 = w.Find("z2"), z3 = w.Find("z3"), z4 = w.Find("z4");
            Check(w.IsIndented(z1), "a key whose text starts with blanks is indented");
            Same(w.Line(z1), "   Windows", "and its line has the blanks");
            Same(w.Shown(z1), "Windows", "its text is without them");
            Check(w.IsIndented(z2), "a plain text with blanks in front is indented");
            Same(w.Shown(z2), "Plain", "and shown without them where the text alone is meant");
            Check(!w.IsIndented(z3), "a plain text is not");
            Check(!w.IsIndented(z4), "a key whose text has no blanks is not");
            Check(w.IsIndented(w.Find("z5")), "a Workshop mod's category shows its indent too");

            Same(w.Rename("z2", "Other"), null, "renaming an indented category works");
            Same(a.Files[0].Doc.Categories[1].DisplayName, "   Other", "and keeps the indent");
            Check(a.Files[0].Doc.Text.Contains("<DisplayName>   Other</DisplayName>"), "the blanks are in the file's text");

            Same(w.SetIndented("z3", true), null, "indenting works");
            Same(a.Files[0].Doc.Categories[2].DisplayName, "   Flat", "three blanks go in front");
            Check(w.IsIndented(w.Find("z3")), "and the menu says so");
            Same(w.SetIndented("z3", true), null, "indenting twice is no problem");
            Same(a.Files[0].Doc.Categories[2].DisplayName, "   Flat", "and adds nothing");
            Same(w.SetIndented("z3", false), null, "taking the indent off works");
            Same(a.Files[0].Doc.Categories[2].DisplayName, "Flat", "the blanks are gone");
            Same(w.SetIndented("z1", false), null, "taking the indent off a key's text works");
            Same(a.Files[0].Doc.Categories[0].DisplayName, "Windows", "the key becomes its text, without blanks");
            Same(w.SetIndented("z4", true), null, "indenting a key's text works");
            Same(a.Files[0].Doc.Categories[3].DisplayName, "   Large Blocks", "the key becomes its text, with blanks");
            string shopBefore = shop.Files[0].Doc.Text;
            Check(w.SetIndented("z5", false) != null, "a Workshop mod's category is not changed");
            Same(shop.Files[0].Doc.Text, shopBefore, "its text stays");
            Check(w.SetIndented("LargeBlocks", true) != null, "nor is one of the game");

            string name;
            Same(w.Create(a, "Sub", true, w.Menu.Count, out name), null, "a new indented category");
            Same(w.Find(name).Parts[0].Entry.DisplayName, "   Sub", "has the blanks in its text");
            Same(w.Create(a, "Top", false, w.Menu.Count, out name), null, "a new one without indent");
            Same(w.Find(name).Parts[0].Entry.DisplayName, "Top", "has none");
            Workspace again = new Workspace(game, new[] { Source("A2", SourceKind.Local, a.Files[0].Doc.Text) });
            Check(again.IsIndented(again.Find("z2")) && !again.IsIndented(again.Find("z1")), "the file reads back with the same indents");
        }

        static void TestCreate()
        {
            ModSource a = Local("A");
            ModSource empty = Source("Empty", SourceKind.Local);
            Workspace w = Space(a, empty);
            string name;
            int at = MenuBuilder.IndexOf(w.Menu, "Section1_Position3_Production");
            Same(w.Create(a, "My Favourites", at, out name), null, "a new category in a mod that has a list");
            Same(name, "Section1_Position3_Power_MyFavourites", "its name");
            CategoryEntry e = a.Files[0].Doc.Categories[2];
            Check(e.Name == name && e.DisplayName == "My Favourites" && e.StrictSearch && e.Items.Count == 0, "it is the file's last category, with strict search");
            Check(a.Files[0].Doc.Text.IndexOf("    <Category xsi:type=\"MyObjectBuilder_GuiBlockCategoryDefinition\">\r\n      <Id>\r\n        <TypeId>GuiBlockCategoryDefinition</TypeId>", StringComparison.Ordinal) > 0, "written like the file's own");
            Check(w.Find(name).Hidden != null, "hidden until it has a block");
            Same(w.AddItems(name, new[] { "Reactor/LargeBlockSmallGenerator" }), null, "a block for it");
            Check(w.Find(name).Hidden == null, "now it is shown");

            Same(w.Create(empty, "Second", w.Menu.Count, out name), null, "a new category in a mod without any");
            Check(empty.Files.Count == 1 && empty.Files[0].IsNew && empty.Files[0].Path.Replace('/', '\\').EndsWith("\\Data\\BlockCategories.sbc", StringComparison.Ordinal), "it gets a new file: " + empty.Files[0].Path);
            Check(SbcDocument.XmlProblem(empty.Files[0].Doc.Text) == null && empty.Files[0].Doc.Categories.Count == 1, "which is a proper file");
            Same(name, "z-mod-digi_Second", "at the end of the menu");

            Check(w.Create(a, "", 1, out name) != null, "a category needs a text");
            Check(w.Create(Source("W", SourceKind.Workshop), "X", 1, out name) != null, "never in a Workshop mod");

            // A file with other definitions but no list of categories gets one.
            ModSource blocks = Source("Blocks", SourceKind.Local, Head + "  <CubeBlocks>\r\n  </CubeBlocks>\r\n</Definitions>\r\n");
            CategoryDocument doc = blocks.Files[0].Doc;
            string text = doc.WithNewCategory(CategoryDocument.CategoryLines("N", "New", null));
            Check(SbcDocument.XmlProblem(text) == null && CategoryDocument.Parse(text).Categories.Count == 1 && text.IndexOf("  </CubeBlocks>\r\n  <CategoryClasses>\r\n    <Category", StringComparison.Ordinal) > 0, "a list is made behind what the file has:\n" + text);
        }

        static void TestItems()
        {
            ModSource a = Local("A"), b = Source("B", SourceKind.Local, ModText(Cat("z-mod-digi", "+ Digi", "", "X/Y", "ElectronicsPanel")));
            Workspace w = Space(a, b);
            string before = a.Files[0].Doc.Text;
            Same(w.AddItems("z-mod-digi", new[] { "CubeBlock/New1", "X/Y", "CubeBlock/New2", "CubeBlock/New1" }), null, "adding blocks");
            Same(a.Files[0].Doc.Text, before.Replace("        <string>MotorStator/ElectronicsPanel4x4</string>\r\n",
                "        <string>MotorStator/ElectronicsPanel4x4</string>\r\n        <string>CubeBlock/New1</string>\r\n        <string>CubeBlock/New2</string>\r\n"),
                "new lines go behind the last block, in front of the blank line that ends the list; what the category has is not added again");
            Check(!b.Files[0].Changed, "the second mod's file is not touched by adding");

            Same(w.RemoveItems("z-mod-digi", new[] { "ElectronicsPanel", "CubeBlock/New1" }), null, "taking blocks out");
            Same(string.Join("|", w.Find("z-mod-digi").Items.ToArray()), "MotorStator/ElectronicsPanel4x4|CubeBlock/New2|X/Y", "gone from the category");
            Same(string.Join("|", b.Files[0].Doc.Categories[0].Items.ToArray()), "X/Y", "also from the second mod, which listed one of them");
            Check(a.Files[0].Doc.Text.IndexOf("<!-- the panels -->\r\n        <string>MotorStator/ElectronicsPanel4x4</string>", StringComparison.Ordinal) > 0, "the comment in front of a block that went stays, in front of the next:\n" + a.Files[0].Doc.Text);
            Check(w.AddItems("Section1_Position3_Power", new[] { "A/B" }) != null && w.RemoveItems("Section1_Position3_Power", new[] { "Reactor/LargeBlockSmallGenerator" }) != null, "the game's categories keep their blocks");
            Same(w.RemoveItems("z-mod-digi", new[] { "Not/There" }), null, "taking out what is not there is no mistake");
        }

        static void TestReadOnly()
        {
            ModSource shop = Source("Shop", SourceKind.Workshop, Digi);
            ModSource mine = Source("Mine", SourceKind.Local, ModText(Cat("z-mod-digi", "+ Digi", "", "X/Y"), Cat("Mine", "Mine", "", "A/B")));
            Workspace w = Space(shop, mine);
            string name;
            Check(w.Rename("z-mod-digi", "X") != null && w.Move("z-mod-digi", 1, out name) != null && w.Remove("z-mod-digi") != null
                && w.MergeInto("z-mod-digi", "Mine") != null && w.AddItems("z-mod-digi", new[] { "A/B" }) != null && w.RemoveItems("z-mod-digi", new[] { "X/Y" }) != null,
                "a category that a Workshop mod shares in is not changed in any way");
            Check(!w.Changed, "and nothing is changed, the local mod's part neither");
            Same(w.MergeInto("Mine", "z-mod-digi"), null, "a local category can be put into a Workshop mod's");
            Check(mine.Files[0].Changed && !shop.Files[0].Changed, "only the local file changes");
        }

        static void TestUndo()
        {
            ModSource a = Local("A"), empty = Source("Empty", SourceKind.Local);
            ModSource fresh = new ModSource();
            fresh.Name = "Fresh";
            fresh.Folder = "C:\\Mods\\Fresh";
            fresh.IsNew = true;
            Workspace w = Space(a, empty);
            string before = Names(w), name;
            w.Rename("z-mod-digi", "X");
            w.Move("LargeBlocks", w.Menu.Count, out name);
            w.Create(empty, "New", 1, out name);
            w.Create(fresh, "Newer", 1, out name);
            Check(w.Mods.Contains(fresh) && w.Changed && w.Log.Count == 4, "four changes, one in a mod that is new: " + w.Log.Count);
            w.UndoAll();
            Same(Names(w), before, "undo gives the menu back");
            Check(!w.Changed && w.Log.Count == 0 && w.Notes.Count == 0 && empty.Files.Count == 0 && !w.Mods.Contains(fresh), "and nothing is left to save");
            Same(w.Shown(w.Find("z-mod-digi")), "+ Digi", "the old text");
        }

        // ---------------------------------------------------------------- disk

        static string TempFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "CategoryCheck-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            return folder;
        }

        static void TestSave()
        {
            string root = TempFolder();
            try
            {
                string mods = Path.Combine(root, "Mods"), backups = Path.Combine(root, "Backups");
                string data = Path.Combine(Path.Combine(mods, "A"), "Data");
                Directory.CreateDirectory(Path.Combine(data, "Sub"));
                // With a byte order mark, to see that it survives.
                byte[] mark = { 0xEF, 0xBB, 0xBF };
                List<byte> bytes = new List<byte>(mark);
                bytes.AddRange(Encoding.UTF8.GetBytes(Digi.Replace("+ Digi", "+ Digi é")));
                string path = Path.Combine(Path.Combine(data, "Sub"), "Cats.sbc");
                File.WriteAllBytes(path, bytes.ToArray());
                File.WriteAllText(Path.Combine(data, "Blocks.sbc"), Head + "  <CubeBlocks>\r\n    <Definition>\r\n      <Id>\r\n        <TypeId>MotorStator</TypeId>\r\n        <SubtypeId>ElectronicsPanel</SubtypeId>\r\n      </Id>\r\n      <DisplayName>Electronics Panel</DisplayName>\r\n      <CubeSize>Large</CubeSize>\r\n    </Definition>\r\n  </CubeBlocks>\r\n</Definitions>\r\n");
                Directory.CreateDirectory(Path.Combine(Path.Combine(mods, "B"), "Data"));
                Directory.CreateDirectory(Path.Combine(mods, "NotAMod"));

                List<ModSource> found = ModFinder.Scan(mods);
                Check(found.Count == 2 && found[0].Name == "A" && found[1].Name == "B", "two mods in the folder");
                Check(found[0].Files.Count == 1 && found[0].Files[0].Shown == Path.Combine("Data", Path.Combine("Sub", "Cats.sbc")), "only the file with categories is kept: " + (found[0].Files.Count > 0 ? found[0].Files[0].Shown : ""));
                Check(found[0].Editable && found[0].Kind == SourceKind.Local, "a local mod");

                Workspace w = new Workspace(Source("Game", SourceKind.Game, GameText()), found);
                ItemInfo info = w.Describe("MotorStator/ElectronicsPanel", w.Find("Section1_Position1_LargeBlocks"));
                Check(info.Name == "Electronics Panel" && info.Size == "Large" && info.DefinedBy == found[0], "a block's name comes from the mod that lists it");
                ItemInfo bare = w.Describe("ElectronicsPanel", w.Find("z-mod-digi"));
                Check(bare.Name == "Electronics Panel", "also for an item that is a subtype alone");
                Check(w.Describe("No/Such", null).DefinedBy == null, "an unknown block has no name");

                string name;
                Same(w.Rename("z-mod-digi", "Digi é 2"), null, "rename");
                Same(w.Create(found[1], "Fresh", 1, out name), null, "new category in the other mod");
                DateTime now = new DateTime(2026, 12, 4, 10, 30, 0);
                Same(w.Save(backups, now), null, "saving");
                byte[] written = File.ReadAllBytes(path);
                Check(written[0] == 0xEF && written[1] == 0xBB && written[2] == 0xBF, "the byte order mark is written again");
                Same(Encoding.UTF8.GetString(written, 3, written.Length - 3), Digi.Replace("+ Digi", "Digi é 2"), "the file on the disk");
                string backup = Path.Combine(Path.Combine(backups, "A"), "20261204-103000 Data_Sub_Cats.sbc");
                Check(File.Exists(backup) && Same(File.ReadAllBytes(backup), bytes.ToArray()), "the copy of the old file is in the backup folder: " + backup);
                string made = Path.Combine(Path.Combine(Path.Combine(mods, "B"), "Data"), "BlockCategories.sbc");
                Check(File.Exists(made) && CategoryDocument.Load(made).Categories.Count == 1, "the new file is written");
                Check(!Directory.Exists(Path.Combine(backups, "B")), "a new file needs no copy");
                Check(!w.Changed && w.Log.Count == 0, "nothing left to save");

                // A file that changed on the disk is not written over.
                Same(w.Rename("z-mod-digi", "Third"), null, "another rename");
                File.AppendAllText(path, "<!-- edited elsewhere -->");
                string problem = w.Save(backups, now);
                Check(problem != null && problem.IndexOf("changed since", StringComparison.Ordinal) >= 0, "a file that changed since it was read is not written: " + problem);
                Check(File.ReadAllText(path).EndsWith("<!-- edited elsewhere -->", StringComparison.Ordinal), "it is as the other program left it");

                // Reading again picks the changes up.
                found[0].Reload();
                Workspace again = new Workspace(Source("Game", SourceKind.Game, GameText()), found);
                Same(again.Shown(again.Find("z-mod-digi")), "Digi é 2", "after reading again");

                // Workshop folders are recognised by their path and are never local.
                string shop = Path.Combine(Path.Combine(Path.Combine(Path.Combine(root, "steamapps"), "workshop"), "content"), "244850");
                Directory.CreateDirectory(Path.Combine(Path.Combine(shop, "123"), "Data"));
                File.WriteAllText(Path.Combine(Path.Combine(Path.Combine(shop, "123"), "Data"), "C.sbc"), Digi);
                List<ModSource> shopMods = ModFinder.Scan(shop);
                Check(shopMods.Count == 1 && shopMods[0].Kind == SourceKind.Workshop && !shopMods[0].Editable, "a mod below workshop\\content is a Workshop mod, wherever it was added from");
                string content = Path.Combine(Path.Combine(Path.Combine(Path.Combine(root, "steamapps"), "common"), "SpaceEngineers"), "Content");
                Directory.CreateDirectory(content);
                Same(ModFinder.WorkshopFolder(content), shop, "the Workshop folder is found from the game's folder");

                // A world's mods are found: local by name, Workshop by number.
                WorldMod local = new WorldMod();
                local.Name = "A";
                ModSource foundA = ModFinder.Find(local, new[] { mods }, shop);
                Check(foundA.Kind == SourceKind.Local && foundA.Files.Count == 1, "a local mod by its folder's name");
                WorldMod numbered = new WorldMod();
                numbered.Name = "123.sbm";
                numbered.Id = 123;
                numbered.FriendlyName = "Digi's mod";
                ModSource found123 = ModFinder.Find(numbered, new[] { mods }, shop);
                Check(found123.Kind == SourceKind.Workshop && found123.Name == "Digi's mod" && found123.Files.Count == 1, "a Workshop mod by its number");
                numbered.Id = 999;
                Check(ModFinder.Find(numbered, new[] { mods }, shop).Kind == SourceKind.Missing, "a mod that is not on this computer");
                local.Name = "Gone";
                Check(ModFinder.Find(local, new[] { mods }, shop).Kind == SourceKind.Missing, "a local mod that is gone");

                // Even a workspace that was talked into it does not write into the Workshop folder.
                shopMods[0].Kind = SourceKind.Local;
                Workspace bad = new Workspace(Source("Game", SourceKind.Game, GameText()), shopMods);
                Same(bad.Rename("z-mod-digi", "Hacked"), null, "changed in memory");
                string refused = bad.Save(backups, now);
                Check(refused != null && File.ReadAllText(Path.Combine(Path.Combine(Path.Combine(shop, "123"), "Data"), "C.sbc")) == Digi, "a file below workshop\\content is never written: " + refused);
            }
            finally
            {
                try { Directory.Delete(root, true); } catch (IOException) { }
            }
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        const string World =
            "<?xml version=\"1.0\"?>\r\n<MyObjectBuilder_WorldConfiguration xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n" +
            "  <Settings>\r\n    <GameMode>Survival</GameMode>\r\n  </Settings>\r\n" +
            "  <Mods>\r\n" +
            "    <ModItem FriendlyName=\"OpenTopCorridor\">\r\n      <Name>OpenTopCorridor</Name>\r\n      <PublishedServiceName>Steam</PublishedServiceName>\r\n    </ModItem>\r\n" +
            "    <ModItem FriendlyName=\"Automatic Doors &amp; Airlocks\">\r\n      <Name>317841523.sbm</Name>\r\n      <PublishedFileId>317841523</PublishedFileId>\r\n      <PublishedServiceName>Steam</PublishedServiceName>\r\n    </ModItem>\r\n" +
            "    <ModItem FriendlyName=\"Seismic surveying landing gear\">\r\n      <Name>2819263781.sbm</Name>\r\n      <PublishedFileId>2819263781</PublishedFileId>\r\n      <PublishedServiceName>Steam</PublishedServiceName>\r\n      <IsDependency>true</IsDependency>\r\n    </ModItem>\r\n" +
            "  </Mods>\r\n  <SessionName>SPACE - Med Shuttle</SessionName>\r\n</MyObjectBuilder_WorldConfiguration>";

        static void TestWorlds()
        {
            List<WorldMod> mods = Worlds.ReadMods(World);
            Check(mods.Count == 3, "three mods in the world: " + mods.Count);
            Check(mods[0].Name == "OpenTopCorridor" && mods[0].Id == 0, "a local mod has no number");
            Check(mods[1].Id == 317841523UL && mods[1].FriendlyName == "Automatic Doors & Airlocks", "a Workshop mod with its number and name");
            Check(mods[2].Id == 2819263781UL, "a number too large for 32 bits");
            Same(Worlds.SessionName(World), "SPACE - Med Shuttle", "the world's name");
            Check(Worlds.ReadMods("<X><Mods /></X>").Count == 0 && Worlds.ReadMods("").Count == 0, "a world without mods");

            string root = TempFolder();
            try
            {
                string a = Path.Combine(Path.Combine(root, "765"), "World A"), b = Path.Combine(Path.Combine(root, "765"), "World B");
                Directory.CreateDirectory(a);
                Directory.CreateDirectory(b);
                Directory.CreateDirectory(Path.Combine(Path.Combine(root, "765"), "No world"));
                File.WriteAllText(Path.Combine(a, Worlds.ConfigFile), World);
                File.WriteAllText(Path.Combine(b, Worlds.ConfigFile), World.Replace("SPACE - Med Shuttle", "Newer"));
                File.SetLastWriteTime(Path.Combine(a, Worlds.ConfigFile), new DateTime(2026, 1, 1));
                File.SetLastWriteTime(Path.Combine(b, Worlds.ConfigFile), new DateTime(2026, 6, 1));
                List<WorldInfo> worlds = Worlds.Find(root);
                Check(worlds.Count == 2 && worlds[0].Name == "Newer" && worlds[1].Name == "SPACE - Med Shuttle", "the worlds of the saves folder, the newest first");
                Check(worlds[0].Mods.Count == 3 && worlds[0].Folder == b, "with their mods and folders");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch (IOException) { }
            }
        }

        static void TestPacked()
        {
            string root = TempFolder();
            try
            {
                string file = Path.Combine(root, "849345084853874228_legacy.bin");
                using (ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Create))
                {
                    Write(zip, "Data\\BlockCategories_SmallShipMod.sbc", Digi);
                    Write(zip, "Data\\CubeBlocks_Windows.sbc", Head + "  <CubeBlocks>\r\n    <Definition>\r\n      <Id>\r\n        <TypeId>MotorStator</TypeId>\r\n        <SubtypeId>ElectronicsPanel4x4</SubtypeId>\r\n      </Id>\r\n      <DisplayName>Panel 4x4</DisplayName>\r\n      <CubeSize>Small</CubeSize>\r\n    </Definition>\r\n  </CubeBlocks>\r\n</Definitions>\r\n");
                    Write(zip, "Models\\x.mwm", "not a model");
                }
                ModSource mod = ModSource.LoadPacked(file, "Small Ship Window Pack");
                Check(mod.Kind == SourceKind.Workshop && !mod.Editable, "a packed mod is a Workshop mod");
                Check(mod.Files.Count == 1 && mod.Files[0].Doc.Categories.Count == 2, "its categories are read out of the packed file");
                Workspace w = Space(mod);
                Same(w.Describe("MotorStator/ElectronicsPanel4x4", w.Find("z-mod-digi")).Name, "Panel 4x4", "and its blocks");
                Check(w.Rename("z-mod-digi", "X") != null, "it is not changed");
                List<FileRef> packed = Workspace.FilesOf(w.Find("z-mod-digi"));
                Check(packed.Count == 1 && packed[0].OnDisk == file && packed[0].Inside != null, "its file on the disk is the packed file, the .sbc an entry inside");
                Check(packed[0].Text.StartsWith(file + " (packed): ", StringComparison.Ordinal), "and the list says so");
                ModSource broken = ModSource.LoadPacked(Path.Combine(root, "missing.bin"), "Gone");
                Check(broken.Files.Count == 0 && broken.Problems.Count == 1, "a packed file that cannot be read is a problem, not a crash");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch (IOException) { }
            }
        }

        static void Write(ZipArchive zip, string name, string text)
        {
            ZipArchiveEntry e = zip.CreateEntry(name);
            using (StreamWriter w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(text);
        }

        static void TestSettings()
        {
            string content = Path.Combine(Path.GetTempPath(), "CategoryCheck-content-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(content, "Data"));
                Check(!ModSource.LooksLikeContent(content) && !ModSource.LooksLikeContent(null) && !ModSource.LooksLikeContent(""), "a folder without the game's list of categories is not the game's");
                File.WriteAllText(Path.Combine(Path.Combine(content, "Data"), "BlockCategories.sbc"), Digi);
                Check(ModSource.LooksLikeContent(content), "with Data\\BlockCategories.sbc it is");
                Check(ModSource.LoadGame(content).Files.Count == 1 && ModSource.LoadGame(content).Kind == SourceKind.Game, "and its categories are read as the game's");
            }
            finally
            {
                try { Directory.Delete(content, true); } catch (IOException) { }
            }

            EditorSettings s = EditorSettings.Parse("; Category Editor\r\nGame=C:\\Steam\\steamapps\\common\\SpaceEngineers\\Content\r\nMods=C:\\Mods\\\r\nMods=c:\\mods\r\nMods=D:\\More\r\nView=C:\\Saves\\1\\World A\r\n");
            Check(s.GameContent.EndsWith("Content", StringComparison.Ordinal) && s.ModFolders.Count == 2 && s.View == "C:\\Saves\\1\\World A", "settings are read, a folder named twice counts once");
            Same(EditorSettings.Parse(s.Write()).Write(), s.Write(), "and written as they are read");
            Check(EditorSettings.Parse("").View == EditorSettings.LocalView, "without a file the local mods are shown");
        }

        // ---------------------------------------------------------------- real files

        static void Real(string content, string modsFolder, string worldFolder, string workshop)
        {
            ModSource game = ModSource.LoadGame(content);
            foreach (string p in game.Problems) Console.WriteLine("  problem: " + p);
            Check(game.Files.Count == 1, "the game has one file with categories: " + game.Files.Count);
            if (game.Files.Count == 0) return;
            CategoryFile file = game.Files[0];
            Check(file.Doc.Unreadable == null, "the game's file is readable");
            Check(Same(file.Doc.Encode(file.Doc.Text), File.ReadAllBytes(file.Path)), "the game's file is written back byte for byte");
            Console.WriteLine("game: " + file.Doc.Categories.Count + " categories, " + game.Catalog.Blocks.Count + " blocks, " + game.Catalog.Texts.Count + " texts");
            Check(file.Doc.Categories.Count > 40, "more than forty categories in the game");

            // Every category of the game survives being renamed, given another text, emptied and filled again.
            int fine = 0;
            for (int i = 0; i < file.Doc.Categories.Count; i++)
            {
                CategoryDocument doc = file.Doc;
                CategoryEntry c = doc.Categories[i];
                List<Expected> expected = doc.AsExpected();
                bool ok = doc.WithItems(c, c.Items) == doc.Text && doc.WithName(c, c.Name) == doc.Text && doc.WithDisplayName(c, c.DisplayName) == doc.Text;
                expected[i].Name = "Other";
                ok &= CategoryDocument.Check(doc.WithName(c, "Other"), expected) == null;
                expected[i].Name = c.Name;
                expected[i].DisplayName = "Shown & told";
                ok &= CategoryDocument.Check(doc.WithDisplayName(c, "Shown & told"), expected) == null;
                expected[i].DisplayName = c.DisplayName;
                if (c.Items.Count > 1)
                {
                    List<string> fewer = new List<string>(c.Items);
                    fewer.RemoveAt(1);
                    expected[i].Items = fewer;
                    string cut = doc.WithItems(c, fewer);
                    ok &= CategoryDocument.Check(cut, expected) == null;
                    expected[i].Items = new List<string>(c.Items);
                }
                expected.RemoveAt(i);
                ok &= CategoryDocument.Check(doc.Without(c), expected) == null;
                if (ok) fine++;
                else Console.WriteLine("  trouble with " + c.Name);
            }
            Check(fine == file.Doc.Categories.Count, "every category of the game can be changed in the text and reads back right (" + fine + " of " + file.Doc.Categories.Count + ")");

            List<ModSource> mods = new List<ModSource>();
            if (worldFolder != null)
            {
                WorldInfo world = Worlds.Read(worldFolder);
                Check(world != null, "the world is read: " + worldFolder);
                if (world != null)
                {
                    Console.WriteLine("world: " + world.Name + ", " + world.Mods.Count + " mods");
                    foreach (WorldMod m in world.Mods) mods.Add(ModFinder.Find(m, new[] { modsFolder }, workshop ?? ModFinder.WorkshopFolder(content)));
                }
            }
            else if (modsFolder != null)
            {
                mods = ModFinder.Scan(modsFolder);
            }
            Workspace w = new Workspace(game, mods);
            foreach (ModSource mod in mods)
            {
                foreach (string p in mod.Problems) Console.WriteLine("  problem in " + mod.Name + ": " + p);
                foreach (CategoryFile f in mod.Files)
                {
                    Check(f.Path.Length > 0 && Same(f.Doc.Encode(f.Doc.Text), mod.Packed != null ? f.Doc.Encode(f.Doc.Text) : File.ReadAllBytes(f.Path)), "written back byte for byte: " + f.Path);
                }
            }
            Console.WriteLine("the build menu, " + mods.Count + " mods:");
            int unknown = 0, items = 0;
            foreach (MenuCategory c in w.Menu)
            {
                List<string> from = new List<string>();
                foreach (ModSource s in c.Sources()) from.Add(s.Name);
                foreach (string item in c.Items)
                {
                    items++;
                    if (!c.Fixed && c.First.IsBlockCategory && !c.First.IsToolCategory && !c.First.IsAnimationCategory && w.Describe(item, c).DefinedBy == null) unknown++;
                }
                Console.WriteLine("  " + (c.Hidden != null ? "- " : "  ") + w.Shown(c).PadRight(34) + " " + c.Name.PadRight(40) + " " + c.Items.Count.ToString().PadLeft(5) + "  "
                    + (c.Editable ? "[local] " : "") + string.Join(", ", from.ToArray()) + (c.Hidden != null ? "   (" + c.Hidden + ")" : ""));
            }
            Console.WriteLine(items + " items, " + unknown + " of the block categories' items are no block of the game or a mod");
            Check(w.Menu.Count > 40, "the menu has its lines");
            Check(w.Shown(w.Menu[0]).Length > 0 && !w.Shown(w.Menu[0]).StartsWith("DisplayName_", StringComparison.Ordinal), "the first line's text comes from the game's texts: " + w.Shown(w.Menu[0]));
        }
    }
}
