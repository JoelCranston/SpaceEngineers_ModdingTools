using System;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;

namespace CategoryEditor.Core
{
    /// <summary>
    /// The menu's "sub-categories". The game has no such thing: a line of the menu is
    /// indented when its text starts with blanks, and that is all. The game's own texts for
    /// Power, Signal and the like start with three blanks, so they stand indented below
    /// whatever line the order of names puts above them. What a category lists has nothing
    /// to do with it.
    /// </summary>
    public static class Indent
    {
        /// <summary>What the game's own texts have in front.</summary>
        public const string Game = "   ";

        /// <summary>The blanks a text starts with.</summary>
        public static string Of(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int n = 0;
            while (n < text.Length && char.IsWhiteSpace(text[n])) n++;
            return n == text.Length ? "" : text.Substring(0, n);
        }

        /// <summary>
        /// The texts of a texts file (MyTexts.resx) that start with blanks, as they are
        /// written. The catalog of blocks reads the same file but cuts the blanks off.
        /// </summary>
        public static Dictionary<string, string> ReadTexts(string xml)
        {
            Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                XDocument doc = XDocument.Parse(xml, LoadOptions.PreserveWhitespace);
                if (doc.Root == null) return found;
                foreach (XElement data in doc.Root.Elements())
                {
                    if (data.Name.LocalName != "data") continue;
                    string name = (string)data.Attribute("name");
                    if (name == null) continue;
                    foreach (XElement e in data.Elements())
                    {
                        if (e.Name.LocalName != "value") continue;
                        string value = e.Value.TrimEnd();
                        if (Of(value).Length > 0) found[name] = value;
                        break;
                    }
                }
            }
            catch (XmlException) { }
            return found;
        }
    }
}
