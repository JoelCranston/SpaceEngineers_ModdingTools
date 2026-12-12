using System;
using System.Collections.Generic;
using VariantGroupEditor.Core;

namespace BlueprintClassEditor.Core
{
    /// <summary>One class in a list of classes: its name in the files, its tab and who offers it.</summary>
    public sealed class ClassLine
    {
        public string Subtype = "", Tab = "", UsedBy = "";
        /// <summary>How many of the game's blocks and item blueprints are in it.</summary>
        public int Blocks, Items;
        /// <summary>A class the mod defines itself.</summary>
        public bool FromMod;
    }

    /// <summary>One blueprint of a class.</summary>
    public sealed class MemberLine
    {
        public string Key = "", Name = "", Kind = "", From = "", Search = "";
    }

    /// <summary>Looking things up: the classes there are and what is in each. Nothing here changes anything.</summary>
    public static class Browse
    {
        public static List<ClassLine> Classes(World world)
        {
            List<ClassLine> lines = new List<ClassLine>();
            Dictionary<string, ClassLine> byName = new Dictionary<string, ClassLine>(StringComparer.Ordinal);
            foreach (string cls in world.ClassList())
            {
                ClassLine line = new ClassLine();
                line.Subtype = cls;
                line.Tab = world.TabName(cls);
                line.UsedBy = world.UserNames(cls, 6);
                line.FromMod = !world.Classes.Classes.ContainsKey(cls);
                lines.Add(line);
                byName[cls] = line;
            }
            foreach (string key in world.Classes.EntryOrder)
            {
                bool block = world.GameBlock(key) != null || key.IndexOf('/') >= 0;
                foreach (string cls in world.Classes.Entries[key])
                {
                    ClassLine line;
                    if (!byName.TryGetValue(cls, out line)) continue;
                    if (block) line.Blocks++;
                    else line.Items++;
                }
            }
            return lines;
        }

        /// <summary>What the game puts into a class, in the files' order.</summary>
        public static List<MemberLine> Members(World world, string cls)
        {
            List<MemberLine> lines = new List<MemberLine>();
            foreach (string key in world.Classes.EntryOrder)
            {
                if (!world.Classes.Entries[key].Contains(cls)) continue;
                MemberLine line = new MemberLine();
                line.Key = key;
                BlockInfo block = world.GameBlock(key);
                BlueprintDef blueprint = block == null ? world.GameBlueprint(key) : null;
                if (block != null)
                {
                    line.Name = world.Text(block.DisplayName);
                    line.Kind = block.CubeSize + " block";
                    line.From = block.Dlc.Length > 0 ? "Game, " + block.Dlc : "Game";
                    if (!block.Public) line.From += ", not public";
                }
                else if (blueprint != null)
                {
                    line.Name = world.NameOf(key);
                    line.Kind = World.ResultKind(blueprint.ResultType);
                    line.From = "Game";
                }
                else
                {
                    line.Name = "(nothing of this name)";
                    line.From = "The game skips it";
                }
                line.Search = (line.Name + " " + line.Key + " " + line.Kind + " " + line.From).ToLowerInvariant();
                lines.Add(line);
            }
            return lines;
        }

        /// <summary>True when a line has every word typed into a Find box.</summary>
        public static bool Fits(MemberLine line, string find)
        {
            foreach (string word in (find ?? "").ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Search.IndexOf(word, StringComparison.Ordinal) < 0) return false;
            }
            return true;
        }

        /// <summary>What some classes are, one sentence each: for the line below a mod's list.</summary>
        public static string Describe(World world, IList<string> classes)
        {
            List<string> parts = new List<string>();
            foreach (string cls in classes) parts.Add(world.ClassLabel(cls) + ".");
            return string.Join("  ", parts.ToArray());
        }
    }
}
