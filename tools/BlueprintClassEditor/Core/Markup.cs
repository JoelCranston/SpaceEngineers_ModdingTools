using System;
using System.Collections.Generic;
using VariantGroupEditor.Core;

namespace BlueprintClassEditor.Core
{
    /// <summary>One attribute of a tag, with the place of its value in the file's text.</summary>
    public sealed class MarkAttribute
    {
        public string Name;
        /// <summary>The value as written, between its quotes.</summary>
        public string Raw;
        public int ValueStart;

        public string Value { get { return SbcDocument.Unescape(Raw); } }
    }

    /// <summary>
    /// An element or a comment of a definition file, with where it stands in the file's
    /// text. That is what lets a change be made in the text itself: a line is put in or
    /// taken out, and everything else stays as its author wrote it.
    /// </summary>
    public sealed class Mark
    {
        /// <summary>The element's name. Null for a comment.</summary>
        public string Name;
        /// <summary>A comment's words. Null for an element.</summary>
        public string Comment;
        /// <summary>From the opening pointed bracket to behind the closing one.</summary>
        public int Start, End;
        /// <summary>What is between the opening and the closing tag. Both are End for a tag that closes itself.</summary>
        public int InnerStart, InnerEnd;
        /// <summary>True for a tag that closes itself, like &lt;Entry /&gt;.</summary>
        public bool Empty;
        public Mark Parent;
        public readonly List<MarkAttribute> Attributes = new List<MarkAttribute>();
        public readonly List<Mark> Children = new List<Mark>();

        public bool IsComment { get { return Name == null; } }

        public MarkAttribute Attribute(string name)
        {
            foreach (MarkAttribute a in Attributes)
            {
                if (a.Name == name) return a;
            }
            return null;
        }

        /// <summary>An attribute's value, or null.</summary>
        public string Value(string name)
        {
            MarkAttribute a = Attribute(name);
            return a == null ? null : a.Value;
        }

        public Mark Child(string name)
        {
            foreach (Mark c in Children)
            {
                if (c.Name == name) return c;
            }
            return null;
        }

        public IEnumerable<Mark> Elements(string name)
        {
            foreach (Mark c in Children)
            {
                if (c.Name == name) yield return c;
            }
        }

        /// <summary>The words between an element's tags, without the comments in them.</summary>
        public string Text(string source)
        {
            if (Name == null || Empty || InnerEnd <= InnerStart) return "";
            string inner = source.Substring(InnerStart, InnerEnd - InnerStart);
            if (Children.Count > 0)
            {
                // Cut the comments and elements out, last first.
                for (int i = Children.Count - 1; i >= 0; i--)
                {
                    Mark c = Children[i];
                    inner = inner.Remove(c.Start - InnerStart, c.End - c.Start);
                }
            }
            return SbcDocument.Unescape(inner.Trim());
        }

        /// <summary>The words of a child element, or null when there is none of that name.</summary>
        public string ChildText(string name, string source)
        {
            Mark c = Child(name);
            return c == null ? null : c.Text(source);
        }
    }

