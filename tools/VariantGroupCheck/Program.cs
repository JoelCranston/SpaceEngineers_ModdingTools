// Offline checks for the Variant Group Editor: reading variant groups out of definition
// files, changing them in the text, comparing with the game's groups, saving.
//
//   dotnet run --project tools/VariantGroupCheck
//   dotnet run --project tools/VariantGroupCheck -- real <game Content folder> [<mod or mods folder>]
//
// The second form reads the game's real files (and a mod's) and tries every group.
// Exit code 1 when a check fails.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using VariantGroupEditor.Core;

namespace VariantGroupCheck
{
    static class Program
    {
        static int failures;
        static int checks;

        static int Main(string[] args)
        {
            TestRead();
            TestComments();
            TestForms();
            TestAdd();
            TestRemoveAndReorder();
            TestLeftOut();
            TestOddLists();
            TestEncodings();
            TestNewGroup();
            TestCompare();
            TestCatalog();
            TestSheet();
            TestMoves();
            TestGameOrder();
            TestRemove();
            TestSaver();
            TestSettings();
            if (args.Length >= 2 && args[0] == "real") Real(args[1], args.Length > 2 ? args[2] : null);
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

        static BlockId B(string type, string subtype) { return new BlockId(type, subtype); }
        static BlockId Gear(string subtype) { return new BlockId("LandingGear", subtype); }

        static string List(IEnumerable<BlockId> blocks)
        {
            StringBuilder sb = new StringBuilder();
            foreach (BlockId id in blocks) sb.Append(sb.Length > 0 ? " " : "").Append(id.Subtype);
            return sb.ToString();
        }

        // A mod's file the way one was found: tabs and blanks mixed, blank lines, a comment, Windows line ends.
        const string Mod =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
            "<Definitions xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"\r\n" +
            "  xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n" +
            "  <BlockVariantGroups>\r\n" +
            "<!-- Override of Landing gear group-->\r\n" +
            "\t  <BlockVariantGroup>\r\n" +
            "\t\t  <Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"LandingGearGroup\" />\r\n" +
            "\t\t  <Icon>Textures\\GUI\\Icons\\Cubes\\landing_gear.dds</Icon>\r\n" +
            "\t\t  <DisplayName>DisplayName_Block_LandingGear</DisplayName>\r\n" +
            "\t\t  <Description>Description_LandingGear</Description>\r\n" +
            "\t\t  <Blocks>\r\n" +
            "\t\t\t  <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"LargeBlockLandingGear\" />\r\n" +
            "\t\t\t  <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"SmallBlockLandingGear\" />\r\n" +
            "\t\t\t  <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"LargeBlockMagneticPlate\" />\r\n" +
            "\t\t\t  \r\n" +
            "\t\t\t  <!-- the mod's own -->\r\n" +
            "\t\t\t  <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"PocketGear\" />\r\n" +
            "\r\n" +
            "\t\t\t  <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"ThumperGear\" />\r\n" +
            "\t  </Blocks>\r\n" +
            "\t  </BlockVariantGroup>\r\n" +
            "  </BlockVariantGroups>\r\n" +
            "</Definitions>\r\n";

        const string Game =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<Definitions>\n" +
            "    <BlockVariantGroups>\n" +
            "        <BlockVariantGroup>\n" +
            "            <Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"LandingGearGroup\" />\n" +
            "            <Icon>Textures\\GUI\\Icons\\Cubes\\landing_gear.dds</Icon>\n" +
            "            <DisplayName>DisplayName_Block_LandingGear</DisplayName>\n" +
            "            <Description>Description_LandingGear</Description>\n" +
            "            <Blocks>\n" +
            "                <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"LargeBlockLandingGear\" />\n" +
            "                <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"SmallBlockLandingGear\" />\n" +
            "                <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"LargeBlockLandingGearReskin\" />\n" +
            "                <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"SmallBlockLandingGearReskin\" />\n" +
            "                <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"LargeBlockMagneticPlate\" />\n" +
            "                <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"SmallBlockMagneticPlate\" />\n" +
            "            </Blocks>\n" +
            "        </BlockVariantGroup>\n" +
            "        <BlockVariantGroup>\n" +
            "            <Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"MergeBlockGroup\" />\n" +
            "            <Icon>Textures\\GUI\\Icons\\Cubes\\MergeBlock.dds</Icon>\n" +
            "            <DisplayName>DisplayName_Block_MergeBlock</DisplayName>\n" +
            "            <Description>Description_MergeBlock</Description>\n" +
            "            <Blocks>\n" +
            "                <Block Type=\"MyObjectBuilder_MergeBlock\" Subtype=\"LargeShipMergeBlock\" />\n" +
            "                <Block Type=\"MyObjectBuilder_MergeBlock\" Subtype=\"SmallShipMergeBlock\" />\n" +
            "            </Blocks>\n" +
            "        </BlockVariantGroup>\n" +
            "    </BlockVariantGroups>\n" +
            "</Definitions>\n";

        const string GameBlocks =
            "<Definitions><CubeBlocks>" +
            "<Definition xsi:type=\"MyObjectBuilder_LandingGearDefinition\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">" +
            "<Id><TypeId>LandingGear</TypeId><SubtypeId>LargeBlockLandingGear</SubtypeId></Id>" +
            "<DisplayName>DisplayName_Block_LandingGear</DisplayName><CubeSize>Large</CubeSize></Definition>" +
            "<Definition><Id><TypeId>LandingGear</TypeId><SubtypeId>SmallBlockLandingGear</SubtypeId></Id>" +
            "<DisplayName>DisplayName_Block_LandingGear</DisplayName><CubeSize>Small</CubeSize></Definition>" +
            "<Definition><Id><TypeId>LandingGear</TypeId><SubtypeId>LargeBlockLandingGearReskin</SubtypeId></Id>" +
            "<DisplayName>DisplayName_Block_LandingGearReskin</DisplayName><CubeSize>Large</CubeSize><DLC>CoreSystems</DLC></Definition>" +
            "<Definition><Id><TypeId>LandingGear</TypeId><SubtypeId>SmallBlockLandingGearReskin</SubtypeId></Id>" +
            "<DisplayName>DisplayName_Block_LandingGearReskin</DisplayName><CubeSize>Small</CubeSize><DLC>CoreSystems</DLC></Definition>" +
            "<Definition><Id><TypeId>LandingGear</TypeId><SubtypeId>LargeBlockMagneticPlate</SubtypeId></Id>" +
            "<DisplayName>DisplayName_Block_MagneticPlate</DisplayName><CubeSize>Large</CubeSize></Definition>" +
            "<Definition><Id><TypeId>LandingGear</TypeId><SubtypeId>SmallBlockMagneticPlate</SubtypeId></Id>" +
            "<DisplayName>DisplayName_Block_MagneticPlate</DisplayName><CubeSize>Small</CubeSize></Definition>" +
            "<Definition><Id Type=\"MyObjectBuilder_MergeBlock\" Subtype=\"LargeShipMergeBlock\" />" +
            "<DisplayName>DisplayName_Block_MergeBlock</DisplayName><CubeSize>Large</CubeSize></Definition>" +
            "</CubeBlocks></Definitions>";

        const string GameTexts =
            "<root><data name=\"DisplayName_Block_LandingGear\" xml:space=\"preserve\"><value>Landing Gear</value></data>" +
            "<data name=\"DisplayName_Block_LandingGearReskin\" xml:space=\"preserve\"><value>Landing Gear Type II</value></data></root>";

        const string ModBlocks =
            "<Definitions><CubeBlocks>" +
            "<Definition><Id><TypeId>LandingGear</TypeId><SubtypeId>PocketGear</SubtypeId></Id>" +
            "<DisplayName>Pocket Gear</DisplayName><CubeSize>Large</CubeSize></Definition>" +
            "<Definition><Id><TypeId>LandingGear</TypeId><SubtypeId>ThumperGear</SubtypeId></Id>" +
            "<DisplayName>DisplayName_Thumper</DisplayName><CubeSize>Large</CubeSize></Definition>" +
            "<Definition><Id><TypeId>LandingGear</TypeId><SubtypeId>SpareGear</SubtypeId></Id>" +
            "<DisplayName>Spare Gear</DisplayName><CubeSize>Small</CubeSize></Definition>" +
            "</CubeBlocks></Definitions>";

        static GameData FakeGame()
        {
            GameData game = new GameData();
            game.AddGroups(SbcDocument.Parse(Game));
            game.Catalog.AddDefinitions(GameBlocks, "CubeBlocks.sbc");
            game.Catalog.AddTexts(GameTexts, "MyTexts.resx");
            return game;
        }

        static void TestRead()
        {
            SbcDocument doc = SbcDocument.Parse(Mod);
            Check(doc.Groups.Count == 1, "one group in the mod's file");
            Check(doc.HasSection, "the mod's file has a list of groups");
            SbcGroup g = doc.Find("LandingGearGroup");
            Check(g != null, "the group is found by its name");
            if (g == null) return;
            Same(List(g.Blocks), "LargeBlockLandingGear SmallBlockLandingGear LargeBlockMagneticPlate PocketGear ThumperGear", "the blocks in file order");
            Same(g.Blocks[0].Type, "LandingGear", "the type is kept without MyObjectBuilder_");
            Same(g.Icon, "Textures\\GUI\\Icons\\Cubes\\landing_gear.dds", "the icon");
            Same(g.DisplayName, "DisplayName_Block_LandingGear", "the display name");
            Same(g.Description, "Description_LandingGear", "the description");
            Same(doc.NewLine, "\r\n", "Windows line ends are noticed");
            Same(SbcDocument.Parse(Game).NewLine, "\n", "Unix line ends are noticed");
            Check(SbcDocument.Parse(Game).Groups.Count == 2, "two groups in the game's file");
            Check(doc.Find("landinggeargroup") == null, "group names are case sensitive, as in the game");
            Same(doc.WithBlocks(g, g.Blocks, g.LeftOut), Mod, "setting the same blocks changes nothing");
        }

        static void TestComments()
        {
            string text = Game.Replace("        <BlockVariantGroup>\n            <Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"MergeBlockGroup\" />",
                                       "        <!--<BlockVariantGroup>\n            <Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"MergeBlockGroup\" />")
                              .Replace("        </BlockVariantGroup>\n    </BlockVariantGroups>", "        </BlockVariantGroup>-->\n    </BlockVariantGroups>");
            SbcDocument doc = SbcDocument.Parse(text);
            Check(doc.Groups.Count == 1 && doc.Find("MergeBlockGroup") == null, "a group that is commented out is not read");

            string one = Game.Replace("                <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"SmallBlockMagneticPlate\" />",
                                      "                <!--<Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"SmallBlockMagneticPlate\" />-->");
            SbcGroup g = SbcDocument.Parse(one).Find("LandingGearGroup");
            Check(g != null && g.Blocks.Count == 5 && !g.Blocks.Contains(Gear("SmallBlockMagneticPlate")), "a block that is commented out is not read");
        }

        static void TestForms()
        {
            string text =
                "<Definitions><BlockVariantGroups><BlockVariantGroup>" +
                "<Id><TypeId>BlockVariantGroup</TypeId><SubtypeId>Own &amp; Co</SubtypeId></Id>" +
                "<Blocks><Block><TypeId>LandingGear</TypeId><SubtypeId>A</SubtypeId></Block>" +
                "<Block Subtype='B' Type='LandingGear'/><Block Type=\"MyObjectBuilder_Gyro\" Subtype=\"\"></Block></Blocks>" +
                "</BlockVariantGroup></BlockVariantGroups></Definitions>";
            SbcDocument doc = SbcDocument.Parse(text);
            SbcGroup g = doc.Find("Own & Co");
            Check(g != null, "an id written as elements, with an escaped letter");
            if (g == null) return;
            Check(g.Blocks.Count == 3, "three blocks in three ways of writing");
            Check(g.Blocks[0].Equals(Gear("A")), "a block written as elements");
            Check(g.Blocks[1].Equals(Gear("B")), "a block with single quotes and the other order");
            Check(g.Blocks[2].Equals(B("Gyro", "")), "a block with an empty subtype");
            Check(B("MyObjectBuilder_LandingGear", "A").Equals(B("LandingGear", "A")), "the type compares the same with and without MyObjectBuilder_");
            Check(!B("LandingGear", "a").Equals(B("LandingGear", "A")), "subtypes are case sensitive");
            Same(B("LandingGear", "A").LongType, "MyObjectBuilder_LandingGear", "the type is written with MyObjectBuilder_");
            BlockId parsed;
            Check(BlockId.TryParse("LandingGear/A", out parsed) && parsed.Equals(Gear("A")), "Type/Subtype is read back");

            // Everything on one line: adding still gives a list that reads back.
            List<BlockId> more = new List<BlockId>(g.Blocks);
            more.Insert(1, Gear("New"));
            string changed = doc.WithBlocks(g, more, null);
            Same(SbcDocument.Check(changed, "Own & Co", more, null), null, "a one line file takes a new block");
        }

        static void TestAdd()
        {
            SbcDocument doc = SbcDocument.Parse(Mod);
            SbcGroup g = doc.Find("LandingGearGroup");
            SbcGroup theirs = SbcDocument.Parse(Game).Find("LandingGearGroup");
            List<BlockId> merged = GroupCompare.Merge(g.Blocks, theirs.Blocks, g.LeftOut);
            Same(List(merged), "LargeBlockLandingGear SmallBlockLandingGear LargeBlockLandingGearReskin SmallBlockLandingGearReskin LargeBlockMagneticPlate SmallBlockMagneticPlate PocketGear ThumperGear",
                "the game's new blocks go where the game has them");

            string changed = doc.WithBlocks(g, merged, null);
            string expected = Mod
                .Replace("Subtype=\"SmallBlockLandingGear\" />\r\n",
                         "Subtype=\"SmallBlockLandingGear\" />\r\n" +
                         "\t\t\t  <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"LargeBlockLandingGearReskin\" />\r\n" +
                         "\t\t\t  <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"SmallBlockLandingGearReskin\" />\r\n")
                .Replace("Subtype=\"LargeBlockMagneticPlate\" />\r\n",
                         "Subtype=\"LargeBlockMagneticPlate\" />\r\n" +
                         "\t\t\t  <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"SmallBlockMagneticPlate\" />\r\n");
            Same(changed, expected, "new lines take the indent of the old ones and nothing else changes");
            Same(SbcDocument.Check(changed, "LandingGearGroup", merged, null), null, "the changed file passes its check");
        }

        static void TestRemoveAndReorder()
        {
            SbcDocument doc = SbcDocument.Parse(Mod);
            SbcGroup g = doc.Find("LandingGearGroup");

            // Take out the block that has a comment in front of it: the comment stays.
            List<BlockId> fewer = new List<BlockId>(g.Blocks);
            fewer.Remove(Gear("PocketGear"));
            string changed = doc.WithBlocks(g, fewer, null);
            Check(changed.IndexOf("PocketGear", StringComparison.Ordinal) < 0, "a block that is taken out is gone from the file");
            Check(changed.IndexOf("<!-- the mod's own -->", StringComparison.Ordinal) >= 0, "a comment in front of it stays");
            Same(List(SbcDocument.Parse(changed).Find("LandingGearGroup").Blocks),
                "LargeBlockLandingGear SmallBlockLandingGear LargeBlockMagneticPlate ThumperGear", "the others stay in order");
            Same(SbcDocument.XmlProblem(changed), null, "still XML after taking a block out");

            List<BlockId> none = new List<BlockId>();
            string empty = doc.WithBlocks(g, none, null);
            Same(SbcDocument.Check(empty, "LandingGearGroup", none, null), null, "a group can be emptied");
            Check(empty.IndexOf("<!-- the mod's own -->", StringComparison.Ordinal) >= 0, "the comment stays in an emptied group");

            List<BlockId> turned = new List<BlockId>(g.Blocks);
            turned.Reverse();
            string reordered = doc.WithBlocks(g, turned, null);
            Same(SbcDocument.Check(reordered, "LandingGearGroup", turned, null), null, "a group can be put in another order");
            Check(reordered.Length == Mod.Length, "a new order adds and loses nothing");

            // The same block twice: both lines are kept.
            List<BlockId> twice = new List<BlockId>(g.Blocks);
            twice.Add(Gear("ThumperGear"));
            string doubled = doc.WithBlocks(g, twice, null);
            SbcDocument again = SbcDocument.Parse(doubled);
            Check(again.Find("LandingGearGroup").Blocks.Count == 6, "a block can be listed twice");
            Same(List(GroupCompare.Twice(again.Find("LandingGearGroup").Blocks)), "ThumperGear", "and is then reported as listed twice");
            Same(again.WithBlocks(again.Find("LandingGearGroup"), g.Blocks, null), Mod, "taking the second one out gives the first file back");
        }

        static void TestLeftOut()
        {
            SbcDocument doc = SbcDocument.Parse(Mod);
            SbcGroup g = doc.Find("LandingGearGroup");
            List<BlockId> left = new List<BlockId> { Gear("SmallBlockMagneticPlate"), Gear("LargeBlockLandingGearReskin") };
            string noted = doc.WithBlocks(g, g.Blocks, left);
            Check(noted.IndexOf("\t\t\t  <!-- Left out on purpose: LandingGear/SmallBlockMagneticPlate -->\r\n", StringComparison.Ordinal) > 0,
                "a block left out on purpose is noted as a comment on its own line");
            Same(SbcDocument.XmlProblem(noted), null, "still XML with the notes");

            SbcDocument again = SbcDocument.Parse(noted);
            SbcGroup g2 = again.Find("LandingGearGroup");
            Same(List(g2.LeftOut), "SmallBlockMagneticPlate LargeBlockLandingGearReskin", "the notes are read back");
            Same(List(g2.Blocks), List(g.Blocks), "the notes are not blocks");

            SbcGroup theirs = SbcDocument.Parse(Game).Find("LandingGearGroup");
            Same(List(GroupCompare.Missing(g2.Blocks, theirs.Blocks, g2.LeftOut)), "SmallBlockLandingGearReskin", "a noted block is not missing any more");

            Same(again.WithBlocks(g2, g2.Blocks, g2.LeftOut), noted, "saving the same again changes nothing");
            Same(again.WithBlocks(g2, g2.Blocks, new List<BlockId>()), Mod, "taking the notes away gives the first file back");
            Check(!SbcDocument.CanNoteLeftOut(B("LandingGear", "a--b")), "a name with -- cannot be put in a comment");
            Same(SbcDocument.Check(doc.WithBlocks(g, g.Blocks, new List<BlockId> { B("LandingGear", "a--b") }), "LandingGearGroup", g.Blocks,
                new List<BlockId> { B("LandingGear", "a--b") }), null, "and is then just not noted");
        }

        static void TestOddLists()
        {
            string open = "<Definitions>\n  <BlockVariantGroups>\n    <BlockVariantGroup>\n      <Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"G\" />\n";
            string close = "    </BlockVariantGroup>\n  </BlockVariantGroups>\n</Definitions>\n";
            List<BlockId> two = new List<BlockId> { Gear("A"), Gear("B") };

            foreach (string blocks in new[] { "      <Blocks />\n", "      <Blocks></Blocks>\n", "      <Blocks>\n      </Blocks>\n", "" })
            {
                SbcDocument doc = SbcDocument.Parse(open + blocks + close);
                SbcGroup g = doc.Find("G");
                Check(g != null && g.Blocks.Count == 0, "an empty group is read: " + Show(blocks));
                if (g == null) continue;
                string changed = doc.WithBlocks(g, two, null);
                Same(SbcDocument.Check(changed, "G", two, null), null, "blocks go into a group with " + Show(blocks));
                Same(changed, open + "      <Blocks>\n        <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"A\" />\n" +
                    "        <Block Type=\"MyObjectBuilder_LandingGear\" Subtype=\"B\" />\n      </Blocks>\n" + close,
                    "and the list is laid out like the rest of the file, from " + Show(blocks));
            }

            Same(SbcDocument.Check("<Definitions><BlockVariantGroups>", "G", two, null) == null ? "ok" : "refused", "refused", "a broken file is refused");
            Same(SbcDocument.Check(open + close, "Other", two, null) == null ? "ok" : "refused", "refused", "a file without the group is refused");
            Same(SbcDocument.Check(open + "<Blocks><Block Type=\"LandingGear\" Subtype=\"A\" /></Blocks>" + close, "G", two, null) == null ? "ok" : "refused",
                "refused", "a file with other blocks than asked for is refused");
            Same(SbcDocument.BlockLine(B("X", "a\"<&>b")), "<Block Type=\"MyObjectBuilder_X\" Subtype=\"a&quot;&lt;&amp;&gt;b\" />", "odd letters in a name are escaped");
        }

        static void TestEncodings()
        {
            foreach (Encoding e in new Encoding[] { new UTF8Encoding(false), new UTF8Encoding(true), new UnicodeEncoding(false, true), new UnicodeEncoding(true, true) })
            {
                string text = Mod.Replace("the mod's own", "die eigenen Bl\u00f6cke \u2713");
                byte[] mark = e.GetPreamble(), body = e.GetBytes(text);
                byte[] bytes = new byte[mark.Length + body.Length];
                Array.Copy(mark, bytes, mark.Length);
                Array.Copy(body, 0, bytes, mark.Length, body.Length);

                Encoding found;
                string read = SbcDocument.Decode(bytes, out found);
                Same(read, text, "text is read from " + e.WebName + (mark.Length > 0 ? " with a mark" : ""));
                SbcDocument doc = SbcDocument.Parse(read);
                doc.Encoding = found;
                Check(Equal(doc.Encode(read), bytes), "and written back as the same bytes, " + e.WebName + (mark.Length > 0 ? " with a mark" : ""));
            }

            // Not UTF-8 at all: every byte still comes back.
            byte[] odd = Encoding.Latin1.GetBytes(Mod.Replace("the mod's own", "Bl\u00f6cke"));
            Encoding latin;
            string oddText = SbcDocument.Decode(odd, out latin);
            SbcDocument oddDoc = SbcDocument.Parse(oddText);
            oddDoc.Encoding = latin;
            Check(Equal(oddDoc.Encode(oddText), odd), "a file that is not UTF-8 is written back byte for byte");
            Check(oddDoc.Groups.Count == 1, "and its group is read");
        }

        static bool Equal(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static void TestNewGroup()
        {
            List<BlockId> blocks = new List<BlockId> { B("MergeBlock", "LargeShipMergeBlock"), B("MergeBlock", "Mine") };

            SbcDocument doc = SbcDocument.Parse(Game);
            Same(doc.IndentUnit(), "    ", "the game's file is indented by four blanks");
            string changed = doc.WithNewGroup(SbcDocument.GroupLines("Own", null, "Own group", null, blocks));
            Same(SbcDocument.Check(changed, "Own", blocks, null), null, "a new group goes into a file with groups");
            Check(changed.EndsWith(
                "        <BlockVariantGroup>\n" +
                "            <Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"Own\" />\n" +
                "            <DisplayName>Own group</DisplayName>\n" +
                "            <Blocks>\n" +
                "                <Block Type=\"MyObjectBuilder_MergeBlock\" Subtype=\"LargeShipMergeBlock\" />\n" +
                "                <Block Type=\"MyObjectBuilder_MergeBlock\" Subtype=\"Mine\" />\n" +
                "            </Blocks>\n" +
                "        </BlockVariantGroup>\n" +
                "    </BlockVariantGroups>\n</Definitions>\n", StringComparison.Ordinal), "and is laid out like the groups before it");
            Check(SbcDocument.Parse(changed).Groups.Count == 3, "the old groups are still there");

            SbcDocument fresh = SbcDocument.Parse(SbcDocument.NewFileText());
            Check(fresh.HasSection && fresh.Groups.Count == 0, "a new file has an empty list");
            string first = fresh.WithNewGroup(SbcDocument.GroupLines("Own", "Icon.dds", "Name", "Text", blocks));
            Same(SbcDocument.Check(first, "Own", blocks, null), null, "a group goes into a new file");
            SbcGroup made = SbcDocument.Parse(first).Find("Own");
            Check(made != null && made.Icon == "Icon.dds" && made.DisplayName == "Name" && made.Description == "Text", "with its icon, name and description");

            foreach (string body in new[] { "<Definitions>\r\n  <CubeBlocks>\r\n  </CubeBlocks>\r\n</Definitions>\r\n",
                                            "<Definitions>\r\n  <BlockVariantGroups />\r\n</Definitions>\r\n",
                                            "<Definitions><CubeBlocks /></Definitions>" })
            {
                SbcDocument other = SbcDocument.Parse(body);
                string with = other.WithNewGroup(SbcDocument.GroupLines("Own", null, null, null, blocks));
                Same(SbcDocument.Check(with, "Own", blocks, null), null, "a group goes into " + Show(body));
            }
        }

        static void TestCompare()
        {
            List<BlockId> game = new List<BlockId> { Gear("A"), Gear("B"), Gear("C"), Gear("D") };
            Same(List(GroupCompare.Merge(new List<BlockId> { Gear("A"), Gear("X"), Gear("D") }, game, null)), "A B C X D",
                "missing blocks follow the block before them in the game's order");
            Same(List(GroupCompare.Merge(new List<BlockId> { Gear("X"), Gear("C") }, game, null)), "X A B C D",
                "with nothing before them they go in front of the next one, and what follows goes behind it");
            Same(List(GroupCompare.Merge(new List<BlockId> { Gear("X") }, game, null)), "A B C D X",
                "with none of the game's blocks they go to the start");
            Same(List(GroupCompare.Merge(new List<BlockId> { Gear("D"), Gear("A") }, game, null)), "D A B C",
                "the mod's own order of the game's blocks is kept");
            Same(List(GroupCompare.Merge(new List<BlockId> { Gear("A") }, game, new List<BlockId> { Gear("C") })), "A B D",
                "a block left out on purpose is not put back");
            Same(List(GroupCompare.Merge(game, game, null)), "A B C D", "a full group stays as it is");
            Check(GroupCompare.Missing(game, game, null).Count == 0, "and has nothing missing");
            Same(List(GroupCompare.Missing(new List<BlockId>(), new List<BlockId> { Gear("A"), Gear("A") }, null)), "A", "a block the game lists twice is missing once");
        }

        static void TestCatalog()
        {
            GameData game = FakeGame();
            Check(game.Catalog.Blocks.Count == 7, "seven block definitions read");
            BlockInfo info = game.Catalog.Get(Gear("LargeBlockLandingGearReskin"));
            Check(info != null && info.CubeSize == "Large" && info.Dlc == "CoreSystems", "size and DLC of a block");
            Same(BlockCatalog.NameOf(Gear("LargeBlockLandingGearReskin"), null, game.Catalog), "Landing Gear Type II", "a block's name comes from the texts");
            Same(BlockCatalog.NameOf(Gear("LargeBlockMagneticPlate"), null, game.Catalog), "DisplayName_Block_MagneticPlate", "a key without text is shown as it is");
            Check(game.Catalog.Has(B("MyObjectBuilder_MergeBlock", "LargeShipMergeBlock")), "an id written as attributes is read");
            Same(game.GroupOf[Gear("SmallBlockMagneticPlate")], "LandingGearGroup", "which group of the game a block is in");

            BlockCatalog bad = new BlockCatalog();
            bad.AddDefinitions("<Definitions><CubeBlocks><Definition>", "broken.sbc");
            Check(bad.Problems.Count == 1 && bad.Blocks.Count == 0, "a broken file is reported and skipped");

            // A mod's group of the same name replaces the game's, as the game does with the file it reads later.
            GameData both = FakeGame();
            both.AddGroups(SbcDocument.Parse(Mod));
            Check(both.Groups.Count == 2 && both.Find("LandingGearGroup").Blocks.Count == 5, "a later group of the same name replaces the earlier one");
            Check(!both.GroupOf.ContainsKey(Gear("SmallBlockMagneticPlate")), "and its dropped blocks are in no group");
        }

        static string TempMod(string name)
        {
            string root = Path.Combine(Path.GetTempPath(), "VariantGroupCheck-" + Guid.NewGuid().ToString("N"));
            string mod = Path.Combine(root, name);
            Directory.CreateDirectory(Path.Combine(mod, "Data", "CubeBlocks"));
            File.WriteAllText(Path.Combine(mod, "Data", "BlockVariantGroups.sbc"), Mod, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(mod, "Data", "CubeBlocks", "Gear.sbc"), ModBlocks);
            Directory.CreateDirectory(Path.Combine(mod, "Data", "Localization"));
            File.WriteAllText(Path.Combine(mod, "Data", "Localization", "MyTexts.resx"),
                "<root><data name=\"DisplayName_Thumper\"><value>Thumper Gear</value></data></root>");
            return mod;
        }

        static void TestSheet()
        {
            GameData game = FakeGame();
            string folder = TempMod("MoreGear");
            try
            {
                List<ModData> mods = ModData.Scan(Path.GetDirectoryName(folder));
                Check(mods.Count == 1 && mods[0].Name == "MoreGear", "a folder of mods is scanned");
                Check(ModData.Scan(folder).Count == 1, "a single mod's folder is scanned too");
                ModData mod = mods[0];
                Check(mod.Files.Count == 1 && mod.Groups().Count == 1, "the mod's file with groups is found");
                Check(mod.Catalog.Blocks.Count == 3, "the mod's own blocks are read");
                Same(BlockCatalog.NameOf(Gear("ThumperGear"), mod.Catalog, game.Catalog), "Thumper Gear", "a mod block's name comes from the mod's texts");
                Same(BlockCatalog.NameOf(Gear("PocketGear"), mod.Catalog, game.Catalog), "Pocket Gear", "or is the plain text of its definition");

                ModGroup mg = mod.Find("LandingGearGroup");
                GroupSheet sheet = GroupSheet.Build(mg.Group, game, mod);
                Check(sheet.ReplacesGameGroup, "the group replaces one of the game");
                Same(Rows(sheet),
                    "In:LargeBlockLandingGear In:SmallBlockLandingGear New:LargeBlockLandingGearReskin New:SmallBlockLandingGearReskin " +
                    "In:LargeBlockMagneticPlate New:SmallBlockMagneticPlate In:PocketGear In:ThumperGear Off:SpareGear",
                    "the list shows the group, the game's new blocks in their places and the mod's spare block");
                Check(sheet.NewCount == 3, "three new blocks");
                Check(sheet.Rows[2].Source == RowSource.Game && sheet.Rows[6].Source == RowSource.Mod, "where a block comes from");
                Check(!sheet.Changed(mg.Group), "nothing changed yet");
                Check(sheet.FirstTicked() == 0, "the first block is the one the game shows");

                sheet.SetTicked(2, true);
                sheet.LeaveOut(5);
                Same(Rows(sheet).Split(' ')[2] + " " + Rows(sheet).Split(' ')[5], "In:LargeBlockLandingGearReskin LeftOut:SmallBlockMagneticPlate", "a tick takes a block in, 'leave out' settles another");
                Check(sheet.NewCount == 1 && sheet.Changed(mg.Group), "one new block left, and the group has changes");
                sheet.SetTicked(0, false);
                Check(sheet.Rows[0].State == RowState.LeftOut, "a game block that loses its tick is left out on purpose");
                sheet.SetTicked(6, false);
                Check(sheet.Rows[6].State == RowState.Off, "a mod block that loses its tick is just out");
                sheet.LeaveOut(6);
                Check(sheet.Rows[6].State == RowState.Off, "'leave out' is only for the game's blocks");
                sheet.SetTicked(0, true);
                sheet.SetTicked(6, true);
                Check(sheet.AddAllNew() == 1 && sheet.NewCount == 0, "'add all new' takes the rest");
                Check(sheet.Move(7, 1) == 8 && sheet.Move(8, 1) == 8 && sheet.Move(0, -1) == 0, "rows move one place and stop at the ends");
                Same(List(sheet.Blocks()), "LargeBlockLandingGear SmallBlockLandingGear LargeBlockLandingGearReskin SmallBlockLandingGearReskin LargeBlockMagneticPlate PocketGear ThumperGear",
                    "the blocks to save are the ticked rows in order");
                Same(List(sheet.LeftOut()), "SmallBlockMagneticPlate", "the left out block to note");
                int at = sheet.Add(B("MergeBlock", "LargeShipMergeBlock"), game, mod);
                Check(sheet.Rows[at].State == RowState.In && sheet.Rows[at].OtherGroup == "MergeBlockGroup" && at == 9,
                    "another block goes behind the last block of the group and says which group of the game has it");
                Check(sheet.Add(Gear("SpareGear"), game, mod) == 7 && sheet.Rows[7].State == RowState.In, "adding a block that is on the list ticks it");

                // A group of the mod's own: nothing of the game's is offered.
                SbcGroup own = SbcDocument.Parse(Mod.Replace("LandingGearGroup", "OwnGroup")).Find("OwnGroup");
                GroupSheet ownSheet = GroupSheet.Build(own, game, mod);
                Check(!ownSheet.ReplacesGameGroup && ownSheet.NewCount == 0, "a group of the mod's own has nothing new from the game");

                List<Finding> findings = Checker.Findings(mods, game);
                Check(findings.Count == 1 && findings[0].Missing.Count == 3, "checking all mods finds the group and its three blocks");
            }
            finally
            {
                Directory.Delete(Path.GetDirectoryName(folder), true);
            }
        }

        /// <summary>A sheet with rows A to F: A, B, C and E are in the group, D is new from the game, F is a spare block.</summary>
        static GroupSheet Letters()
        {
            GroupSheet sheet = new GroupSheet();
            foreach (string name in new[] { "A", "B", "C", "D", "E", "F" })
            {
                SheetRow row = new SheetRow();
                row.Id = Gear(name);
                row.State = name == "D" ? RowState.New : name == "F" ? RowState.Off : RowState.In;
                sheet.Rows.Add(row);
            }
            return sheet;
        }

        static string Order(GroupSheet sheet)
        {
            StringBuilder sb = new StringBuilder();
            foreach (SheetRow row in sheet.Rows) sb.Append(row.Id.Subtype);
            return sb.ToString();
        }

        static string Places(List<int> rows)
        {
            StringBuilder sb = new StringBuilder();
            foreach (int i in rows) sb.Append(sb.Length > 0 ? "," : "").Append(i);
            return sb.ToString();
        }

        static void TestMoves()
        {
            GroupSheet s = Letters();
            Same(Places(s.MoveBy(new[] { 1, 2 }, 1)) + " " + Order(s), "2,3 ADBCEF", "two rows move down together");
            Same(Places(s.MoveBy(new[] { 3, 2 }, -1)) + " " + Order(s), "1,2 ABCDEF", "and up again, whatever order they were picked in");
            Same(Places(s.MoveBy(new[] { 0, 1 }, -1)) + " " + Order(s), "0,1 ABCDEF", "rows at the top stay there");
            Same(Places(s.MoveBy(new[] { 0, 2 }, -1)) + " " + Order(s), "0,1 ACBDEF", "a row behind a gap closes up to the one that cannot move");
            s = Letters();
            Same(Places(s.MoveBy(new[] { 1, 3 }, 1)) + " " + Order(s), "2,4 ACBEDF", "rows that are apart keep their distance");
            Same(Places(s.MoveBy(new[] { 4, 5 }, 1)) + " " + Order(s), "4,5 ACBEDF", "rows at the bottom stay there");
            Same(Places(s.MoveBy(new[] { 9, -1, 2, 2 }, 1)) + " " + Order(s), "3 ACEBDF", "numbers that are no row are skipped, a row named twice moves once");
            Check(s.CanMoveBy(new[] { 0, 1 }, 1) && !s.CanMoveBy(new[] { 0, 1 }, -1), "the top rows can go down but not up");
            Check(!s.CanMoveBy(new[] { 4, 5 }, 1) && s.CanMoveBy(new[] { 4, 5 }, -1), "the bottom rows can go up but not down");
            Check(s.CanMoveBy(new[] { 0, 2 }, -1) && !s.CanMoveBy(new int[0], 1), "a row behind a gap can go up, and nothing picked moves nothing");

            s = Letters();
            Same(Places(s.MoveTo(new[] { 1 }, 4)) + " " + Order(s), "3 ACDBEF", "a row dropped further down lands in front of the row it was dropped on");
            Same(Places(s.MoveTo(new[] { 3 }, 0)) + " " + Order(s), "0 BACDEF", "a row dropped at the top is first");
            Same(Places(s.MoveTo(new[] { 0 }, 6)) + " " + Order(s), "5 ACDEFB", "a row dropped behind the last row is last");
            s = Letters();
            Same(Places(s.MoveTo(new[] { 0, 2, 4 }, 3)) + " " + Order(s), "1,2,3 BACEDF", "rows from several places are dropped as one piece, in their order");
            s = Letters();
            Same(Places(s.MoveTo(new[] { 1, 2 }, 2)) + " " + Order(s), "1,2 ABCDEF", "a drop onto the picked rows changes nothing");
            Same(Places(s.MoveTo(new[] { 1, 2 }, 3)) + " " + Order(s), "1,2 ABCDEF", "nor does a drop right behind them");
            Same(Places(s.MoveTo(new[] { 2 }, 99)) + " " + Order(s), "5 ABDEFC", "a place past the end is the end");

            s = Letters();
            Same(Places(s.MoveToTop(new[] { 2, 4 })) + " " + Order(s), "0,1 CEABDF", "'move to top' puts the picked rows first");
            Check(s.FirstTicked() == 0 && s.Rows[0].Id.Equals(Gear("C")), "and the first of them is the block the game shows");
            s = Letters();
            Same(Places(s.MoveToBottom(new[] { 0 })) + " " + Order(s), "4 BCDEAF", "'move to bottom' puts a row behind the last ticked one, in front of the spare block");
            Same(List(s.Blocks()), "B C E A", "so it is last in the group");
            Same(Places(s.MoveToBottom(new[] { 4 })) + " " + Order(s), "4 BCDEAF", "the last block of the group stays where it is");
            Same(Places(s.MoveToBottom(new[] { 2 })) + " " + Order(s), "5 BCEAFD", "a row without a tick goes to the end of the list");
            s = Letters();
            Same(Places(s.MoveToBottom(new[] { 0, 1, 2, 4 })) + " " + Order(s), "0,1,2,3 ABCEDF", "with every ticked row picked they are gathered where the first one is");
        }

        static string Rows(GroupSheet sheet)
        {
            StringBuilder sb = new StringBuilder();
            foreach (SheetRow row in sheet.Rows) sb.Append(sb.Length > 0 ? " " : "").Append(row.State).Append(':').Append(row.Id.Subtype);
            return sb.ToString();
        }

        static BlockId Box(string subtype) { return new BlockId("CargoContainer", subtype); }

        static string BoxDef(string subtype, string name, string size, string pair)
        {
            return "<Definition><Id><TypeId>CargoContainer</TypeId><SubtypeId>" + subtype + "</SubtypeId></Id><DisplayName>" + name + "</DisplayName>"
                 + "<CubeSize>" + size + "</CubeSize>" + (pair != null ? "<BlockPairName>" + pair + "</BlockPairName>" : "") + "</Definition>";
        }

        static List<BlockId> Boxes(string names)
        {
            List<BlockId> list = new List<BlockId>();
            foreach (string n in names.Split(' ')) list.Add(Box(n));
            return list;
        }

        static string Subtypes(IEnumerable<BlockId> blocks)
        {
            List<string> names = new List<string>();
            foreach (BlockId id in blocks) names.Add(id.Subtype);
            return string.Join(" ", names.ToArray());
        }

        /// <summary>Which block the game shows for a group: its own reordering, followed step by step.</summary>
        static void TestGameOrder()
        {
            // A/a and B/b exist as a large and a small block. T is a large block only, as the game's cargo terminal.
            BlockCatalog game = new BlockCatalog();
            game.AddDefinitions("<Definitions><CubeBlocks>"
                + BoxDef("A", "Small Container", "Large", "PairA") + BoxDef("a", "Small Container", "Small", "PairA")
                + BoxDef("B", "Name_B", "Large", null) + BoxDef("b", "Name_B", "Small", null)
                + BoxDef("T", "Terminal", "Large", "PairT") + BoxDef("X", "Solo", "Large", null)
                + BoxDef("C", "Same Name", "Large", "PairC") + BoxDef("c", "Same Name", "Small", "PairOther")
                + "</CubeBlocks></Definitions>", "CubeBlocks.sbc");

            Same(game.Get(Box("B")).PairName, "Name_B", "a block without a pair name is paired by its display name as written");
            Dictionary<string, BlockId?[]> pairs = GameOrder.Pairs(game, null);
            Check(pairs["PairA"][0].Value.Equals(Box("A")) && pairs["PairA"][1].Value.Equals(Box("a")), "a pair is a large and a small block of one pair name");
            Check(pairs["PairT"][1] == null, "a block of one size is half a pair");

            GameOrderResult r = GameOrder.Of(Boxes("A a T B b"), game, null);
            Check(Subtypes(r.Order) == "A a T B b" && r.Key.Equals(Box("A")) && !r.Moved, "a list that starts with a pair stays as it is");

            r = GameOrder.Of(Boxes("T A a B"), game, null);
            Same(Subtypes(r.Order), "A a T B", "the game moves the first pair of both sizes in front of a block of one size");
            Check(r.Moved && r.Key.Equals(Box("A")) && r.First.Equals(Box("T")), "and shows the pair's large block, not the top of the list");

            r = GameOrder.Of(Boxes("T B A a b"), game, null);
            Same(Subtypes(r.Order), "B b T A a", "the pair that comes first in the list is the one moved");

            r = GameOrder.Of(Boxes("a A T"), game, null);
            Check(Subtypes(r.Order) == "a A T" && r.Key.Equals(Box("a")) && !r.Moved, "a pair at the top with its small block first stays so");

            r = GameOrder.Of(Boxes("a T A"), game, null);
            Check(Subtypes(r.Order) == "a A T" && r.Key.Equals(Box("a")), "the rest of a pair is moved up behind its first block");

            r = GameOrder.Of(Boxes("T a X"), game, null);
            Check(Subtypes(r.Order) == "a T X" && r.Key.Equals(Box("a")) && r.Moved, "half a pair in the list is moved too when its other half exists");

            r = GameOrder.Of(Boxes("T X"), game, null);
            Check(Subtypes(r.Order) == "T X" && r.Key.Equals(Box("T")) && !r.Moved, "without a pair of both sizes the first block is shown");

            r = GameOrder.Of(Boxes("T C c"), game, null);
            Check(r.Key.Equals(Box("T")), "blocks of one name with different pair names are no pair");

            r = GameOrder.Of(Boxes("Nowhere T X"), game, null);
            Check(Subtypes(r.Order) == "T X" && r.First.Equals(Box("T")), "a block without a definition is not in the game's list");
            Check(!GameOrder.Of(Boxes("Nowhere"), game, null).HasKey, "a group of unknown blocks shows nothing");

            // A mod's definition takes the place of the game's: here it breaks the pair A/a and makes T a pair.
            BlockCatalog mod = new BlockCatalog();
            mod.AddDefinitions("<Definitions><CubeBlocks>" + BoxDef("a", "Small Container", "Small", "Apart")
                + BoxDef("t", "Terminal", "Small", "PairT") + "</CubeBlocks></Definitions>", "Mod.sbc");
            r = GameOrder.Of(Boxes("X A a T"), game, mod);
            Same(Subtypes(r.Order), "T X A a", "a mod's blocks and changed blocks count for the pairs");

            // The editor's list: the note goes to the row the game shows.
            GameData fake = FakeGame();
            string folder = TempMod("MoreGear");
            try
            {
                ModData m = ModData.Load(folder);
                GroupSheet sheet = GroupSheet.Build(m.Find("LandingGearGroup").Group, fake, m);
                Check(sheet.KeyRow() == 0, "the row of the block the game shows");
                int pocket = -1;
                for (int i = 0; i < sheet.Rows.Count; i++) if (sheet.Rows[i].Id.Equals(Gear("PocketGear"))) pocket = i;
                sheet.MoveToTop(new[] { pocket });
                Check(sheet.FirstTicked() == 0 && sheet.Rows[0].Id.Equals(Gear("PocketGear")), "a block of one size moved to the top of the list");
                Check(sheet.KeyRow() == 1 && sheet.Rows[1].Id.Equals(Gear("LargeBlockLandingGear")) && sheet.InGame().Moved,
                    "is not the block the game shows: that stays the pair's large block");
                sheet.SetTicked(1, false);
                sheet.SetTicked(2, false);
                int plate = -1;
                for (int i = 0; i < sheet.Rows.Count; i++) if (sheet.Rows[i].Id.Equals(Gear("LargeBlockMagneticPlate"))) plate = i;
                Check(sheet.KeyRow() == plate, "without that pair the next block that exists in both sizes is shown, also when only one of the two is in the group");
                sheet.SetTicked(plate, false);
                Check(sheet.KeyRow() == 0, "without any such block the top block is shown");
            }
            finally
            {
                Directory.Delete(Path.GetDirectoryName(folder), true);
            }
        }

        /// <summary>Taking a group out of a file's text.</summary>
        static void TestRemove()
        {
            SbcDocument doc = SbcDocument.Parse(Game);
            SbcGroup gear = doc.Find("LandingGearGroup"), merge = doc.Find("MergeBlockGroup");
            string noMerge = doc.WithoutGroup(merge);
            int at = Game.IndexOf("        <BlockVariantGroup>\n            <Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"MergeBlockGroup\" />", StringComparison.Ordinal);
            int end = Game.IndexOf("    </BlockVariantGroups>", StringComparison.Ordinal);
            Same(noMerge, Game.Substring(0, at) + Game.Substring(end), "a group goes with its lines, the rest stays letter for letter");
            Same(doc.CheckRemoved(noMerge, merge), null, "and the file still reads well");
            SbcDocument left = SbcDocument.Parse(noMerge);
            Check(left.Groups.Count == 1 && left.Find("LandingGearGroup") != null, "the other group is still there");

            string none = left.WithoutGroup(left.Find("LandingGearGroup"));
            Check(SbcDocument.XmlProblem(none) == null && SbcDocument.Parse(none).Groups.Count == 0 && SbcDocument.Parse(none).HasSection,
                "the last group leaves an empty list of groups");
            Same(doc.WithNewGroup(SbcDocument.GroupLines("X", null, null, null, new List<BlockId>())).Length > 0 ? "ok" : "", "ok", "a group can be added to the game's layout");
            SbcDocument again = SbcDocument.Parse(SbcDocument.Parse(none).WithNewGroup(SbcDocument.GroupLines("Own", null, null, null, Boxes("A"))));
            Check(again.Groups.Count == 1 && again.Find("Own") != null, "and a new group can go into the emptied list");

            Check(doc.CheckRemoved(Game, gear) != null, "a text that still has the group is refused");
            Check(doc.CheckRemoved(none, gear) != null, "a text that lost another group too is refused");

            string oneLine = "<Definitions><BlockVariantGroups><!-- mine --><BlockVariantGroup><Id Type=\"BlockVariantGroup\" Subtype=\"One\" />"
                + "<Blocks><Block Type=\"CargoContainer\" Subtype=\"A\" /></Blocks></BlockVariantGroup><BlockVariantGroup>"
                + "<Id Type=\"BlockVariantGroup\" Subtype=\"Two\" /><Blocks><Block Type=\"CargoContainer\" Subtype=\"B\" /></Blocks>"
                + "</BlockVariantGroup></BlockVariantGroups></Definitions>";
            SbcDocument flat = SbcDocument.Parse(oneLine);
            string cut = flat.WithoutGroup(flat.Find("One"));
            Check(cut.StartsWith("<Definitions><BlockVariantGroups><!-- mine --><BlockVariantGroup><Id Type=\"BlockVariantGroup\" Subtype=\"Two\"", StringComparison.Ordinal)
                && flat.CheckRemoved(cut, flat.Find("One")) == null, "a group that shares its line with others goes alone");

            SbcDocument crlf = SbcDocument.Parse(Mod);
            string emptied = crlf.WithoutGroup(crlf.Find("LandingGearGroup"));
            Check(emptied.IndexOf("\n\n", StringComparison.Ordinal) < 0 && emptied.Replace("\r\n", "").IndexOf('\n') < 0 && SbcDocument.XmlProblem(emptied) == null,
                "Windows line ends stay whole");
        }

        static void TestSaver()
        {
            GameData game = FakeGame();
            string folder = TempMod("MoreGear");
            string root = Path.GetDirectoryName(folder);
            string backups = Path.Combine(root, "backups");
            string file = Path.Combine(folder, "Data", "BlockVariantGroups.sbc");
            DateTime now = new DateTime(2026, 12, 3, 19, 45, 12);
            try
            {
                ModData mod = ModData.Load(folder);
                ModGroup mg = mod.Find("LandingGearGroup");
                List<BlockId> merged = GroupCompare.Merge(mg.Group.Blocks, game.Find("LandingGearGroup").Blocks, null);

                Same(Saver.BackupPath(@"C:\B", @"C:\Mods\MoreGear", @"C:\Mods\MoreGear\Data\Sub\Groups.sbc", now).Replace('/', '\\'),
                    @"C:\B\MoreGear\20261203-194512 Data_Sub_Groups.sbc", "where a copy of a file goes");

                Same(Saver.SetBlocks(mg, mg.Group.Blocks, mg.Group.LeftOut, backups, now), null, "saving without a change is fine");
                Check(!Directory.Exists(backups), "and writes no copy");

                Same(Saver.SetBlocks(mg, merged, null, backups, now), null, "the merged group is saved");
                string copy = Path.Combine(backups, "MoreGear", "20261203-194512 Data_BlockVariantGroups.sbc");
                Check(File.Exists(copy) && File.ReadAllText(copy) == Mod, "the file as it was is copied outside the mod first");
                Check(Directory.GetFiles(Path.Combine(folder, "Data")).Length == 1, "no copy is left in the mod's Data folder");

                Check(Saver.SetBlocks(mg, mg.Group.Blocks, null, backups, now) != null, "a file that changed since it was read is not written over");

                mod.Reload();
                mg = mod.Find("LandingGearGroup");
                Check(SbcDocument.Same(mg.Group.Blocks, merged), "after a reload the mod has the merged group");
                Check(Checker.Findings(new[] { mod }, game).Count == 0, "and checking all mods finds nothing");

                Same(Saver.SetBlocks(mg, new List<BlockId>(mg.Group.Blocks) { Gear("SpareGear") }, null, backups, now), null, "a second save in the same second");
                Check(Directory.GetFiles(Path.Combine(backups, "MoreGear")).Length == 2, "keeps both copies");

                Check(Saver.AddGroup(mod, "LandingGearGroup", null, null, null, null, backups, now) != null, "a second group of the same name is refused");
                Check(Saver.AddGroup(mod, " ", null, null, null, null, backups, now) != null, "a group without a name is refused");
                SbcGroup merge = game.Find("MergeBlockGroup");
                Same(Saver.AddGroup(mod, merge.Subtype, merge.Icon, merge.DisplayName, merge.Description, merge.Blocks, backups, now), null, "a copy of a game's group is added");
                mod.Reload();
                Check(mod.Groups().Count == 2 && SbcDocument.Same(mod.Find("MergeBlockGroup").Group.Blocks, merge.Blocks), "and is read back with the game's blocks");
                Check(File.ReadAllText(file).IndexOf("\t  <BlockVariantGroup>\r\n\t\t  <Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"MergeBlockGroup\" />\r\n", StringComparison.Ordinal) > 0,
                    "laid out like the mod's own group");

                // Deleting a group again: the file as it was before the group was added.
                string withBoth = File.ReadAllText(file);
                int copies = Directory.GetFiles(Path.Combine(backups, "MoreGear")).Length;
                ModGroup stale = mod.Find("MergeBlockGroup");
                File.WriteAllText(file, withBoth + " ");
                Check(Saver.RemoveGroup(stale, backups, now) != null && File.ReadAllText(file) == withBoth + " ", "a group is not deleted from a file that changed since it was read");
                File.WriteAllText(file, withBoth);
                Same(Saver.RemoveGroup(stale, backups, now), null, "a group is deleted");
                Check(Directory.GetFiles(Path.Combine(backups, "MoreGear")).Length == copies + 1, "after a copy of the file was saved");
                mod.Reload();
                Check(mod.Groups().Count == 1 && mod.Find("MergeBlockGroup") == null && mod.Find("LandingGearGroup") != null, "and only that group is gone");
                Check(SbcDocument.Same(mod.Find("LandingGearGroup").Group.Blocks, new List<BlockId>(merged) { Gear("SpareGear") }), "the other group has its blocks as before");

                // A mod without any file of groups gets one.
                string bare = Path.Combine(root, "Bare");
                Directory.CreateDirectory(Path.Combine(bare, "Data"));
                ModData bareMod = ModData.Load(bare);
                Check(bareMod.Groups().Count == 0, "a mod without groups");
                Same(Saver.AddGroup(bareMod, "OwnGroup", null, null, null, new List<BlockId> { Gear("A") }, backups, now), null, "gets its first group");
                bareMod.Reload();
                Check(bareMod.Groups().Count == 1 && File.Exists(Path.Combine(bare, "Data", "BlockVariantGroups.sbc")), "in a new BlockVariantGroups.sbc");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        static void TestSettings()
        {
            Settings s = new Settings();
            s.GameContent = @"C:\Steam\steamapps\common\SpaceEngineers\Content";
            Check(s.AddModFolder(@"C:\Users\J\Development\SE Mods\"), "a mods folder is added");
            Check(!s.AddModFolder(@"c:\users\j\development\se mods"), "but not twice");
            s.AddModFolder(@"C:\Users\J\AppData\Roaming\SpaceEngineers\Mods");
            Settings back = Settings.Parse(s.Write());
            Check(back.GameContent == s.GameContent && back.ModFolders.Count == 2 && back.ModFolders[0] == @"C:\Users\J\Development\SE Mods",
                "settings are read back as written");
            Check(Settings.Parse("nonsense\n;Game=x\nGame=\n").GameContent == "", "odd lines in the settings file are skipped");

            string vdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\Games\"\n\t}\n}\n";
            List<string> libs = SteamFinder.Libraries(vdf);
            Check(libs.Count == 2 && libs[1] == @"D:\Games", "Steam's library folders are read");
            List<string> where = SteamFinder.Candidates(@"C:/Program Files (x86)/Steam", vdf);
            Check(where[1] == @"D:\Games\steamapps\common\SpaceEngineers\Content", "the game is looked for in each library");
            Check(where.IndexOf(@"C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Content") == where.LastIndexOf(@"C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Content"),
                "and no folder twice");
        }

        // ---------------------------------------------------------------- the real files

        static void Real(string content, string mods)
        {
            Check(GameData.LooksLikeContent(content), "the folder is the game's Content: " + content);
            GameData game = GameData.Load(content);
            foreach (string p in game.Problems) Console.WriteLine("  problem: " + p);
            Console.WriteLine("game: " + game.Groups.Count + " groups, " + game.Catalog.Blocks.Count + " blocks, " + game.Catalog.Texts.Count + " texts");
            Check(game.Groups.Count > 100, "more than a hundred groups in the game");

            string file = Folders.FileIn(Folders.Sub(content, "Data"), "BlockVariantGroups.sbc");
            SbcDocument doc = SbcDocument.Load(file);
            byte[] bytes = File.ReadAllBytes(file);
            Check(Equal(doc.Encode(doc.Text), bytes), "the game's file is written back byte for byte");
            int unknown = 0, same = 0, undone = 0;
            foreach (SbcGroup g in doc.Groups)
            {
                if (doc.WithBlocks(g, g.Blocks, g.LeftOut) == doc.Text) same++;
                foreach (BlockId id in g.Blocks) if (!game.Catalog.Has(id)) unknown++;

                // Take the second block out and merge it back in: the same list again.
                if (g.Blocks.Count < 2) { undone++; continue; }
                List<BlockId> fewer = new List<BlockId>(g.Blocks);
                fewer.RemoveAt(1);
                SbcDocument cut = SbcDocument.Parse(doc.WithBlocks(g, fewer, null));
                SbcGroup cutGroup = cut.Find(g.Subtype);
                List<BlockId> merged = GroupCompare.Merge(cutGroup.Blocks, g.Blocks, null);
                if (cut.WithBlocks(cutGroup, merged, null) == doc.Text) undone++;
            }
            Check(same == doc.Groups.Count, "every group of the game is left alone when nothing changes (" + same + " of " + doc.Groups.Count + ")");
            Check(undone == doc.Groups.Count, "taking a block out and merging it back gives the game's file again (" + undone + " of " + doc.Groups.Count + ")");
            Console.WriteLine("blocks in groups without a definition: " + unknown);

            // Deleting any one group leaves every other group as it was.
            int removed = 0;
            foreach (SbcGroup g in doc.Groups) if (doc.CheckRemoved(doc.WithoutGroup(g), g) == null) removed++;
            Check(removed == doc.Groups.Count, "every group of the game can be taken out alone (" + removed + " of " + doc.Groups.Count + ")");

            // The block the game shows for each of its groups.
            Dictionary<string, BlockId?[]> pairs = GameOrder.Pairs(game.Catalog, null);
            int moved = 0;
            foreach (SbcGroup g in doc.Groups)
            {
                GameOrderResult o = GameOrder.Of(g.Blocks, game.Catalog, null, pairs);
                if (o.HasKey && o.Moved)
                {
                    moved++;
                    Console.WriteLine("  " + g.Subtype + ": the list starts with " + o.First + ", the game shows " + o.Key);
                }
            }
            Console.WriteLine("groups whose first block is not the one the game shows: " + moved);
            SbcGroup cargo = doc.Find("ContainerGroup");
            if (cargo != null && cargo.Blocks.Contains(new BlockId("CargoContainer", "LargeBlockCargoTerminal")))
            {
                List<BlockId> terminalFirst = new List<BlockId>(cargo.Blocks);
                terminalFirst.Remove(new BlockId("CargoContainer", "LargeBlockCargoTerminal"));
                terminalFirst.Insert(0, new BlockId("CargoContainer", "LargeBlockCargoTerminal"));
                GameOrderResult o = GameOrder.Of(terminalFirst, game.Catalog, null, pairs);
                Check(o.Moved && o.Key.Equals(new BlockId("CargoContainer", "LargeBlockSmallContainer")),
                    "with the cargo terminal at the top the game still shows the small cargo container (Joel saw this in the game)");
            }

            if (mods == null) return;
            foreach (ModData mod in ModData.Scan(mods))
            {
                Console.WriteLine("mod " + mod.Name + ": " + mod.Groups().Count + " groups, " + mod.Catalog.Blocks.Count + " blocks");
                foreach (ModGroup mg in mod.Groups())
                {
                    GroupSheet sheet = GroupSheet.Build(mg.Group, game, mod);
                    Console.WriteLine("  " + mg.Group.Subtype + (sheet.ReplacesGameGroup ? " (replaces the game's)" : " (own)") + ", new from the game: " + sheet.NewCount);
                    foreach (SheetRow row in sheet.Rows)
                    {
                        Console.WriteLine("    " + (row.Ticked ? "[x] " : "[ ] ") + row.State.ToString().PadRight(8) + row.Source.ToString().PadRight(8)
                            + row.Id + "  \"" + BlockCatalog.NameOf(row.Id, mod.Catalog, game.Catalog) + "\"");
                    }
                    Check(mg.File.WithBlocks(mg.Group, mg.Group.Blocks, mg.Group.LeftOut) == mg.File.Text, "the mod's file is left alone when nothing changes");
                }
            }
        }
    }
}
