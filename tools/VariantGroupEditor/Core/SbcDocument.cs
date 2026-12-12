using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace VariantGroupEditor.Core
{
    /// <summary>One &lt;BlockVariantGroup&gt; of a definition file.</summary>
    public sealed class SbcGroup
    {
        public string Subtype = "";
        public string Icon;
        public string DisplayName;
        public string Description;
        public readonly List<BlockId> Blocks = new List<BlockId>();

        /// <summary>
        /// Blocks of the game's group the mod's author does not want. They are kept in the
        /// file as comments ("Left out on purpose: Type/Subtype"), so the knowledge travels
        /// with the mod.
        /// </summary>
        public readonly List<BlockId> LeftOut = new List<BlockId>();

        // Places in the document's text.
        internal int Start, End;
        internal int CloseStart;
        internal bool HasBlocks;
        internal int BlocksStart, InnerStart, InnerEnd, BlocksEnd;
        internal readonly List<Item> Items = new List<Item>();

        internal struct Item
        {
            public int Start, End;
            public BlockId Id;
        }
    }

    /// <summary>
    /// A definition file (.sbc) as text. The variant groups are found in the text and
    /// changed in the text, so everything else in the file (comments, blank lines, the way
    /// it is indented, its line ends and its encoding) stays as its author wrote it.
    /// </summary>
    public sealed class SbcDocument
    {
        public const string LeftOutWords = "Left out on purpose:";

        public string Path;
        public string Text;
        public string NewLine = "\r\n";
        public Encoding Encoding = new UTF8Encoding(false);
        public readonly List<SbcGroup> Groups = new List<SbcGroup>();

        /// <summary>True when the file has a &lt;BlockVariantGroups&gt; list, even an empty one.</summary>
        public bool HasSection;

        static readonly RegexOptions Opt = RegexOptions.Singleline | RegexOptions.CultureInvariant;
        static readonly Regex GroupOpen = new Regex(@"<BlockVariantGroup(?=[\s/>])[^>]*>", Opt);
        static readonly Regex GroupClose = new Regex(@"</BlockVariantGroup\s*>", Opt);
        static readonly Regex IdTag = new Regex(@"<Id(?=[\s/>])([^>]*)>", Opt);
        static readonly Regex IdClose = new Regex(@"</Id\s*>", Opt);
        static readonly Regex BlocksOpen = new Regex(@"<Blocks\s*(/?)>", Opt);
        static readonly Regex BlocksClose = new Regex(@"</Blocks\s*>", Opt);
        static readonly Regex BlockItem = new Regex(@"<Block(?=[\s/>])([^>]*?)(?:/>|>(.*?)</Block\s*>)", Opt);
        static readonly Regex SectionOpen = new Regex(@"<BlockVariantGroups\s*(/?)>", Opt);
        static readonly Regex SectionClose = new Regex(@"</BlockVariantGroups\s*>", Opt);
        static readonly Regex RootClose = new Regex(@"</Definitions\s*>", Opt);
        static readonly Regex LeftOutComment = new Regex(
            @"<!--\s*" + LeftOutWords + @"\s*([^\s/]+)\s*/\s*(.*?)\s*-->", Opt);
        static readonly Regex LeftOutLine = new Regex(
            @"(\r?\n)?[ \t]*<!--\s*" + LeftOutWords + @".*?-->", Opt);

        // ---------------------------------------------------------------- reading

        public static SbcDocument Load(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            Encoding encoding;
            string text = Decode(bytes, out encoding);
            SbcDocument doc = Parse(text);
            doc.Path = path;
            doc.Encoding = encoding;
            return doc;
        }

        /// <summary>Bytes to text, remembering how to write the same bytes again.</summary>
        public static string Decode(byte[] bytes, out Encoding encoding)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                encoding = new UTF8Encoding(true);
                return encoding.GetString(bytes, 3, bytes.Length - 3);
            }
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                encoding = new UnicodeEncoding(false, true);
                return encoding.GetString(bytes, 2, bytes.Length - 2);
            }
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                encoding = new UnicodeEncoding(true, true);
                return encoding.GetString(bytes, 2, bytes.Length - 2);
            }
            try
            {
                encoding = new UTF8Encoding(false, true);
                string text = encoding.GetString(bytes);
                encoding = new UTF8Encoding(false);
                return text;
            }
            catch (ArgumentException)
            {
                // Not UTF-8. Latin 1 gives every byte back as it was.
                encoding = Encoding.GetEncoding(28591);
                return encoding.GetString(bytes);
            }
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

        public static SbcDocument Parse(string text)
        {
            SbcDocument doc = new SbcDocument();
            doc.Text = text;
            doc.NewLine = text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 || text.IndexOf('\n') < 0 ? "\r\n" : "\n";

            // The same text with comments blanked out, so a group that is commented out is not found.
            string masked = Mask(text);
            doc.HasSection = SectionOpen.IsMatch(masked);

            int at = 0;
            while (true)
            {
                Match open = GroupOpen.Match(masked, at);
                if (!open.Success) break;
                at = open.Index + open.Length;
                if (open.Value.EndsWith("/>", StringComparison.Ordinal)) continue;
                Match close = GroupClose.Match(masked, at);
                if (!close.Success) break;

                SbcGroup g = new SbcGroup();
                g.Start = open.Index;
                g.CloseStart = close.Index;
                g.End = close.Index + close.Length;
                ReadGroup(text, masked, at, close.Index, g);
                doc.Groups.Add(g);
                at = g.End;
            }
            return doc;
        }

        static void ReadGroup(string text, string masked, int from, int to, SbcGroup g)
        {
            Match id = IdTag.Match(masked, from, to - from);
            if (id.Success)
            {
                string subtype = Attribute(id.Groups[1].Value, "Subtype");
                if (subtype == null && !id.Value.EndsWith("/>", StringComparison.Ordinal))
                {
                    int idFrom = id.Index + id.Length;
                    Match idEnd = IdClose.Match(masked, idFrom, to - idFrom);
                    if (idEnd.Success) subtype = Element(masked, idFrom, idEnd.Index, "SubtypeId");
                }
                g.Subtype = subtype ?? "";
            }

            Match blocks = BlocksOpen.Match(masked, from, to - from);
            if (blocks.Success)
            {
                g.BlocksStart = blocks.Index;
                if (blocks.Groups[1].Length > 0)
                {
                    // <Blocks /> : an empty list.
                    g.BlocksEnd = blocks.Index + blocks.Length;
                }
                else
                {
                    int inner = blocks.Index + blocks.Length;
                    Match end = BlocksClose.Match(masked, inner, to - inner);
                    if (end.Success)
                    {
                        g.HasBlocks = true;
                        g.InnerStart = inner;
                        g.InnerEnd = end.Index;
                        g.BlocksEnd = end.Index + end.Length;
                        ReadBlocks(text, masked, g);
                    }
                    else
                    {
                        g.BlocksStart = 0;
                    }
                }
            }

            g.Icon = Element(masked, from, to, "Icon");
            g.DisplayName = Element(masked, from, to, "DisplayName");
            g.Description = Element(masked, from, to, "Description");
        }

        static void ReadBlocks(string text, string masked, SbcGroup g)
        {
            Match m = BlockItem.Match(masked, g.InnerStart, g.InnerEnd - g.InnerStart);
            while (m.Success)
            {
                string type = Attribute(m.Groups[1].Value, "Type");
                string subtype = Attribute(m.Groups[1].Value, "Subtype");
                if (m.Groups[2].Success)
                {
                    int a = m.Groups[2].Index, b = a + m.Groups[2].Length;
                    if (type == null) type = Element(masked, a, b, "TypeId");
                    if (subtype == null) subtype = Element(masked, a, b, "SubtypeId");
                }
                SbcGroup.Item item = new SbcGroup.Item();
                item.Start = m.Index;
                item.End = m.Index + m.Length;
                item.Id = new BlockId(type, subtype);
                g.Items.Add(item);
                g.Blocks.Add(item.Id);
                m = m.NextMatch();
                if (m.Success && m.Index >= g.InnerEnd) break;
            }

            Match c = LeftOutComment.Match(text, g.InnerStart, g.InnerEnd - g.InnerStart);
            while (c.Success && c.Index < g.InnerEnd)
            {
                BlockId id = new BlockId(Unescape(c.Groups[1].Value), Unescape(c.Groups[2].Value));
                if (!g.LeftOut.Contains(id)) g.LeftOut.Add(id);
                c = c.NextMatch();
            }
        }

        static string Mask(string text)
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
            return Unescape(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
        }

        static string Element(string masked, int from, int to, string name)
        {
            Match m = new Regex("<" + name + @"\s*>(.*?)</" + name + @"\s*>", Opt).Match(masked, from, to - from);
            return m.Success ? Unescape(m.Groups[1].Value.Trim()) : null;
        }

        public static string Unescape(string s)
        {
            if (s.IndexOf('&') < 0) return s;
            return s.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"")
                    .Replace("&apos;", "'").Replace("&amp;", "&");
        }

        public static string Escape(string s)
        {
            return (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        public SbcGroup Find(string subtype)
        {
            foreach (SbcGroup g in Groups)
            {
                if (string.Equals(g.Subtype, subtype, StringComparison.Ordinal)) return g;
            }
            return null;
        }

        // ---------------------------------------------------------------- changing

        public static string BlockLine(BlockId id)
        {
            return "<Block Type=\"" + Escape(id.LongType) + "\" Subtype=\"" + Escape(id.Subtype) + "\" />";
        }

        public static string LeftOutLineFor(BlockId id)
        {
            return "<!-- " + LeftOutWords + " " + id.Type + "/" + id.Subtype + " -->";
        }

        /// <summary>A comment cannot hold "--", so such a block cannot be noted as left out.</summary>
        public static bool CanNoteLeftOut(BlockId id)
        {
            string s = id.Type + "/" + id.Subtype;
            return s.IndexOf("--", StringComparison.Ordinal) < 0 && !s.EndsWith("-", StringComparison.Ordinal)
                && id.Subtype.IndexOf('/') < 0 && id.Type.IndexOfAny(new[] { ' ', '\t', '/' }) < 0;
        }

        /// <summary>
        /// The file's text with this group's block list set to <paramref name="blocks"/>, in that
        /// order. Lines of blocks that stay are kept as they are, with what stands before them.
        /// </summary>
        public string WithBlocks(SbcGroup g, IList<BlockId> blocks, IList<BlockId> leftOut)
        {
            string nl = NewLine;
            string groupIndent = IndentAt(g.Start) ?? "";

            if (!g.HasBlocks)
            {
                string unit = groupIndent.IndexOf('\t') >= 0 ? "\t" : "  ";
                string child = groupIndent + unit;
                StringBuilder made = new StringBuilder();
                made.Append("<Blocks>");
                AppendNew(made, blocks, leftOut, nl, child + unit);
                made.Append(nl).Append(child).Append("</Blocks>");
                if (g.BlocksStart > 0)
                {
                    return Text.Substring(0, g.BlocksStart) + made + Text.Substring(g.BlocksEnd);
                }
                // No list at all: put one in front of the group's end.
                int lineStart = LineStart(g.CloseStart);
                bool ownLine = Text.Substring(lineStart, g.CloseStart - lineStart).Trim().Length == 0;
                if (ownLine)
                {
                    return Text.Substring(0, lineStart) + child + made + nl + Text.Substring(lineStart);
                }
                return Text.Substring(0, g.CloseStart) + nl + child + made + nl + groupIndent + Text.Substring(g.CloseStart);
            }

            string blocksIndent = IndentAt(g.BlocksStart) ?? groupIndent;
            string itemIndent = g.Items.Count > 0 ? IndentAt(g.Items[0].Start) : null;
            if (itemIndent == null) itemIndent = blocksIndent + (blocksIndent.IndexOf('\t') >= 0 ? "\t" : "  ");

            // What stands in front of each block (line break, indent, maybe a comment), and behind the last.
            int n = g.Items.Count;
            string[] lead = new string[n];
            for (int i = 0; i < n; i++)
            {
                int from = i == 0 ? g.InnerStart : g.Items[i - 1].End;
                lead[i] = LeftOutLine.Replace(Text.Substring(from, g.Items[i].Start - from), "");
            }
            int tailFrom = n == 0 ? g.InnerStart : g.Items[n - 1].End;
            string tail = LeftOutLine.Replace(Text.Substring(tailFrom, g.InnerEnd - tailFrom), "");

            // Which old line each wanted block takes.
            bool[] used = new bool[n];
            int[] plan = new int[blocks.Count];
            for (int b = 0; b < blocks.Count; b++)
            {
                plan[b] = -1;
                for (int i = 0; i < n; i++)
                {
                    if (!used[i] && g.Items[i].Id.Equals(blocks[b]))
                    {
                        used[i] = true;
                        plan[b] = i;
                        break;
                    }
                }
            }

            // A comment in front of a block that goes is handed to the next block that stays.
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
            for (int b = 0; b < blocks.Count; b++)
            {
                int i = plan[b];
                if (i >= 0)
                {
                    inner.Append(lead[i]).Append(Text, g.Items[i].Start, g.Items[i].End - g.Items[i].Start);
                }
                else
                {
                    inner.Append(nl).Append(itemIndent).Append(BlockLine(blocks[b]));
                }
            }
            if (leftOut != null)
            {
                foreach (BlockId id in leftOut)
                {
                    if (CanNoteLeftOut(id)) inner.Append(nl).Append(itemIndent).Append(LeftOutLineFor(id));
                }
            }
            if (tail.IndexOf('\n') < 0 && inner.ToString().IndexOf('\n') >= 0)
            {
                tail = tail.TrimEnd(' ', '\t') + nl + blocksIndent;
            }
            inner.Append(tail);

            return Text.Substring(0, g.InnerStart) + inner + Text.Substring(g.InnerEnd);
        }

        static void AppendNew(StringBuilder sb, IList<BlockId> blocks, IList<BlockId> leftOut, string nl, string indent)
        {
            foreach (BlockId id in blocks) sb.Append(nl).Append(indent).Append(BlockLine(id));
            if (leftOut == null) return;
            foreach (BlockId id in leftOut)
            {
                if (CanNoteLeftOut(id)) sb.Append(nl).Append(indent).Append(LeftOutLineFor(id));
            }
        }

        /// <summary>The lines of a new group. Each starts with one tab per level, which <see cref="WithNewGroup"/> turns into the file's own indent.</summary>
        public static List<string> GroupLines(string subtype, string icon, string displayName, string description, IList<BlockId> blocks)
        {
            List<string> lines = new List<string>();
            lines.Add("<BlockVariantGroup>");
            lines.Add("\t<Id Type=\"MyObjectBuilder_BlockVariantGroup\" Subtype=\"" + Escape(subtype) + "\" />");
            if (!string.IsNullOrEmpty(icon)) lines.Add("\t<Icon>" + Escape(icon) + "</Icon>");
            if (!string.IsNullOrEmpty(displayName)) lines.Add("\t<DisplayName>" + Escape(displayName) + "</DisplayName>");
            if (!string.IsNullOrEmpty(description)) lines.Add("\t<Description>" + Escape(description) + "</Description>");
            lines.Add("\t<Blocks>");
            if (blocks != null)
            {
                foreach (BlockId id in blocks) lines.Add("\t\t" + BlockLine(id));
            }
            lines.Add("\t</Blocks>");
            lines.Add("</BlockVariantGroup>");
            return lines;
        }

        /// <summary>The indent step this file uses.</summary>
        public string IndentUnit()
        {
            foreach (SbcGroup g in Groups)
            {
                string a = IndentAt(g.Start), b = g.BlocksStart > 0 ? IndentAt(g.BlocksStart) : null;
                if (a != null && b != null && b.Length > a.Length && b.StartsWith(a, StringComparison.Ordinal))
                {
                    return b.Substring(a.Length);
                }
            }
            return Text.IndexOf("\n\t", StringComparison.Ordinal) >= 0 ? "\t" : "  ";
        }

        /// <summary>
        /// The indents of a group, of what is in it and of its blocks. They are taken from a
        /// group the file has, so a file that mixes tabs and blanks gets its own mix again.
        /// </summary>
        string[] GroupIndents(string sectionIndent)
        {
            string unit = IndentUnit();
            foreach (SbcGroup g in Groups)
            {
                string a = IndentAt(g.Start);
                string b = g.BlocksStart > 0 ? IndentAt(g.BlocksStart) : null;
                string c = g.Items.Count > 0 ? IndentAt(g.Items[0].Start) : null;
                if (a != null && b != null && c != null) return new[] { a, b, c };
            }
            string first = Groups.Count > 0 ? IndentAt(Groups[0].Start) : null;
            if (first == null) first = sectionIndent + unit;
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

        /// <summary>The file's text with one more group at the end of its list. The lines come from <see cref="GroupLines"/>.</summary>
        public string WithNewGroup(IList<string> lines)
        {
            string nl = NewLine;
            string masked = Mask(Text);
            string unit = IndentUnit();

            Match close = null;
            for (Match m = SectionClose.Match(masked); m.Success; m = m.NextMatch()) close = m;
            if (close != null)
            {
                string sectionIndent = IndentAt(close.Index) ?? "";
                return InsertLines(close.Index, Indented(lines, GroupIndents(sectionIndent)), sectionIndent);
            }

            // No list yet: make one, in place of an empty <BlockVariantGroups /> or at the end of the file.
            Match empty = SectionOpen.Match(masked);
            if (empty.Success && empty.Groups[1].Length > 0)
            {
                string indent = IndentAt(empty.Index) ?? "";
                List<string> section = Section(lines, indent, unit);
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < section.Count; i++)
                {
                    if (i > 0) sb.Append(nl);
                    sb.Append(i == 0 ? section[i].Substring(indent.Length) : section[i]);
                }
                return Text.Substring(0, empty.Index) + sb + Text.Substring(empty.Index + empty.Length);
            }

            Match root = null;
            for (Match m = RootClose.Match(masked); m.Success; m = m.NextMatch()) root = m;
            if (root == null) throw new InvalidDataException("The file has no <Definitions> to put a group into.");
            string rootIndent = IndentAt(root.Index) ?? "";
            return InsertLines(root.Index, Section(lines, rootIndent + unit, unit), rootIndent);
        }

        /// <summary>
        /// The file's text without this group. Its lines go as a whole when nothing else is
        /// on them, everything around it stays as it is, an emptied list of groups too.
        /// </summary>
        public string WithoutGroup(SbcGroup g)
        {
            int start = g.Start, end = g.End;
            int lineStart = LineStart(start);
            int lineEnd = Text.IndexOf('\n', end);
            lineEnd = lineEnd < 0 ? Text.Length : lineEnd + 1;
            if (Text.Substring(lineStart, start - lineStart).Trim().Length == 0 && Text.Substring(end, lineEnd - end).Trim().Length == 0)
            {
                start = lineStart;
                end = lineEnd;
            }
            return Text.Substring(0, start) + Text.Substring(end);
        }

        /// <summary>
        /// Looks at a text a group was taken out of before it is written: still XML, one group
        /// fewer, and every other group as it was. Null when all is well.
        /// </summary>
        public string CheckRemoved(string text, SbcGroup gone)
        {
            string xml = XmlProblem(text);
            if (xml != null) return "The changed file would not be valid XML: " + xml;
            List<SbcGroup> left = Parse(text).Groups;
            if (left.Count != Groups.Count - 1) return "Taking out " + gone.Subtype + " would change the number of groups by more than one.";
            int at = 0;
            foreach (SbcGroup g in Groups)
            {
                if (ReferenceEquals(g, gone)) continue;
                SbcGroup now = left[at++];
                if (now.Subtype != g.Subtype || !Same(now.Blocks, g.Blocks) || !Same(now.LeftOut, g.LeftOut))
                {
                    return "Taking out " + gone.Subtype + " would change the group " + g.Subtype + " too.";
                }
            }
            return null;
        }

        static List<string> Section(IList<string> lines, string indent, string unit)
        {
            List<string> section = new List<string>();
            section.Add(indent + "<BlockVariantGroups>");
            section.AddRange(Indented(lines, new[] { indent + unit, indent + unit + unit, indent + unit + unit + unit }));
            section.Add(indent + "</BlockVariantGroups>");
            return section;
        }

        string InsertLines(int before, IList<string> lines, string closeIndent)
        {
            string nl = NewLine;
            int lineStart = LineStart(before);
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

        /// <summary>A new definition file with an empty list of groups.</summary>
        public static string NewFileText()
        {
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n"
                 + "<Definitions xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n"
                 + "  <BlockVariantGroups>\r\n"
                 + "  </BlockVariantGroups>\r\n"
                 + "</Definitions>\r\n";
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

        // ---------------------------------------------------------------- checking

        /// <summary>
        /// Looks at a changed text before it is written: it must still be XML, and the group
        /// must read back as exactly the blocks that were asked for. Null when all is well.
        /// </summary>
        public static string Check(string text, string subtype, IList<BlockId> blocks, IList<BlockId> leftOut)
        {
            string xml = XmlProblem(text);
            if (xml != null) return "The changed file would not be valid XML: " + xml;

            SbcGroup g = Parse(text).Find(subtype);
            if (g == null) return "The group " + subtype + " is not in the changed file.";
            if (!Same(g.Blocks, blocks)) return "The group " + subtype + " does not read back as it was set.";
            if (leftOut != null)
            {
                List<BlockId> notable = new List<BlockId>();
                foreach (BlockId id in leftOut)
                {
                    if (CanNoteLeftOut(id)) notable.Add(id);
                }
                if (!Same(g.LeftOut, notable)) return "The left out blocks of " + subtype + " do not read back as they were set.";
            }
            return null;
        }

        public static string XmlProblem(string text)
        {
            try
            {
                XmlReaderSettings settings = new XmlReaderSettings();
                settings.DtdProcessing = DtdProcessing.Prohibit;
                settings.XmlResolver = null;
                using (XmlReader reader = XmlReader.Create(new StringReader(text), settings))
                {
                    while (reader.Read()) { }
                }
                return null;
            }
            catch (XmlException e)
            {
                return e.Message;
            }
        }

        public static bool Same(IList<BlockId> a, IList<BlockId> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (!a[i].Equals(b[i])) return false;
            }
            return true;
        }
    }
}