    /// <summary>Reads a definition file's text into its elements and comments.</summary>
    public static class Markup
    {
        /// <summary>
        /// The file's outermost elements and comments under a nameless top. When the text
        /// is not well formed, <paramref name="problem"/> says where, and what was read up
        /// to there is given back.
        /// </summary>
        public static Mark Read(string text, out string problem)
        {
            problem = null;
            Mark top = new Mark();
            top.Name = "";
            top.End = top.InnerEnd = text.Length;
            Mark at = top;
            int i = 0, n = text.Length;
            while (i < n)
            {
                int lt = text.IndexOf('<', i);
                if (lt < 0) break;
                if (Is(text, lt, "<!--"))
                {
                    int end = text.IndexOf("-->", lt + 4, StringComparison.Ordinal);
                    if (end < 0) { problem = "A comment is not closed" + Where(text, lt); break; }
                    Mark c = new Mark();
                    c.Comment = text.Substring(lt + 4, end - lt - 4);
                    c.Start = lt;
                    c.End = c.InnerStart = c.InnerEnd = end + 3;
                    c.Parent = at;
                    at.Children.Add(c);
                    i = end + 3;
                }
                else if (Is(text, lt, "<![CDATA["))
                {
                    int end = text.IndexOf("]]>", lt, StringComparison.Ordinal);
                    if (end < 0) { problem = "A CDATA part is not closed" + Where(text, lt); break; }
                    i = end + 3;
                }
                else if (Is(text, lt, "<?"))
                {
                    int end = text.IndexOf("?>", lt, StringComparison.Ordinal);
                    if (end < 0) { problem = "The file's first line is not closed" + Where(text, lt); break; }
                    i = end + 2;
                }
                else if (Is(text, lt, "<!"))
                {
                    int end = text.IndexOf('>', lt);
                    if (end < 0) { problem = "A tag is not closed" + Where(text, lt); break; }
                    i = end + 1;
                }
                else if (Is(text, lt, "</"))
                {
                    int end = text.IndexOf('>', lt);
                    if (end < 0) { problem = "A tag is not closed" + Where(text, lt); break; }
                    string name = text.Substring(lt + 2, end - lt - 2).Trim();
                    if (at == top || at.Name != name)
                    {
                        problem = "</" + name + "> closes nothing" + Where(text, lt);
                        break;
                    }
                    at.InnerEnd = lt;
                    at.End = end + 1;
                    at = at.Parent;
                    i = end + 1;
                }
                else
                {
                    Mark e = new Mark();
                    e.Start = lt;
                    int p = lt + 1;
                    while (p < n && !char.IsWhiteSpace(text[p]) && text[p] != '/' && text[p] != '>') p++;
                    e.Name = text.Substring(lt + 1, p - lt - 1);
                    if (e.Name.Length == 0) { problem = "A pointed bracket stands alone" + Where(text, lt); break; }
                    bool closed = false, ok = false;
                    while (p < n)
                    {
                        while (p < n && char.IsWhiteSpace(text[p])) p++;
                        if (p >= n) break;
                        if (text[p] == '>') { p++; ok = true; break; }
                        if (text[p] == '/' && p + 1 < n && text[p + 1] == '>') { p += 2; ok = true; closed = true; break; }
                        int nameStart = p;
                        while (p < n && !char.IsWhiteSpace(text[p]) && text[p] != '=' && text[p] != '>' && text[p] != '/') p++;
                        string attribute = text.Substring(nameStart, p - nameStart);
                        while (p < n && char.IsWhiteSpace(text[p])) p++;
                        if (p >= n || text[p] != '=' || attribute.Length == 0) break;
                        p++;
                        while (p < n && char.IsWhiteSpace(text[p])) p++;
                        if (p >= n || (text[p] != '"' && text[p] != '\'')) break;
                        char quote = text[p];
                        int close = text.IndexOf(quote, p + 1);
                        if (close < 0) break;
                        MarkAttribute a = new MarkAttribute();
                        a.Name = attribute;
                        a.ValueStart = p + 1;
                        a.Raw = text.Substring(p + 1, close - p - 1);
                        e.Attributes.Add(a);
                        p = close + 1;
                    }
                    if (!ok) { problem = "The tag <" + e.Name + " is not written right" + Where(text, lt); break; }
                    e.Parent = at;
                    at.Children.Add(e);
                    e.InnerStart = p;
                    if (closed)
                    {
                        e.Empty = true;
                        e.End = e.InnerEnd = p;
                    }
                    else
                    {
                        at = e;
                    }
                    i = p;
                }
            }
            if (problem == null && at != top) problem = "<" + at.Name + "> is not closed" + Where(text, at.Start);
            // What was left open ends where the text does.
            for (Mark open = at; open != null && open != top; open = open.Parent)
            {
                open.InnerEnd = open.End = text.Length;
            }
            return top;
        }

        static bool Is(string text, int at, string what)
        {
            return string.CompareOrdinal(text, at, what, 0, what.Length) == 0;
        }

        static string Where(string text, int at)
        {
            int line = 1;
            for (int i = 0; i < at && i < text.Length; i++)
            {
                if (text[i] == '\n') line++;
            }
            return " (line " + line + ")";
        }
    }
}
