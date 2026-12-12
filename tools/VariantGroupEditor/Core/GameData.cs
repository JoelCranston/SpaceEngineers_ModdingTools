using System;
using System.Collections.Generic;
using System.IO;

namespace VariantGroupEditor.Core
{
    /// <summary>What the editor reads from the game's Content folder: its variant groups, blocks and texts.</summary>
    public sealed class GameData
    {
        public string ContentFolder = "";
        public readonly List<SbcGroup> Groups = new List<SbcGroup>();
        public readonly Dictionary<string, SbcGroup> BySubtype = new Dictionary<string, SbcGroup>(StringComparer.Ordinal);
        public readonly Dictionary<BlockId, string> GroupOf = new Dictionary<BlockId, string>();
        public BlockCatalog Catalog = new BlockCatalog();
        public readonly List<string> Problems = new List<string>();

        /// <summary>Files larger than this are not looked into for groups (the particle list is 27 MB).</summary>
        const long LargeFile = 8 * 1024 * 1024;

        public static bool LooksLikeContent(string folder)
        {
            string data = Folders.Sub(folder, "Data");
            return data != null && Folders.FileIn(data, "BlockVariantGroups.sbc") != null;
        }

        public SbcGroup Find(string subtype)
        {
            SbcGroup g;
            return BySubtype.TryGetValue(subtype, out g) ? g : null;
        }

        public static GameData Load(string contentFolder)
        {
            GameData game = new GameData();
            game.ContentFolder = contentFolder ?? "";
            string data = Folders.Sub(contentFolder, "Data");
            if (data == null)
            {
                game.Problems.Add("There is no Data folder in " + contentFolder);
                return game;
            }

            foreach (string file in Folders.SbcFiles(data, false))
            {
                try
                {
                    if (new FileInfo(file).Length > LargeFile) continue;
                    string text = File.ReadAllText(file);
                    if (text.IndexOf("<BlockVariantGroup", StringComparison.Ordinal) >= 0) game.AddGroups(SbcDocument.Parse(text));
                    game.Catalog.AddDefinitions(text, file);
                }
                catch (IOException e) { game.Problems.Add(file + ": " + e.Message); }
                catch (UnauthorizedAccessException e) { game.Problems.Add(file + ": " + e.Message); }
            }

            string cubes = Folders.Sub(data, "CubeBlocks");
            if (cubes != null)
            {
                foreach (string file in Folders.SbcFiles(cubes, true))
                {
                    try { game.Catalog.AddDefinitions(File.ReadAllText(file), file); }
                    catch (IOException e) { game.Problems.Add(file + ": " + e.Message); }
                    catch (UnauthorizedAccessException e) { game.Problems.Add(file + ": " + e.Message); }
                }
            }

            string texts = Folders.FileIn(Folders.Sub(data, "Localization"), "MyTexts.resx");
            if (texts != null)
            {
                try { game.Catalog.AddTexts(File.ReadAllText(texts), texts); }
                catch (IOException e) { game.Problems.Add(texts + ": " + e.Message); }
            }

            game.Problems.AddRange(game.Catalog.Problems);
            if (game.Groups.Count == 0) game.Problems.Add("No block variant groups were found in " + data);
            return game;
        }

        public void AddGroups(SbcDocument doc)
        {
            foreach (SbcGroup g in doc.Groups)
            {
                if (g.Subtype.Length == 0) continue;
                // A later file replaces an earlier one's group, as in the game.
                SbcGroup old;
                if (BySubtype.TryGetValue(g.Subtype, out old)) Groups.Remove(old);
                BySubtype[g.Subtype] = g;
                Groups.Add(g);
            }
            GroupOf.Clear();
            foreach (SbcGroup g in Groups)
            {
                foreach (BlockId id in g.Blocks) GroupOf[id] = g.Subtype;
            }
        }
    }
}
