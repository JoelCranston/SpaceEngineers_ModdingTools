using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using VariantGroupEditor.Core;

namespace ProgressionEditor.Core
{
    /// <summary>One item of a list in a file's text, with its place.</summary>
    internal struct Item
    {
        public int Start, End;
        public string Key;
    }

    /// <summary>A list in a file's text: &lt;UnlockedByGroups&gt; of a block or &lt;Members&gt; of a group.</summary>
    internal sealed class ListPlace
    {
        /// <summary>The element is there, maybe only as &lt;Name /&gt;.</summary>
        public bool Exists;
        /// <summary>It has an opening and a closing tag, so there is an inside to change.</summary>
        public bool Open;
        public int Start, End, InnerStart, InnerEnd;
        public readonly List<Item> Items = new List<Item>();
    }

    /// <summary>One &lt;ResearchBlock&gt;: a block and the groups that unlock it.</summary>
    public sealed class ResearchEntry
    {
        public BlockId Id;
        public readonly List<string> Groups = new List<string>();
        internal int Start, End, CloseStart, IdStart = -1;
        internal ListPlace List = new ListPlace();
    }

    /// <summary>One &lt;ResearchGroup&gt;: building any of its members unlocks the blocks that name the group.</summary>
    public sealed class ResearchGroup
    {
        public string Subtype = "";
        public readonly List<BlockId> Members = new List<BlockId>();
        /// <summary>Members of the game's group the mod's author does not want, kept as comments in the list.</summary>
        public readonly List<BlockId> LeftOut = new List<BlockId>();
        internal int Start, End, CloseStart, IdStart = -1;
        internal ListPlace List = new ListPlace();
    }

    /// <summary>
    /// A definition file (.sbc) as text, with the research blocks and research groups found
    /// in it. Everything is changed in the text, so the rest of the file (comments, blank
    /// lines, indents, line ends, encoding) stays as its author wrote it. A change gives
    /// back the new text and leaves this document as it was: read the new text again
    /// (<see cref="Parse"/>) before the next change.
    /// </summary>
    public sealed class ResearchDocument
    {
        public const string FreeWords = "Always available on purpose:";
        public const string BlocksSection = "ResearchBlocks";
        public const string GroupsSection = "ResearchGroups";

        public string Path;
        public string Text;
        public string NewLine = "\r\n";
        public Encoding Encoding = new UTF8Encoding(false);
        public readonly List<ResearchEntry> Entries = new List<ResearchEntry>();
        public readonly List<ResearchGroup> Groups = new List<ResearchGroup>();

        /// <summary>
        /// Blocks the mod's author wants without progression although the game's blocks of
        /// their kind have it. Kept as comments ("Always available on purpose: Type/Subtype"),
        /// so the knowledge travels with the mod and the game does not see it.
        /// </summary>
        public readonly List<BlockId> Free = new List<BlockId>();

        /// <summary>True when the file has a &lt;ResearchBlocks&gt; list, even an empty one.</summary>
        public bool HasBlockSection;
        /// <summary>True when the file has a &lt;ResearchGroups&gt; list, even an empty one.</summary>
        public bool HasGroupSection;
        /// <summary>False for a file that is not there yet.</summary>
        public bool OnDisk = true;

        string masked;

