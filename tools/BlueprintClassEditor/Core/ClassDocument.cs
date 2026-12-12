using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using VariantGroupEditor.Core;

namespace BlueprintClassEditor.Core
{
    /// <summary>One &lt;Entry&gt; of a file's blueprint class entries: it puts a blueprint into a class.</summary>
    public sealed class EntryRef
    {
        public string Class = "";
        /// <summary>BlueprintSubtypeId: an item blueprint's subtype, or "Type/Subtype" for a block.</summary>
        public string Key = "";
        /// <summary>BlueprintTypeId as written, which hardly any file has. Empty without.</summary>
        public string TypeId = "";
        /// <summary>False for an entry that takes one of the same class and blueprint away (&lt;Enabled&gt;false).</summary>
        public bool Enabled = true;
        public int Start, End;
        /// <summary>Where the class's name stands in the text, to change it in place. -1 without a Class attribute.</summary>
        public int ClassStart = -1, ClassLength;
    }

    /// <summary>A comment that says a block or blueprint has no entry on purpose.</summary>
    public sealed class NoteRef
    {
        public string Key = "";
        public int Start, End;
    }

    /// <summary>A file's &lt;BlueprintClassEntries&gt; list.</summary>
    public sealed class SectionRef
    {
        public int Start, End, InnerStart, InnerEnd;
        public bool Empty;
    }

    /// <summary>A blueprint class as a file defines it: a tab of a production block's screen.</summary>
    public sealed class ClassDef
    {
        public string Subtype = "";
        public string DisplayName = "";
    }

    /// <summary>An item blueprint as a file defines it.</summary>
    public sealed class BlueprintDef
    {
        public string Subtype = "";
        public string DisplayName = "";
        /// <summary>Type and subtype of what it makes first, without "MyObjectBuilder_".</summary>
        public string ResultType = "", ResultSubtype = "";
        public bool Public = true;
        public string File = "";
    }

    /// <summary>A block that makes things, with the classes it offers, in the file's order.</summary>
    public sealed class Producer
    {
        public BlockId Id;
        public string DisplayName = "";
        public readonly List<string> Classes = new List<string>();
    }

    /// <summary>
    /// A definition file (.sbc) as text, with what it says about blueprint classes: the
    /// entries, the classes, the item blueprints and the blocks that make things. Entries
    /// are changed in the text, so everything else in the file (comments, blank lines, the
    /// way it is indented, its line ends and its encoding) stays as its author wrote it.
    /// </summary>
    public sealed class ClassDocument
    {
        public const string OnPurposeWords = "No blueprint class on purpose:";

        public string Path = "";
        public string Text = "";
        public string NewLine = "\r\n";
        public Encoding Encoding = new UTF8Encoding(false);
        /// <summary>False for a file that is still to be made.</summary>
        public bool OnDisk;
        /// <summary>Set when the text is not well formed. Such a file is read as far as it goes and never changed.</summary>
        public string Problem;

        public readonly List<SectionRef> Sections = new List<SectionRef>();
        public readonly List<EntryRef> Entries = new List<EntryRef>();
        public readonly List<NoteRef> Notes = new List<NoteRef>();
        public readonly List<ClassDef> Classes = new List<ClassDef>();
        public readonly List<BlueprintDef> Blueprints = new List<BlueprintDef>();
        public readonly List<Producer> Producers = new List<Producer>();

        Mark root;

        static readonly Regex NoteText = new Regex(@"^\s*" + OnPurposeWords + @"\s*(.+?)\s*$",
            RegexOptions.Singleline | RegexOptions.CultureInvariant);
        static readonly Regex Comments = new Regex(@"<!--.*?-->", RegexOptions.Singleline | RegexOptions.CultureInvariant);

        /// <summary>True when the file has anything this program looks at.</summary>
        public bool HasAnything
        {
            get
            {
                return Sections.Count > 0 || Notes.Count > 0 || Classes.Count > 0 || Blueprints.Count > 0 || Producers.Count > 0;
            }
        }

        /// <summary>A quick look at a text: can it hold anything this program reads?</summary>
        public static bool Worth(string text)
        {
            return text.IndexOf("<BlueprintClass", StringComparison.Ordinal) >= 0
                || text.IndexOf("<Blueprints", StringComparison.Ordinal) >= 0
                || text.IndexOf(OnPurposeWords, StringComparison.Ordinal) >= 0;
        }

        // ---------------------------------------------------------------- reading

        public static ClassDocument Load(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            Encoding encoding;
            string text = SbcDocument.Decode(bytes, out encoding);
            ClassDocument doc = Parse(text);
            doc.Path = path;
            doc.Encoding = encoding;
            doc.OnDisk = true;
            return doc;
        }

