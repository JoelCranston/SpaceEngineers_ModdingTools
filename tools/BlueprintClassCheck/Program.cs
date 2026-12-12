// Offline checks for the Blueprint Class Editor: reading blueprint class entries out of
// definition files, changing them in the text, proposing a class, saving.
//
//   dotnet run --project tools/BlueprintClassCheck
//   dotnet run --project tools/BlueprintClassCheck -- real <game Content folder> [<mod or mods folder>]
//
// The second form reads the game's real files (and mods) and tries every change on copies.
// Exit code 1 when a check fails.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BlueprintClassEditor.Core;
using VariantGroupEditor.Core;

namespace BlueprintClassCheck
{
    static class Program
    {
        static int failures;
        static int checks;

        static int Main(string[] args)
        {
            TestMarkup();
            TestRead();
            TestForms();
            TestAddLine();
            TestRemoveAndChange();
            TestNotes();
            TestKeys();
            TestGame();
            TestSuggest();
            TestSheet();
            TestChecker();
            TestSaver();
            TestSaverOddFiles();
            TestWhereEntriesGo();
            TestBrowse();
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

        static string Says(ClassDocument doc) { return string.Join(" | ", doc.Says().ToArray()); }

        static string Join(IEnumerable<string> parts) { return string.Join(",", new List<string>(parts).ToArray()); }

        // A mod's file of entries the way such files are found: tabs, Windows line ends, a
        // comment, a blank line.
        const string Head = "<?xml version=\"1.0\" ?>\r\n<Definitions xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\r\n";
        const string Entries =
            Head
            + "\t<BlueprintClassEntries>\r\n"
            + "<!-- Large  -->\r\n"
            + "\t\t<Entry Class=\"LargeBlocks\" BlueprintSubtypeId=\"CargoContainer/BigBox\" />\r\n"
            + "\t\t<Entry Class=\"LargeBlocks\" BlueprintSubtypeId=\"Door/SideDoor\" />\r\n"
            + "\r\n"
            + "\t\t<Entry Class=\"SmallBlocks\" BlueprintSubtypeId=\"CargoContainer/SmallBox\" />\r\n"
            + "   </BlueprintClassEntries>\r\n"
            + "</Definitions>\r\n";

        // ---------------------------------------------------------------- reading

        static void TestMarkup()
        {
            string problem;
            string text = "<?xml version=\"1.0\"?>\n<A x=\"1\" y='two &amp; 2'>\n  <!-- note -->\n  <B>text &lt;here&gt;</B>\n  <C z=\"a>b\" />\n  <![CDATA[ <not a tag> ]]>\n</A>\n";
            Mark top = Markup.Read(text, out problem);
            Check(problem == null, "well formed text reads without a problem: " + problem);
            Mark a = top.Child("A");
            Check(a != null && a.Children.Count == 3, "A has a comment and two elements");
            Same(a.Value("x") + "|" + a.Value("y"), "1|two & 2", "attributes in both kinds of quotes, unescaped");
            Check(a.Children[0].IsComment && a.Children[0].Comment == " note ", "the comment's words");
            Same(a.ChildText("B", text), "text <here>", "an element's words, unescaped");
            Mark c = a.Child("C");
            Check(c.Empty && c.Value("z") == "a>b", "a pointed bracket inside an attribute does not end the tag");
            Same(text.Substring(c.Start, c.End - c.Start), "<C z=\"a>b\" />", "an element's place in the text");
            Same(text.Substring(a.InnerStart, 4), "\n  <", "where an element's inside starts");
            Same(text.Substring(a.InnerEnd, 4), "</A>", "where an element's inside ends");
            MarkAttribute z = c.Attribute("z");
            Same(text.Substring(z.ValueStart, z.Raw.Length), "a>b", "an attribute value's place in the text");

            Markup.Read("<A><B></A>", out problem);
            Check(problem != null && problem.Contains("</A>"), "a wrong closing tag is a problem: " + problem);
            Markup.Read("<A>\n<B>\n</B>\n", out problem);
            Check(problem != null && problem.Contains("<A>") && problem.Contains("line 1"), "an element left open is a problem: " + problem);
            Markup.Read("<A><!-- never closed </A>", out problem);
            Check(problem != null, "a comment left open is a problem");
            Markup.Read("<A b=c></A>", out problem);
            Check(problem != null, "an attribute without quotes is a problem");
            Mark mixed = Markup.Read("<A>one<!-- x -->two</A>", out problem).Child("A");
            Same(mixed.Text("<A>one<!-- x -->two</A>"), "onetwo", "comments are not part of an element's words");
        }

        static void TestRead()
        {
            ClassDocument doc = ClassDocument.Parse(Entries);
            Check(doc.Problem == null, "the file is well formed");
            Check(doc.Sections.Count == 1 && doc.Entries.Count == 3, "one list, three entries");
            Same(Says(doc), "entry LargeBlocks = CargoContainer/BigBox | entry LargeBlocks = Door/SideDoor | entry SmallBlocks = CargoContainer/SmallBox", "what the file says");
            Same(doc.NewLine, "\r\n", "Windows line ends are seen");
            EntryRef e = doc.Entries[1];
            Same(Entries.Substring(e.Start, e.End - e.Start), "<Entry Class=\"LargeBlocks\" BlueprintSubtypeId=\"Door/SideDoor\" />", "an entry's place in the text");
            Same(Entries.Substring(e.ClassStart, e.ClassLength), "LargeBlocks", "the place of an entry's class in the text");
            Same(doc.IndentUnit(), "\t", "the file's indent step");
            Check(doc.EntriesFor("Door/SideDoor").Count == 1 && doc.EntriesFor("Door/sidedoor").Count == 0, "names are compared letter for letter");
            Check(ClassDocument.Worth(Entries) && !ClassDocument.Worth("<Definitions><CubeBlocks /></Definitions>"), "a quick look tells which files to read");

            // An entry in a comment is not an entry.
            ClassDocument commented = ClassDocument.Parse(Head.Replace("\r\n", "\n") + "<BlueprintClassEntries>\n<!--<Entry Class=\"LargeBlocks\" BlueprintSubtypeId=\"PistonBase/LargePistonBase\" />\n-->\n<Entry Class=\"LargeBlocks\" BlueprintSubtypeId=\"A/B\" />\n</BlueprintClassEntries></Definitions>");
            Same(Says(commented), "entry LargeBlocks = A/B", "an entry inside a comment is not read");
            Same(commented.NewLine, "\n", "Unix line ends are seen");
        }

        static void TestForms()
        {
            string text = Head
                + "  <BlueprintClasses>\r\n"
                + "    <Class>\r\n      <Id>\r\n        <TypeId>BlueprintClassDefinition</TypeId>\r\n        <SubtypeId>LargeBlocks</SubtypeId>\r\n      </Id>\r\n"
                + "      <DisplayName>DisplayName_BlueprintClass_LargeBlocks</DisplayName>\r\n    </Class>\r\n"
                + "    <Class><Id Type=\"BlueprintClassDefinition\" Subtype=\"MyClass\" /><DisplayName>My tab</DisplayName></Class>\r\n"
                + "  </BlueprintClasses>\r\n"
                + "  <BlueprintClassEntries>\r\n"
                + "    <Entry Class=\"Components\" BlueprintSubtypeId=\"Gear &amp; Co\" />\r\n"
                + "    <Entry BlueprintSubtypeId='Typed' Class='Components' BlueprintTypeId=\"BlueprintDefinition\"></Entry>\r\n"
                + "    <Entry Class=\"Components\" BlueprintSubtypeId=\"SteelPlate\"><Enabled>false</Enabled></Entry>\r\n"
                + "  </BlueprintClassEntries>\r\n"
                + "  <Blueprints>\r\n"
                + "    <Blueprint>\r\n      <Id><TypeId>BlueprintDefinition</TypeId><SubtypeId>Gear &amp; Co</SubtypeId></Id>\r\n"
                + "      <DisplayName>Gear</DisplayName>\r\n"
                + "      <Prerequisites><Item Amount=\"1\" TypeId=\"Ingot\" SubtypeId=\"Iron\" /></Prerequisites>\r\n"
                + "      <Result Amount=\"1\" TypeId=\"MyObjectBuilder_Component\" SubtypeId=\"Gear\" />\r\n    </Blueprint>\r\n"
                + "    <Blueprint><Id><TypeId>BlueprintDefinition</TypeId><SubtypeId>Two</SubtypeId></Id>\r\n"
                + "      <Results><Item Amount=\"1\" TypeId=\"Ingot\" SubtypeId=\"Iron\" /><Item Amount=\"1\" TypeId=\"Ingot\" SubtypeId=\"Nickel\" /></Results><Public>false</Public></Blueprint>\r\n"
                + "  </Blueprints>\r\n"
                + "  <CubeBlocks>\r\n"
                + "    <Definition xsi:type=\"MyObjectBuilder_AssemblerDefinition\">\r\n      <Id><TypeId>Assembler</TypeId><SubtypeId>MyAssembler</SubtypeId></Id>\r\n"
                + "      <DisplayName>My Assembler</DisplayName>\r\n      <BlueprintClasses><Class>MyClass</Class><Class>Components</Class></BlueprintClasses>\r\n    </Definition>\r\n"
                + "    <Definition><Id><TypeId>CubeBlock</TypeId><SubtypeId>Plain</SubtypeId></Id></Definition>\r\n"
                + "  </CubeBlocks>\r\n"
                + "</Definitions>\r\n";
            ClassDocument doc = ClassDocument.Parse(text);
            Check(doc.Problem == null, "the file with everything is well formed: " + doc.Problem);
            Same(Says(doc), "entry Components = Gear & Co | entry Components = SteelPlate off | entry Components = Typed type BlueprintDefinition", "entries of every form");
            Check(doc.Classes.Count == 2 && doc.Classes[0].Subtype == "LargeBlocks" && doc.Classes[0].DisplayName == "DisplayName_BlueprintClass_LargeBlocks"
                && doc.Classes[1].Subtype == "MyClass" && doc.Classes[1].DisplayName == "My tab", "classes, with the id as elements and as attributes");
            Check(doc.Blueprints.Count == 2 && doc.Blueprints[0].Subtype == "Gear & Co" && doc.Blueprints[0].ResultType == "Component"
                && doc.Blueprints[0].ResultSubtype == "Gear" && doc.Blueprints[0].Public, "a blueprint with one result; the things it needs are not its result");
            Check(doc.Blueprints[1].ResultType == "Ingot" && doc.Blueprints[1].ResultSubtype == "Iron" && !doc.Blueprints[1].Public, "a blueprint with a list of results, not public");
            Check(doc.Producers.Count == 1 && doc.Producers[0].Id.ToString() == "Assembler/MyAssembler"
                && Join(doc.Producers[0].Classes) == "MyClass,Components" && doc.Producers[0].DisplayName == "My Assembler", "a block that makes things, with its classes");
            Check(doc.EntriesFor("SteelPlate").Count == 0, "an entry that is switched off puts nothing into a class");
        }

        // ---------------------------------------------------------------- changing the text

        static void TestAddLine()
        {
            ClassDocument doc = ClassDocument.Parse(Entries);
            string line = ClassDocument.EntryLine("LargeBlocks", "Door/New");
            Same(line, "<Entry Class=\"LargeBlocks\" BlueprintSubtypeId=\"Door/New\" />", "an entry's line");
            Same(ClassDocument.EntryLine("A", "x<&\">"), "<Entry Class=\"A\" BlueprintSubtypeId=\"x&lt;&amp;&quot;&gt;\" />", "odd letters are escaped");

            string end = doc.WithLine(line, null);
            Same(end, Entries.Replace("SmallBox\" />\r\n", "SmallBox\" />\r\n\t\t" + line + "\r\n"), "a new line goes behind the list's last entry, with its indent");
            Check(SbcDocument.XmlProblem(end) == null, "and the text is still XML");

            string after = doc.WithLine(line, doc.Entries[0]);
            Same(after, Entries.Replace("BigBox\" />\r\n", "BigBox\" />\r\n\t\t" + line + "\r\n"), "or behind a given entry");

            // An empty list, written three ways.
            string open = Head + "  <BlueprintClassEntries>\r\n  </BlueprintClassEntries>\r\n</Definitions>\r\n";
            Same(ClassDocument.Parse(open).WithLine(line, null),
                Head + "  <BlueprintClassEntries>\r\n    " + line + "\r\n  </BlueprintClassEntries>\r\n</Definitions>\r\n", "into an empty list");
            string self = Head + "\t<BlueprintClassEntries />\r\n</Definitions>\r\n";
            Same(ClassDocument.Parse(self).WithLine(line, null),
                Head + "\t<BlueprintClassEntries>\r\n\t\t" + line + "\r\n\t</BlueprintClassEntries>\r\n</Definitions>\r\n", "into a list that closes itself");
            string tight = Head + "  <BlueprintClassEntries></BlueprintClassEntries>\r\n</Definitions>\r\n";
            Same(ClassDocument.Parse(tight).WithLine(line, null),
                Head + "  <BlueprintClassEntries>\r\n    " + line + "\r\n  </BlueprintClassEntries>\r\n</Definitions>\r\n", "into a list on one line");

            // No list at all: one is made at the end of the file.
            string none = Head + "    <CubeBlocks>\r\n    </CubeBlocks>\r\n</Definitions>\r\n";
            string made = ClassDocument.Parse(none).WithLine(line, null);
            Same(made, Head + "    <CubeBlocks>\r\n    </CubeBlocks>\r\n    <BlueprintClassEntries>\r\n        " + line
                + "\r\n    </BlueprintClassEntries>\r\n</Definitions>\r\n", "a file without a list gets one, indented like the rest");
            Same(Says(ClassDocument.Parse(made)), "entry LargeBlocks = Door/New", "which reads back");

            // Several entries on one line, and a comment behind an entry.
            string crowded = Head.Replace("\r\n", "\n") + "<BlueprintClassEntries>\n  <Entry Class=\"A\" BlueprintSubtypeId=\"1\" /><Entry Class=\"A\" BlueprintSubtypeId=\"2\" /> <!-- two -->\n</BlueprintClassEntries>\n</Definitions>\n";
            ClassDocument c = ClassDocument.Parse(crowded);
            string between = c.WithLine(line, c.Entries[0]);
            Check(SbcDocument.XmlProblem(between) == null && Says(ClassDocument.Parse(between)) == "entry A = 1 | entry A = 2 | entry LargeBlocks = Door/New",
                "a line behind the first of two entries on one line");
            string behind = c.WithLine(line, c.Entries[1]);
            Check(behind.Contains("<!-- two -->\n  " + line + "\n</BlueprintClassEntries>"), "a comment behind an entry stays on the entry's line: " + Show(behind));

            // A new file.
            ClassDocument fresh = ClassDocument.New("x.sbc");
            Check(!fresh.OnDisk && fresh.Sections.Count == 1 && fresh.Entries.Count == 0, "a new file has an empty list");
            string first = fresh.WithLine(line, null);
            Check(SbcDocument.XmlProblem(first) == null && first.Contains("  <BlueprintClassEntries>\r\n    " + line + "\r\n  </BlueprintClassEntries>"), "and takes a line");

            // Two lists: the last one is used.
            string two = Head + "  <BlueprintClassEntries>\r\n    <Entry Class=\"A\" BlueprintSubtypeId=\"1\" />\r\n  </BlueprintClassEntries>\r\n"
                + "  <BlueprintClassEntries>\r\n    <Entry Class=\"A\" BlueprintSubtypeId=\"2\" />\r\n  </BlueprintClassEntries>\r\n</Definitions>\r\n";
            Check(ClassDocument.Parse(two).WithLine(line, null).Contains("\"2\" />\r\n    " + line), "of two lists the last one takes the line");

            bool refused = false;
            try { ClassDocument.Parse("<Other></Other>").WithLine(line, null); }
            catch (InvalidDataException) { refused = true; }
            Check(refused, "a file that is not a list of definitions is refused");
        }

        static void TestRemoveAndChange()
        {
            ClassDocument doc = ClassDocument.Parse(Entries);
            EntryRef side = doc.Entries[1];
            string gone = doc.Without(side.Start, side.End);
            Same(gone, Entries.Replace("\t\t<Entry Class=\"LargeBlocks\" BlueprintSubtypeId=\"Door/SideDoor\" />\r\n", ""), "an entry goes with its whole line");
            Check(gone.Contains("<!-- Large  -->") && gone.Contains("/>\r\n\r\n\t\t<Entry"), "the comment and the blank line stay");

            string moved = doc.WithClass(doc.Entries[0], "SmallBlocks");
            Same(moved, Entries.Replace("Class=\"LargeBlocks\" BlueprintSubtypeId=\"CargoContainer/BigBox\"", "Class=\"SmallBlocks\" BlueprintSubtypeId=\"CargoContainer/BigBox\""), "an entry's class is changed where it stands");

            string crowded = Head.Replace("\r\n", "\n") + "<BlueprintClassEntries>\n  <Entry Class=\"A\" BlueprintSubtypeId=\"1\" /><Entry Class=\"A\" BlueprintSubtypeId=\"2\" />\n</BlueprintClassEntries>\n</Definitions>\n";
            ClassDocument c = ClassDocument.Parse(crowded);
            Same(c.Without(c.Entries[0].Start, c.Entries[0].End), crowded.Replace("<Entry Class=\"A\" BlueprintSubtypeId=\"1\" />", ""), "of two entries on a line only the one goes");

            string single = Head + "<BlueprintClassEntries>\n  <Entry BlueprintSubtypeId='1' Class='Old Name' />\n</BlueprintClassEntries>\n</Definitions>\n";
            ClassDocument s = ClassDocument.Parse(single);
            Same(s.WithClass(s.Entries[0], "New"), single.Replace("Old Name", "New"), "single quotes and another order of attributes");

            string noClass = Head + "<BlueprintClassEntries>\n  <Entry BlueprintSubtypeId='1' />\n</BlueprintClassEntries>\n</Definitions>\n";
            bool refused = false;
            try { ClassDocument n = ClassDocument.Parse(noClass); n.WithClass(n.Entries[0], "X"); }
            catch (InvalidDataException) { refused = true; }
            Check(refused, "an entry without a class cannot be moved");
        }

        static void TestNotes()
        {
            Same(ClassDocument.NoteLine("CubeBlock/Deco"), "<!-- No blueprint class on purpose: CubeBlock/Deco -->", "the note's line");
            Check(ClassDocument.CanNote("CubeBlock/Deco") && ClassDocument.CanNote("Door/(null)"), "ordinary names can be noted");
            Check(!ClassDocument.CanNote("A/b--c") && !ClassDocument.CanNote("A/b-") && !ClassDocument.CanNote(""), "a name with two dashes cannot stand in a comment");

            ClassDocument doc = ClassDocument.Parse(Entries);
            string noted = doc.WithLine(ClassDocument.NoteLine("CubeBlock/Deco"), null);
            ClassDocument back = ClassDocument.Parse(noted);
            Check(back.Notes.Count == 1 && back.Notes[0].Key == "CubeBlock/Deco" && back.NoteFor("CubeBlock/Deco") != null, "a note reads back");
            Check(Says(back).EndsWith("| note CubeBlock/Deco"), "and is part of what the file says");
            Check(back.Entries.Count == 3, "the author's own comment is no note, and a note is no entry");
            NoteRef n = back.Notes[0];
            Same(back.Without(n.Start, n.End), Entries, "taking the note out gives the file as it was");

            ClassDocument top = ClassDocument.Parse(Head + "<!-- No blueprint class on purpose:   A/B  -->\n<BlueprintClassEntries />\n</Definitions>");
            Check(top.Notes.Count == 1 && top.Notes[0].Key == "A/B", "a note outside the list is read too, without its blanks");
        }

        static void TestKeys()
        {
            Same(Keys.OfBlock(new BlockId("MyObjectBuilder_CargoContainer", "LargeBlockSmallContainer")), "CargoContainer/LargeBlockSmallContainer", "a block's blueprint is named by type and subtype");
            Same(Keys.OfBlock(new BlockId("Door", "")), "Door/(null)", "a block without a subtype, as the game writes it");
            Same(Keys.OfBlock(new BlockId("CubeBlock", "MyObjectBuilder_Odd")), "CubeBlock/Odd", "the game takes the prefix out wherever it stands");
        }

        // ---------------------------------------------------------------- a made-up game and mods

        static string temp;

        static string TempFolder(string name)
        {
            if (temp == null)
            {
                temp = Path.Combine(Path.GetTempPath(), "BlueprintClassCheck-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);
            }
            string folder = Path.Combine(temp, name);
            Directory.CreateDirectory(folder);
            return folder;
        }

        static void Write(string folder, string file, string text)
        {
            string path = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        static string Block(string type, string subtype, string size, string name, string more)
        {
            return "    <Definition>\r\n      <Id>\r\n        <TypeId>" + type + "</TypeId>\r\n        <SubtypeId>" + subtype + "</SubtypeId>\r\n      </Id>\r\n"
                 + "      <DisplayName>" + name + "</DisplayName>\r\n      <CubeSize>" + size + "</CubeSize>\r\n" + (more ?? "") + "    </Definition>\r\n";
        }

        static string Blocks(params string[] blocks)
        {
            return Head + "  <CubeBlocks>\r\n" + string.Join("", blocks) + "  </CubeBlocks>\r\n</Definitions>\r\n";
        }

        static string Blueprint(string subtype, string name, string resultType, string resultSubtype)
        {
            return "    <Blueprint>\r\n      <Id>\r\n        <TypeId>BlueprintDefinition</TypeId>\r\n        <SubtypeId>" + subtype + "</SubtypeId>\r\n      </Id>\r\n"
                 + "      <DisplayName>" + name + "</DisplayName>\r\n      <Result Amount=\"1\" TypeId=\"" + resultType + "\" SubtypeId=\"" + resultSubtype + "\" />\r\n    </Blueprint>\r\n";
        }

        static string ClassXml(string subtype, string name)
        {
            return "    <Class>\r\n      <Id>\r\n        <TypeId>BlueprintClassDefinition</TypeId>\r\n        <SubtypeId>" + subtype + "</SubtypeId>\r\n      </Id>\r\n"
                 + "      <DisplayName>" + name + "</DisplayName>\r\n    </Class>\r\n";
        }

        static string E(string cls, string key) { return "    " + ClassDocument.EntryLine(cls, key) + "\r\n"; }

        static string gameFolder;
        static GameData game;
        static GameClasses gameClasses;

        /// <summary>A small game: an assembler and a survival kit, some blocks, some items.</summary>
        static void MakeGame()
        {
            if (gameFolder != null) return;
            gameFolder = TempFolder("Content");
            string data = Path.Combine(gameFolder, "Data");
            Write(data, "BlockVariantGroups.sbc", Head + "  <BlockVariantGroups>\r\n    <BlockVariantGroup>\r\n      <Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"G\" />\r\n      <Blocks>\r\n        <Block Type=\"MyObjectBuilder_CargoContainer\" Subtype=\"LargeBox\" />\r\n      </Blocks>\r\n    </BlockVariantGroup>\r\n  </BlockVariantGroups>\r\n</Definitions>\r\n");
            Write(data, "CubeBlocks/Blocks.sbc", Blocks(
                Block("CargoContainer", "LargeBox", "Large", "DisplayName_Box", null),
                Block("CargoContainer", "LargeBox2", "Large", "Box Two", "      <DLC>Deco</DLC>\r\n"),
                Block("CargoContainer", "SmallBox", "Small", "Small Box", null),
                Block("MyObjectBuilder_Door", "", "Large", "Door", null),
                Block("JumpDrive", "LargeJump", "Large", "Jump Drive", null),
                Block("JumpDrive", "ProtoJump", "Large", "Prototech Jump Drive", null),
                Block("CubeBlock", "Plushie", "Small", "Plushie", null),
                Block("CubeBlock", "Hidden", "Large", "Hidden", "      <Public>false</Public>\r\n"),
                Block("Assembler", "LargeAssembler", "Large", "Assembler", "      <BlueprintClasses>\r\n        <Class>LargeBlocks</Class>\r\n        <Class>SmallBlocks</Class>\r\n        <Class>Components</Class>\r\n        <Class>Tools</Class>\r\n      </BlueprintClasses>\r\n"),
                Block("SurvivalKit", "Kit", "Large", "Survival Kit", "      <BlueprintClasses>\r\n        <Class>BasicComponents</Class>\r\n      </BlueprintClasses>\r\n")));
            Write(data, "BlueprintClasses.sbc", Head
                + "  <BlueprintClasses>\r\n"
                + ClassXml("LargeBlocks", "DisplayName_BlueprintClass_LargeBlocks") + ClassXml("SmallBlocks", "Small Blocks")
                + ClassXml("Components", "Components") + ClassXml("BasicComponents", "Components") + ClassXml("Tools", "Tools")
                + ClassXml("ProtoBlocks", "Prototech Blocks")
                + "  </BlueprintClasses>\r\n"
                + "  <BlueprintClassEntries>\r\n"
                + E("LargeBlocks", "CargoContainer/LargeBox") + E("LargeBlocks", "CargoContainer/LargeBox2") + E("SmallBlocks", "CargoContainer/SmallBox")
                + E("LargeBlocks", "Door/(null)") + E("LargeBlocks", "JumpDrive/LargeJump") + E("ProtoBlocks", "JumpDrive/ProtoJump")
                + E("LargeBlocks", "Assembler/LargeAssembler") + E("LargeBlocks", "SurvivalKit/Kit") + E("LargeBlocks", "CubeBlock/Gone")
                + E("Components", "SteelPlate") + E("BasicComponents", "SteelPlate") + E("Components", "Motor") + E("Components", "Computer") + E("BasicComponents", "Computer")
                + E("Components", "Display") + E("Tools", "Welder")
                + "  </BlueprintClassEntries>\r\n</Definitions>\r\n");
            Write(data, "Blueprints.sbc", Head + "  <Blueprints>\r\n"
                + Blueprint("SteelPlate", "DisplayName_Item_SteelPlate", "Component", "SteelPlate") + Blueprint("Motor", "Motor", "Component", "Motor")
                + Blueprint("Computer", "Computer", "Component", "Computer") + Blueprint("Display", "Display", "Component", "Display")
                + Blueprint("Welder", "Welder", "PhysicalGunObject", "WelderItem") + Blueprint("Scrap", "Scrap", "Ingot", "Scrap")
                + "  </Blueprints>\r\n</Definitions>\r\n");
            Write(data, "Localization/MyTexts.resx", "<root>\r\n  <data name=\"DisplayName_Box\"><value>Cargo Box</value></data>\r\n"
                + "  <data name=\"DisplayName_BlueprintClass_LargeBlocks\"><value>Large Blocks\nBlocks for big ships</value></data>\r\n"
                + "  <data name=\"DisplayName_Item_SteelPlate\"><value>Steel Plate</value></data>\r\n</root>\r\n");
            game = GameData.Load(gameFolder);
            gameClasses = GameClasses.Load(gameFolder);
        }

        static ModClasses MakeMod(string name, params string[] filesAndTexts)
        {
            string folder = TempFolder(Path.Combine("Mods", name));
            for (int i = 0; i + 1 < filesAndTexts.Length; i += 2) Write(folder, Path.Combine("Data", filesAndTexts[i]), filesAndTexts[i + 1]);
            return ModClasses.Load(ModData.Load(folder));
        }

        static string EntryFile(params string[] entries)
        {
            return Head + "  <BlueprintClassEntries>\r\n" + string.Join("", entries) + "  </BlueprintClassEntries>\r\n</Definitions>\r\n";
        }

        static void TestGame()
        {
            MakeGame();
            Check(GameData.LooksLikeContent(gameFolder) && gameClasses.Found, "the made-up game is found");
            Check(gameClasses.Problems.Count == 0, "and reads without problems: " + Join(gameClasses.Problems));
            Same(Join(gameClasses.ClassOrder), "LargeBlocks,SmallBlocks,Components,BasicComponents,Tools,ProtoBlocks", "the classes in the file's order");
            Same(Join(gameClasses.ClassesOf("SteelPlate")), "Components,BasicComponents", "a blueprint in two classes");
            Check(gameClasses.ClassesOf("Nothing").Count == 0, "and one in none");
            Check(gameClasses.EntryCount == 16, "all entries counted: " + gameClasses.EntryCount);
            Check(gameClasses.Blueprints.Count == 6 && gameClasses.Blueprints["Welder"].ResultType == "PhysicalGunObject", "the item blueprints");
            Check(gameClasses.Producers.Count == 2, "the blocks that make things");

            World world = new World(game, gameClasses, null);
            Same(world.NameOf("CargoContainer/LargeBox"), "Cargo Box", "a block's name through the game's texts");
            Same(world.NameOf("SteelPlate"), "Steel Plate", "an item's name through the game's texts");
            Same(world.NameOf("Door/(null)"), "Door", "the block without a subtype is found by the game's spelling");
            Same(world.KindOf("CargoContainer/SmallBox") + "|" + world.KindOf("Motor") + "|" + world.KindOf("Welder") + "|" + world.KindOf("What"), "Small block|Component|Tool or weapon|", "kinds");
            Same(world.TabName("LargeBlocks"), "Large Blocks", "a tab's name is the first line of the class's text");
            Same(world.UserNames("LargeBlocks", 4), "Assembler", "who offers a class");
            Same(world.ClassLabel("LargeBlocks"), "LargeBlocks: the Large Blocks tab of Assembler", "a class in words");
            Same(world.ClassLabel("ProtoBlocks"), "ProtoBlocks: the Prototech Blocks tab, which no block offers", "a class nobody offers");
            Same(world.ClassLabel("Nope"), "Nope: no class of this name", "a class that does not exist");
            Check(world.ClassExists("Tools") && !world.ClassExists("tools"), "class names are compared letter for letter");
            Same(world.Names(new List<string>(new[] { "SteelPlate", "Motor", "X/Y", "Computer" }), 3), "Steel Plate, Motor, X/Y and 1 more", "names for a line of text");
        }

        static void TestSuggest()
        {
            MakeGame();
            Suggester s = new Suggester(game, gameClasses);
            BlockInfo large = new BlockInfo();
            large.Id = new BlockId("CargoContainer", "ModBox");
            large.CubeSize = "Large";
            Suggestion a = s.ForBlock(large);
            Same(Join(a.Classes), "LargeBlocks", "a large container goes where the game's large containers are");
            Same(a.Why, "The game's 2 large blocks of this type are in LargeBlocks.", "and it says why");

            BlockInfo small = new BlockInfo();
            small.Id = new BlockId("CargoContainer", "ModSmall");
            small.CubeSize = "Small";
            Same(s.ForBlock(small).Why, "The game's small block of this type is in SmallBlocks.", "one block to go by");

            BlockInfo jump = new BlockInfo();
            jump.Id = new BlockId("JumpDrive", "ModJump");
            jump.CubeSize = "Large";
            Suggestion j = s.ForBlock(jump);
            Same(Join(j.Classes) + "|" + j.Why, "LargeBlocks|The game's large blocks are in LargeBlocks.", "a type the game splits in half falls back on the size");

            BlockInfo odd = new BlockInfo();
            odd.Id = new BlockId("NewType", "X");
            odd.CubeSize = "Small";
            Same(Join(s.ForBlock(odd).Classes), "SmallBlocks", "a type the game does not have goes by size");
            odd.CubeSize = "Huge";
            Check(!s.ForBlock(odd).Has, "a size the game does not have gets nothing");

            BlueprintDef part = new BlueprintDef();
            part.Subtype = "Gear";
            part.ResultType = "Component";
            Suggestion p = s.ForBlueprint(part);
            Same(Join(p.Classes), "Components", "a component goes where more than half of the game's are: all four in Components, two in BasicComponents");
            Same(p.Why, "Most of the game's 4 blueprints of this kind (component) are in Components.", "and it says why");
            part.ResultType = "Ingot";
            Check(!s.ForBlueprint(part).Has, "nothing to go by for a kind the game has in no class");
            Same(Suggester.Join(new[] { "A" }) + "|" + Suggester.Join(new[] { "A", "B" }) + "|" + Suggester.Join(new[] { "A", "B", "C" }), "A|A and B|A, B and C", "lists in words");

            Check(!new Suggester(new GameData(), new GameClasses()).ForBlock(large).Has, "without the game nothing is proposed");
        }

        static ModClasses SheetMod(string name)
        {
            return MakeMod(name,
                "CubeBlocks/Boxes.sbc", Blocks(
                    Block("CargoContainer", "ModBox", "Large", "Mod Box", null),
                    Block("CargoContainer", "ModBoxB", "Large", "Mod Box B", null),
                    Block("CargoContainer", "ModSmall", "Small", "Mod Small Box", null),
                    Block("CargoContainer", "ModWrong", "Small", "Mod Wrong Box", null),
                    Block("CargoContainer", "LargeBox", "Large", "Better Box", null),
                    Block("CubeBlock", "ModHidden", "Large", "Hidden", "      <Public>false</Public>\r\n"),
                    Block("CubeBlock", "ModDeco", "Large", "Deco", null)),
                "Items.sbc", Head + "  <Blueprints>\r\n" + Blueprint("Gear", "Gear", "Component", "Gear") + Blueprint("Dust", "Dust", "Ingot", "Dust")
                    + Blueprint("SteelPlate", "Cheap Plate", "Component", "SteelPlate") + "  </Blueprints>\r\n</Definitions>\r\n",
                "Entries.sbc", EntryFile(
                    E("LargeBlocks", "CargoContainer/ModBox"),
                    E("LargeBlocks", "CargoContainer/ModWrong"),
                    E("Nowhere", "CargoContainer/ModBoxB"),
                    E("LargeBlocks", "CargoContainer/Typo"),
                    E("BasicComponents", "Motor"),
                    "    <!-- No blueprint class on purpose: CubeBlock/ModDeco -->\r\n"));
        }

        static ClassRow RowOf(ClassSheet sheet, string key)
        {
            foreach (ClassRow row in sheet.Rows) if (row.Key == key) return row;
            return null;
        }

        static int IndexOf(ClassSheet sheet, string key)
        {
            for (int i = 0; i < sheet.Rows.Count; i++) if (sheet.Rows[i].Key == key) return i;
            return -1;
        }

        static void TestSheet()
        {
            MakeGame();
            ModClasses mod = SheetMod("SheetMod");
            ClassSheet sheet = ClassSheet.Build(mod, game, gameClasses);
            List<string> keys = new List<string>();
            foreach (ClassRow row in sheet.Rows) keys.Add(row.Key);
            Same(Join(keys), "CargoContainer/ModBox,CargoContainer/ModBoxB,CargoContainer/ModSmall,CargoContainer/ModWrong,CargoContainer/LargeBox,"
                + "CubeBlock/ModHidden,CubeBlock/ModDeco,Gear,Dust,SteelPlate,CargoContainer/Typo,Motor",
                "the mod's blocks, its item blueprints, then what else its entries name");

            ClassRow has = RowOf(sheet, "CargoContainer/ModBox");
            Check(has.State == ClassState.Has && has.Ticked && has.IsBlock && has.InMod && !has.InGame, "a block with an entry");
            Same(sheet.ClassText(has) + "|" + sheet.Note(has), "LargeBlocks|", "needs no note");

            ClassRow missing = RowOf(sheet, "CargoContainer/ModSmall");
            Check(missing.State == ClassState.Missing && !missing.Ticked, "a block without an entry is reported");
            Same(sheet.Note(missing), "No entry, so it is on no production tab. The game's small block of this type is in SmallBlocks. Tick to add it.", "with what is proposed");

            ClassRow wrong = RowOf(sheet, "CargoContainer/ModWrong");
            Check(wrong.State == ClassState.Has, "a small block in the class for large blocks has an entry");
            Same(sheet.Note(wrong), "Not the class the game uses. The game's small block of this type is in SmallBlocks.", "and a note");

            ClassRow nowhere = RowOf(sheet, "CargoContainer/ModBoxB");
            Check(sheet.Problem(nowhere) != null && sheet.Note(nowhere) == "There is no class named Nowhere: the game drops the entry.", "an entry for a class that does not exist is a problem");

            ClassRow replaced = RowOf(sheet, "CargoContainer/LargeBox");
            Check(replaced.State == ClassState.GameHas && replaced.Ticked && replaced.InMod && replaced.InGame, "a block of the game that the mod replaces has the game's entry");
            Same(sheet.ClassText(replaced), "LargeBlocks  (the game's entry)", "which the list shows");

            Check(RowOf(sheet, "CubeBlock/ModHidden").State == ClassState.NotPublic, "a block that is not public needs no entry");
            Check(RowOf(sheet, "CubeBlock/ModDeco").State == ClassState.OnPurpose, "a block noted as without on purpose is not reported");

            ClassRow gear = RowOf(sheet, "Gear");
            Check(!gear.IsBlock && gear.State == ClassState.Missing && Join(gear.Suggestion.Classes) == "Components", "an item blueprint without an entry is reported");
            Check(RowOf(sheet, "Dust").State == ClassState.Plain, "one with nothing to go by is not");
            Same(sheet.Note(RowOf(sheet, "Dust")), "No entry.", "and says so");
            Check(RowOf(sheet, "SteelPlate").State == ClassState.GameHas, "a blueprint of the game that the mod replaces has the game's entries");

            ClassRow typo = RowOf(sheet, "CargoContainer/Typo");
            Check(typo.State == ClassState.Has && !typo.Exists && sheet.Note(typo).StartsWith("Neither this mod nor the game has"), "an entry that names nothing is shown as such");
            ClassRow motor = RowOf(sheet, "Motor");
            Check(motor.State == ClassState.Has && !motor.InMod && motor.InGame && !motor.IsBlock, "an entry for a blueprint of the game");
            Same(sheet.ClassText(motor) + "|" + sheet.Note(motor), "BasicComponents|A blueprint of the game.", "shows the mod's class for it");

            Check(sheet.MissingCount == 2 && !sheet.Changed, "two are missing, nothing is changed yet");

            // Ticks.
            int small = IndexOf(sheet, "CargoContainer/ModSmall");
            Check(sheet.Tick(small) && Join(sheet.Rows[small].Classes) == "SmallBlocks" && sheet.Rows[small].State == ClassState.Has, "a tick takes what is proposed");
            Check(sheet.Note(sheet.Rows[small]) == "Not saved yet.", "and is marked as not saved");
            sheet.Untick(small);
            Check(sheet.Rows[small].State == ClassState.OnPurpose && sheet.Rows[small].Changed, "taking the tick off again leaves it without on purpose");
            Check(sheet.Tick(small) && !sheet.Rows[small].OnPurpose, "and a tick takes that back");

            int dust = IndexOf(sheet, "Dust");
            Check(!sheet.Tick(dust), "a tick with nothing proposed asks");
            sheet.Set(new[] { dust }, new[] { "Tools", "Components" });
            Same(Join(sheet.Rows[dust].Classes), "Tools,Components", "classes set by hand");

            int box = IndexOf(sheet, "CargoContainer/LargeBox");
            Check(!sheet.CanUntick(box) && sheet.CanUntick(IndexOf(sheet, "CargoContainer/ModBox")), "the game's entry cannot be unticked, the mod's can");

            int typoRow = IndexOf(sheet, "CargoContainer/Typo");
            sheet.Untick(typoRow);
            Check(sheet.Rows[typoRow].State == ClassState.Plain && !sheet.Rows[typoRow].OnPurpose && sheet.Note(sheet.Rows[typoRow]) == "Not saved yet. The entry is taken out.",
                "an entry that names nothing is taken out without a note");

            int deco = IndexOf(sheet, "CubeBlock/ModDeco");
            Check(sheet.Tick(deco) && Join(sheet.Rows[deco].Classes) == "LargeBlocks" && !sheet.Rows[deco].OnPurpose, "a tick on a block that was without on purpose");

            List<int> used = sheet.UseSuggestions();
            Check(used.Count == 1 && sheet.Rows[used[0]].Key == "Gear" && sheet.MissingCount == 0, "\"Use suggestions\" fills in what is left");

            List<KeyChange> changes = sheet.Changes();
            List<string> said = new List<string>();
            foreach (KeyChange c in changes) said.Add(c.Key + "=" + string.Join("+", c.Classes) + (c.OnPurpose ? "!" : ""));
            Same(Join(said), "CargoContainer/ModSmall=SmallBlocks,CubeBlock/ModDeco=LargeBlocks,Gear=Components,Dust=Tools+Components,CargoContainer/Typo=", "the changes a save gets");

            Check(ClassSheet.Same(new[] { "A", "B" }, new[] { "B", "A" }) && !ClassSheet.Same(new[] { "A" }, new[] { "A", "B" }), "the order of classes does not matter");

            // A mod that takes a game's entry away.
            ModClasses off = MakeMod("OffMod", "E.sbc", EntryFile("    <Entry Class=\"BasicComponents\" BlueprintSubtypeId=\"SteelPlate\"><Enabled>false</Enabled></Entry>\r\n"));
            ClassRow plate = RowOf(ClassSheet.Build(off, game, gameClasses), "SteelPlate");
            Check(plate != null && Join(plate.GameClasses) == "Components" && plate.State == ClassState.GameHas, "an entry that is switched off takes the game's class away");
        }

        static void TestChecker()
        {
            MakeGame();
            List<ModClasses> mods = new List<ModClasses>();
            mods.Add(SheetMod("CheckMod"));
            mods.Add(MakeMod("FineMod", "B.sbc", Blocks(Block("CargoContainer", "Fine", "Large", "Fine", null)), "E.sbc", EntryFile(E("LargeBlocks", "CargoContainer/Fine"))));
            ModClasses workshop = MakeMod(Path.Combine("steamapps", "workshop", "content", "244850", "123"), "B.sbc", Blocks(Block("CargoContainer", "W", "Large", "W", null)));
            mods.Add(workshop);
            Check(workshop.ReadOnly && !mods[0].ReadOnly, "a mod below Steam's Workshop folder is read only");
            Check(ModClasses.IsWorkshop(@"C:\Steam\steamapps\workshop\content\244850\1") && ModClasses.IsWorkshop("D:/Lib/SteamApps/Workshop/content/1")
                && !ModClasses.IsWorkshop(@"C:\Users\J\AppData\Roaming\SpaceEngineers\Mods\X"), "Workshop folders are told from the local Mods folder");
            List<ClassFinding> found = ClassChecker.Findings(mods, game, gameClasses);
            Check(found.Count == 1 && found[0].Mod == mods[0], "only the mod with something missing is found, and Workshop mods are left out");
            Same(Join(found[0].Keys), "CargoContainer/ModSmall,Gear", "what it lacks");
        }

        // ---------------------------------------------------------------- saving

        static string ReadFile(ModClasses mod, string file)
        {
            return File.ReadAllText(Path.Combine(mod.Mod.DataFolder, file));
        }

        static KeyChange Change(string key, bool onPurpose, params string[] classes)
        {
            KeyChange c = new KeyChange();
            c.Key = key;
            c.Classes = classes;
            c.OnPurpose = onPurpose;
            return c;
        }

        static void TestSaver()
        {
            MakeGame();
            ModClasses mod = SheetMod("SaveMod");
            string backups = TempFolder("Backups");
            DateTime now = new DateTime(2026, 12, 5, 13, 14, 15);
            string before = ReadFile(mod, "Entries.sbc");

            ClassSheet sheet = ClassSheet.Build(mod, game, gameClasses);
            sheet.UseSuggestions();
            string problem = ClassSaver.Save(mod, sheet.Changes(), backups, now);
            Check(problem == null, "saving the suggestions works: " + problem);
            string after = ReadFile(mod, "Entries.sbc");
            Same(after, before.Replace("    <!-- No blueprint class on purpose: CubeBlock/ModDeco -->\r\n",
                "    <!-- No blueprint class on purpose: CubeBlock/ModDeco -->\r\n" + E("SmallBlocks", "CargoContainer/ModSmall") + E("Components", "Gear")),
                "the new entries stand at the end of the mod's list, the rest is as it was");
            string copy = Path.Combine(Path.Combine(backups, "SaveMod"), "20261205-131415 Data_Entries.sbc");
            Check(File.Exists(copy) && File.ReadAllText(copy) == before, "the file as it was is in the backups");
            Check(Directory.GetFiles(mod.Mod.DataFolder, "*", SearchOption.AllDirectories).Length == 3, "and no copy is inside the mod");

            mod.Reload();
            sheet = ClassSheet.Build(mod, game, gameClasses);
            Check(sheet.MissingCount == 0 && !sheet.Changed, "after reading again nothing is missing");

            // A class changed in place, an entry taken out, a note set and a note taken away, in one save.
            List<KeyChange> changes = new List<KeyChange>();
            changes.Add(Change("CargoContainer/ModWrong", false, "SmallBlocks"));
            changes.Add(Change("CargoContainer/Typo", false));
            changes.Add(Change("CargoContainer/ModBox", true));
            changes.Add(Change("CubeBlock/ModDeco", false, "LargeBlocks"));
            changes.Add(Change("Gear", false, "Components", "BasicComponents"));
            string was = ReadFile(mod, "Entries.sbc");
            problem = ClassSaver.Save(mod, changes, backups, now.AddSeconds(1));
            Check(problem == null, "a mixed save works: " + problem);
            string mixed = ReadFile(mod, "Entries.sbc");
            string expected = was
                .Replace(E("LargeBlocks", "CargoContainer/ModBox"), "")
                .Replace(E("LargeBlocks", "CargoContainer/ModWrong"), E("SmallBlocks", "CargoContainer/ModWrong"))
                .Replace(E("LargeBlocks", "CargoContainer/Typo"), "")
                .Replace("    <!-- No blueprint class on purpose: CubeBlock/ModDeco -->\r\n", "")
                .Replace(E("Components", "Gear"), E("Components", "Gear") + E("BasicComponents", "Gear")
                    + E("LargeBlocks", "CubeBlock/ModDeco") + "    <!-- No blueprint class on purpose: CargoContainer/ModBox -->\r\n");
            // The second class of Gear goes behind its first, the others to the end of the list in the order of the changes.
            expected = expected.Replace(E("BasicComponents", "Gear") + E("LargeBlocks", "CubeBlock/ModDeco") + "    <!-- No blueprint class on purpose: CargoContainer/ModBox -->\r\n",
                "    <!-- No blueprint class on purpose: CargoContainer/ModBox -->\r\n" + E("LargeBlocks", "CubeBlock/ModDeco") + E("BasicComponents", "Gear"));
            ClassDocument now2 = ClassDocument.Parse(mixed);
            Same(Says(now2), "entry BasicComponents = Gear | entry BasicComponents = Motor | entry Components = Gear | entry LargeBlocks = CubeBlock/ModDeco | "
                + "entry Nowhere = CargoContainer/ModBoxB | entry SmallBlocks = CargoContainer/ModSmall | entry SmallBlocks = CargoContainer/ModWrong | note CargoContainer/ModBox",
                "the file says what was asked for");
            Check(mixed.Contains(E("Components", "Gear") + E("BasicComponents", "Gear")), "a second class goes behind the first entry of the same name");
            Check(mixed.Contains(E("SmallBlocks", "CargoContainer/ModWrong")) && mixed.IndexOf("ModWrong") < mixed.IndexOf("ModBoxB"), "a changed class stays where the entry stood");

            // Nothing to do, a file that changed, a Workshop mod.
            mod.Reload();
            Check(ClassSaver.Save(mod, new List<KeyChange>(), backups, now) == null, "saving nothing is no problem");
            string same = ReadFile(mod, "Entries.sbc");
            Check(ClassSaver.Save(mod, new[] { Change("Gear", false, "Components", "BasicComponents") }, backups, now.AddSeconds(2)) == null && ReadFile(mod, "Entries.sbc") == same,
                "saving what is there already writes nothing");
            File.AppendAllText(Path.Combine(mod.Mod.DataFolder, "Entries.sbc"), "\r\n");
            problem = ClassSaver.Save(mod, new[] { Change("Gear", false) }, backups, now.AddSeconds(3));
            Check(problem != null && problem.StartsWith("The file changed since it was read"), "a file that changed since it was read is not written: " + problem);

            ModClasses workshop = MakeMod(Path.Combine("steamapps", "workshop", "content", "244850", "456"), "B.sbc", Blocks(Block("CargoContainer", "W", "Large", "W", null)));
            problem = ClassSaver.Save(workshop, new[] { Change("CargoContainer/W", false, "LargeBlocks") }, backups, now);
            Check(problem != null && problem.Contains("Workshop") && Directory.GetFiles(workshop.Mod.DataFolder).Length == 1, "a Workshop mod is refused and nothing is written");
        }

        static void TestSaverOddFiles()
        {
            MakeGame();
            string backups = TempFolder("Backups2");
            DateTime now = new DateTime(2026, 12, 5, 9, 0, 0);

            // A mod without any list of entries: a new file.
            ModClasses bare = MakeMod("BareMod", "CubeBlocks/B.sbc", Blocks(Block("CargoContainer", "Bare", "Large", "Bare", null), Block("CargoContainer", "BareS", "Small", "Bare S", null)));
            ClassSheet sheet = ClassSheet.Build(bare, game, gameClasses);
            sheet.UseSuggestions();
            string problem = ClassSaver.Save(bare, sheet.Changes(), backups, now);
            Check(problem == null, "a mod without a list gets a new file: " + problem);
            string made = Path.Combine(bare.Mod.DataFolder, "BlueprintClassEntries.sbc");
            Check(File.Exists(made), "named BlueprintClassEntries.sbc");
            Same(File.ReadAllText(made), ClassDocument.NewFileText().Replace("  </BlueprintClassEntries>",
                "    " + ClassDocument.EntryLine("LargeBlocks", "CargoContainer/Bare") + "\r\n    " + ClassDocument.EntryLine("SmallBlocks", "CargoContainer/BareS") + "\r\n  </BlueprintClassEntries>"),
                "with both entries in it");
            Check(!Directory.Exists(Path.Combine(backups, "BareMod")), "a file that was not there needs no copy");
            bare.Reload();
            Check(ClassSheet.Build(bare, game, gameClasses).MissingCount == 0, "and the mod reads back complete");

            // Double entries, and one of them in another file.
            ModClasses twice = MakeMod("TwiceMod",
                "A.sbc", EntryFile(E("LargeBlocks", "CargoContainer/X"), E("LargeBlocks", "CargoContainer/X"), E("SmallBlocks", "CargoContainer/X")),
                "B.sbc", EntryFile(E("LargeBlocks", "CargoContainer/X"), E("LargeBlocks", "CargoContainer/Y")));
            problem = ClassSaver.Save(twice, new[] { Change("CargoContainer/X", false, "LargeBlocks") }, backups, now);
            Check(problem == null, "double entries are cleared up: " + problem);
            Same(ReadFile(twice, "A.sbc"), EntryFile(E("LargeBlocks", "CargoContainer/X")), "one entry is left in the first file");
            Same(ReadFile(twice, "B.sbc"), EntryFile(E("LargeBlocks", "CargoContainer/Y")), "and the other file keeps its other entry");

            // A file that is not well formed is never written.
            string broken = Head + "  <BlueprintClassEntries>\r\n" + E("LargeBlocks", "CargoContainer/Z") + "  </BlueprintClassEntries>\r\n";
            ModClasses bad = MakeMod("BrokenMod", "E.sbc", broken);
            Check(bad.Problems.Count == 1 && bad.Problems[0].Contains("<Definitions> is not closed"), "a file that is not well formed is reported: " + Join(bad.Problems));
            problem = ClassSaver.Save(bad, new[] { Change("CargoContainer/Z", false) }, backups, now);
            Check(problem != null && problem.Contains("not well formed") && ReadFile(bad, "E.sbc") == broken, "and not changed: " + problem);

            // Encodings and line ends come back as they were.
            string folder = TempFolder(Path.Combine("Mods", "EncodingMod"));
            string unix = (EntryFile(E("LargeBlocks", "CargoContainer/Ä")) ).Replace("\r\n", "\n");
            Directory.CreateDirectory(Path.Combine(folder, "Data"));
            File.WriteAllBytes(Path.Combine(folder, "Data", "E.sbc"), Concat(new byte[] { 0xEF, 0xBB, 0xBF }, new UTF8Encoding(false).GetBytes(unix)));
            ModClasses enc = ModClasses.Load(ModData.Load(folder));
            problem = ClassSaver.Save(enc, new[] { Change("CargoContainer/Ö", false, "SmallBlocks") }, backups, now);
            byte[] bytes = File.ReadAllBytes(Path.Combine(folder, "Data", "E.sbc"));
            string text = new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);
            Check(problem == null && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "the byte order mark is kept: " + problem);
            Check(text.IndexOf('\r') < 0 && text.Contains("CargoContainer/Ä\" />\n    <Entry Class=\"SmallBlocks\" BlueprintSubtypeId=\"CargoContainer/Ö\" />\n"), "Unix line ends and letters beyond ASCII are kept");
        }

        static byte[] Concat(byte[] a, byte[] b)
        {
            byte[] all = new byte[a.Length + b.Length];
            Array.Copy(a, all, a.Length);
            Array.Copy(b, 0, all, a.Length, b.Length);
            return all;
        }

        static void TestWhereEntriesGo()
        {
            MakeGame();
            // A mod that keeps a file of entries per kind of block, as Joel's Cockpits mod does.
            ModClasses mod = MakeMod("TwoFiles",
                "CubeBlocks/EntriesCab.sbc", EntryFile(E("LargeBlocks", "Cockpit/TSOCapCockpit"), E("LargeBlocks", "Cockpit/TSOCapCockpitB")),
                "CubeBlocks/EntriesFlush.sbc", EntryFile(E("LargeBlocks", "Cockpit/TSOCockpitFlushLG")),
                "Other.sbc", Head + "  <Blueprints>\r\n  </Blueprints>\r\n</Definitions>\r\n");
            Check(mod.FileForEntries("Cockpit/TSOCockpitFlushSGB").EndsWith("EntriesFlush.sbc"), "a new entry goes into the file whose entries are named most like it");
            Check(mod.FileForEntries("Cockpit/TSOCapCockpitC").EndsWith("EntriesCab.sbc"), "the other way round too");
            Check(mod.FileForEntries("Door/Something").EndsWith("EntriesCab.sbc"), "with nothing alike the first file is taken");
            string problem = ClassSaver.Save(mod, new[] { Change("Cockpit/TSOCockpitFlushSGB", false, "SmallBlocks") }, TempFolder("Backups3"), new DateTime(2026, 1, 1));
            Check(problem == null && ReadFile(mod, Path.Combine("CubeBlocks", "EntriesFlush.sbc")).Contains("TSOCockpitFlushSGB")
                && !ReadFile(mod, Path.Combine("CubeBlocks", "EntriesCab.sbc")).Contains("TSOCockpitFlushSGB"), "and the save puts it there: " + problem);

            ModClasses none = MakeMod("NoList", "CubeBlocks/B.sbc", Blocks(Block("CargoContainer", "N", "Large", "N", null)));
            Same(none.FileForEntries("CargoContainer/N"), Path.Combine(none.Mod.DataFolder, "BlueprintClassEntries.sbc"), "a mod without a list gets a file in its Data folder");
        }

        // ---------------------------------------------------------------- looking up, settings

        static void TestBrowse()
        {
            MakeGame();
            World world = new World(game, gameClasses, null);
            List<ClassLine> classes = Browse.Classes(world);
            Check(classes.Count == 6 && classes[0].Subtype == "LargeBlocks" && classes[0].Tab == "Large Blocks" && classes[0].UsedBy == "Assembler", "the list of classes");
            Check(classes[0].Blocks == 7 && classes[0].Items == 0 && classes[2].Subtype == "Components" && classes[2].Items == 4 && classes[2].Blocks == 0, "with how much is in each");
            List<MemberLine> large = Browse.Members(world, "LargeBlocks");
            Check(large.Count == 7 && large[0].Name == "Cargo Box" && large[0].Kind == "Large block" && large[1].From == "Game, Deco", "what is in a class");
            Check(large[6].Key == "CubeBlock/Gone" && large[6].Name == "(nothing of this name)", "an entry of the game that names nothing");
            Check(Browse.Fits(large[0], "cargo BOX") && Browse.Fits(large[0], "") && !Browse.Fits(large[0], "cargo door") && Browse.Fits(large[1], "deco"), "the Find box takes every word");
            Same(Browse.Describe(world, new[] { "LargeBlocks", "Tools" }), "LargeBlocks: the Large Blocks tab of Assembler.  Tools: the Tools tab of Assembler.", "classes in words");

            // A mod's own class and its own block that makes things.
            ModClasses mod = MakeMod("ClassMod", "C.sbc", Head + "  <BlueprintClasses>\r\n" + ClassXml("ModParts", "Mod Parts") + "  </BlueprintClasses>\r\n"
                + "  <CubeBlocks>\r\n" + Block("Assembler", "ModAssembler", "Large", "Mod Assembler", "      <BlueprintClasses>\r\n        <Class>ModParts</Class>\r\n        <Class>Tools</Class>\r\n      </BlueprintClasses>\r\n")
                + "  </CubeBlocks>\r\n</Definitions>\r\n");
            World with = new World(game, gameClasses, mod);
            Check(with.ClassExists("ModParts") && Join(with.ClassList()).EndsWith("ProtoBlocks,ModParts"), "the mod's own class is known");
            Same(with.ClassLabel("ModParts"), "ModParts: the Mod Parts tab of Mod Assembler", "with who offers it");
            Same(with.UserNames("Tools", 4), "Mod Assembler, Assembler", "the mod's block offers a class of the game too");
            List<ClassLine> lines = Browse.Classes(with);
            Check(lines[lines.Count - 1].FromMod && !lines[0].FromMod, "and the list tells whose a class is");
        }

        static void TestSettings()
        {
            EditorSettings s = EditorSettings.Parse("; x\r\nGame=C:\\Game\\Content\r\nMods=C:\\Mods\\\r\nMods=c:\\mods\r\nMods=D:\\Other\r\n");
            Check(s.GameContent == "C:\\Game\\Content" && s.ModFolders.Count == 2, "settings read, the same folder once");
            Same(s.Write(), "; Blueprint Class Editor\r\nGame=C:\\Game\\Content\r\nMods=C:\\Mods\r\nMods=D:\\Other\r\n", "and written");
            Check(EditorSettings.Folder.EndsWith("BlueprintClassEditor") && EditorSettings.BackupFolder.EndsWith("Backups"), "the program's own folder");
        }

        // ---------------------------------------------------------------- the real files

        static void Real(string content, string modsFolder)
        {
            Console.WriteLine("Reading " + content);
            GameData realGame = GameData.Load(content);
            GameClasses real = GameClasses.Load(content);
            Check(real.Found, "the game's classes are found");
            foreach (string p in real.Problems) Console.WriteLine("  problem: " + p);
            Check(real.Problems.Count == 0, "the game's files read without problems");
            World world = new World(realGame, real, null);
            Console.WriteLine("  " + real.Classes.Count + " classes, " + real.EntryCount + " entries, " + real.Blueprints.Count + " item blueprints, "
                + real.Producers.Count + " blocks that make things, " + realGame.Catalog.Blocks.Count + " blocks");

            int blocks = 0, withEntry = 0, bySize = 0, nothing = 0;
            Suggester suggester = new Suggester(realGame, real);
            foreach (BlockInfo first in realGame.Catalog.InOrder)
            {
                BlockInfo info = realGame.Catalog.Get(first.Id);
                if (!info.Public) continue;
                blocks++;
                List<string> has = real.ClassesOf(Keys.OfBlock(info.Id));
                if (has.Count == 0) continue;
                withEntry++;
                Suggestion s = suggester.ForBlock(info);
                if (s.Has && (has.Contains(s.Classes[0]) || has[0].IndexOf("Prototech", StringComparison.Ordinal) >= 0)) bySize++;
                else Console.WriteLine("  proposed " + Join(s.Classes) + " for " + info.Id + ", the game has " + Join(has));
            }
            foreach (string key in real.EntryOrder)
            {
                if (world.GameBlock(key) == null && world.GameBlueprint(key) == null) nothing++;
            }
            Console.WriteLine("  " + blocks + " public blocks, " + withEntry + " with an entry, " + bySize + " where the proposal is the game's own class, "
                + nothing + " entries that name nothing");
            Check(withEntry > 1000 && bySize == withEntry, "for every block of the game the proposal is the class the game has it in");
            Check(real.ClassesOf("Door/(null)").Count == 1 && world.GameBlock("Door/(null)") != null, "the door without a subtype is found under the game's spelling");

            int items = 0, itemsRight = 0;
            foreach (string subtype in real.BlueprintOrder)
            {
                List<string> has = real.ClassesOf(subtype);
                if (has.Count == 0) continue;
                items++;
                Suggestion s = suggester.ForBlueprint(real.Blueprints[subtype]);
                bool all = s.Has;
                foreach (string cls in s.Classes) if (!has.Contains(cls)) all = false;
                if (all) itemsRight++;
            }
            Console.WriteLine("  " + items + " item blueprints with an entry, for " + itemsRight + " every proposed class is one the game has it in");
            Check(itemsRight * 2 > items, "for most item blueprints the proposal is among the game's classes");

            foreach (ClassLine line in Browse.Classes(world))
            {
                Console.WriteLine("    " + line.Subtype.PadRight(26) + line.Tab.PadRight(30) + (line.Blocks + " blocks, " + line.Items + " items").PadRight(24) + line.UsedBy);
            }

            if (modsFolder == null) return;
            string work = TempFolder("RealMods");
            foreach (ModData source in ModData.Scan(modsFolder))
            {
                // Everything is tried on a copy.
                string copy = Path.Combine(work, source.Name);
                CopyData(source.Folder, copy);
                ModClasses mod = ModClasses.Load(ModData.Load(copy));
                ClassSheet sheet = ClassSheet.Build(mod, realGame, real, suggester);
                int has = 0, stale = 0, notes = 0;
                foreach (ClassRow row in sheet.Rows)
                {
                    if (row.State == ClassState.Has) has++;
                    if (row.State == ClassState.Has && !row.Exists) stale++;
                    if (row.State == ClassState.Has && sheet.Note(row).Length > 0) notes++;
                }
                Console.WriteLine("  " + source.Name + ": " + mod.Mod.Catalog.Blocks.Count + " blocks, " + mod.Blueprints.Count + " item blueprints, "
                    + has + " with an entry (" + stale + " name nothing), " + sheet.MissingCount + " missing");
                foreach (string p in mod.Problems) Console.WriteLine("    problem: " + p);
                foreach (ClassRow row in sheet.Rows)
                {
                    if (row.State == ClassState.Has && sheet.Note(row).Length > 0) Console.WriteLine("    " + row.Key + ": " + sheet.Note(row));
                }
                if (sheet.MissingCount == 0) continue;

                Dictionary<string, string> before = Texts(mod);
                List<int> rows = sheet.UseSuggestions();
                Console.WriteLine("    adds " + rows.Count + ": " + world.Names(KeysOf(sheet, rows), 4) + " into " + Path.GetFileName(mod.FileForEntries(sheet.Rows[rows[0]].Key)));
                List<KeyChange> add = sheet.Changes();
                string problem = ClassSaver.Save(mod, add, Path.Combine(work, "Backups"), DateTime.Now);
                Check(problem == null, source.Name + ": the suggestions are saved: " + problem);
                mod.Reload();
                ClassSheet again = ClassSheet.Build(mod, realGame, real, suggester);
                Check(again.MissingCount == 0, source.Name + ": nothing is missing after the save");

                // And taken out again: every file is as it was, or was not there.
                List<KeyChange> undo = new List<KeyChange>();
                foreach (KeyChange c in add) undo.Add(Change(c.Key, false));
                problem = ClassSaver.Save(mod, undo, Path.Combine(work, "Backups"), DateTime.Now);
                Check(problem == null, source.Name + ": the entries are taken out again: " + problem);
                mod.Reload();
                Dictionary<string, string> after = Texts(mod);
                bool same = true;
                foreach (KeyValuePair<string, string> file in before)
                {
                    if (!after.ContainsKey(file.Key) || after[file.Key] != file.Value) { same = false; Console.WriteLine("    differs: " + file.Key); }
                }
                foreach (KeyValuePair<string, string> file in after)
                {
                    if (!before.ContainsKey(file.Key) && file.Value != ClassDocument.NewFileText()) { same = false; Console.WriteLine("    left behind: " + file.Key); }
                }
                Check(same, source.Name + ": after adding and taking out, every file is as it was");
            }
        }

        static List<string> KeysOf(ClassSheet sheet, List<int> rows)
        {
            List<string> keys = new List<string>();
            foreach (int i in rows) keys.Add(sheet.Rows[i].Key);
            return keys;
        }

        static Dictionary<string, string> Texts(ModClasses mod)
        {
            Dictionary<string, string> all = new Dictionary<string, string>();
            foreach (string file in Folders.SbcFiles(mod.Mod.DataFolder, true)) all[file] = File.ReadAllText(file);
            return all;
        }

        static void CopyData(string from, string to)
        {
            string data = Folders.Sub(from, "Data");
            if (data == null) return;
            foreach (string file in Folders.SbcFiles(data, true))
            {
                string target = Path.Combine(Path.Combine(to, "Data"), file.Substring(data.Length).TrimStart('\\', '/'));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target, true);
            }
        }
    }
}