        static readonly RegexOptions Opt = RegexOptions.Singleline | RegexOptions.CultureInvariant;
        static readonly Regex EntryOpen = new Regex(@"<ResearchBlock(?=[\s/>])[^>]*>", Opt);
        static readonly Regex EntryClose = new Regex(@"</ResearchBlock\s*>", Opt);
        static readonly Regex GroupOpen = new Regex(@"<ResearchGroup(?=[\s/>])[^>]*>", Opt);
        static readonly Regex GroupClose = new Regex(@"</ResearchGroup\s*>", Opt);
        static readonly Regex IdTag = new Regex(@"<Id(?=[\s/>])([^>]*)>", Opt);
        static readonly Regex IdClose = new Regex(@"</Id\s*>", Opt);
        static readonly Regex UnlockOpen = new Regex(@"<UnlockedByGroups\s*(/?)>", Opt);
        static readonly Regex UnlockClose = new Regex(@"</UnlockedByGroups\s*>", Opt);
        static readonly Regex UnlockItem = new Regex(@"<GroupSubtype\s*/>|<GroupSubtype\s*>(.*?)</GroupSubtype\s*>", Opt);
        static readonly Regex MembersOpen = new Regex(@"<Members\s*(/?)>", Opt);
        static readonly Regex MembersClose = new Regex(@"</Members\s*>", Opt);
        static readonly Regex MemberItem = new Regex(@"<BlockId(?=[\s/>])([^>]*?)(?:/>|>(.*?)</BlockId\s*>)", Opt);
        static readonly Regex RootClose = new Regex(@"</Definitions\s*>", Opt);
        static readonly Regex Xsi = new Regex(@"<Definitions(?=[\s>])[^>]*\sxmlns:xsi\s*=", Opt);
        static readonly Regex FreeComment = new Regex(@"<!--\s*" + FreeWords + @"\s*([^\s/]+)\s*/\s*(.*?)\s*-->", Opt);
        static readonly Regex LeftOutComment = new Regex(
            @"<!--\s*" + SbcDocument.LeftOutWords + @"\s*([^\s/]+)\s*/\s*(.*?)\s*-->", Opt);
        static readonly Regex LeftOutLine = new Regex(
            @"(\r?\n)?[ \t]*<!--\s*" + SbcDocument.LeftOutWords + @".*?-->", Opt);

        // ---------------------------------------------------------------- reading

        public static ResearchDocument Load(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            Encoding encoding;
            string text = SbcDocument.Decode(bytes, out encoding);
            ResearchDocument doc = Parse(text);
            doc.Path = path;
            doc.Encoding = encoding;
            return doc;
        }

        /// <summary>A file that is not there yet: empty, to be filled by the first change.</summary>
        public static ResearchDocument New(string path)
        {
            ResearchDocument doc = Parse(
                "<?xml version=\"1.0\"?>\r\n"
              + "<Definitions xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\r\n"
              + "</Definitions>\r\n");
            doc.Path = path;
            doc.OnDisk = false;
            return doc;
        }