        /// <summary>A file that does not exist yet, with an empty list of entries.</summary>
        public static ClassDocument New(string path)
        {
            ClassDocument doc = Parse(NewFileText());
            doc.Path = path;
            return doc;
        }

        public static string NewFileText()
        {
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n"
                 + "<Definitions xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n"
                 + "  <BlueprintClassEntries>\r\n"
                 + "  </BlueprintClassEntries>\r\n"
                 + "</Definitions>\r\n";
        }

        /// <summary>The same file with another text.</summary>
        public ClassDocument With(string text)
        {
            ClassDocument doc = Parse(text);
            doc.Path = Path;
            doc.Encoding = Encoding;
            doc.OnDisk = OnDisk;
            return doc;
        }

        public byte[] Encode(string text)
        {
            byte[] mark = Encoding.GetPreamble();
            byte[] body = Encoding.GetBytes(text);
            byte[] all = new byte[mark.Length + body.Length];
            Array.Copy(mark, all, mark.Length);
            Array.Copy(body, 0, all, mark.Length, body.Length);
            return all;
        }

        public static ClassDocument Parse(string text)
        {
            ClassDocument doc = new ClassDocument();
            doc.Text = text ?? "";
            doc.NewLine = doc.Text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n"
                        : doc.Text.IndexOf('\n') >= 0 ? "\n" : "\r\n";
            string problem;
            Mark top = Markup.Read(doc.Text, out problem);
            doc.Problem = problem;
            foreach (Mark m in top.Children)
            {
                if (m.IsComment) continue;
                if (m.Name == "Definitions") doc.root = m;
                break;
            }
            if (doc.root == null) return doc;

            foreach (Mark list in doc.root.Children)
            {
                if (list.IsComment) doc.ReadNote(list);
                else if (list.Name == "BlueprintClassEntries") doc.ReadSection(list);
                else if (list.Name == "BlueprintClasses") doc.ReadClasses(list);
                else if (list.Name == "Blueprints") doc.ReadBlueprints(list);
                else if (list.Name == "CubeBlocks") doc.ReadProducers(list);
            }
            return doc;
        }

        void ReadNote(Mark comment)
        {
            Match m = NoteText.Match(comment.Comment);
            if (!m.Success) return;
            NoteRef note = new NoteRef();
            note.Key = m.Groups[1].Value;
            note.Start = comment.Start;
            note.End = comment.End;
            Notes.Add(note);
        }

        void ReadSection(Mark list)
        {
            SectionRef s = new SectionRef();
            s.Start = list.Start;
            s.End = list.End;
            s.InnerStart = list.InnerStart;
            s.InnerEnd = list.InnerEnd;
            s.Empty = list.Empty;
            Sections.Add(s);
            foreach (Mark m in list.Children)
            {
                if (m.IsComment) { ReadNote(m); continue; }
                if (m.Name != "Entry") continue;
                EntryRef e = new EntryRef();
                MarkAttribute cls = m.Attribute("Class");
                if (cls != null)
                {
                    e.Class = cls.Value.Trim();
                    e.ClassStart = cls.ValueStart;
                    e.ClassLength = cls.Raw.Length;
                }
                e.Key = (m.Value("BlueprintSubtypeId") ?? "").Trim();
                e.TypeId = (m.Value("BlueprintTypeId") ?? "").Trim();
                string enabled = m.ChildText("Enabled", Text);
                e.Enabled = !string.Equals(enabled, "false", StringComparison.OrdinalIgnoreCase);
                e.Start = m.Start;
                e.End = m.End;
                Entries.Add(e);
            }
        }

        void ReadClasses(Mark list)
        {
            foreach (Mark m in list.Elements("Class"))
            {
                string type, subtype;
                if (!ReadId(m, out type, out subtype) || subtype.Length == 0) continue;
                ClassDef c = new ClassDef();
                c.Subtype = subtype;
                c.DisplayName = m.ChildText("DisplayName", Text) ?? "";
                Classes.Add(c);
            }
        }

        void ReadBlueprints(Mark list)
        {
            foreach (Mark m in list.Elements("Blueprint"))
            {
                string type, subtype;
                if (!ReadId(m, out type, out subtype) || subtype.Length == 0) continue;
                BlueprintDef b = new BlueprintDef();
                b.Subtype = subtype;
                b.DisplayName = m.ChildText("DisplayName", Text) ?? "";
                b.Public = !string.Equals(m.ChildText("Public", Text), "false", StringComparison.OrdinalIgnoreCase);
                Mark result = m.Child("Result");
                if (result == null)
                {
                    Mark results = m.Child("Results");
                    if (results != null) result = results.Child("Item");
                }
                if (result != null)
                {
                    b.ResultType = Short(result.Value("TypeId") ?? result.Value("Type") ?? "");
                    b.ResultSubtype = (result.Value("SubtypeId") ?? result.Value("Subtype") ?? "").Trim();
                }
                Blueprints.Add(b);
            }
        }

