// Offline checks for the Progression Editor: reading research blocks and research groups
// out of definition files, changing them in the text, proposing what unlocks a block,
// saving.
//
//   dotnet run --project tools/ProgressionCheck
//   dotnet run --project tools/ProgressionCheck -- real <game Content folder> [<mod or mods folder>]
//
// The second form reads the game's real files (and mods) and tries every change on copies.
// Exit code 1 when a check fails.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ProgressionEditor.Core;
using VariantGroupEditor.Core;

namespace ProgressionCheck
{
    static class Program
    {
        static int failures;
        static int checks;

        static int Main(string[] args)
        {
            TestRead();
            TestForms();
            TestSetGroups();
            TestOddEntries();
            TestAddEntry();
            TestRemoveEntry();
            TestFreeNotes();
            TestMembers();
            TestAddAndRemoveGroup();
            TestEncodings();
            TestWorld();
            TestBrowse();
            TestSuggest();
            TestSheet();
            TestMemberSheet();
            TestChecker();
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

        static string Says(ResearchDocument doc) { return string.Join(" | ", doc.Says().ToArray()); }

        static string Join(IEnumerable<string> parts) { return string.Join(",", new List<string>(parts).ToArray()); }

        static string Ids(IEnumerable<BlockId> ids)
        {
            List<string> all = new List<string>();
            foreach (BlockId id in ids) all.Add(id.ToString());
            return string.Join(",", all.ToArray());
        }

        // A mod's research blocks the way such files are found: tabs, Windows line ends, a
        // comment with an entry in it, and entries for blocks the mod does not define.
        const string Blocks =
            "<?xml version=\"1.0\"?>\r\n" +
            "<Definitions xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n" +
            "\t<ResearchBlocks>\r\n" +
            "\t\t<!-- Power -->\r\n" +
            "\t\t<ResearchBlock xsi:type=\"ResearchBlock\">\r\n" +
            "\t\t\t<Id Type=\"MyObjectBuilder_BatteryBlock\" Subtype=\"ModBattery\" />\r\n" +
            "\t\t\t<UnlockedByGroups>\r\n" +
            "\t\t\t\t<GroupSubtype>22</GroupSubtype>\r\n" +
            "\t\t\t</UnlockedByGroups>\r\n" +
            "\t\t</ResearchBlock>\r\n" +
            "\t\t<!--<ResearchBlock xsi:type=\"ResearchBlock\">\r\n" +
            "\t\t\t<Id Type=\"MyObjectBuilder_Reactor\" Subtype=\"Old\" />\r\n" +
            "\t\t\t<UnlockedByGroups><GroupSubtype>3</GroupSubtype></UnlockedByGroups>\r\n" +
            "\t\t</ResearchBlock>-->\r\n" +
            "\t\t<ResearchBlock xsi:type=\"ResearchBlock\">\r\n" +
            "\t\t\t<Id Type=\"MyObjectBuilder_Reactor\" Subtype=\"ModReactor\" />\r\n" +
            "\t\t\t<UnlockedByGroups>\r\n" +
            "\t\t\t\t<GroupSubtype>22</GroupSubtype>\r\n" +
            "\t\t\t\t<!-- or solar -->\r\n" +
            "\t\t\t\t<GroupSubtype>27</GroupSubtype>\r\n" +
            "\t\t\t</UnlockedByGroups>\r\n" +
            "\t\t</ResearchBlock>\r\n" +
            "\t</ResearchBlocks>\r\n" +
            "</Definitions>\r\n";

        const string Groups =
            "<?xml version=\"1.0\"?>\n" +
            "<Definitions xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\n" +
            "  <ResearchGroups>\n" +
            "    <ResearchGroup xsi:type=\"ResearchGroup\">\n" +
            "      <Id Type=\"MyObjectBuilder_ResearchGroupDefinition\" Subtype=\"22\" />\n" +
            "      <Members>\n" +
            "        <BlockId Type=\"MyObjectBuilder_BatteryBlock\" Subtype=\"LargeBlockBatteryBlock\" />\n" +
            "        <!-- the mod's own -->\n" +
            "        <BlockId Type=\"MyObjectBuilder_BatteryBlock\" Subtype=\"ModBattery\" />\n" +
            "        <!-- Left out on purpose: BatteryBlock/SmallBlockBatteryBlock -->\n" +
            "      </Members>\n" +
            "    </ResearchGroup>\n" +
            "    <ResearchGroup xsi:type=\"ResearchGroup\">\n" +
            "      <Id Type=\"MyObjectBuilder_ResearchGroupDefinition\" Subtype=\"ModPower\" />\n" +
            "      <Members>\n" +
            "        <BlockId Type=\"MyObjectBuilder_Reactor\" Subtype=\"ModReactor\" />\n" +
            "      </Members>\n" +
            "    </ResearchGroup>\n" +
            "  </ResearchGroups>\n" +
            "</Definitions>\n";

        // ---------------------------------------------------------------- reading

        static void TestRead()
        {
            ResearchDocument doc = ResearchDocument.Parse(Blocks);
            Check(doc.HasBlockSection && !doc.HasGroupSection, "the file has research blocks and no research groups");
            Same(Says(doc), "block BatteryBlock/ModBattery = 22 | block Reactor/ModReactor = 22,27", "entries are read, the one in a comment is not");
            Same(doc.NewLine, "\r\n", "Windows line ends are seen");
            Check(doc.EntriesFor(B("Reactor", "ModReactor")).Count == 1 && doc.EntriesFor(B("Reactor", "Old")).Count == 0, "entries are found by block");

            ResearchDocument groups = ResearchDocument.Parse(Groups);
            Check(!groups.HasBlockSection && groups.HasGroupSection, "the file has research groups and no research blocks");
            Same(Says(groups),
                "group 22 = BatteryBlock/LargeBlockBatteryBlock,BatteryBlock/ModBattery ; left out BatteryBlock/SmallBlockBatteryBlock"
                + " | group ModPower = Reactor/ModReactor ; left out ", "groups are read with their members and what is left out");
            Same(groups.NewLine, "\n", "Unix line ends are seen");
            Check(groups.FindGroup("ModPower") != null && groups.FindGroup("modpower") == null, "group names are told apart by case");

            Check(ResearchDocument.Mentions(Blocks) && ResearchDocument.Mentions(Groups), "both files are worth reading");
            Check(!ResearchDocument.Mentions("<Definitions><CubeBlocks /></Definitions>"), "a file without research is not");

            // A block definition's own <ResearchGroup> (an old field: a name, not a group) is not a research group.
            ResearchDocument block = ResearchDocument.Parse("<Definitions><CubeBlocks><Definition><Id><TypeId>X</TypeId><SubtypeId>Y</SubtypeId></Id>"
                + "<ResearchGroup>Tier00Basics</ResearchGroup><ResearchCost>5</ResearchCost></Definition></CubeBlocks></Definitions>");
            Check(block.Groups.Count == 0 && block.Entries.Count == 0 && !block.HasGroupSection, "only what stands in the two lists is read");

            ResearchDocument twice = ResearchDocument.Parse("<Definitions><ResearchGroups>"
                + "<ResearchGroup><Id Subtype=\"A\" /><Members><BlockId Type=\"X\" Subtype=\"1\" /></Members></ResearchGroup>"
                + "<ResearchGroup><Id Subtype=\"A\" /><Members><BlockId Type=\"X\" Subtype=\"2\" /></Members></ResearchGroup>"
                + "</ResearchGroups></Definitions>");
            Same(Ids(twice.FindGroup("A").Members), "X/2", "of two groups of a name the last one counts, as in the game");
        }

        static void TestForms()
        {
            // Ids written with elements, no xsi:type, an empty subtype, an escaped name.
            ResearchDocument doc = ResearchDocument.Parse(
                "<Definitions>\n <ResearchBlocks>\n"
                + "  <ResearchBlock>\n   <Id>\n    <TypeId>GravityGenerator</TypeId>\n    <SubtypeId />\n   </Id>\n"
                + "   <UnlockedByGroups>\n    <GroupSubtype>26</GroupSubtype>\n   </UnlockedByGroups>\n  </ResearchBlock>\n"
                + "  <ResearchBlock>\n   <Id Type='MyObjectBuilder_CubeBlock' Subtype='A &amp; B' />\n"
                + "   <UnlockedByGroups>\n    <GroupSubtype> R&amp;D </GroupSubtype>\n   </UnlockedByGroups>\n  </ResearchBlock>\n"
                + "  <ResearchBlock>\n   <Id Type=\"Beacon\" Subtype=\"NoList\" />\n  </ResearchBlock>\n"
                + "  <ResearchBlock>\n   <Id Type=\"Beacon\" Subtype=\"EmptyList\" />\n   <UnlockedByGroups />\n  </ResearchBlock>\n"
                + " </ResearchBlocks>\n <ResearchGroups>\n"
                + "  <ResearchGroup>\n   <Id>\n    <TypeId>ResearchGroupDefinition</TypeId>\n    <SubtypeId>R&amp;D</SubtypeId>\n   </Id>\n"
                + "   <Members>\n    <BlockId>\n     <TypeId>MyObjectBuilder_GravityGenerator</TypeId>\n     <SubtypeId />\n    </BlockId>\n"
                + "    <BlockId Type=\"CubeBlock\" Subtype=\"A &amp; B\" />\n   </Members>\n  </ResearchGroup>\n"
                + " </ResearchGroups>\n</Definitions>\n");
            Same(Says(doc),
                "block Beacon/EmptyList =  | block Beacon/NoList =  | block CubeBlock/A & B = R&D | block GravityGenerator/ = 26"
                + " | group R&D = GravityGenerator/,CubeBlock/A & B ; left out ",
                "ids with elements, with single quotes, with an empty subtype and with escapes are read");

            // Changed and read again, the escapes are written back.
            ResearchEntry entry = doc.EntriesFor(B("Beacon", "NoList"))[0];
            ResearchDocument now = ResearchDocument.Parse(doc.WithGroups(entry, new[] { "R&D" }));
            Same(Join(now.EntriesFor(B("Beacon", "NoList"))[0].Groups), "R&D", "a group name with & survives being written");
            Check(now.Text.Contains("<GroupSubtype>R&amp;D</GroupSubtype>"), "and is escaped in the file");
            Check(SbcDocument.XmlProblem(now.Text) == null, "the result is valid XML");
        }

        // ---------------------------------------------------------------- an entry's groups

        static void TestSetGroups()
        {
            ResearchDocument doc = ResearchDocument.Parse(Blocks);
            ResearchEntry reactor = doc.EntriesFor(B("Reactor", "ModReactor"))[0];

            // One more group: the new line takes the indent of the old ones, the comment stays where it is.
            string more = doc.WithGroups(reactor, new[] { "22", "27", "3" });
            Same(more, Blocks.Replace(
                "\t\t\t\t<GroupSubtype>27</GroupSubtype>\r\n",
                "\t\t\t\t<GroupSubtype>27</GroupSubtype>\r\n\t\t\t\t<GroupSubtype>3</GroupSubtype>\r\n"), "a group is added at the end, nothing else changes");

            // A group less: its line goes, its comment is handed to the next.
            string less = doc.WithGroups(reactor, new[] { "27" });
            Same(less, Blocks.Replace(
                "\t\t\t\t<GroupSubtype>22</GroupSubtype>\r\n\t\t\t\t<!-- or solar -->",
                "\t\t\t\t<!-- or solar -->"), "a group is taken out, the comment of the other stays");

            // Another order keeps each line as it was written.
            string turned = doc.WithGroups(reactor, new[] { "27", "22" });
            Same(Join(ResearchDocument.Parse(turned).EntriesFor(B("Reactor", "ModReactor"))[0].Groups), "27,22", "the order can be changed");
            Check(turned.Contains("<!-- or solar -->"), "and the comment is still there");

            // The other entry is untouched by all of it.
            foreach (string text in new[] { more, less, turned })
            {
                Same(Join(ResearchDocument.Parse(text).EntriesFor(B("BatteryBlock", "ModBattery"))[0].Groups), "22", "the other entry is as it was");
                Check(SbcDocument.XmlProblem(text) == null, "valid XML");
                Check(text.Contains("Subtype=\"Old\""), "the entry in a comment is still in its comment");
            }

            // Same groups: the same text, to the letter.
            Same(doc.WithGroups(reactor, new[] { "22", "27" }), Blocks, "nothing to change gives the text back as it was");
        }

        static void TestOddEntries()
        {
            // An entry on one line, one without a list, one with <UnlockedByGroups />, blanks as indent.
            string text =
                "<Definitions>\n" +
                "  <ResearchBlocks>\n" +
                "    <ResearchBlock><Id Type=\"Beacon\" Subtype=\"OneLine\" /><UnlockedByGroups><GroupSubtype>4</GroupSubtype></UnlockedByGroups></ResearchBlock>\n" +
                "    <ResearchBlock>\n" +
                "      <Id Type=\"Beacon\" Subtype=\"NoList\" />\n" +
                "    </ResearchBlock>\n" +
                "    <ResearchBlock>\n" +
                "      <Id Type=\"Beacon\" Subtype=\"EmptyList\" />\n" +
                "      <UnlockedByGroups />\n" +
                "    </ResearchBlock>\n" +
                "  </ResearchBlocks>\n" +
                "</Definitions>\n";
            ResearchDocument doc = ResearchDocument.Parse(text);

            string a = doc.WithGroups(doc.EntriesFor(B("Beacon", "NoList"))[0], new[] { "4", "5" });
            Same(a, text.Replace(
                "      <Id Type=\"Beacon\" Subtype=\"NoList\" />\n",
                "      <Id Type=\"Beacon\" Subtype=\"NoList\" />\n      <UnlockedByGroups>\n        <GroupSubtype>4</GroupSubtype>\n        <GroupSubtype>5</GroupSubtype>\n      </UnlockedByGroups>\n"),
                "an entry without a list gets one, indented like its Id");

            string b = doc.WithGroups(doc.EntriesFor(B("Beacon", "EmptyList"))[0], new[] { "4" });
            Same(b, text.Replace(
                "      <UnlockedByGroups />\n",
                "      <UnlockedByGroups>\n        <GroupSubtype>4</GroupSubtype>\n      </UnlockedByGroups>\n"),
                "an empty list is opened up");

            string c = doc.WithGroups(doc.EntriesFor(B("Beacon", "OneLine"))[0], new[] { "4", "5" });
            ResearchDocument cDoc = ResearchDocument.Parse(c);
            Same(Join(cDoc.EntriesFor(B("Beacon", "OneLine"))[0].Groups), "4,5", "an entry written on one line can be changed");
            Check(SbcDocument.XmlProblem(c) == null, "and stays valid XML");
            Same(Says(cDoc).Replace("block Beacon/OneLine = 4,5", "block Beacon/OneLine = 4"), Says(doc), "and nothing else changes");

            string d = doc.WithGroups(doc.EntriesFor(B("Beacon", "OneLine"))[0], new string[0]);
            Same(Join(ResearchDocument.Parse(d).EntriesFor(B("Beacon", "OneLine"))[0].Groups), "", "all groups can be taken out");
            Check(SbcDocument.XmlProblem(d) == null, "valid XML");
        }

        // ---------------------------------------------------------------- entries

        static void TestAddEntry()
        {
            ResearchDocument doc = ResearchDocument.Parse(Blocks);
            string added = doc.WithEntry(B("Beacon", "ModBeacon"), new[] { "4", "5" });
            string entry =
                "\t\t<ResearchBlock xsi:type=\"ResearchBlock\">\r\n" +
                "\t\t\t<Id Type=\"MyObjectBuilder_Beacon\" Subtype=\"ModBeacon\" />\r\n" +
                "\t\t\t<UnlockedByGroups>\r\n" +
                "\t\t\t\t<GroupSubtype>4</GroupSubtype>\r\n" +
                "\t\t\t\t<GroupSubtype>5</GroupSubtype>\r\n" +
                "\t\t\t</UnlockedByGroups>\r\n" +
                "\t\t</ResearchBlock>\r\n";
            Same(added, Blocks.Replace("\t</ResearchBlocks>", entry + "\t</ResearchBlocks>"), "a new entry goes to the end of the list, indented like the others");

            // A file with other definitions and no research: the list is made in front of the end.
            string other = "<?xml version=\"1.0\"?>\n<Definitions>\n  <CubeBlocks>\n    <Definition />\n  </CubeBlocks>\n</Definitions>\n";
            string made = ResearchDocument.Parse(other).WithEntry(B("Beacon", "ModBeacon"), new[] { "4" });
            Same(made,
                "<?xml version=\"1.0\"?>\n<Definitions>\n  <CubeBlocks>\n    <Definition />\n  </CubeBlocks>\n"
                + "  <ResearchBlocks>\n    <ResearchBlock>\n      <Id Type=\"MyObjectBuilder_Beacon\" Subtype=\"ModBeacon\" />\n"
                + "      <UnlockedByGroups>\n        <GroupSubtype>4</GroupSubtype>\n      </UnlockedByGroups>\n    </ResearchBlock>\n"
                + "  </ResearchBlocks>\n</Definitions>\n",
                "a file without a list gets one, with the file's own indent, and no xsi:type where xsi is not declared");

            // <ResearchBlocks /> is opened up.
            string empty = "<Definitions xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\r\n\t<ResearchBlocks />\r\n</Definitions>\r\n";
            string opened = ResearchDocument.Parse(empty).WithEntry(B("Beacon", "ModBeacon"), new[] { "4" });
            Same(Says(ResearchDocument.Parse(opened)), "block Beacon/ModBeacon = 4", "an empty list written as one tag is opened up");
            Check(opened.Contains("\t<ResearchBlocks>\r\n\t\t<ResearchBlock xsi:type=\"ResearchBlock\">\r\n") && opened.Contains("\r\n\t</ResearchBlocks>\r\n"),
                "with its lines in place");

            // A file that is not there yet.
            ResearchDocument fresh = ResearchDocument.New("x.sbc");
            Check(!fresh.OnDisk && fresh.Entries.Count == 0, "a new file is empty and known as not on disk");
            string first = fresh.WithEntry(B("Beacon", "ModBeacon"), new[] { "4" });
            Check(SbcDocument.XmlProblem(first) == null, "the first entry of a new file gives valid XML");
            Same(Says(ResearchDocument.Parse(first)), "block Beacon/ModBeacon = 4", "and reads back");
            Check(first.StartsWith("<?xml version=\"1.0\"?>\r\n<Definitions "), "with the usual head");

            foreach (string text in new[] { added, made, opened, first }) Check(SbcDocument.XmlProblem(text) == null, "valid XML");

            // Two entries one after the other, as a save does it.
            ResearchDocument second = fresh.With(first);
            Same(Says(ResearchDocument.Parse(second.WithEntry(B("Beacon", "Two"), new[] { "5" }))),
                "block Beacon/ModBeacon = 4 | block Beacon/Two = 5", "a second entry follows the first");
        }

        static void TestRemoveEntry()
        {
            ResearchDocument doc = ResearchDocument.Parse(Blocks);
            string gone = doc.WithoutEntry(doc.EntriesFor(B("BatteryBlock", "ModBattery"))[0]);
            Same(Says(ResearchDocument.Parse(gone)), "block Reactor/ModReactor = 22,27", "an entry is taken out");
            Check(gone.Contains("\t\t<!-- Power -->\r\n\t\t<!--<ResearchBlock"), "its lines go as a whole, the comments around it stay");
            Check(SbcDocument.XmlProblem(gone) == null, "valid XML");

            string none = ResearchDocument.Parse(gone).WithoutEntry(ResearchDocument.Parse(gone).Entries[0]);
            ResearchDocument left = ResearchDocument.Parse(none);
            Check(left.Entries.Count == 0 && left.HasBlockSection, "the last entry can go, the list stays");
            Check(SbcDocument.XmlProblem(none) == null, "valid XML");
        }

        static void TestFreeNotes()
        {
            ResearchDocument doc = ResearchDocument.Parse(Blocks);
            string noted = doc.WithFreeNote(B("Beacon", "ModBeacon"));
            Same(noted, Blocks.Replace("\t</ResearchBlocks>", "\t\t<!-- Always available on purpose: Beacon/ModBeacon -->\r\n\t</ResearchBlocks>"),
                "the note is a comment at the end of the list");
            ResearchDocument now = ResearchDocument.Parse(noted);
            Same(Ids(now.Free), "Beacon/ModBeacon", "and is read back");
            Same(now.WithFreeNote(B("Beacon", "ModBeacon")), noted, "a second note for the same block changes nothing");
            Same(now.WithoutFreeNote(B("Beacon", "ModBeacon")), Blocks, "taking the note out gives the file as it was");
            Same(now.WithoutFreeNote(B("Beacon", "Other")), noted, "taking out a note that is not there changes nothing");

            // A mod without any research file: the note makes the list.
            ResearchDocument fresh = ResearchDocument.New("x.sbc");
            string first = fresh.WithFreeNote(B("Beacon", "ModBeacon"));
            Check(SbcDocument.XmlProblem(first) == null, "a note in a new file gives valid XML");
            Same(Says(ResearchDocument.Parse(first)), "free Beacon/ModBeacon", "and reads back");
            Check(ResearchDocument.Mentions(first), "and the file is found again by it");

            Check(!ResearchDocument.CanNote(B("Beacon", "a--b")), "a name with -- cannot be in a comment");
            Check(!ResearchDocument.CanNote(B("Beacon", "a b")), "a name with a blank would not read back");
            Check(!ResearchDocument.CanNote(B("Beacon", "")), "nor an empty one");
            Same(doc.WithFreeNote(B("Beacon", "a--b")), Blocks, "so no note is written for it");
        }

        // ---------------------------------------------------------------- groups

        static void TestMembers()
        {
            ResearchDocument doc = ResearchDocument.Parse(Groups);
            ResearchGroup g = doc.FindGroup("22");
            BlockId large = B("BatteryBlock", "LargeBlockBatteryBlock"), small = B("BatteryBlock", "SmallBlockBatteryBlock");
            BlockId own = B("BatteryBlock", "ModBattery"), warfare = B("BatteryBlock", "LargeBlockBatteryBlockWarfare2");

            // The left out block is taken in: its note goes, its line comes.
            string taken = doc.WithMembers(g, new[] { large, own, small }, new BlockId[0]);
            Same(taken, Groups.Replace(
                "        <!-- Left out on purpose: BatteryBlock/SmallBlockBatteryBlock -->\n",
                "        <BlockId Type=\"MyObjectBuilder_BatteryBlock\" Subtype=\"SmallBlockBatteryBlock\" />\n"),
                "a block left out is taken in: one line for the other");

            // A new block of the game is left out on purpose: a second note.
            string two = doc.WithMembers(g, new[] { large, own }, new[] { small, warfare });
            ResearchGroup g2 = ResearchDocument.Parse(two).FindGroup("22");
            Same(Ids(g2.LeftOut), "BatteryBlock/SmallBlockBatteryBlock,BatteryBlock/LargeBlockBatteryBlockWarfare2", "two blocks are left out");
            Same(Ids(g2.Members), "BatteryBlock/LargeBlockBatteryBlock,BatteryBlock/ModBattery", "the members are as they were");
            Check(two.Contains("        <!-- the mod's own -->\n        <BlockId Type=\"MyObjectBuilder_BatteryBlock\" Subtype=\"ModBattery\" />\n"), "the author's comment stays in front of its block");

            // A member goes: the comment in front of it is kept.
            string less = doc.WithMembers(g, new[] { large }, new[] { small });
            Same(Ids(ResearchDocument.Parse(less).FindGroup("22").Members), "BatteryBlock/LargeBlockBatteryBlock", "a member is taken out");
            Check(less.Contains("<!-- the mod's own -->"), "its comment stays");

            foreach (string text in new[] { taken, two, less })
            {
                Check(SbcDocument.XmlProblem(text) == null, "valid XML");
                Same(Ids(ResearchDocument.Parse(text).FindGroup("ModPower").Members), "Reactor/ModReactor", "the other group is as it was");
            }
            Same(doc.WithMembers(g, new[] { large, own }, new[] { small }), Groups, "nothing to change gives the text back as it was");
        }

        static void TestAddAndRemoveGroup()
        {
            ResearchDocument doc = ResearchDocument.Parse(Groups);
            string added = doc.WithGroup("ModTools", new[] { B("Drill", "ModDrill") });
            string group =
                "    <ResearchGroup xsi:type=\"ResearchGroup\">\n" +
                "      <Id Type=\"MyObjectBuilder_ResearchGroupDefinition\" Subtype=\"ModTools\" />\n" +
                "      <Members>\n" +
                "        <BlockId Type=\"MyObjectBuilder_Drill\" Subtype=\"ModDrill\" />\n" +
                "      </Members>\n" +
                "    </ResearchGroup>\n";
            Same(added, Groups.Replace("  </ResearchGroups>", group + "  </ResearchGroups>"), "a new group goes to the end of the list, indented like the others");

            // Into the file of research blocks: a second list.
            string both = ResearchDocument.Parse(Blocks).WithGroup("ModTools", new BlockId[0]);
            ResearchDocument bothDoc = ResearchDocument.Parse(both);
            Check(bothDoc.HasBlockSection && bothDoc.HasGroupSection && bothDoc.FindGroup("ModTools") != null, "a file of research blocks can take a list of groups");
            Check(SbcDocument.XmlProblem(both) == null, "valid XML");
            Check(both.Contains("\t</ResearchBlocks>\r\n\t<ResearchGroups>\r\n\t\t<ResearchGroup xsi:type=\"ResearchGroup\">\r\n"), "the list follows the other, with tabs");

            // An empty group can be filled afterwards.
            string filled = bothDoc.WithMembers(bothDoc.FindGroup("ModTools"), new[] { B("Drill", "ModDrill") }, null);
            Same(Ids(ResearchDocument.Parse(filled).FindGroup("ModTools").Members), "Drill/ModDrill", "an empty group is filled");
            Check(filled.Contains("\t\t\t<Members>\r\n\t\t\t\t<BlockId Type=\"MyObjectBuilder_Drill\" Subtype=\"ModDrill\" />\r\n\t\t\t</Members>\r\n"), "with its lines in place");

            string gone = doc.WithoutGroup(doc.FindGroup("22"));
            Same(Says(ResearchDocument.Parse(gone)), "group ModPower = Reactor/ModReactor ; left out ", "a group is taken out");
            Check(gone.Contains("  <ResearchGroups>\n    <ResearchGroup xsi:type=\"ResearchGroup\">\n      <Id Type=\"MyObjectBuilder_ResearchGroupDefinition\" Subtype=\"ModPower\" />"),
                "its lines go as a whole");
            Check(SbcDocument.XmlProblem(gone) == null && SbcDocument.XmlProblem(added) == null, "valid XML");
        }

        static void TestEncodings()
        {
            string folder = Path.Combine(Path.GetTempPath(), "ProgressionCheck-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Encoding[] all = { new UTF8Encoding(false), new UTF8Encoding(true), new UnicodeEncoding(false, true) };
                foreach (Encoding enc in all)
                {
                    string file = Path.Combine(folder, "a.sbc");
                    byte[] mark = enc.GetPreamble(), body = enc.GetBytes(Blocks.Replace("<!-- Power -->", "<!-- Énergie -->"));
                    byte[] bytes = new byte[mark.Length + body.Length];
                    Array.Copy(mark, bytes, mark.Length);
                    Array.Copy(body, 0, bytes, mark.Length, body.Length);
                    File.WriteAllBytes(file, bytes);
                    ResearchDocument doc = ResearchDocument.Load(file);
                    Check(doc.Entries.Count == 2, "a file in " + enc.WebName + (mark.Length > 0 ? " with a mark" : "") + " is read");
                    byte[] back = doc.Encode(doc.Text);
                    Check(Convert.ToBase64String(back) == Convert.ToBase64String(bytes), "and written back byte for byte");
                }
            }
            finally { Directory.Delete(folder, true); }
        }

        // ---------------------------------------------------------------- made-up game and mod

        static string Def(string type, string subtype, string name, string size, bool isPublic)
        {
            return "<Definition><Id><TypeId>" + type + "</TypeId><SubtypeId>" + subtype + "</SubtypeId></Id><DisplayName>" + name
                + "</DisplayName><CubeSize>" + size + "</CubeSize>" + (isPublic ? "" : "<Public>false</Public>") + "</Definition>";
        }

        static string Entry(string type, string subtype, params string[] groups)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<ResearchBlock><Id Type=\"MyObjectBuilder_" + type + "\" Subtype=\"" + subtype + "\" /><UnlockedByGroups>");
            foreach (string g in groups) sb.Append("<GroupSubtype>" + g + "</GroupSubtype>");
            return sb.Append("</UnlockedByGroups></ResearchBlock>").ToString();
        }