        /// <summary>The same file with another text: what a change gave back, read again.</summary>
        public ResearchDocument With(string text)
        {
            ResearchDocument doc = Parse(text);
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

        /// <summary>True when a text could hold research definitions at all. Saves reading large files closely.</summary>
        public static bool Mentions(string text)
        {
            return text.IndexOf("<" + BlocksSection, StringComparison.Ordinal) >= 0
                || text.IndexOf("<" + GroupsSection, StringComparison.Ordinal) >= 0
                || text.IndexOf(FreeWords, StringComparison.Ordinal) >= 0;
        }

        public static ResearchDocument Parse(string text)
        {
            ResearchDocument doc = new ResearchDocument();
            doc.Text = text;
            doc.NewLine = text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 || text.IndexOf('\n') < 0 ? "\r\n" : "\n";

            // The same text with comments blanked out, so what is commented out is not found.
            string masked = Mask(text);
            doc.masked = masked;
            doc.HasBlockSection = new Regex("<" + BlocksSection + @"\s*/?>", Opt).IsMatch(masked);
            doc.HasGroupSection = new Regex("<" + GroupsSection + @"\s*/?>", Opt).IsMatch(masked);

            // Only what stands in the two lists counts: a block definition can have a
            // <ResearchGroup> of its own, an old field that is a name and not a group.
            foreach (KeyValuePair<int, int> section in Sections(masked, BlocksSection))
            {
            int at = section.Key;
            while (true)
            {
                Match open = EntryOpen.Match(masked, at, section.Value - at);
                if (!open.Success) break;
                at = open.Index + open.Length;
                if (open.Value.EndsWith("/>", StringComparison.Ordinal)) continue;
                Match close = EntryClose.Match(masked, at, section.Value - at);
                if (!close.Success) break;

                ResearchEntry e = new ResearchEntry();
                e.Start = open.Index;
                e.CloseStart = close.Index;
                e.End = close.Index + close.Length;
                string subtype;
                e.Id = new BlockId(ReadId(masked, at, close.Index, out e.IdStart, out subtype), subtype);
                e.List = ReadList(masked, at, close.Index, UnlockOpen, UnlockClose);
                if (e.List.Open)
                {
                    for (Match m = UnlockItem.Match(masked, e.List.InnerStart, e.List.InnerEnd - e.List.InnerStart);
                         m.Success && m.Index < e.List.InnerEnd; m = m.NextMatch())
                    {
                        Item item = new Item();
                        item.Start = m.Index;
                        item.End = m.Index + m.Length;
                        item.Key = m.Groups[1].Success ? SbcDocument.Unescape(m.Groups[1].Value.Trim()) : "";
                        e.List.Items.Add(item);
                        e.Groups.Add(item.Key);
                    }
                }
                doc.Entries.Add(e);
                at = e.End;
            }
            }

            foreach (KeyValuePair<int, int> section in Sections(masked, GroupsSection))
            {
            int at = section.Key;
            while (true)
            {
                Match open = GroupOpen.Match(masked, at, section.Value - at);
                if (!open.Success) break;
                at = open.Index + open.Length;
                if (open.Value.EndsWith("/>", StringComparison.Ordinal)) continue;
                Match close = GroupClose.Match(masked, at, section.Value - at);
                if (!close.Success) break;

                ResearchGroup g = new ResearchGroup();
                g.Start = open.Index;
                g.CloseStart = close.Index;
                g.End = close.Index + close.Length;
                string subtype;
                ReadId(masked, at, close.Index, out g.IdStart, out subtype);
                g.Subtype = subtype;
                g.List = ReadList(masked, at, close.Index, MembersOpen, MembersClose);
                if (g.List.Open)
                {
                    for (Match m = MemberItem.Match(masked, g.List.InnerStart, g.List.InnerEnd - g.List.InnerStart);
                         m.Success && m.Index < g.List.InnerEnd; m = m.NextMatch())
                    {
                        string type = Attribute(m.Groups[1].Value, "Type");
                        string sub = Attribute(m.Groups[1].Value, "Subtype");
                        if (m.Groups[2].Success)
                        {
                            int a = m.Groups[2].Index, b = a + m.Groups[2].Length;
                            if (type == null) type = Element(masked, a, b, "TypeId");
                            if (sub == null) sub = Element(masked, a, b, "SubtypeId");
                        }
                        BlockId id = new BlockId(type, sub);
                        Item item = new Item();
                        item.Start = m.Index;
                        item.End = m.Index + m.Length;
                        item.Key = id.ToString();
                        g.List.Items.Add(item);
                        g.Members.Add(id);
                    }
                    for (Match c = LeftOutComment.Match(text, g.List.InnerStart, g.List.InnerEnd - g.List.InnerStart);
                         c.Success && c.Index < g.List.InnerEnd; c = c.NextMatch())
                    {
                        BlockId id = new BlockId(SbcDocument.Unescape(c.Groups[1].Value), SbcDocument.Unescape(c.Groups[2].Value));
                        if (!g.LeftOut.Contains(id)) g.LeftOut.Add(id);
                    }
                }
                doc.Groups.Add(g);
                at = g.End;
            }
            }

            for (Match c = FreeComment.Match(text); c.Success; c = c.NextMatch())
            {
                BlockId id = new BlockId(SbcDocument.Unescape(c.Groups[1].Value), SbcDocument.Unescape(c.Groups[2].Value));
                if (!doc.Free.Contains(id)) doc.Free.Add(id);
            }
            return doc;
        }

        /// <summary>The insides of every list of this name in the text: where each starts and ends.</summary>
        static List<KeyValuePair<int, int>> Sections(string masked, string name)
        {
            List<KeyValuePair<int, int>> found = new List<KeyValuePair<int, int>>();
            Regex open = new Regex("<" + name + @"\s*>", Opt), close = new Regex("</" + name + @"\s*>", Opt);
            int at = 0;
            while (true)
            {
                Match o = open.Match(masked, at);
                if (!o.Success) break;
                Match c = close.Match(masked, o.Index + o.Length);
                if (!c.Success) break;
                found.Add(new KeyValuePair<int, int>(o.Index + o.Length, c.Index));
                at = c.Index + c.Length;
            }
            return found;
        }

        /// <summary>Reads an &lt;Id&gt;, written with attributes or with elements. Gives back the type.</summary>
        static string ReadId(string masked, int from, int to, out int idStart, out string subtype)
        {
            idStart = -1;
            subtype = "";
            Match id = IdTag.Match(masked, from, to - from);
            if (!id.Success) return "";
            idStart = id.Index;
            string type = Attribute(id.Groups[1].Value, "Type");
            string sub = Attribute(id.Groups[1].Value, "Subtype");
            if (!id.Value.EndsWith("/>", StringComparison.Ordinal))
            {
                int idFrom = id.Index + id.Length;
                Match idEnd = IdClose.Match(masked, idFrom, to - idFrom);
                if (idEnd.Success)
                {
                    if (type == null) type = Element(masked, idFrom, idEnd.Index, "TypeId");
                    if (sub == null) sub = Element(masked, idFrom, idEnd.Index, "SubtypeId");
                }
            }
            subtype = sub ?? "";
            return type ?? "";
        }

        static ListPlace ReadList(string masked, int from, int to, Regex open, Regex close)
        {
            ListPlace list = new ListPlace();
            Match m = open.Match(masked, from, to - from);
            if (!m.Success) return list;
            list.Exists = true;
            list.Start = m.Index;
            list.End = m.Index + m.Length;
            if (m.Groups[1].Length > 0) return list;
            int inner = m.Index + m.Length;
            Match end = close.Match(masked, inner, to - inner);
            if (!end.Success)
            {
                list.Exists = false;
                return list;
            }
            list.Open = true;
            list.InnerStart = inner;
            list.InnerEnd = end.Index;
            list.End = end.Index + end.Length;
            return list;
        }

        internal static string Mask(string text)
        {
            int at = text.IndexOf("<!--", StringComparison.Ordinal);
            if (at < 0) return text;
            StringBuilder sb = new StringBuilder(text);
            while (at >= 0)
            {
                int end = text.IndexOf("-->", at + 4, StringComparison.Ordinal);
                end = end < 0 ? text.Length : end + 3;
                for (int i = at; i < end; i++)
                {
                    if (sb[i] != '\r' && sb[i] != '\n') sb[i] = ' ';
                }
                at = text.IndexOf("<!--", end, StringComparison.Ordinal);
            }
            return sb.ToString();
        }

        static string Attribute(string tag, string name)
        {
            Match m = Regex.Match(tag, @"(?<![\w:.-])" + name + @"\s*=\s*(?:""([^""]*)""|'([^']*)')", Opt);
            if (!m.Success) return null;
            return SbcDocument.Unescape(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
        }

        static string Element(string masked, int from, int to, string name)
        {
            Match m = new Regex("<" + name + @"\s*>(.*?)</" + name + @"\s*>", Opt).Match(masked, from, to - from);
            if (m.Success) return SbcDocument.Unescape(m.Groups[1].Value.Trim());
            // <SubtypeId /> is an empty name, not a missing one.
            return new Regex("<" + name + @"\s*/>", Opt).Match(masked, from, to - from).Success ? "" : null;
        }

        /// <summary>Every entry for a block. More than one is a mistake of the file, but it happens.</summary>
        public List<ResearchEntry> EntriesFor(BlockId id)
        {
            List<ResearchEntry> found = new List<ResearchEntry>();
            foreach (ResearchEntry e in Entries)
            {
                if (e.Id.Equals(id)) found.Add(e);
            }
            return found;
        }

        public ResearchGroup FindGroup(string subtype)
        {
            ResearchGroup found = null;
            foreach (ResearchGroup g in Groups)
            {
                // The game keeps the last one of a name.
                if (string.Equals(g.Subtype, subtype, StringComparison.Ordinal)) found = g;
            }
            return found;
        }

        // ---------------------------------------------------------------- lines

        public static string GroupLine(string subtype)
        {
            return "<GroupSubtype>" + SbcDocument.Escape(subtype) + "</GroupSubtype>";
        }

        public static string MemberLine(BlockId id)
        {
            return "<BlockId Type=\"" + SbcDocument.Escape(id.LongType) + "\" Subtype=\"" + SbcDocument.Escape(id.Subtype) + "\" />";
        }

        public static string FreeLine(BlockId id)
        {
            return "<!-- " + FreeWords + " " + id.Type + "/" + id.Subtype + " -->";
        }

        /// <summary>A comment cannot hold "--", and the note is read back by its blanks and its slash.</summary>
        public static bool CanNote(BlockId id)
        {
            return SbcDocument.CanNoteLeftOut(id) && id.Subtype.IndexOfAny(new[] { ' ', '\t' }) < 0 && id.Subtype.Length > 0;
        }

        static string MemberLineOfKey(string key)
        {
            BlockId id;
            BlockId.TryParse(key, out id);
            return MemberLine(id);
        }

        static List<string> Keys(IList<BlockId> ids)
        {
            List<string> keys = new List<string>();
            foreach (BlockId id in ids) keys.Add(id.ToString());
            return keys;
        }

        // ---------------------------------------------------------------- changing blocks

        /// <summary>The file's text with this entry's groups set to <paramref name="groups"/>, in that order.</summary>
        public string WithGroups(ResearchEntry e, IList<string> groups)
        {
            string child = e.IdStart >= 0 ? IndentAt(e.IdStart) : null;
            return WithList(e.Start, e.CloseStart, e.List, "UnlockedByGroups", child, groups, GroupLine, null, null);
        }

        /// <summary>The file's text with one more entry at the end of its list of research blocks.</summary>
        public string WithEntry(BlockId id, IList<string> groups)
        {
            List<string> lines = new List<string>();
            lines.Add(Xsi.IsMatch(masked) ? "<ResearchBlock xsi:type=\"ResearchBlock\">" : "<ResearchBlock>");
            lines.Add("\t<Id Type=\"" + SbcDocument.Escape(id.LongType) + "\" Subtype=\"" + SbcDocument.Escape(id.Subtype) + "\" />");
            lines.Add("\t<UnlockedByGroups>");
            foreach (string g in groups) lines.Add("\t\t" + GroupLine(g));
            lines.Add("\t</UnlockedByGroups>");
            lines.Add("</ResearchBlock>");
            return Append(BlocksSection, lines, EntryIndents());
        }

        /// <summary>The file's text without this entry. Its lines go as a whole when nothing else is on them.</summary>
        public string WithoutEntry(ResearchEntry e)
        {
            return Cut(e.Start, e.End);
        }

        /// <summary>The file's text with a note that this block is to stay without progression.</summary>
        public string WithFreeNote(BlockId id)
        {
            if (Free.Contains(id) || !CanNote(id)) return Text;
            string[] indents = EntryIndents();
            return Append(BlocksSection, new[] { FreeLine(id) }, indents);
        }

        /// <summary>The file's text without the note for this block.</summary>
        public string WithoutFreeNote(BlockId id)
        {
            string text = Text;
            while (true)
            {
                Match found = null;
                for (Match c = FreeComment.Match(text); c.Success; c = c.NextMatch())
                {
                    BlockId noted = new BlockId(SbcDocument.Unescape(c.Groups[1].Value), SbcDocument.Unescape(c.Groups[2].Value));
                    if (noted.Equals(id)) { found = c; break; }
                }
                if (found == null) return text;
                text = Cut(text, found.Index, found.Index + found.Length);
            }
        }

        string[] EntryIndents()
        {
            for (int i = Entries.Count - 1; i >= 0; i--)
            {
                ResearchEntry e = Entries[i];
                string a = IndentAt(e.Start);
                string b = e.IdStart >= 0 ? IndentAt(e.IdStart) : null;
                string c = e.List.Items.Count > 0 ? IndentAt(e.List.Items[0].Start) : null;
                if (a != null && b != null && c != null) return new[] { a, b, c };
            }
            return null;
        }

        // ---------------------------------------------------------------- changing groups

        /// <summary>The file's text with this group's members set, in that order, and its "left out" notes.</summary>
        public string WithMembers(ResearchGroup g, IList<BlockId> members, IList<BlockId> leftOut)
        {
            List<string> notes = new List<string>();
            if (leftOut != null)
            {
                foreach (BlockId id in leftOut)
                {
                    if (SbcDocument.CanNoteLeftOut(id)) notes.Add(SbcDocument.LeftOutLineFor(id));
                }
            }
            string child = g.IdStart >= 0 ? IndentAt(g.IdStart) : null;
            return WithList(g.Start, g.CloseStart, g.List, "Members", child, Keys(members), MemberLineOfKey, notes, LeftOutLine);
        }

        /// <summary>The file's text with one more group at the end of its list of research groups.</summary>
        public string WithGroup(string subtype, IList<BlockId> members)
        {
            List<string> lines = new List<string>();
            lines.Add(Xsi.IsMatch(masked) ? "<ResearchGroup xsi:type=\"ResearchGroup\">" : "<ResearchGroup>");
            lines.Add("\t<Id Type=\"MyObjectBuilder_ResearchGroupDefinition\" Subtype=\"" + SbcDocument.Escape(subtype) + "\" />");
            lines.Add("\t<Members>");
            if (members != null)
            {
                foreach (BlockId id in members) lines.Add("\t\t" + MemberLine(id));
            }
            lines.Add("\t</Members>");
            lines.Add("</ResearchGroup>");
            string[] indents = null;
            for (int i = Groups.Count - 1; i >= 0 && indents == null; i--)
            {
                ResearchGroup g = Groups[i];
                string a = IndentAt(g.Start);
                string b = g.IdStart >= 0 ? IndentAt(g.IdStart) : null;
                string c = g.List.Items.Count > 0 ? IndentAt(g.List.Items[0].Start) : null;
                if (a != null && b != null && c != null) indents = new[] { a, b, c };
            }
            return Append(GroupsSection, lines, indents);
        }

        public string WithoutGroup(ResearchGroup g)
        {
            return Cut(g.Start, g.End);
        }

        // ---------------------------------------------------------------- the text work

        /// <summary>
        /// Sets a list to the wanted items. Lines of items that stay are kept as they are,
        /// with what stands before them, and new lines take the indent of the old ones.
        /// </summary>
        string WithList(int ownerStart, int ownerCloseStart, ListPlace list, string name, string childIndent,
            IList<string> keys, Func<string, string> line, IList<string> notes, Regex noteLine)
        {
            string nl = NewLine;
            string ownerIndent = IndentAt(ownerStart) ?? "";
            string unit = Unit();

            if (!list.Open)
            {
                string child = childIndent ?? ownerIndent + unit;
                StringBuilder made = new StringBuilder();
                made.Append('<').Append(name).Append('>');
                foreach (string key in keys) made.Append(nl).Append(child).Append(unit).Append(line(key));
                if (notes != null)
                {
                    foreach (string note in notes) made.Append(nl).Append(child).Append(unit).Append(note);
                }
                made.Append(nl).Append(child).Append("</").Append(name).Append('>');
                if (list.Exists) return Text.Substring(0, list.Start) + made + Text.Substring(list.End);
                // No list at all: put one in front of the owner's end.
                int lineStart = LineStart(Text, ownerCloseStart);
                bool ownLine = Text.Substring(lineStart, ownerCloseStart - lineStart).Trim().Length == 0;
                if (ownLine) return Text.Substring(0, lineStart) + child + made + nl + Text.Substring(lineStart);
                return Text.Substring(0, ownerCloseStart) + nl + child + made + nl + ownerIndent + Text.Substring(ownerCloseStart);
            }

            string listIndent = IndentAt(list.Start) ?? childIndent ?? ownerIndent + unit;
            string itemIndent = list.Items.Count > 0 ? IndentAt(list.Items[0].Start) : null;
            if (itemIndent == null) itemIndent = listIndent + unit;

            // What stands in front of each item (line break, indent, maybe a comment), and behind the last.
            int n = list.Items.Count;
            string[] lead = new string[n];
            for (int i = 0; i < n; i++)
            {
                int from = i == 0 ? list.InnerStart : list.Items[i - 1].End;
                lead[i] = Text.Substring(from, list.Items[i].Start - from);
                if (noteLine != null) lead[i] = noteLine.Replace(lead[i], "");
            }
            int tailFrom = n == 0 ? list.InnerStart : list.Items[n - 1].End;
            string tail = Text.Substring(tailFrom, list.InnerEnd - tailFrom);
            if (noteLine != null) tail = noteLine.Replace(tail, "");

            // Which old line each wanted item takes.
            bool[] used = new bool[n];
            int[] plan = new int[keys.Count];
            for (int k = 0; k < keys.Count; k++)
            {
                plan[k] = -1;
                for (int i = 0; i < n; i++)
                {
                    if (!used[i] && string.Equals(list.Items[i].Key, keys[k], StringComparison.Ordinal))
                    {
                        used[i] = true;
                        plan[k] = i;
                        break;
                    }
                }
            }

            // A comment in front of an item that goes is handed to the next item that stays.
            for (int i = 0; i < n; i++)
            {
                if (used[i] || lead[i].Trim().Length == 0) continue;
                int next = -1;
                for (int j = i + 1; j < n; j++)
                {
                    if (used[j]) { next = j; break; }
                }
                if (next >= 0) lead[next] = lead[i] + lead[next];
                else tail = lead[i] + tail;
            }

            StringBuilder inner = new StringBuilder();
            for (int k = 0; k < keys.Count; k++)
            {
                int i = plan[k];
                if (i >= 0) inner.Append(lead[i]).Append(Text, list.Items[i].Start, list.Items[i].End - list.Items[i].Start);
                else inner.Append(nl).Append(itemIndent).Append(line(keys[k]));
            }
            if (notes != null)
            {
                foreach (string note in notes) inner.Append(nl).Append(itemIndent).Append(note);
            }
            if (tail.IndexOf('\n') < 0 && inner.ToString().IndexOf('\n') >= 0)
            {
                tail = tail.TrimEnd(' ', '\t') + nl + listIndent;
            }
            inner.Append(tail);
            return Text.Substring(0, list.InnerStart) + inner + Text.Substring(list.InnerEnd);
        }

        /// <summary>
        /// Puts lines at the end of a list of the file, making the list when the file has
        /// none. A line starts with one tab per level below the list, which is turned into
        /// the file's own indents: those of <paramref name="indents"/> when given.
        /// </summary>
        string Append(string section, IList<string> lines, string[] indents)
        {
            string nl = NewLine;
            string unit = Unit();
            Regex closeTag = new Regex("</" + section + @"\s*>", Opt);
            Regex openTag = new Regex("<" + section + @"\s*(/?)>", Opt);

            Match close = null;
            for (Match m = closeTag.Match(masked); m.Success; m = m.NextMatch()) close = m;
            if (close != null)
            {
                string sectionIndent = IndentAt(close.Index);
                if (sectionIndent == null)
                {
                    // The list ends on a line with something in front: take the indent of where it starts.
                    Match open = openTag.Match(masked);
                    sectionIndent = (open.Success ? IndentAt(open.Index) : null) ?? "";
                }
                return InsertLines(close.Index, Indented(lines, indents ?? Steps(sectionIndent + unit, unit)), sectionIndent);
            }

            Match empty = openTag.Match(masked);
            if (empty.Success && empty.Groups[1].Length > 0)
            {
                string indent = IndentAt(empty.Index) ?? "";
                StringBuilder sb = new StringBuilder();
                sb.Append('<').Append(section).Append('>');
                foreach (string line in Indented(lines, indents ?? Steps(indent + unit, unit))) sb.Append(nl).Append(line);
                sb.Append(nl).Append(indent).Append("</").Append(section).Append('>');
                return Text.Substring(0, empty.Index) + sb + Text.Substring(empty.Index + empty.Length);
            }

            Match root = null;
            for (Match m = RootClose.Match(masked); m.Success; m = m.NextMatch()) root = m;
            if (root == null) throw new InvalidDataException("The file has no <Definitions> to put " + section + " into.");
            string rootIndent = IndentAt(root.Index) ?? "";
            List<string> all = new List<string>();
            all.Add(rootIndent + unit + "<" + section + ">");
            all.AddRange(Indented(lines, Steps(rootIndent + unit + unit, unit)));
            all.Add(rootIndent + unit + "</" + section + ">");
            return InsertLines(root.Index, all, rootIndent);
        }

        static string[] Steps(string first, string unit)
        {
            return new[] { first, first + unit, first + unit + unit };
        }

        static List<string> Indented(IList<string> lines, string[] indents)
        {
            List<string> result = new List<string>();
            foreach (string line in lines)
            {
                int depth = 0;
                while (depth < line.Length && line[depth] == '\t') depth++;
                result.Add(indents[Math.Min(depth, indents.Length - 1)] + line.Substring(depth));
            }
            return result;
        }

        string InsertLines(int before, IList<string> lines, string closeIndent)
        {
            string nl = NewLine;
            int lineStart = LineStart(Text, before);
            StringBuilder sb = new StringBuilder();
            if (Text.Substring(lineStart, before - lineStart).Trim().Length == 0)
            {
                foreach (string line in lines) sb.Append(line).Append(nl);
                return Text.Substring(0, lineStart) + sb + Text.Substring(lineStart);
            }
            foreach (string line in lines) sb.Append(nl).Append(line);
            sb.Append(nl).Append(closeIndent);
            return Text.Substring(0, before) + sb + Text.Substring(before);
        }

        string Cut(int start, int end) { return Cut(Text, start, end); }

        /// <summary>Takes a piece out of a text, with its lines when nothing else is on them.</summary>
        static string Cut(string text, int start, int end)
        {
            int lineStart = LineStart(text, start);
            int lineEnd = text.IndexOf('\n', end);
            lineEnd = lineEnd < 0 ? text.Length : lineEnd + 1;
            if (text.Substring(lineStart, start - lineStart).Trim().Length == 0 && text.Substring(end, lineEnd - end).Trim().Length == 0)
            {
                start = lineStart;
                end = lineEnd;
            }
            return text.Substring(0, start) + text.Substring(end);
        }

        /// <summary>The indent step this file uses.</summary>
        string Unit()
        {
            foreach (ResearchEntry e in Entries)
            {
                string a = IndentAt(e.Start), b = e.IdStart >= 0 ? IndentAt(e.IdStart) : null;
                if (a != null && b != null && b.Length > a.Length && b.StartsWith(a, StringComparison.Ordinal)) return b.Substring(a.Length);
            }
            foreach (ResearchGroup g in Groups)
            {
                string a = IndentAt(g.Start), b = g.IdStart >= 0 ? IndentAt(g.IdStart) : null;
                if (a != null && b != null && b.Length > a.Length && b.StartsWith(a, StringComparison.Ordinal)) return b.Substring(a.Length);
            }
            // No research in the file yet: the smallest indent any of its lines has.
            string least = null;
            int at = 0;
            while (at < Text.Length)
            {
                int end = at;
                while (end < Text.Length && (Text[end] == ' ' || Text[end] == '\t')) end++;
                if (end > at && end < Text.Length && Text[end] == '<' && (least == null || end - at < least.Length)) least = Text.Substring(at, end - at);
                int nl = Text.IndexOf('\n', end);
                if (nl < 0) break;
                at = nl + 1;
            }
            return least ?? "    ";
        }

        static int LineStart(string text, int at)
        {
            int nl = at == 0 ? -1 : text.LastIndexOf('\n', at - 1);
            return nl + 1;
        }

        /// <summary>The blanks in front of this place, or null when something else is on its line before it.</summary>
        string IndentAt(int at)
        {
            int start = LineStart(Text, at);
            string s = Text.Substring(start, at - start);
            return s.Trim().Length == 0 ? s : null;
        }

        // ---------------------------------------------------------------- checking

        /// <summary>
        /// What a file says, one line per thing, sorted: for comparing a changed text with
        /// what it was meant to become.
        /// </summary>
        public List<string> Says()
        {
            List<string> all = new List<string>();
            foreach (ResearchEntry e in Entries) all.Add("block " + e.Id + " = " + string.Join(",", e.Groups.ToArray()));
            foreach (ResearchGroup g in Groups)
            {
                all.Add("group " + g.Subtype + " = " + string.Join(",", Keys(g.Members).ToArray())
                    + " ; left out " + string.Join(",", Keys(g.LeftOut).ToArray()));
            }
            foreach (BlockId id in Free) all.Add("free " + id);
            all.Sort(StringComparer.Ordinal);
            return all;
        }
    }
}