        void ReadProducers(Mark list)
        {
            foreach (Mark m in list.Elements("Definition"))
            {
                Mark classes = m.Child("BlueprintClasses");
                if (classes == null) continue;
                string type, subtype;
                if (!ReadId(m, out type, out subtype)) continue;
                Producer p = new Producer();
                p.Id = new BlockId(type, subtype);
                p.DisplayName = m.ChildText("DisplayName", Text) ?? "";
                foreach (Mark c in classes.Elements("Class"))
                {
                    string name = c.Text(Text);
                    if (name.Length > 0 && !p.Classes.Contains(name)) p.Classes.Add(name);
                }
                Producers.Add(p);
            }
        }

        bool ReadId(Mark definition, out string type, out string subtype)
        {
            type = subtype = "";
            Mark id = definition.Child("Id");
            if (id == null) return false;
            type = (id.Value("Type") ?? id.ChildText("TypeId", Text) ?? "").Trim();
            subtype = (id.Value("Subtype") ?? id.ChildText("SubtypeId", Text) ?? "").Trim();
            return type.Length > 0;
        }

        static string Short(string type)
        {
            type = (type ?? "").Trim();
            return type.StartsWith(BlockId.Prefix, StringComparison.Ordinal) ? type.Substring(BlockId.Prefix.Length) : type;
        }

        /// <summary>The entries for one blueprint that put it into a class.</summary>
        public List<EntryRef> EntriesFor(string key)
        {
            List<EntryRef> found = new List<EntryRef>();
            foreach (EntryRef e in Entries)
            {
                if (e.Enabled && string.Equals(e.Key, key, StringComparison.Ordinal)) found.Add(e);
            }
            return found;
        }

        public NoteRef NoteFor(string key)
        {
            foreach (NoteRef n in Notes)
            {
                if (string.Equals(n.Key, key, StringComparison.Ordinal)) return n;
            }
            return null;
        }

        /// <summary>
        /// What the file says, one line per entry and note, sorted. A save compares this
        /// with what was wanted before anything is written.
        /// </summary>
        public List<string> Says()
        {
            List<string> all = new List<string>();
            foreach (EntryRef e in Entries)
            {
                all.Add("entry " + e.Class + " = " + e.Key + (e.TypeId.Length > 0 ? " type " + e.TypeId : "") + (e.Enabled ? "" : " off"));
            }
            foreach (NoteRef n in Notes) all.Add("note " + n.Key);
            all.Sort(StringComparer.Ordinal);
            return all;
        }

        // ---------------------------------------------------------------- changing

        public static string EntryLine(string cls, string key)
        {
            return "<Entry Class=\"" + SbcDocument.Escape(cls) + "\" BlueprintSubtypeId=\"" + SbcDocument.Escape(key) + "\" />";
        }

        public static string NoteLine(string key)
        {
            return "<!-- " + OnPurposeWords + " " + key + " -->";
        }

        /// <summary>A comment cannot hold "--", so such a name cannot be noted.</summary>
        public static bool CanNote(string key)
        {
            return !string.IsNullOrEmpty(key) && key.IndexOf("--", StringComparison.Ordinal) < 0
                && !key.EndsWith("-", StringComparison.Ordinal) && key.IndexOfAny(new[] { '\r', '\n' }) < 0
                && key == key.Trim();
        }

        /// <summary>
        /// The text with one more line: behind <paramref name="after"/>, an entry of this
        /// file, or at the end of the file's last list of entries. A file without a list
        /// gets one.
        /// </summary>
        public string WithLine(string line, EntryRef after)
        {
            if (after != null) return InsertAfter(after.Start, after.End, line);
            if (Sections.Count == 0) return WithSection(line);

            SectionRef s = Sections[Sections.Count - 1];
            int lastStart = -1, lastEnd = -1;
            foreach (EntryRef e in Entries)
            {
                if (e.Start >= s.InnerStart && e.End <= s.InnerEnd && e.End > lastEnd) { lastStart = e.Start; lastEnd = e.End; }
            }
            foreach (NoteRef n in Notes)
            {
                if (n.Start >= s.InnerStart && n.End <= s.InnerEnd && n.End > lastEnd) { lastStart = n.Start; lastEnd = n.End; }
            }
            if (lastEnd >= 0) return InsertAfter(lastStart, lastEnd, line);

            string sectionIndent = IndentAt(s.Start) ?? LineIndent(s.Start);
            string unit = IndentUnit();
            if (s.Empty)
            {
                string open = "<BlueprintClassEntries>" + NewLine + sectionIndent + unit + line + NewLine
                            + sectionIndent + "</BlueprintClassEntries>";
                return Text.Substring(0, s.Start) + open + Text.Substring(s.End);
            }
            string closeIndent = IndentAt(s.InnerEnd);
            if (closeIndent != null)
            {
                int lineStart = LineStart(s.InnerEnd);
                return Text.Substring(0, lineStart) + closeIndent + unit + line + NewLine + Text.Substring(lineStart);
            }
            return Text.Substring(0, s.InnerEnd) + NewLine + sectionIndent + unit + line + NewLine + sectionIndent
                 + Text.Substring(s.InnerEnd);
        }