        static string Group(string subtype, params string[] members)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<ResearchGroup><Id Type=\"MyObjectBuilder_ResearchGroupDefinition\" Subtype=\"" + subtype + "\" /><Members>");
            foreach (string m in members)
            {
                string[] p = m.Split('/');
                sb.Append("<BlockId Type=\"MyObjectBuilder_" + p[0] + "\" Subtype=\"" + p[1] + "\" />");
            }
            return sb.Append("</Members></ResearchGroup>").ToString();
        }

        // A small game: an assembler unlocks batteries and beacons, a battery unlocks reactors.
        // Armor has no entries, like the game's.
        static GameData Game()
        {
            GameData game = new GameData();
            game.Catalog.AddDefinitions("<Definitions><CubeBlocks>"
                + Def("Assembler", "BasicAssembler", "Basic Assembler", "Large", true)
                + Def("BatteryBlock", "LargeBattery", "Battery", "Large", true)
                + Def("BatteryBlock", "SmallBattery", "Battery", "Small", true)
                + Def("BatteryBlock", "PrototypeBattery", "Prototype", "Large", false)
                + Def("Reactor", "LargeReactor", "Large Reactor", "Large", true)
                + Def("Reactor", "SmallReactor", "Small Reactor", "Large", true)
                + Def("Beacon", "LargeBeacon", "Beacon", "Large", true)
                + Def("Beacon", "SmallBeacon", "Beacon", "Small", true)
                + Def("Beacon", "OddBeacon", "Odd Beacon", "Large", true)
                + Def("CubeBlock", "LargeArmor", "Armor", "Large", true)
                + Def("CubeBlock", "SmallArmor", "Armor", "Small", true)
                + Def("CubeBlock", "Window", "Window", "Large", true)
                + "</CubeBlocks></Definitions>", "CubeBlocks.sbc");
            game.AddGroups(SbcDocument.Parse("<Definitions><BlockVariantGroups>"
                + "<BlockVariantGroup><Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"WindowGroup\" /><Blocks>"
                + "<Block Type=\"MyObjectBuilder_CubeBlock\" Subtype=\"Window\" /></Blocks></BlockVariantGroup>"
                + "</BlockVariantGroups></Definitions>"));
            return game;
        }

        static GameResearch Research()
        {
            GameResearch research = new GameResearch();
            research.Add(ResearchDocument.Parse("<Definitions><ResearchBlocks>"
                + Entry("BatteryBlock", "LargeBattery", "0")
                + Entry("BatteryBlock", "SmallBattery", "0")
                + Entry("BatteryBlock", "PrototypeBattery", "9")
                + Entry("Reactor", "LargeReactor", "22")
                + Entry("Reactor", "SmallReactor", "22")
                + Entry("Beacon", "LargeBeacon", "0")
                + Entry("Beacon", "SmallBeacon", "0")
                + Entry("Beacon", "OddBeacon", "22", "3")
                + Entry("CubeBlock", "Window", "0")
                + "</ResearchBlocks><ResearchGroups>"
                + Group("0", "Assembler/BasicAssembler")
                + Group("22", "BatteryBlock/LargeBattery", "BatteryBlock/SmallBattery", "BatteryBlock/Removed")
                + Group("3", "Reactor/LargeReactor", "Reactor/SmallReactor")
                + Group("9", "Gone/Gone")
                + "</ResearchGroups></Definitions>"));
            return research;
        }

        /// <summary>Writes a mod into a new folder and gives back the folder.</summary>
        static string MakeMod(string name, string blocks, string research, string variantGroups)
        {
            string root = Path.Combine(Path.GetTempPath(), "ProgressionCheck-" + Guid.NewGuid().ToString("N"));
            string mod = Path.Combine(root, name);
            Directory.CreateDirectory(Path.Combine(mod, "Data"));
            File.WriteAllText(Path.Combine(mod, "Data", "CubeBlocks.sbc"), "<Definitions><CubeBlocks>" + blocks + "</CubeBlocks></Definitions>");
            if (research != null) File.WriteAllText(Path.Combine(mod, "Data", "Research.sbc"), research);
            if (variantGroups != null) File.WriteAllText(Path.Combine(mod, "Data", "BlockVariantGroups.sbc"), variantGroups);
            return mod;
        }

        static void Delete(string modFolder)
        {
            try { Directory.Delete(Path.GetDirectoryName(modFolder), true); }
            catch (IOException) { }
        }

        const string ModBlocks = null;

        static string StandardMod()
        {
            return MakeMod("PowerMod",
                Def("BatteryBlock", "ModBattery", "Big Battery", "Large", true)
                + Def("Reactor", "ModReactor", "Mod Reactor", "Large", true)
                + Def("Beacon", "ModBeacon", "Mod Beacon", "Large", true)
                + Def("CubeBlock", "ModArmor", "Mod Armor", "Large", true)
                + Def("CubeBlock", "ModWindow", "Mod Window", "Large", true)
                + Def("Drill", "ModDrill", "Mod Drill", "Large", true)
                + Def("Reactor", "ModSecret", "Secret Reactor", "Large", false),
                "<?xml version=\"1.0\"?>\r\n<Definitions xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\r\n"
                + "\t<ResearchBlocks>\r\n"
                + "\t\t<ResearchBlock xsi:type=\"ResearchBlock\">\r\n"
                + "\t\t\t<Id Type=\"MyObjectBuilder_BatteryBlock\" Subtype=\"ModBattery\" />\r\n"
                + "\t\t\t<UnlockedByGroups>\r\n"
                + "\t\t\t\t<GroupSubtype>0</GroupSubtype>\r\n"
                + "\t\t\t</UnlockedByGroups>\r\n"
                + "\t\t</ResearchBlock>\r\n"
                + "\t\t<ResearchBlock xsi:type=\"ResearchBlock\">\r\n"
                + "\t\t\t<Id Type=\"MyObjectBuilder_Reactor\" Subtype=\"LargeReactor\" />\r\n"
                + "\t\t\t<UnlockedByGroups>\r\n"
                + "\t\t\t\t<GroupSubtype>ModPower</GroupSubtype>\r\n"
                + "\t\t\t</UnlockedByGroups>\r\n"
                + "\t\t</ResearchBlock>\r\n"
                + "\t</ResearchBlocks>\r\n"
                + "\t<ResearchGroups>\r\n"
                + "\t\t<ResearchGroup xsi:type=\"ResearchGroup\">\r\n"
                + "\t\t\t<Id Type=\"MyObjectBuilder_ResearchGroupDefinition\" Subtype=\"22\" />\r\n"
                + "\t\t\t<Members>\r\n"
                + "\t\t\t\t<BlockId Type=\"MyObjectBuilder_BatteryBlock\" Subtype=\"LargeBattery\" />\r\n"
                + "\t\t\t\t<BlockId Type=\"MyObjectBuilder_BatteryBlock\" Subtype=\"ModBattery\" />\r\n"
                + "\t\t\t</Members>\r\n"
                + "\t\t</ResearchGroup>\r\n"
                + "\t\t<ResearchGroup xsi:type=\"ResearchGroup\">\r\n"
                + "\t\t\t<Id Type=\"MyObjectBuilder_ResearchGroupDefinition\" Subtype=\"ModPower\" />\r\n"
                + "\t\t\t<Members>\r\n"
                + "\t\t\t\t<BlockId Type=\"MyObjectBuilder_BatteryBlock\" Subtype=\"ModBattery\" />\r\n"
                + "\t\t\t</Members>\r\n"
                + "\t\t</ResearchGroup>\r\n"
                + "\t</ResearchGroups>\r\n"
                + "</Definitions>\r\n",
                "<Definitions><BlockVariantGroups>"
                + "<BlockVariantGroup><Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"WindowGroup\" /><Blocks>"
                + "<Block Type=\"MyObjectBuilder_CubeBlock\" Subtype=\"Window\" /><Block Type=\"MyObjectBuilder_CubeBlock\" Subtype=\"ModWindow\" />"
                + "</Blocks></BlockVariantGroup></BlockVariantGroups></Definitions>");
        }

        // ---------------------------------------------------------------- looking things up

        static string Names(IEnumerable<LookRow> rows)
        {
            List<string> all = new List<string>();
            foreach (LookRow row in rows) all.Add(row.Id.Subtype);
            return string.Join(",", all.ToArray());
        }

        static string Parts(List<KindPart> parts)
        {
            List<string> all = new List<string>();
            foreach (KindPart part in parts)
            {
                all.Add(part.Blocks.Count + ":" + Join(part.Groups) + (part.StartOf.Count > 0 ? ":start " + Join(part.StartOf) : ""));
            }
            return string.Join(" | ", all.ToArray());
        }

        static void TestBrowse()
        {
            GameData game = Game();
            GameResearch research = Research();
            World world = new World(game, research, null);

            LookRow start = Browse.Row(world, B("Assembler", "BasicAssembler"));
            Same(start.UnlockedBy, Browse.StartBlock, "a block in a group and without entry is where the progression starts");
            Same(start.Unlocks, "Group 0 (5 blocks)", "and it says what building it unlocks");
            Same(start.From + "," + start.Size + "," + start.Name, "Game,Large,Basic Assembler", "a row has the block's name, size and where it is from");
            LookRow battery = Browse.Row(world, B("BatteryBlock", "LargeBattery"));
            Same(battery.UnlockedBy, "Group 0: Basic Assembler", "a block with an entry names the group by its blocks");
            Same(battery.Unlocks, "Group 22 (3 blocks)", "a block can be unlocked and unlock others");
            Same(Browse.Row(world, B("Beacon", "OddBeacon")).UnlockedBy, "Group 22: Battery or Group 3: Large Reactor, Small Reactor",
                "two groups are two ways to unlock");
            LookRow armor = Browse.Row(world, B("CubeBlock", "LargeArmor"));
            Same(armor.UnlockedBy + "|" + armor.Unlocks, Browse.Always + "|", "a block without entry that is in no group is plainly always available");
            Check(!Browse.Row(world, B("BatteryBlock", "PrototypeBattery")).Public, "a block players cannot build is marked");
            LookRow nobody = Browse.Row(world, B("BatteryBlock", "Removed"));
            Same(nobody.From + "|" + nobody.Name, "|", "a block nobody defines has no name and comes from nowhere");

            List<LookRow> all = Browse.Blocks(world);
            Check(all.Count == 12, "every block of the game is listed once (" + all.Count + ")");
            Same(Names(Browse.Members(world, "22")), "LargeBattery,SmallBattery,Removed", "a group's members, also one without a definition");
            Same(Names(Browse.Unlocked(world, "22")), "LargeReactor,SmallReactor,OddBeacon", "the blocks a group unlocks");
            Check(Browse.Members(world, "77").Count == 0 && Browse.Unlocked(world, "77").Count == 0, "a group nobody has shows nothing");

            Same(Names(Browse.Filter(all, "")), Names(all), "an empty filter keeps every row");
            Same(Names(Browse.Filter(all, "battery")), "LargeBattery,SmallBattery,PrototypeBattery",
                "a word finds blocks by name, type and subtype, and not the blocks a battery unlocks");
            Same(Names(Browse.Filter(all, "small BEACON")), "SmallBeacon", "every word has to be there, in any case");
            Same(Names(Browse.Filter(all, "group 22")), "LargeBattery,SmallBattery,LargeReactor,SmallReactor,OddBeacon",
                "\"group 22\" finds the group's own blocks and the blocks it unlocks");
            Same(Names(Browse.Filter(all, "Group 22 reactor")), "LargeReactor,SmallReactor", "a group and a word together");
            Same(Names(Browse.Filter(all, "group 2")), "", "a group is found by its whole name");
            Same(Names(Browse.Filter(all, "always")), "BasicAssembler,LargeArmor,SmallArmor", "\"always\" finds the blocks that need no unlocking");
            Same(Names(Browse.Filter(all, "starting")), "BasicAssembler", "and \"starting\" the ones the progression starts with");

            Same(Parts(Browse.Kind(world, "BatteryBlock")), "2:0", "blocks of a type with the same entry are one part, without the ones players cannot build");
            Same(Parts(Browse.Kind(world, "Beacon")), "2:0 | 1:22,3", "the most common answer comes first");
            Same(Parts(Browse.Kind(world, "CubeBlock")), "2: | 1:0", "blocks without progression are a part too");
            Same(Parts(Browse.Kind(world, "Assembler")), "1::start 0", "a starting block says which group it is in");
            Same(Browse.KindText(world, "Beacon"), "The game's 3 Beacon blocks: 2 need Group 0 (Beacon). 1 needs Group 22 or Group 3 (Odd Beacon).",
                "the line on a type says how many have what, with names");
            Same(Browse.KindText(world, "CubeBlock"), "The game's 3 CubeBlock blocks: 2 are always available (Armor). 1 needs Group 0 (Window).",
                "always available is said plainly");
            Same(Browse.KindText(world, "Assembler"),
                "The game's one Assembler block: 1 is always available as a starting block of Group 0 (Basic Assembler).",
                "a starting block is said to be one");
            Same(Browse.KindText(world, "Drill"), "The game has no Drill blocks that a player can build.", "a type the game does not have");

            // An entry that names only a group nobody has does not lock.
            GameResearch odd = Research();
            odd.Add(ResearchDocument.Parse("<Definitions><ResearchBlocks>" + Entry("CubeBlock", "LargeArmor", "77") + "</ResearchBlocks></Definitions>"));
            World oddWorld = new World(game, odd, null);
            Same(Browse.Row(oddWorld, B("CubeBlock", "LargeArmor")).UnlockedBy, Browse.Always + ": Group 77 does not exist: the game skips it",
                "an entry whose groups the game skips leaves the block always available, and the row says why");
            Same(Parts(Browse.Kind(oddWorld, "CubeBlock")), "2: | 1:0", "and it counts as always available");
            Same(Names(Browse.Filter(Browse.Blocks(oddWorld), "always armor")), "LargeArmor,SmallArmor", "and is found as such");

            string folder = StandardMod();
            try
            {
                ModResearch mod = ModResearch.Load(ModData.Load(folder));
                World with = new World(game, research, mod);
                Check(Browse.Blocks(with).Count == 19, "with a mod, its blocks follow the game's");
                LookRow own = Browse.Row(with, B("BatteryBlock", "ModBattery"));
                Same(own.From, "PowerMod", "a mod's block says which mod it is from");
                Same(own.Unlocks, "Group 22 (2 blocks), Group ModPower (1 block)", "a block in two groups names both");
                Same(Names(Browse.Members(with, "22")), "LargeBattery,ModBattery", "the mod's group stands in place of the game's");
                Same(Names(Browse.Unlocked(with, "22")), "SmallReactor,OddBeacon", "and the mod's entries in place of the game's");
                Same(Names(Browse.Filter(Browse.Blocks(with), "powermod reactor")), "ModReactor,ModSecret", "the mod's name finds its blocks");
                Same(Parts(Browse.Kind(with, "Reactor")), "2:22", "what the game's blocks of a type have is the game's own, whatever the mod says");
            }
            finally
            {
                Delete(folder);
            }
        }

        // ---------------------------------------------------------------- the game's view

        static void TestWorld()
        {
            GameData game = Game();
            GameResearch research = Research();
            string folder = StandardMod();
            try
            {
                ModResearch mod = ModResearch.Load(ModData.Load(folder));
                Check(!mod.ReadOnly, "a mod in any folder can be changed");
                Check(ModResearch.IsWorkshop(@"C:\Steam\steamapps\workshop\content\244850\123"), "a Workshop download is known by its path");
                Check(ModResearch.IsWorkshop("D:/Games/SteamApps/Workshop/content/244850/123"), "whatever the slashes and the case");
                Check(!ModResearch.IsWorkshop(@"C:\Users\J\AppData\Roaming\SpaceEngineers\Mods\Workshop Mods\X"), "a folder that only has the word is not one");
                Same(Join(mod.EntryOf(B("BatteryBlock", "ModBattery"))), "0", "the mod's entry is read");
                Check(mod.EntryOf(B("Reactor", "ModReactor")) == null, "no entry is no entry");
                Check(mod.FindGroup("22") != null && mod.FindGroup("3") == null, "the mod's groups are found by name");

                World world = new World(game, research, mod);
                Same(Ids(world.Members("22")), "BatteryBlock/LargeBattery,BatteryBlock/ModBattery", "the mod's group stands in place of the game's");
                Same(Ids(world.Members("3")), "Reactor/LargeReactor,Reactor/SmallReactor", "a group the mod does not have is the game's");
                Check(world.Members("77") == null, "a group nobody has is none");
                Same(Join(world.EntryOf(B("Reactor", "LargeReactor"))), "ModPower", "the mod's entry for a block of the game stands in place of the game's");
                Same(Join(world.EntryOf(B("Reactor", "SmallReactor"))), "22", "other blocks keep the game's entry");
                Same(Join(world.GroupList()), "0,22,3,9,ModPower", "the game's groups, then the mod's own");

                Same(world.GroupName("0"), "Basic Assembler", "a group of one block is called by it");
                Same(world.GroupName("22"), "Battery, Big Battery", "two names are both said");
                Same(world.GroupName("3"), "Large Reactor, Small Reactor", "two names of the game's group");
                Same(world.GroupLabel("0"), "Group 0: Basic Assembler", "the label has the name the files use, and the blocks");
                Same(world.GroupLabel("77"), "Group 77", "a group that does not exist has only that");
                World plain = new World(game, research, null);
                Same(plain.GroupName("22"), "Battery", "a name is said once, and a block without a definition is not named: it unlocks nothing");

                Check(world.GroupProblem("0") == null, "a group with a block that exists is fine");
                Check(world.GroupProblem("77").Contains("does not exist"), "a group that does not exist is said so");
                Check(world.GroupProblem("9").Contains("never"), "a group whose blocks do not exist locks for good");
                Check(world.Locks(new[] { "0" }) && !world.Locks(new[] { "77" }) && world.Locks(new[] { "77", "9" }), "what locks is what the game takes for it");

                Same(Join(world.Parents("22")), "0", "batteries come after the assembler");
                Same(Join(world.Parents("3")), "ModPower,22", "reactors after the mod's group and the batteries");
                Same(Join(world.Parents("0")), "", "the assembler is a root");
                Check(world.UnlockCount("0") == 6 && world.UnlockCount("22") == 2 && world.UnlockCount("ModPower") == 1,
                    "how many blocks a group unlocks, the mod's entries in place of the game's");

                StringBuilder tree = new StringBuilder();
                foreach (KeyValuePair<string, int> t in world.Tree()) tree.Append(t.Key).Append(':').Append(t.Value).Append(' ');
                Same(tree.ToString().Trim(), "0:0 22:1 3:2 ModPower:1 9:0", "the groups in the order of the progression tree");
            }
            finally { Delete(folder); }
        }

        static void TestSuggest()
        {
            GameData game = Game();
            GameResearch research = Research();

            Suggestion battery = Suggest.For(B("BatteryBlock", "ModBattery"), game, research, null);
            Same(Join(battery.Groups), "0", "a battery is unlocked like the game's batteries");
            Check(battery.Same == 2 && battery.Of == 2, "both of the game's public batteries agree: the one players cannot build is not counted");
            Same(battery.Like, "the game's BatteryBlock blocks", "and it says what it went by");

            Suggestion beacon = Suggest.For(B("Beacon", "ModBeacon"), game, research, null);
            Same(Join(beacon.Groups), "0", "most beacons decide");
            Check(beacon.Same == 2 && beacon.Of == 3 && beacon.Has, "two of three");

            Suggestion armor = Suggest.For(B("CubeBlock", "ModArmor"), game, research, null);
            Check(armor.Groups != null && armor.Groups.Length == 0 && !armor.Has, "most plain blocks have no entry: always available");
            Check(armor.Same == 2 && armor.Of == 3 && Join(armor.Locked) == "0" && armor.LockedSame == 1, "what the one that needs unlocking has is kept for a tick");
            Check(battery.Locked != null && Join(battery.Locked) == "0", "and for a kind that is proposed for it is the same");

            // The blocks the game's progression starts with are not what a mod's block is like:
            // the basic containers are free because building one unlocks the conveyors.
            GameData cargoGame = new GameData();
            cargoGame.Catalog.AddDefinitions("<Definitions><CubeBlocks>"
                + Def("CargoContainer", "Small", "Small Container", "Large", true)
                + Def("CargoContainer", "Medium", "Medium Container", "Large", true)
                + Def("CargoContainer", "Large", "Large Container", "Large", true)
                + Def("CargoContainer", "LockerA", "Locker", "Large", true)
                + Def("CargoContainer", "LockerB", "Lockers", "Large", true)
                + Def("LandingGear", "Gear", "Landing Gear", "Large", true)
                + Def("Gyro", "GyroA", "Gyroscope", "Large", true)
                + Def("Gyro", "GyroB", "Big Gyroscope", "Large", true)
                + "</CubeBlocks></Definitions>", "CubeBlocks.sbc");
            GameResearch cargoResearch = new GameResearch();
            cargoResearch.Add(ResearchDocument.Parse("<Definitions><ResearchBlocks>"
                + Entry("CargoContainer", "LockerA", "5") + Entry("CargoContainer", "LockerB", "5") + Entry("Gyro", "GyroB", "24")
                + "</ResearchBlocks><ResearchGroups>"
                + Group("24", "CargoContainer/Small", "CargoContainer/Medium", "CargoContainer/Large")
                + Group("14", "LandingGear/Gear") + Group("5", "CargoContainer/LockerA")
                + "</ResearchGroups></Definitions>"));
            Check(cargoResearch.IsStart(B("CargoContainer", "Small")) && !cargoResearch.IsStart(B("CargoContainer", "LockerA"))
                && !cargoResearch.IsStart(B("Gyro", "GyroA")), "a starting block is in a group and needs no unlocking");
            Suggestion cargo = Suggest.For(B("CargoContainer", "ModCargo"), cargoGame, cargoResearch, null);
            Check(Join(cargo.Groups) == "5" && cargo.Same == 2 && cargo.Of == 2, "three starting blocks do not outvote two that need unlocking");
            Suggestion gear = Suggest.For(B("LandingGear", "ModGear"), cargoGame, cargoResearch, null);
            Check(gear.Groups != null && gear.Groups.Length == 0 && gear.Of == 1 && gear.Locked == null, "a kind with starting blocks only is always available");
            Suggestion gyro = Suggest.For(B("Gyro", "ModGyro"), cargoGame, cargoResearch, null);
            Check(Join(gyro.Groups) == "24" && gyro.Same == 1 && gyro.Of == 2, "one for and one against: progression");

            Suggestion drill = Suggest.For(B("Drill", "ModDrill"), game, research, null);
            Check(drill.Groups == null && !drill.Has && drill.Of == 0, "no block of the kind in the game: nothing to go by");

            // The game's blocks of the block's variant group go first.
            Suggestion window = Suggest.For(B("CubeBlock", "ModWindow"), game, research, new[] { B("CubeBlock", "Window") });
            Same(Join(window.Groups), "0", "a block in a variant group with a block of the game is unlocked like that one");
            Same(window.Like, "the game's blocks in its variant group", "and it says so");

            // A block of the game is not compared with itself.
            Suggestion odd = Suggest.For(B("Beacon", "OddBeacon"), game, research, null);
            Check(odd.Of == 2 && Join(odd.Groups) == "0", "a block is not counted as its own kind");

            Check(Suggest.SameGroups(new[] { "a", "b" }, new[] { "a", "b" }) && !Suggest.SameGroups(new[] { "a", "b" }, new[] { "b", "a" })
                && !Suggest.SameGroups(null, new string[0]) && Suggest.SameGroups(null, null), "comparing groups");
        }

        // ---------------------------------------------------------------- a mod's page

        static int RowOf(ProgressionSheet sheet, string subtype)
        {
            for (int i = 0; i < sheet.Rows.Count; i++) if (sheet.Rows[i].Id.Subtype == subtype) return i;
            return -1;
        }

        static void TestSheet()
        {
            GameData game = Game();
            GameResearch research = Research();
            string folder = StandardMod();
            try
            {
                ModResearch mod = ModResearch.Load(ModData.Load(folder));
                ProgressionSheet sheet = ProgressionSheet.Build(mod, game, research);
                StringBuilder rows = new StringBuilder();
                foreach (BlockRow r in sheet.Rows) rows.Append(r.Id.Subtype).Append(':').Append(r.State).Append(' ');
                Same(rows.ToString().Trim(),
                    "ModBattery:Locked ModReactor:Suggested ModBeacon:Suggested ModArmor:Free ModWindow:Suggested ModDrill:Free ModSecret:Free LargeReactor:Locked",
                    "the mod's blocks in the mod's order, then the other blocks it has entries for");
                Check(sheet.SuggestedCount == 3 && sheet.LockedCount == 2 && !sheet.Changed, "counts, and nothing changed yet");

                int battery = RowOf(sheet, "ModBattery"), reactor = RowOf(sheet, "ModReactor"), beacon = RowOf(sheet, "ModBeacon");
                int armor = RowOf(sheet, "ModArmor"), window = RowOf(sheet, "ModWindow"), drill = RowOf(sheet, "ModDrill");
                int secret = RowOf(sheet, "ModSecret"), large = RowOf(sheet, "LargeReactor");

                Same(sheet.UnlockedBy(sheet.Rows[battery]), "Group 0: Basic Assembler", "what unlocks a block, by name");
                Same(sheet.Note(sheet.Rows[battery]), "", "a block with progression needs no note");
                Same(sheet.Note(sheet.Rows[reactor]), "No progression yet. Suggested like the game's Reactor blocks", "a proposal says what it goes by");
                Same(sheet.UnlockedBy(sheet.Rows[reactor]), "Suggested: Group 22: Battery, Big Battery", "and what it is");
                Same(sheet.Note(sheet.Rows[beacon]), "No progression yet. Suggested like 2 of 3 of the game's Beacon blocks", "and how many of the game's blocks agree, when not all do");
                Same(sheet.Note(sheet.Rows[window]), "No progression yet. Suggested like the game's blocks in its variant group", "the variant group goes first");
                Same(sheet.Note(sheet.Rows[armor]), "Always available, like 2 of 3 of the game's CubeBlock blocks", "armor is free like most of the game's");
                Same(sheet.Note(sheet.Rows[drill]), "Always available. The game has no Drill blocks to go by", "nothing to go by is said so");
                Same(sheet.Note(sheet.Rows[secret]), "Not public: players cannot build it", "a block players cannot build gets no proposal");
                Check(sheet.Rows[large].InGame && !sheet.Rows[large].InMod, "an entry for a block of the game is on the page");
                Same(sheet.UnlockedBy(sheet.Rows[large]), "Group ModPower: Big Battery", "with the mod's own group by name");

                // A tick takes the proposal.
                Check(sheet.Tick(reactor), "a tick on a proposed row works at once");
                Same(Join(sheet.Rows[reactor].Groups), "22", "and takes the proposal");
                Same(sheet.Note(sheet.Rows[reactor]), "New, like the game's Reactor blocks", "the note says it is new");
                Check(sheet.Changed, "the page is changed");

                // No proposal and nothing picked yet: the window has to ask.
                Check(!sheet.Tick(drill) && !sheet.Rows[drill].Ticked, "a tick on a row without a proposal asks first");
                sheet.Set(new[] { drill }, new[] { "3", "3", "22" });
                Same(Join(sheet.Rows[drill].Groups), "3,22", "picked groups are set, each once");
                Same(sheet.Note(sheet.Rows[drill]), "New", "new without a proposal");
                sheet.Untick(drill);
                Check(sheet.Tick(drill) && Join(sheet.Rows[drill].Groups) == "3,22", "the next tick without a proposal takes what was picked last");
                Check(sheet.Tick(armor) && Join(sheet.Rows[armor].Groups) == "0", "a tick on a kind that is mostly free takes what its blocks that need unlocking have");

                // Unticking a proposed row is a decision, noted in the mod.
                sheet.Untick(beacon);
                Check(sheet.Rows[beacon].Free && sheet.Rows[beacon].State == BlockState.OnPurpose, "no tick where one is proposed: on purpose");
                Same(sheet.Note(sheet.Rows[beacon]), "Always available on purpose", "and said so");
                sheet.Untick(armor);
                Check(!sheet.Rows[armor].Free && !sheet.Rows[armor].Changed, "no tick where none is proposed is just no entry");
                sheet.Untick(battery);
                Check(sheet.Rows[battery].Free && sheet.Rows[battery].Changed, "taking an entry away where the game's kind has one is on purpose too");

                List<BlockChange> changes = sheet.Changes();
                StringBuilder c = new StringBuilder();
                foreach (BlockChange ch in changes) c.Append(ch.Id.Subtype).Append('=').Append(Join(ch.Groups)).Append(ch.Free ? "free" : "").Append(' ');
                Same(c.ToString().Trim(), "ModBattery=free ModReactor=22 ModBeacon=free ModDrill=3,22", "what is to be saved");

                sheet.Reset(new[] { battery, reactor, beacon, drill });
                Check(!sheet.Changed, "undo gives the page as the files have it");

                List<int> used = sheet.UseSuggestions();
                Same(string.Join(",", used.ConvertAll(delegate(int i) { return sheet.Rows[i].Id.Subtype; }).ToArray()),
                    "ModReactor,ModBeacon,ModWindow", "\"Use suggestions\" ticks every proposed row");
                Check(sheet.SuggestedCount == 0 && sheet.LockedCount == 5, "none is left");

                // Problems are said in the note.
                sheet.Set(new[] { drill }, new[] { "77" });
                Check(sheet.Problem(sheet.Rows[drill]).Contains("does not exist"), "a group that does not exist is a problem");
                sheet.Set(new[] { drill }, new[] { "9" });
                Check(sheet.Note(sheet.Rows[drill]).Contains("never be unlocked"), "a group without real blocks too");
                sheet.Set(new[] { drill }, new string[0]);
                Check(!sheet.Rows[drill].Ticked, "no groups is no tick");

                Same(sheet.GroupsText(new[] { "0", "3" }), "Group 0: Basic Assembler  or  Group 3: Large Reactor, Small Reactor", "two groups: one or the other");
            }
            finally { Delete(folder); }

            // An entry for a block nobody defines, and an "on purpose" note from the file.
            string odd = MakeMod("Odd", Def("Beacon", "A", "A", "Large", true) + Def("Beacon", "B", "B", "Large", true),
                "<Definitions><ResearchBlocks>" + Entry("Beacon", "Ghost", "0") + "<!-- Always available on purpose: Beacon/B -->"
                + "</ResearchBlocks></Definitions>", null);
            try
            {
                ProgressionSheet sheet = ProgressionSheet.Build(ModResearch.Load(ModData.Load(odd)), Game(), Research());
                Check(sheet.Rows[RowOf(sheet, "B")].State == BlockState.OnPurpose && !sheet.Rows[RowOf(sheet, "B")].Changed, "the note in the file is read as the block's state");
                Check(sheet.SuggestedCount == 1, "so only the other block is proposed for");
                BlockRow ghost = sheet.Rows[RowOf(sheet, "Ghost")];
                Check(sheet.Note(ghost) == ProgressionSheet.NotHere && sheet.Problem(ghost) == null, "an entry for a block that is not the mod's or the game's is said so, and is no problem");
                Check(sheet.Tick(RowOf(sheet, "B")) && !sheet.Rows[RowOf(sheet, "B")].Free, "a tick takes the note away");
            }
            finally { Delete(odd); }
        }

        static void TestMemberSheet()
        {
            GameData game = Game();
            GameResearch research = Research();
            string folder = StandardMod();
            try
            {
                ModResearch mod = ModResearch.Load(ModData.Load(folder));
                ResearchGroup group = mod.FindGroup("22").Group;
                MemberSheet sheet = MemberSheet.Build(group, mod, game, research);
                StringBuilder rows = new StringBuilder();
                foreach (MemberRow r in sheet.Rows) rows.Append(r.Id.Subtype).Append(':').Append(r.State).Append(' ');
                Same(rows.ToString().Trim(),
                    "LargeBattery:In ModBattery:In SmallBattery:New Removed:New ModReactor:Off ModBeacon:Off ModArmor:Off ModWindow:Off ModDrill:Off ModSecret:Off",
                    "members, then what the game's group has more, then the mod's blocks that are in no group");
                Check(sheet.NewCount == 2 && !sheet.Changed(group), "two are new, nothing changed");

                sheet.SetTicked(2, false);
                Check(sheet.Rows[2].State == MemberState.LeftOut && sheet.Changed(group), "a new block without a tick is left out on purpose");
                Same(Ids(sheet.LeftOut()), "BatteryBlock/SmallBattery", "and is named for the note");
                sheet.SetTicked(2, true);
                Same(string.Join(",", sheet.AddAllNew().ConvertAll(delegate(int i) { return i.ToString(); }).ToArray()), "3", "\"Add all new\" ticks what is still new");
                Same(Ids(sheet.Members()), "BatteryBlock/LargeBattery,BatteryBlock/ModBattery,BatteryBlock/SmallBattery,BatteryBlock/Removed", "the members to save");
                sheet.SetTicked(4, true);
                Check(sheet.Rows[4].State == MemberState.In, "a block of the mod is ticked into the group");
                sheet.SetTicked(4, false);
                Check(sheet.Rows[4].State == MemberState.Off && sheet.LeftOut().Count == 0, "and out again, without a note");

                Check(sheet.Has(B("Reactor", "ModReactor")) && !sheet.Has(B("Assembler", "BasicAssembler")), "what is on the list is known");
                int added = sheet.Add(B("Assembler", "BasicAssembler"));
                Check(added == 4 && sheet.Rows[4].State == MemberState.In && sheet.Rows[4].InGame && sheet.Rows.Count == 11, "another block is put below the last member");
                Check(sheet.Add(B("Reactor", "ModReactor")) == 5 && sheet.Rows.Count == 11 && sheet.Rows[5].Ticked, "a block that is on the list is ticked where it is");

                World w = new World(game, research, mod);
                Same(Ids(w.Unlocked("22")), "Reactor/SmallReactor,Beacon/OddBeacon", "the blocks a group unlocks");
                Same(w.Names(w.Unlocked("0"), 3), "Big Battery, Battery, Beacon and 1 more", "names for a line of text, each once");

                MemberSheet own = MemberSheet.Build(mod.FindGroup("ModPower").Group, mod, game, research);
                Check(own.NewCount == 0 && own.Rows[0].State == MemberState.In, "a group of the mod's own has nothing new");
            }
            finally { Delete(folder); }
        }

        static void TestChecker()
        {
            GameData game = Game();
            GameResearch research = Research();
            string folder = StandardMod();
            try
            {
                ModResearch mod = ModResearch.Load(ModData.Load(folder));
                List<ResearchFinding> findings = ResearchChecker.Findings(new[] { mod }, game, research);
                Check(findings.Count == 2, "two findings: blocks without progression, and a group that lacks blocks");
                Check(findings[0].Group == null && Ids(findings[0].Blocks) == "Reactor/ModReactor,Beacon/ModBeacon,CubeBlock/ModWindow", "the blocks a proposal exists for");
                Check(findings[1].Group == "22" && Ids(findings[1].Blocks) == "BatteryBlock/SmallBattery,BatteryBlock/Removed", "the blocks the game's group has more");

                mod.ReadOnly = true;
                Check(ResearchChecker.Findings(new[] { mod }, game, research).Count == 0, "a Workshop mod is not reported: it cannot be changed");
            }
            finally { Delete(folder); }
        }

        // ---------------------------------------------------------------- saving

        static void TestSaver()
        {
            GameData game = Game();
            GameResearch research = Research();
            DateTime now = new DateTime(2026, 12, 4, 10, 30, 0);

            // A mod without any research file: the first save makes Data\ResearchBlocks.sbc.
            string bare = MakeMod("Bare", Def("Reactor", "R1", "R1", "Large", true) + Def("Beacon", "B1", "B1", "Large", true), null, null);
            string backups = Path.Combine(Path.GetDirectoryName(bare), "Backups");
            try
            {
                ModResearch mod = ModResearch.Load(ModData.Load(bare));
                ProgressionSheet sheet = ProgressionSheet.Build(mod, game, research);
                Check(sheet.SuggestedCount == 2, "both blocks get a proposal");
                sheet.Tick(RowOf(sheet, "R1"));
                sheet.Untick(RowOf(sheet, "B1"));
                string problem = ProgressionSaver.SaveBlocks(mod, sheet.Changes(), backups, now);
                Check(problem == null, "the first save works: " + problem);
                string file = Path.Combine(bare, "Data", "ResearchBlocks.sbc");
                Check(File.Exists(file), "it makes Data\\ResearchBlocks.sbc");
                Check(!Directory.Exists(backups), "a new file needs no backup");
                Same(File.ReadAllText(file),
                    "<?xml version=\"1.0\"?>\r\n"
                    + "<Definitions xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\r\n"
                    + "    <ResearchBlocks>\r\n"
                    + "        <ResearchBlock xsi:type=\"ResearchBlock\">\r\n"
                    + "            <Id Type=\"MyObjectBuilder_Reactor\" Subtype=\"R1\" />\r\n"
                    + "            <UnlockedByGroups>\r\n"
                    + "                <GroupSubtype>22</GroupSubtype>\r\n"
                    + "            </UnlockedByGroups>\r\n"
                    + "        </ResearchBlock>\r\n"
                    + "        <!-- Always available on purpose: Beacon/B1 -->\r\n"
                    + "    </ResearchBlocks>\r\n"
                    + "</Definitions>\r\n", "the new file as the game's own files look");

                mod.Reload();
                sheet = ProgressionSheet.Build(mod, game, research);
                Check(!sheet.Changed && sheet.SuggestedCount == 0 && sheet.LockedCount == 1, "read again, the page has what was saved");

                // The second save changes the file and keeps a copy of it as it was.
                string before = File.ReadAllText(file);
                sheet.Tick(RowOf(sheet, "B1"));
                sheet.Untick(RowOf(sheet, "R1"));
                problem = ProgressionSaver.SaveBlocks(mod, sheet.Changes(), backups, now);
                Check(problem == null, "the second save works: " + problem);
                string copy = Saver.BackupPath(backups, bare, file, now);
                Check(File.Exists(copy) && File.ReadAllText(copy) == before, "a copy of the file as it was is outside the mod");
                mod.Reload();
                Same(Join(mod.Files[0].Says()), "block Beacon/B1 = 0,free Reactor/R1", "the entry and the note have changed places");

                // A file changed behind the editor's back is not written over.
                File.WriteAllText(file, File.ReadAllText(file).Replace("B1", "B2"));
                sheet = ProgressionSheet.Build(mod, game, research);
                sheet.Set(new[] { RowOf(sheet, "B1") }, new[] { "3" });
                problem = ProgressionSaver.SaveBlocks(mod, sheet.Changes(), backups, now);
                Check(problem != null && problem.Contains("changed since it was read"), "a file changed meanwhile is refused: " + problem);
                Check(File.ReadAllText(file).Contains("B2"), "and left alone");

                // A Workshop mod is never written.
                mod.Reload();
                mod.ReadOnly = true;
                BlockChange change = new BlockChange();
                change.Id = B("Reactor", "R1");
                change.Groups = new[] { "22" };
                string was = File.ReadAllText(file);
                Check(ProgressionSaver.SaveBlocks(mod, new[] { change }, backups, now).Contains("Workshop"), "a Workshop mod is refused");
                Check(ProgressionSaver.AddGroup(mod, "X", null, backups, now).Contains("Workshop"), "also for a new group");
                Check(ProgressionSaver.SaveMembers(mod, "X", new BlockId[0], null, backups, now).Contains("Workshop"), "for members");
                Check(ProgressionSaver.RemoveGroup(mod, "X", backups, now).Contains("Workshop"), "and for deleting");
                Check(File.ReadAllText(file) == was, "nothing was written");
            }
            finally { Delete(bare); }

            // A mod with files of its own: entries change in place, new ones join the mod's list.
            string folder = StandardMod();
            backups = Path.Combine(Path.GetDirectoryName(folder), "Backups");
            try
            {
                ModResearch mod = ModResearch.Load(ModData.Load(folder));
                string file = Path.Combine(folder, "Data", "Research.sbc");
                string before = File.ReadAllText(file);
                ProgressionSheet sheet = ProgressionSheet.Build(mod, game, research);
                sheet.UseSuggestions();
                sheet.Set(new[] { RowOf(sheet, "ModBattery") }, new[] { "0", "3" });
                string problem = ProgressionSaver.SaveBlocks(mod, sheet.Changes(), backups, now);
                Check(problem == null, "saving into the mod's own file works: " + problem);
                Check(!File.Exists(Path.Combine(folder, "Data", "ResearchBlocks.sbc")), "no second file is made");
                string after = File.ReadAllText(file);
                Check(after.Contains("\t\t\t\t<GroupSubtype>0</GroupSubtype>\r\n\t\t\t\t<GroupSubtype>3</GroupSubtype>\r\n"), "the changed entry has its new group, with tabs");
                Check(after.Contains("\t\t<ResearchBlock xsi:type=\"ResearchBlock\">\r\n\t\t\t<Id Type=\"MyObjectBuilder_Beacon\" Subtype=\"ModBeacon\" />\r\n"), "new entries are written like the old");
                Check(after.EndsWith(before.Substring(before.IndexOf("\t<ResearchGroups>", StringComparison.Ordinal))), "the groups below are untouched, to the letter");
                mod.Reload();
                Check(ProgressionSheet.Build(mod, game, research).SuggestedCount == 0, "nothing is proposed any more");

                // Members of a group, with a block left out on purpose.
                MemberSheet members = MemberSheet.Build(mod.FindGroup("22").Group, mod, game, research);
                members.SetTicked(2, true);
                members.SetTicked(3, false);
                problem = ProgressionSaver.SaveMembers(mod, "22", members.Members(), members.LeftOut(), backups, now);
                Check(problem == null, "saving a group's members works: " + problem);
                mod.Reload();
                ResearchGroup g = mod.FindGroup("22").Group;
                Same(Ids(g.Members), "BatteryBlock/LargeBattery,BatteryBlock/ModBattery,BatteryBlock/SmallBattery", "the members are saved");
                Same(Ids(g.LeftOut), "BatteryBlock/Removed", "and the block left out");
                Check(ResearchChecker.Missing(g, research).Count == 0, "nothing is missing any more");
                Check(File.ReadAllText(file).Contains("\t\t\t\t<!-- Left out on purpose: BatteryBlock/Removed -->\r\n\t\t\t</Members>"), "the note is a comment in the list");

                // A new group, in the mod's file of groups.
                Check(ProgressionSaver.AddGroup(mod, "ModPower", null, backups, now).Contains("already"), "a name the mod has is refused");
                Check(ProgressionSaver.AddGroup(mod, "  ", null, backups, now).Contains("name"), "and an empty one");
                problem = ProgressionSaver.AddGroup(mod, "3", research.Groups["3"], backups, now);
                Check(problem == null, "copying a group of the game into the mod works: " + problem);
                mod.Reload();
                Same(Ids(mod.FindGroup("3").Group.Members), "Reactor/LargeReactor,Reactor/SmallReactor", "with the game's members");

                // Deleting a group.
                problem = ProgressionSaver.RemoveGroup(mod, "22", backups, now);
                Check(problem == null, "deleting a group works: " + problem);
                mod.Reload();
                Check(mod.FindGroup("22") == null && mod.FindGroup("ModPower") != null && mod.FindGroup("3") != null, "only that group is gone");
                Check(ProgressionSaver.RemoveGroup(mod, "22", backups, now).Contains("no research group"), "a group that is not there cannot be deleted");
                Check(SbcDocument.XmlProblem(File.ReadAllText(file)) == null, "the file is valid XML after all of it");

                // Every save kept the file as it was before it.
                string first = Saver.BackupPath(backups, folder, file, now);
                Check(File.Exists(first) && File.ReadAllText(first) == before, "the first copy is the file as it was at the start");
                Check(Directory.GetFiles(Path.GetDirectoryName(first)).Length == 4, "four saves, four copies");

                // A mod's groups go into a new file when the mod has entries only.
                string only = MakeMod("Only", Def("Reactor", "R1", "R1", "Large", true), null, null);
                try
                {
                    ModResearch m = ModResearch.Load(ModData.Load(only));
                    Check(ProgressionSaver.AddGroup(m, "Mine", new[] { B("Reactor", "R1") }, backups, now) == null, "a first group in a mod without research files");
                    Check(File.Exists(Path.Combine(only, "Data", "ResearchGroups.sbc")), "makes Data\\ResearchGroups.sbc");
                    m.Reload();
                    Same(Ids(m.FindGroup("Mine").Group.Members), "Reactor/R1", "and it reads back");
                }
                finally { Delete(only); }
            }
            finally { Delete(folder); }

            // Two entries for one block in two files: both are set alike, and both go together.
            string twice = MakeMod("Twice", Def("Reactor", "R1", "R1", "Large", true),
                "<Definitions>\n  <ResearchBlocks>\n    " + Entry("Reactor", "R1", "0") + "\n  </ResearchBlocks>\n</Definitions>\n", null);
            backups = Path.Combine(Path.GetDirectoryName(twice), "Backups");
            try
            {
                File.WriteAllText(Path.Combine(twice, "Data", "More.sbc"),
                    "<Definitions>\n  <ResearchBlocks>\n    " + Entry("Reactor", "R1", "3") + "\n  </ResearchBlocks>\n</Definitions>\n");
                ModResearch mod = ModResearch.Load(ModData.Load(twice));
                BlockChange change = new BlockChange();
                change.Id = B("Reactor", "R1");
                change.Groups = new[] { "22" };
                Check(ProgressionSaver.SaveBlocks(mod, new[] { change }, backups, now) == null, "a block with two entries is saved");
                mod.Reload();
                Same(Join(mod.Files[0].Says()) + " / " + Join(mod.Files[1].Says()), "block Reactor/R1 = 22 / block Reactor/R1 = 22", "both entries say the same now");
                change.Groups = new string[0];
                Check(ProgressionSaver.SaveBlocks(mod, new[] { change }, backups, now) == null, "and taken away");
                mod.Reload();
                Check(mod.EntryOf(B("Reactor", "R1")) == null && mod.Files.Count == 2, "both entries are gone, the files stay");
            }
            finally { Delete(twice); }
        }

        static void TestSettings()
        {
            EditorSettings s = EditorSettings.Parse("; Variant Group Editor\r\nGame=C:\\Game\\Content\r\nMods=C:\\Mods\\\r\nMods=c:\\mods\r\nMods=D:\\Other\r\n");
            Same(s.GameContent, "C:\\Game\\Content", "the game folder is read, also from the Variant Group Editor's file");
            Same(string.Join("|", s.ModFolders.ToArray()), "C:\\Mods|D:\\Other", "mod folders are read, each once");
            Same(EditorSettings.Parse(s.Write()).Write(), s.Write(), "written and read again, the settings are the same");
            Check(EditorSettings.BackupFolder.Contains("ProgressionEditor"), "backups have a folder of their own");
        }

        // ---------------------------------------------------------------- the real files

        static void Real(string content, string mods)
        {
            Check(GameData.LooksLikeContent(content), "the folder is the game's Content: " + content);
            GameData game = GameData.Load(content);
            GameResearch research = GameResearch.Load(content);
            Console.WriteLine("Game: " + game.Catalog.Blocks.Count + " blocks, " + research.Entries.Count + " research blocks, "
                + research.Groups.Count + " research groups");
            Check(research.Entries.Count > 500 && research.Groups.Count > 10, "the game's progression is read");

            // Every entry of the game names groups that exist.
            int bad = 0;
            World world = new World(game, research, null);
            foreach (BlockId id in research.EntryOrder)
            {
                foreach (string g in research.Entries[id]) if (!research.Groups.ContainsKey(g)) bad++;
            }
            Check(bad == 0, "every group the game's entries name exists (" + bad + " do not)");
            List<KeyValuePair<string, int>> tree = world.Tree();
            Check(tree.Count == research.Groups.Count, "every group is in the tree once");
            foreach (KeyValuePair<string, int> t in tree)
            {
                Console.WriteLine("  " + new string(' ', t.Value * 2) + world.GroupLabel(t.Key) + "   unlocks " + world.UnlockCount(t.Key));
            }

            // Looking things up: every block once, and "group N" finds a group's own blocks and the ones it unlocks.
            List<LookRow> rows = Browse.Blocks(world);
            Check(rows.Count == game.Catalog.InOrder.Count, "every block of the game is in the list to look things up");
            int wrong = 0;
            foreach (string g in research.GroupOrder)
            {
                HashSet<BlockId> expected = new HashSet<BlockId>();
                foreach (BlockId id in research.Groups[g]) if (game.Catalog.Has(id)) expected.Add(id);
                foreach (BlockId id in world.Unlocked(g)) if (game.Catalog.Has(id)) expected.Add(id);
                List<LookRow> found = Browse.Filter(rows, "group " + g);
                if (found.Count != expected.Count) wrong++;
                foreach (LookRow row in found) if (!expected.Contains(row.Id)) wrong++;
            }
            Check(wrong == 0, "\"group N\" finds each group's blocks and the blocks it unlocks, and no others (" + wrong + " differ)");
            HashSet<string> types = new HashSet<string>();
            int kinds = 0, publics = 0;
            foreach (BlockInfo info in game.Catalog.InOrder)
            {
                if (info.Public) publics++;
                if (!types.Add(info.Id.Type)) continue;
                foreach (KindPart part in Browse.Kind(world, info.Id.Type)) kinds += part.Blocks.Count;
            }
            Check(kinds == publics, "the parts of all types together are the blocks a player can build (" + kinds + " of " + publics + ")");
            Console.WriteLine("  " + Browse.KindText(world, "CargoContainer"));

            // How well the proposals fit the game's own blocks: each against the others of its kind.
            int same = 0, of = 0;
            foreach (BlockInfo info in game.Catalog.InOrder)
            {
                if (!info.Public) continue;
                string[] has;
                if (!research.Entries.TryGetValue(info.Id, out has)) has = new string[0];
                Suggestion s = Suggest.For(info.Id, game, research, null);
                if (s.Groups == null) continue;
                of++;
                if (Sorted(s.Groups) == Sorted(has)) same++;
            }
            Console.WriteLine("Proposals for the game's own blocks: " + same + " of " + of + " are what the game has");
            Check(same * 2 > of, "the proposal is what the game has for most of its own blocks");

            // The game's own files: every entry changed and changed back.
            string data = Folders.Sub(content, "Data");
            foreach (string name in new[] { "ResearchBlocks.sbc", "ResearchGroups.sbc" })
            {
                string file = Folders.FileIn(data, name);
                if (file == null) continue;
                TryFile(ResearchDocument.Load(file));
            }

            if (mods == null) return;
            foreach (ModData mod in ModData.Scan(mods))
            {
                ModResearch mr = ModResearch.Load(mod);
                ProgressionSheet sheet = ProgressionSheet.Build(mr, game, research);
                int authorSame = 0, authorOf = 0;
                foreach (BlockRow row in sheet.Rows)
                {
                    if (!row.InMod || !row.Ticked || row.Suggestion.Groups == null) continue;
                    authorOf++;
                    if (Sorted(row.Suggestion.Groups) == Sorted(row.Groups)) authorSame++;
                }
                Console.WriteLine(mod.Name + ": " + mod.Catalog.Blocks.Count + " blocks, " + mr.Files.Count + " research files, "
                    + sheet.LockedCount + " with progression, " + sheet.SuggestedCount + " proposed"
                    + (authorOf > 0 ? ", " + authorSame + " of " + authorOf + " of the author's entries are what would be proposed" : ""));
                foreach (string p in mr.Problems) Console.WriteLine("  " + p);
                foreach (ResearchDocument doc in mr.Files) TryFile(doc);
                foreach (ModGroupRef r in mr.Groups())
                {
                    List<BlockId> missing = ResearchChecker.Missing(r.Group, research);
                    if (missing.Count > 0) Console.WriteLine("  group " + r.Group.Subtype + " lacks " + missing.Count + " of the game's: " + Ids(missing));
                }

                // A whole save on a copy of the mod.
                string copy = Path.Combine(Path.GetTempPath(), "ProgressionCheck-" + Guid.NewGuid().ToString("N"));
                try
                {
                    CopyData(mod.Folder, Path.Combine(copy, mod.Name));
                    ModResearch c = ModResearch.Load(ModData.Load(Path.Combine(copy, mod.Name)));
                    ProgressionSheet s = ProgressionSheet.Build(c, game, research);
                    int proposed = s.UseSuggestions().Count;
                    string problem = ProgressionSaver.SaveBlocks(c, s.Changes(), Path.Combine(copy, "Backups"), DateTime.Now);
                    Check(problem == null, mod.Name + ": taking every proposal saves: " + problem);
                    c.Reload();
                    ProgressionSheet after = ProgressionSheet.Build(c, game, research);
                    Check(after.SuggestedCount == 0 && after.LockedCount == s.LockedCount && !after.Changed,
                        mod.Name + ": read again, " + proposed + " more blocks have progression and nothing is proposed");
                    foreach (ResearchDocument doc in c.Files) Check(SbcDocument.XmlProblem(doc.Text) == null, mod.Name + ": " + Path.GetFileName(doc.Path) + " is valid XML");
                    foreach (ModGroupRef r in c.Groups())
                    {
                        MemberSheet ms = MemberSheet.Build(r.Group, c, game, research);
                        if (ms.NewCount == 0) continue;
                        ms.AddAllNew();
                        problem = ProgressionSaver.SaveMembers(c, r.Group.Subtype, ms.Members(), ms.LeftOut(), Path.Combine(copy, "Backups"), DateTime.Now);
                        Check(problem == null, mod.Name + ": bringing group " + r.Group.Subtype + " up to date saves: " + problem);
                        c.Reload();
                    }
                    foreach (ModGroupRef r in c.Groups()) Check(ResearchChecker.Missing(r.Group, research).Count == 0, mod.Name + ": group " + r.Group.Subtype + " lacks nothing afterwards");
                }
                finally
                {
                    try { Directory.Delete(copy, true); } catch (IOException) { }
                }
            }
        }

        static string Sorted(string[] groups)
        {
            string[] copy = (string[])groups.Clone();
            Array.Sort(copy, StringComparer.Ordinal);
            return string.Join(",", copy);
        }

        static void CopyData(string from, string to)
        {
            string data = Folders.Sub(from, "Data");
            if (data == null) return;
            foreach (string file in Directory.GetFiles(data, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(to, "Data", file.Substring(data.Length).TrimStart('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target);
            }
        }

        /// <summary>Every entry and group of a real file: changed, and changed back, the text must be the same again.</summary>
        static void TryFile(ResearchDocument doc)
        {
            string name = Path.GetFileName(doc.Path);
            Check(SbcDocument.XmlProblem(doc.Text) == null, name + " is valid XML to begin with");
            int entries = 0, groups = 0;
            foreach (ResearchEntry e in doc.Entries)
            {
                List<string> more = new List<string>(e.Groups);
                more.Add("ZZ-check");
                string added = doc.WithGroups(e, more);
                ResearchDocument now = doc.With(added);
                List<ResearchEntry> same = now.EntriesFor(e.Id);
                ResearchEntry changed = null;
                foreach (ResearchEntry x in same) if (x.Groups.Contains("ZZ-check")) changed = x;
                bool ok = changed != null && SbcDocument.XmlProblem(added) == null && now.Entries.Count == doc.Entries.Count;
                if (ok)
                {
                    string back = now.WithGroups(changed, e.Groups);
                    ok = back == doc.Text;
                }
                if (!ok) Check(false, name + ": a group added to " + e.Id + " and taken out again gives the file as it was");
                entries++;
            }
            foreach (ResearchGroup g in doc.Groups)
            {
                List<BlockId> more = new List<BlockId>(g.Members);
                more.Add(B("CubeBlock", "ZZ-check"));
                string added = doc.WithMembers(g, more, g.LeftOut);
                ResearchDocument now = doc.With(added);
                ResearchGroup changed = null;
                foreach (ResearchGroup x in now.Groups) if (x.Members.Contains(B("CubeBlock", "ZZ-check"))) changed = x;
                bool ok = changed != null && SbcDocument.XmlProblem(added) == null && now.Groups.Count == doc.Groups.Count;
                if (ok)
                {
                    string back = now.WithMembers(changed, g.Members, g.LeftOut);
                    ok = back == doc.Text;
                }
                if (!ok) Check(false, name + ": a block added to group " + g.Subtype + " and taken out again gives the file as it was");
                groups++;
            }
            if (doc.Entries.Count > 0)
            {
                string added = doc.WithEntry(B("CubeBlock", "ZZ-check"), new[] { "0" });
                ResearchDocument now = doc.With(added);
                bool ok = now.EntriesFor(B("CubeBlock", "ZZ-check")).Count == 1 && SbcDocument.XmlProblem(added) == null
                    && now.WithoutEntry(now.EntriesFor(B("CubeBlock", "ZZ-check"))[0]) == doc.Text;
                Check(ok, name + ": an entry added and taken out again gives the file as it was");
                string noted = doc.WithFreeNote(B("CubeBlock", "ZZ-check"));
                Check(doc.With(noted).WithoutFreeNote(B("CubeBlock", "ZZ-check")) == doc.Text && SbcDocument.XmlProblem(noted) == null,
                    name + ": a note added and taken out again gives the file as it was");
            }
            if (doc.Groups.Count > 0)
            {
                string added = doc.WithGroup("ZZ-check", new[] { B("CubeBlock", "ZZ-check") });
                ResearchDocument now = doc.With(added);
                bool ok = now.FindGroup("ZZ-check") != null && SbcDocument.XmlProblem(added) == null
                    && now.WithoutGroup(now.FindGroup("ZZ-check")) == doc.Text;
                Check(ok, name + ": a group added and taken out again gives the file as it was");
            }
            Check(true, name);
            Console.WriteLine("  " + name + ": " + entries + " entries and " + groups + " groups changed and changed back");
        }
    }
}
