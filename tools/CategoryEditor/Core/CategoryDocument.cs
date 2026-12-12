using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using VariantGroupEditor.Core;

namespace CategoryEditor.Core
{
    /// <summary>One &lt;Category&gt; of a definition file: one line of the build menu (G), or a mod's blocks for one.</summary>
    public sealed class CategoryEntry
    {
        public const string GameType = "MyObjectBuilder_GuiBlockCategoryDefinition";

        /// <summary>The key. The game puts all categories of one name together, and sorts the menu by it.</summary>
        public string Name = "";

        /// <summary>What the menu shows, as written: a key of the game's texts or plain text.</summary>
        public string DisplayName = "";

        /// <summary>"Type/Subtype", or a subtype alone.</summary>
        public readonly List<string> Items = new List<string>();

        public bool Public = true;
        public bool IsBlockCategory = true;
        public bool IsShipCategory;
        public bool IsToolCategory;
        public bool IsAnimationCategory;
        public bool SearchBlocks = true;
        public bool ShowInCreative = true;
        public bool AvailableInSurvival = true;
        public bool StrictSearch;
        public string Dlc = "";

        /// <summary>The xsi:type as written, null when there is none.</summary>
        public string XsiType;

        // Places in the document's text.
        internal int Start, End;
        internal int OpenEnd;
        internal int IdEnd = -1;
        internal int NameStart = -1, NameEnd = -1;
        internal int DisplayStart = -1, DisplayEnd = -1;
        internal int ListStart = -1, ListEnd = -1;
        internal bool HasList;
        internal int InnerStart, InnerEnd;
        internal readonly List<Span> Spans = new List<Span>();

        internal struct Span
        {
            public int Start, End;
            public string Id;
        }
    }

    /// <summary>
    /// A definition file (.sbc) as text. The categories are found in the text and changed in
    /// the text, so everything else in the file (comments, blank lines, the way it is
    /// indented, its line ends and its encoding) stays as its author wrote it.
    /// </summary>
    public sealed class CategoryDocument
    {
        public string Path;
        public string Text;
        public string NewLine = "\r\n";
        public Encoding Encoding = new UTF8Encoding(false);
        public readonly List<CategoryEntry> Categories = new List<CategoryEntry>();

        /// <summary>True when the file has a &lt;CategoryClasses&gt; list, even an empty one.</summary>
        public bool HasSection;

        /// <summary>Why the game cannot read this file, or null. The game then skips the whole file.</summary>
        public string Unreadable;

        static readonly RegexOptions Opt = RegexOptions.Singleline | RegexOptions.CultureInvariant;
        static readonly Regex CategoryOpen = new Regex(@"<Category(?=[\s/>])([^>]*)>", Opt);
        static readonly Regex CategoryClose = new Regex(@"</Category\s*>", Opt);
        static readonly Regex IdClose = new Regex(@"</Id\s*>|<Id(?=[\s/>])[^>]*/>", Opt);
        static readonly Regex ListOpen = new Regex(@"<ItemIds\s*(/?)>", Opt);
        static readonly Regex ListClose = new Regex(@"</ItemIds\s*>", Opt);
        static readonly Regex Item = new Regex(@"<string\s*(?:/>|>(.*?)</string\s*>)", Opt);
        static readonly Regex SectionOpen = new Regex(@"<CategoryClasses\s*(/?)>", Opt);
        static readonly Regex SectionClose = new Regex(@"</CategoryClasses\s*>", Opt);
        static readonly Regex RootClose = new Regex(@"</Definitions\s*>", Opt);

        // ---------------------------------------------------------------- reading

        public static CategoryDocument Load(string path)
        {
            CategoryDocument doc = FromBytes(File.ReadAllBytes(path));
            doc.Path = path;
            return doc;
        }