        string InsertAfter(int start, int end, string line)
        {
            string indent = IndentAt(start) ?? LineIndent(start);
            int eol = Text.IndexOf('\n', end);
            string rest = eol < 0 ? Text.Substring(end) : Text.Substring(end, eol - end);
            // A comment behind the entry on its line stays with it.
            if (Comments.Replace(rest, "").Trim().Length == 0)
            {
                if (eol < 0) return Text + NewLine + indent + line;
                return Text.Substring(0, eol + 1) + indent + line + NewLine + Text.Substring(eol + 1);
            }
            return Text.Substring(0, end) + NewLine + indent + line + NewLine + indent + Text.Substring(end).TrimStart(' ', '\t');
        }

        string WithSection(string line)
        {
            if (root == null || root.Empty || Problem != null)
            {
                throw new InvalidDataException("The file is not a list of definitions that can be added to.\n" + Path);
            }
            string unit = IndentUnit();
            int close = root.InnerEnd;
            string closeIndent = IndentAt(close);
            string outer = closeIndent ?? LineIndent(root.Start);
            string block = outer + unit + "<BlueprintClassEntries>" + NewLine
                         + outer + unit + unit + line + NewLine
                         + outer + unit + "</BlueprintClassEntries>" + NewLine;
            if (closeIndent != null)
            {
                int lineStart = LineStart(close);
                return Text.Substring(0, lineStart) + block + Text.Substring(lineStart);
            }
            return Text.Substring(0, close) + NewLine + block + outer + Text.Substring(close);
        }

        /// <summary>The text without what stands from <paramref name="start"/> to <paramref name="end"/>, and without its line when nothing else is on it.</summary>
        public string Without(int start, int end)
        {
            string indent = IndentAt(start);
            int eol = Text.IndexOf('\n', end);
            string rest = eol < 0 ? Text.Substring(end) : Text.Substring(end, eol - end);
            if (indent != null && rest.Trim().Length == 0)
            {
                int lineStart = LineStart(start);
                return Text.Substring(0, lineStart) + (eol < 0 ? "" : Text.Substring(eol + 1));
            }
            return Text.Substring(0, start) + Text.Substring(end);
        }

        /// <summary>The text with an entry moved to another class, where it stands.</summary>
        public string WithClass(EntryRef e, string cls)
        {
            if (e.ClassStart < 0) throw new InvalidDataException("The entry has no class to change.\n" + Path);
            return Text.Substring(0, e.ClassStart) + SbcDocument.Escape(cls) + Text.Substring(e.ClassStart + e.ClassLength);
        }

        /// <summary>The indent step this file uses.</summary>
        public string IndentUnit()
        {
            foreach (SectionRef s in Sections)
            {
                string a = IndentAt(s.Start);
                if (a == null) continue;
                foreach (EntryRef e in Entries)
                {
                    if (e.Start < s.InnerStart || e.End > s.InnerEnd) continue;
                    string b = IndentAt(e.Start);
                    if (b != null && b.Length > a.Length && b.StartsWith(a, StringComparison.Ordinal)) return b.Substring(a.Length);
                }
            }
            if (root != null)
            {
                string outer = IndentAt(root.Start) ?? "";
                foreach (Mark child in root.Children)
                {
                    if (child.IsComment) continue;
                    string inner = IndentAt(child.Start);
                    if (inner != null && inner.Length > outer.Length && inner.StartsWith(outer, StringComparison.Ordinal))
                    {
                        return inner.Substring(outer.Length);
                    }
                }
            }
            return Text.IndexOf("\n\t", StringComparison.Ordinal) >= 0 ? "\t" : "  ";
        }

        int LineStart(int at)
        {
            int nl = at == 0 ? -1 : Text.LastIndexOf('\n', at - 1);
            return nl + 1;
        }

        /// <summary>The blanks in front of this place, or null when something else is on its line before it.</summary>
        string IndentAt(int at)
        {
            int start = LineStart(at);
            string s = Text.Substring(start, at - start);
            return s.Trim().Length == 0 ? s : null;
        }

        /// <summary>The blanks the line of this place starts with.</summary>
        string LineIndent(int at)
        {
            int start = LineStart(at), p = start;
            while (p < at && (Text[p] == ' ' || Text[p] == '\t')) p++;
            return Text.Substring(start, p - start);
        }
    }
}
