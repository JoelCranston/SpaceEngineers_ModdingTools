using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace VariantGroupEditor.Core
{
    /// <summary>What a block definition says about a block, as far as the editor shows it.</summary>
    public sealed class BlockInfo
    {
        public BlockId Id;
        public string DisplayName = "";
        public string CubeSize = "";
        /// <summary>BlockPairName, or the display name as written when there is none, as the game does. Blocks of one pair name are one block in a large and a small size.</summary>
        public string PairName = "";
        public string Dlc = "";
        public bool Public = true;
        public string File = "";
    }

    /// <summary>The block definitions and texts found in one Data folder (the game's or a mod's).</summary>
    public sealed class BlockCatalog
    {
        public readonly Dictionary<BlockId, BlockInfo> Blocks = new Dictionary<BlockId, BlockInfo>();
        public readonly List<BlockInfo> InOrder = new List<BlockInfo>();
        public readonly Dictionary<string, string> Texts = new Dictionary<string, string>(StringComparer.Ordinal);
        public readonly List<string> Problems = new List<string>();

        public bool Has(BlockId id) { return Blocks.ContainsKey(id); }

        public BlockInfo Get(BlockId id)
        {
            BlockInfo info;
            return Blocks.TryGetValue(id, out info) ? info : null;
        }

        /// <summary>Reads the &lt;CubeBlocks&gt; definitions out of a definition file's text.</summary>
        public void AddDefinitions(string xml, string file)
        {
            if (xml.IndexOf("<CubeBlocks", StringComparison.Ordinal) < 0) return;
            XDocument doc;
            try
            {
                doc = XDocument.Parse(xml);
            }
            catch (XmlException e)
            {
                Problems.Add(file + ": " + e.Message);
                return;
            }
            if (doc.Root == null) return;
            foreach (XElement list in doc.Root.Elements())
            {
                if (list.Name.LocalName != "CubeBlocks") continue;
                foreach (XElement def in list.Elements())
                {
                    if (def.Name.LocalName != "Definition") continue;
                    XElement id = Child(def, "Id");
                    if (id == null) continue;
                    string type = (string)id.Attribute("Type") ?? Value(id, "TypeId");
                    string subtype = (string)id.Attribute("Subtype") ?? Value(id, "SubtypeId") ?? "";
                    if (string.IsNullOrEmpty(type)) continue;

                    BlockInfo info = new BlockInfo();
                    info.Id = new BlockId(type, subtype);
                    info.DisplayName = Value(def, "DisplayName") ?? "";
                    info.CubeSize = Value(def, "CubeSize") ?? "";
                    info.PairName = Value(def, "BlockPairName") ?? info.DisplayName;
                    info.Dlc = Value(def, "DLC") ?? "";
                    info.Public = !string.Equals(Value(def, "Public"), "false", StringComparison.OrdinalIgnoreCase);
                    info.File = file;
                    if (!Blocks.ContainsKey(info.Id)) InOrder.Add(info);
                    Blocks[info.Id] = info;
                }
            }
        }

        /// <summary>Reads a texts file (MyTexts.resx): name and value.</summary>
        public void AddTexts(string xml, string file)
        {
            try
            {
                XDocument doc = XDocument.Parse(xml);
                if (doc.Root == null) return;
                foreach (XElement data in doc.Root.Elements())
                {
                    if (data.Name.LocalName != "data") continue;
                    string name = (string)data.Attribute("name");
                    string value = Value(data, "value");
                    if (name != null && value != null) Texts[name] = value;
                }
            }
            catch (XmlException e)
            {
                Problems.Add(file + ": " + e.Message);
            }
        }

        static XElement Child(XElement parent, string name)
        {
            foreach (XElement e in parent.Elements())
            {
                if (e.Name.LocalName == name) return e;
            }
            return null;
        }

        static string Value(XElement parent, string name)
        {
            XElement e = Child(parent, name);
            return e == null ? null : e.Value.Trim();
        }

        /// <summary>
        /// A block's name as the player reads it: the definition's display name, looked up in
        /// the texts when it is a key. The mod's own texts come first, then the game's.
        /// </summary>
        public static string NameOf(BlockId id, BlockCatalog mod, BlockCatalog game)
        {
            BlockInfo info = (mod != null ? mod.Get(id) : null) ?? (game != null ? game.Get(id) : null);
            if (info == null) return "";
            return Text(info.DisplayName, mod, game);
        }

        public static string Text(string key, BlockCatalog mod, BlockCatalog game)
        {
            if (string.IsNullOrEmpty(key)) return "";
            string value;
            if (mod != null && mod.Texts.TryGetValue(key, out value)) return value;
            if (game != null && game.Texts.TryGetValue(key, out value)) return value;
            return key;
        }
    }

    /// <summary>Folder and file helpers that do not care about upper and lower case, as Windows does not.</summary>
    public static class Folders
    {
        public static string Sub(string folder, string name)
        {
            if (folder == null || !Directory.Exists(folder)) return null;
            string direct = Path.Combine(folder, name);
            if (Directory.Exists(direct)) return direct;
            foreach (string dir in Directory.GetDirectories(folder))
            {
                if (string.Equals(Path.GetFileName(dir), name, StringComparison.OrdinalIgnoreCase)) return dir;
            }
            return null;
        }

        public static string FileIn(string folder, string name)
        {
            if (folder == null || !Directory.Exists(folder)) return null;
            string direct = Path.Combine(folder, name);
            if (File.Exists(direct)) return direct;
            foreach (string file in Directory.GetFiles(folder))
            {
                if (string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase)) return file;
            }
            return null;
        }

        /// <summary>All definition files below a folder. Never throws: a folder that cannot be read is skipped.</summary>
        public static List<string> SbcFiles(string folder, bool deep)
        {
            List<string> found = new List<string>();
            Collect(folder, deep, found, 0);
            found.Sort(StringComparer.OrdinalIgnoreCase);
            return found;
        }

        static void Collect(string folder, bool deep, List<string> found, int depth)
        {
            try
            {
                foreach (string file in Directory.GetFiles(folder))
                {
                    if (file.EndsWith(".sbc", StringComparison.OrdinalIgnoreCase)) found.Add(file);
                }
                if (!deep || depth > 8) return;
                foreach (string dir in Directory.GetDirectories(folder)) Collect(dir, true, found, depth + 1);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