        public static CategoryDocument FromBytes(byte[] bytes)
        {
            Encoding encoding;
            string text = SbcDocument.Decode(bytes, out encoding);
            CategoryDocument doc = Parse(text);
            doc.Encoding = encoding;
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

        /// <summary>True when a file's text may hold categories at all. Saves reading the others closely.</summary>
        public static bool MayHold(string text)
        {
            return text.IndexOf("<CategoryClasses", StringComparison.Ordinal) >= 0;
        }

        public static CategoryDocument Parse(string text)
        {
            CategoryDocument doc = new CategoryDocument();
            doc.Text = text;
            doc.NewLine = text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 || text.IndexOf('\n') < 0 ? "\r\n" : "\n";

            // The same text with comments blanked out, so a category that is commented out is not found.
            string masked = Mask(text);
            doc.HasSection = SectionOpen.IsMatch(masked);

            int at = 0;
            while (true)
            {
                Match open = CategoryOpen.Match(masked, at);
                if (!open.Success) break;
                at = open.Index + open.Length;
                if (open.Value.EndsWith("/>", StringComparison.Ordinal)) continue;
                Match close = CategoryClose.Match(masked, at);
                if (!close.Success) break;

                CategoryEntry c = new CategoryEntry();
                c.Start = open.Index;
                c.OpenEnd = at;
                c.End = close.Index + close.Length;
                c.XsiType = Attribute(open.Groups[1].Value, "xsi:type");
                Read(masked, at, close.Index, c);
                doc.Categories.Add(c);
                at = c.End;
            }

            string xml = SbcDocument.XmlProblem(text);
            if (xml != null)
            {
                doc.Unreadable = "it is not valid XML: " + xml;
            }
            else
            {
                foreach (CategoryEntry c in doc.Categories)
                {
                    if (c.XsiType != null && c.XsiType != CategoryEntry.GameType)
                    {
                        doc.Unreadable = "a category is marked as \"" + c.XsiType + "\", a type the game does not know";
                        break;
                    }
                }
            }
            return doc;
        }

        static void Read(string masked, int from, int to, CategoryEntry c)
        {
            Match id = IdClose.Match(masked, from, to - from);
            if (id.Success) c.IdEnd = id.Index + id.Length;

            Match list = ListOpen.Match(masked, from, to - from);
            int listFrom = to, listTo = to;
            if (list.Success)
            {
                c.ListStart = list.Index;
                listFrom = list.Index;
                if (list.Groups[1].Length > 0)
                {
                    // <ItemIds /> : an empty list.
                    c.ListEnd = list.Index + list.Length;
                    listTo = c.ListEnd;
                }
                else
                {
                    int inner = list.Index + list.Length;
                    Match end = ListClose.Match(masked, inner, to - inner);
                    if (end.Success)
                    {
                        c.HasList = true;
                        c.InnerStart = inner;
                        c.InnerEnd = end.Index;
                        c.ListEnd = end.Index + end.Length;
                        listTo = c.ListEnd;
                        Match m = Item.Match(masked, inner, end.Index - inner);
                        while (m.Success && m.Index < end.Index)
                        {
                            CategoryEntry.Span span = new CategoryEntry.Span();
                            span.Start = m.Index;
                            span.End = m.Index + m.Length;
                            span.Id = m.Groups[1].Success ? SbcDocument.Unescape(m.Groups[1].Value) : "";
                            c.Spans.Add(span);
                            c.Items.Add(span.Id);
                            m = m.NextMatch();
                        }
                    }
                    else
                    {
                        c.ListStart = -1;
                        listFrom = to;
                    }
                }
            }

            // The category's own elements stand in front of the list or behind it, never in it.
            Match name = Element(masked, from, to, listFrom, listTo, "Name");
            if (name != null)
            {
                c.NameStart = name.Index;
                c.NameEnd = name.Index + name.Length;
                c.Name = Value(name);
            }
            Match display = Element(masked, from, to, listFrom, listTo, "DisplayName");
            if (display != null)
            {
                c.DisplayStart = display.Index;
                c.DisplayEnd = display.Index + display.Length;
                c.DisplayName = Value(display);
            }
            c.Public = Flag(masked, from, to, listFrom, listTo, "Public", true);
            c.IsBlockCategory = Flag(masked, from, to, listFrom, listTo, "IsBlockCategory", true);
            c.IsShipCategory = Flag(masked, from, to, listFrom, listTo, "IsShipCategory", false);
            c.IsToolCategory = Flag(masked, from, to, listFrom, listTo, "IsToolCategory", false);
            c.IsAnimationCategory = Flag(masked, from, to, listFrom, listTo, "IsAnimationCategory", false);
            c.SearchBlocks = Flag(masked, from, to, listFrom, listTo, "SearchBlocks", true);
            c.ShowInCreative = Flag(masked, from, to, listFrom, listTo, "ShowInCreative", true);
            c.AvailableInSurvival = Flag(masked, from, to, listFrom, listTo, "AvailableInSurvival", true);
            c.StrictSearch = Flag(masked, from, to, listFrom, listTo, "StrictSearch", false);
            Match dlc = Element(masked, from, to, listFrom, listTo, "DLC");
            if (dlc != null) c.Dlc = Value(dlc).Trim();
        }

        /// <summary>The first element of this name between from and to, outside the list of items.</summary>
        static Match Element(string masked, int from, int to, int listFrom, int listTo, string name)
        {
            Regex r = new Regex("<" + name + @"\s*(?:/>|>(.*?)</" + name + @"\s*>)", Opt);
            Match m = r.Match(masked, from, to - from);
            while (m.Success && m.Index < to)
            {
                if (m.Index < listFrom || m.Index >= listTo) return m;
                m = m.NextMatch();
            }
            return null;
        }

        static string Value(Match element)
        {
            return element.Groups[1].Success ? SbcDocument.Unescape(element.Groups[1].Value) : "";
        }

        static bool Flag(string masked, int from, int to, int listFrom, int listTo, string name, bool unless)
        {
            Match m = Element(masked, from, to, listFrom, listTo, name);
            if (m == null) return unless;
            string v = Value(m).Trim();
            if (v == "true" || v == "1") return true;
            if (v == "false" || v == "0") return false;
            return unless;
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
            Match m = Regex.Match(tag, @"(?<![\w:.-])" + Regex.Escape(name) + @"\s*=\s*(?:""([^""]*)""|'([^']*)')", Opt);
            if (!m.Success) return null;
            return SbcDocument.Unescape(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
        }

        // ---------------------------------------------------------------- changing

        /// <summary>The file's text with this category under another name (its key).</summary>
        public string WithName(CategoryEntry c, string name)
        {
            return WithElement(c, c.NameStart, c.NameEnd, "Name", name);
        }

        /// <summary>The file's text with another text for the menu to show for this category.</summary>
        public string WithDisplayName(CategoryEntry c, string displayName)
        {
            return WithElement(c, c.DisplayStart, c.DisplayEnd, "DisplayName", displayName);
        }

        string WithElement(CategoryEntry c, int start, int end, string tag, string value)
        {
            string made = "<" + tag + ">" + SbcDocument.Escape(value) + "</" + tag + ">";
            if (start >= 0) return Text.Substring(0, start) + made + Text.Substring(end);

            // The category has none: a line of its own behind the Id, or as the first line.
            int at = c.IdEnd >= 0 ? c.IdEnd : c.OpenEnd;
            return Text.Substring(0, at) + NewLine + ChildIndent(c) + made + Text.Substring(at);
        }

        /// <summary>The indent of what stands directly in a category.</summary>
        string ChildIndent(CategoryEntry c)
        {
            string own = IndentAt(c.Start) ?? "";
            foreach (int at in new[] { c.NameStart, c.DisplayStart, c.ListStart })
            {
                string indent = at >= 0 ? IndentAt(at) : null;
                if (indent != null) return indent;
            }
            return own + IndentUnit();
        }

        /// <summary>
        /// The file's text with this category's items set to <paramref name="items"/>, in that
        /// order. Lines of items that stay are kept as they are, with what stands before them.
        /// </summary>
        public string WithItems(CategoryEntry c, IList<string> items)
        {
            string nl = NewLine;
            string child = ChildIndent(c);
            string unit = IndentUnit();

            if (!c.HasList)
            {
                StringBuilder made = new StringBuilder();
                made.Append("<ItemIds>");
                foreach (string id in items) made.Append(nl).Append(child).Append(unit).Append(ItemLine(id));
                made.Append(nl).Append(child).Append("</ItemIds>");
                if (c.ListStart >= 0)
                {
                    return Text.Substring(0, c.ListStart) + made + Text.Substring(c.ListEnd);
                }
                // No list at all: put one in front of the category's end.
                int closeStart = Text.LastIndexOf("</", c.End - 1, StringComparison.Ordinal);
                int lineStart = LineStart(closeStart);
                if (Text.Substring(lineStart, closeStart - lineStart).Trim().Length == 0)
                {
                    return Text.Substring(0, lineStart) + child + made + nl + Text.Substring(lineStart);
                }
                return Text.Substring(0, closeStart) + nl + child + made + nl + (IndentAt(c.Start) ?? "") + Text.Substring(closeStart);
            }

            string listIndent = IndentAt(c.ListStart) ?? child;
            string itemIndent = c.Spans.Count > 0 ? IndentAt(c.Spans[0].Start) : null;
            if (itemIndent == null) itemIndent = listIndent + unit;

            // What stands in front of each item (line break, indent, maybe a comment), and behind the last.
            int n = c.Spans.Count;
            string[] lead = new string[n];
            for (int i = 0; i < n; i++)
            {
                int from = i == 0 ? c.InnerStart : c.Spans[i - 1].End;
                lead[i] = Text.Substring(from, c.Spans[i].Start - from);
            }
            int tailFrom = n == 0 ? c.InnerStart : c.Spans[n - 1].End;
            string tail = Text.Substring(tailFrom, c.InnerEnd - tailFrom);

            // Which old line each wanted item takes.
            bool[] used = new bool[n];
            int[] plan = new int[items.Count];
            for (int b = 0; b < items.Count; b++)
            {
                plan[b] = -1;
                for (int i = 0; i < n; i++)
                {
                    if (!used[i] && string.Equals(c.Spans[i].Id, items[b], StringComparison.Ordinal))
                    {
                        used[i] = true;
                        plan[b] = i;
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
                // Without the line break and indent that led to the item itself, or an empty
                // line would be left where it stood.
                string kept = lead[i].TrimEnd();
                if (next >= 0) lead[next] = kept + lead[next];
                else tail = kept + tail;
            }

            StringBuilder inner = new StringBuilder();
            for (int b = 0; b < items.Count; b++)
            {
                int i = plan[b];
                if (i >= 0) inner.Append(lead[i]).Append(Text, c.Spans[i].Start, c.Spans[i].End - c.Spans[i].Start);
                else inner.Append(nl).Append(itemIndent).Append(ItemLine(items[b]));
            }
            // New lines go in front of what closed the old list: its blank lines and comments stay at the end.
            string innerText = inner.ToString();
            if (tail.IndexOf('\n') < 0 && innerText.IndexOf('\n') >= 0)
            {
                tail = tail.TrimEnd(' ', '\t') + nl + listIndent;
            }
            return Text.Substring(0, c.InnerStart) + innerText + tail + Text.Substring(c.InnerEnd);
        }

        public static string ItemLine(string id)
        {
            return "<string>" + SbcDocument.Escape(id) + "</string>";
        }

        /// <summary>
        /// The lines of a new category, the way the game's own file writes one. Each starts
        /// with one tab per level, which <see cref="WithNewCategory"/> turns into the file's
        /// own indent. StrictSearch makes the menu show every block that is listed, also one
        /// that is not the block its variant group shows.
        /// </summary>
        public static List<string> CategoryLines(string name, string displayName, IList<string> items)
        {
            List<string> lines = new List<string>();
            lines.Add("<Category xsi:type=\"" + CategoryEntry.GameType + "\">");
            lines.Add("\t<Id>");
            lines.Add("\t\t<TypeId>GuiBlockCategoryDefinition</TypeId>");
            lines.Add("\t\t<SubtypeId />");
            lines.Add("\t</Id>");
            lines.Add("\t<DisplayName>" + SbcDocument.Escape(displayName) + "</DisplayName>");
            lines.Add("\t<Name>" + SbcDocument.Escape(name) + "</Name>");
            lines.Add("\t<StrictSearch>true</StrictSearch>");
            lines.Add("\t<ItemIds>");
            if (items != null)
            {
                foreach (string id in items) lines.Add("\t\t" + ItemLine(id));
            }
            lines.Add("\t</ItemIds>");
            lines.Add("</Category>");
            return lines;
        }

        /// <summary>The indent step this file uses.</summary>
        public string IndentUnit()
        {
            foreach (CategoryEntry c in Categories)
            {
                string a = IndentAt(c.Start);
                foreach (int at in new[] { c.NameStart, c.DisplayStart, c.ListStart })
                {
                    string b = at >= 0 ? IndentAt(at) : null;
                    if (a != null && b != null && b.Length > a.Length && b.StartsWith(a, StringComparison.Ordinal))
                    {
                        return b.Substring(a.Length);
                    }
                }
            }
            return Text.IndexOf("\n\t", StringComparison.Ordinal) >= 0 ? "\t" : "  ";
        }

        List<string> Indented(IList<string> lines, string first)
        {
            string unit = IndentUnit();
            List<string> result = new List<string>();
            foreach (string line in lines)
            {
                int depth = 0;
                while (depth < line.Length && line[depth] == '\t') depth++;
                StringBuilder sb = new StringBuilder(first);
                for (int i = 0; i < depth; i++) sb.Append(unit);
                result.Add(sb.Append(line, depth, line.Length - depth).ToString());
            }
            return result;
        }

        /// <summary>The file's text with one more category at the end of its list. The lines come from <see cref="CategoryLines"/>.</summary>
        public string WithNewCategory(IList<string> lines)
        {
            string nl = NewLine;
            string masked = Mask(Text);
            string unit = IndentUnit();

            Match close = null;
            for (Match m = SectionClose.Match(masked); m.Success; m = m.NextMatch()) close = m;
            if (close != null)
            {
                string sectionIndent = IndentAt(close.Index) ?? "";
                string first = Categories.Count > 0 ? IndentAt(Categories[0].Start) : null;
                return InsertLines(close.Index, Indented(lines, first ?? sectionIndent + unit), sectionIndent);
            }

            // No list yet: make one, in place of an empty <CategoryClasses /> or at the end of the file.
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
            if (root == null) throw new InvalidDataException("The file has no <Definitions> to put a category into.");
            string rootIndent = IndentAt(root.Index) ?? "";
            return InsertLines(root.Index, Section(lines, rootIndent + unit, unit), rootIndent);
        }

        List<string> Section(IList<string> lines, string indent, string unit)
        {
            List<string> section = new List<string>();
            section.Add(indent + "<CategoryClasses>");
            section.AddRange(Indented(lines, indent + unit));
            section.Add(indent + "</CategoryClasses>");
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

        /// <summary>
        /// The file's text without this category. Its lines go as a whole when nothing else is
        /// on them, everything around it stays as it is, an emptied list of categories too.
        /// </summary>
        public string Without(CategoryEntry c)
        {
            int start = c.Start, end = c.End;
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

        /// <summary>A new definition file with an empty list of categories.</summary>
        public static string NewFileText()
        {
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n"
                 + "<Definitions xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n"
                 + "  <CategoryClasses>\r\n"
                 + "  </CategoryClasses>\r\n"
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
        /// Looks at a changed text before it is taken: it must still be XML, and it must read
        /// back as <paramref name="expected"/>: the categories in order, each with its name, the
        /// text it shows and its items. Null when all is well.
        /// </summary>
        public static string Check(string text, IList<Expected> expected)
        {
            string xml = SbcDocument.XmlProblem(text);
            if (xml != null) return "The changed file would not be valid XML: " + xml;
            List<CategoryEntry> now = Parse(text).Categories;
            if (now.Count != expected.Count) return "The changed file would have " + now.Count + " categories, not " + expected.Count + ".";
            for (int i = 0; i < now.Count; i++)
            {
                Expected e = expected[i];
                if (now[i].Name != e.Name) return "The category " + e.Name + " does not read back under that name.";
                if (now[i].DisplayName != e.DisplayName) return "The category " + e.Name + " does not read back with the text it was given.";
                if (!Same(now[i].Items, e.Items)) return "The blocks of the category " + e.Name + " do not read back as they were set.";
            }
            return null;
        }

        /// <summary>What this file's categories read as now, to change one and compare with <see cref="Check"/>.</summary>
        public List<Expected> AsExpected()
        {
            List<Expected> all = new List<Expected>();
            foreach (CategoryEntry c in Categories) all.Add(new Expected(c.Name, c.DisplayName, c.Items));
            return all;
        }

        public static bool Same(IList<string> a, IList<string> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
            }
            return true;
        }
    }

    /// <summary>What one category of a file has to read back as after a change.</summary>
    public sealed class Expected
    {
        public string Name;
        public string DisplayName;
        public List<string> Items;

        public Expected(string name, string displayName, IEnumerable<string> items)
        {
            Name = name;
            DisplayName = displayName;
            Items = new List<string>(items);
        }
    }
}
