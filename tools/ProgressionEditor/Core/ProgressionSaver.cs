using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using VariantGroupEditor.Core;

namespace ProgressionEditor.Core
{
    /// <summary>
    /// Writes changes into a mod's research files. Before that it checks that every file
    /// is still the one that was read, works the change out in the text, reads the changed
    /// text back and compares it with what was wanted, and saves a copy of each file as it
    /// was outside the mod (a copy inside the mod would be uploaded with it, and one named
    /// .sbc inside Data would be read by the game). Nothing is written when anything is
    /// wrong. Every call gives back null, or what went wrong.
    /// </summary>
    public static class ProgressionSaver
    {
        const string Workshop = "This mod comes from the Workshop, and Steam writes over its files. "
            + "Copy the mod into your Mods folder to change it.";

        /// <summary>The files a save touches: each as it was read, and as it is to be.</summary>
        sealed class Work
        {
            readonly ModResearch mod;
            public readonly List<ResearchDocument> Before = new List<ResearchDocument>();
            public readonly List<ResearchDocument> Now = new List<ResearchDocument>();

            public Work(ModResearch mod)
            {
                this.mod = mod;
                foreach (ResearchDocument doc in mod.Files)
                {
                    Before.Add(doc);
                    Now.Add(doc);
                }
            }

            /// <summary>The place of a file in the lists. A file the mod's research does not have yet is read or made.</summary>
            public int Open(string path)
            {
                for (int i = 0; i < Now.Count; i++)
                {
                    if (string.Equals(Now[i].Path, path, StringComparison.OrdinalIgnoreCase)) return i;
                }
                ResearchDocument doc = File.Exists(path) ? ResearchDocument.Load(path) : ResearchDocument.New(path);
                Before.Add(doc);
                Now.Add(doc);
                return Now.Count - 1;
            }

            public void Set(int i, string text)
            {
                if (!string.Equals(text, Now[i].Text, StringComparison.Ordinal)) Now[i] = Now[i].With(text);
            }

            public List<string> SaysBefore() { return Says(Before); }
            public List<string> SaysNow() { return Says(Now); }

            static List<string> Says(List<ResearchDocument> docs)
            {
                List<string> all = new List<string>();
                foreach (ResearchDocument doc in docs) all.AddRange(doc.Says());
                all.Sort(StringComparer.Ordinal);
                return all;
            }

            /// <summary>Checks and writes. <paramref name="expected"/> is what all the files together are to say.</summary>
            public string Commit(List<string> expected, string backupFolder, DateTime now)
            {
                expected.Sort(StringComparer.Ordinal);
                List<string> got = SaysNow();
                if (got.Count != expected.Count) return "The changed files would not read back as wanted.\nNothing was written.";
                for (int i = 0; i < got.Count; i++)
                {
                    if (got[i] != expected[i]) return "The changed files would not read back as wanted (" + got[i] + ").\nNothing was written.";
                }

                List<int> changed = new List<int>();
                for (int i = 0; i < Now.Count; i++)
                {
                    if (string.Equals(Now[i].Text, Before[i].Text, StringComparison.Ordinal) && Before[i].OnDisk) continue;
                    if (!Before[i].OnDisk && Now[i].Entries.Count == 0 && Now[i].Groups.Count == 0 && Now[i].Free.Count == 0) continue;
                    string xml = SbcDocument.XmlProblem(Now[i].Text);
                    if (xml != null) return "The changed file would not be valid XML: " + xml + "\n" + Now[i].Path + "\nNothing was written.";
                    if (Before[i].OnDisk)
                    {
                        if (!File.Exists(Before[i].Path)
                            || !string.Equals(ResearchDocument.Load(Before[i].Path).Text, Before[i].Text, StringComparison.Ordinal))
                        {
                            return "The file changed since it was read. Scan again first.\n" + Before[i].Path;
                        }
                    }
                    else if (File.Exists(Before[i].Path))
                    {
                        return "The file was made since the mod was read. Scan again first.\n" + Before[i].Path;
                    }
                    changed.Add(i);
                }

                foreach (int i in changed)
                {
                    if (Before[i].OnDisk) Backup(mod.Mod.Folder, Before[i].Path, backupFolder, now);
                }
                foreach (int i in changed)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Now[i].Path));
                    File.WriteAllBytes(Now[i].Path, Now[i].Encode(Now[i].Text));
                }
                return null;
            }
        }

        /// <summary>Sets, for each block, the groups that unlock it (none: no entry) and the "on purpose" note.</summary>
        public static string SaveBlocks(ModResearch mod, IList<BlockChange> changes, string backupFolder, DateTime now)
        {
            if (mod.ReadOnly) return Workshop;
            if (changes.Count == 0) return null;
            try
            {
                Work work = new Work(mod);
                List<string> expected = work.SaysBefore();

                foreach (BlockChange change in changes)
                {
                    BlockId id = change.Id;
                    bool free = change.Free && change.Groups.Length == 0 && ResearchDocument.CanNote(id);
                    string blockLine = "block " + id + " = ";
                    string freeLine = "free " + id;
                    expected.RemoveAll(delegate(string line) { return line.StartsWith(blockLine, StringComparison.Ordinal); });
                    expected.RemoveAll(delegate(string line) { return line == freeLine; });

                    // Every entry the mod has for the block is set alike, or goes.
                    int found = 0;
                    for (int i = 0; i < work.Now.Count; i++)
                    {
                        while (true)
                        {
                            List<ResearchEntry> entries = work.Now[i].EntriesFor(id);
                            if (change.Groups.Length > 0)
                            {
                                ResearchEntry todo = null;
                                foreach (ResearchEntry e in entries)
                                {
                                    if (!Suggest.SameGroups(e.Groups.ToArray(), change.Groups)) { todo = e; break; }
                                }
                                found += todo == null ? entries.Count : 0;
                                if (todo == null) break;
                                work.Set(i, work.Now[i].WithGroups(todo, change.Groups));
                            }
                            else
                            {
                                if (entries.Count == 0) break;
                                work.Set(i, work.Now[i].WithoutEntry(entries[0]));
                            }
                        }
                        if (work.Now[i].Free.Contains(id) && !free) work.Set(i, work.Now[i].WithoutFreeNote(id));
                    }

                    if (change.Groups.Length > 0)
                    {
                        if (found == 0)
                        {
                            int at = work.Open(mod.FileForBlocks());
                            work.Set(at, work.Now[at].WithEntry(id, change.Groups));
                            found = 1;
                        }
                        for (int n = 0; n < found; n++) expected.Add(blockLine + string.Join(",", change.Groups));
                    }
                    else if (free)
                    {
                        bool noted = false;
                        foreach (ResearchDocument doc in work.Now) if (doc.Free.Contains(id)) noted = true;
                        if (!noted)
                        {
                            int at = work.Open(mod.FileForBlocks());
                            work.Set(at, work.Now[at].WithFreeNote(id));
                        }
                        expected.Add(freeLine);
                    }
                }
                return work.Commit(expected, backupFolder, now);
            }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
            catch (InvalidDataException e) { return e.Message; }
        }

        /// <summary>Sets the members of one of the mod's research groups, and the blocks of the game's group it leaves out on purpose.</summary>
        public static string SaveMembers(ModResearch mod, string subtype, IList<BlockId> members, IList<BlockId> leftOut,
            string backupFolder, DateTime now)
        {
            if (mod.ReadOnly) return Workshop;
            ModGroupRef target = mod.FindGroup(subtype);
            if (target == null) return "The mod has no research group named " + subtype + ".";
            try
            {
                Work work = new Work(mod);
                List<string> expected = work.SaysBefore();
                int at = work.Open(target.File.Path);
                ResearchDocument doc = work.Now[at];
                ResearchGroup group = doc.FindGroup(subtype);

                List<BlockId> notable = new List<BlockId>();
                if (leftOut != null)
                {
                    foreach (BlockId id in leftOut)
                    {
                        if (SbcDocument.CanNoteLeftOut(id) && !notable.Contains(id)) notable.Add(id);
                    }
                }
                expected.Remove(GroupSays(group.Subtype, group.Members, group.LeftOut));
                expected.Add(GroupSays(subtype, members, notable));
                work.Set(at, doc.WithMembers(group, members, notable));
                return work.Commit(expected, backupFolder, now);
            }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
            catch (InvalidDataException e) { return e.Message; }
        }

        /// <summary>Gives the mod a research group, in its file of groups or in a new one.</summary>
        public static string AddGroup(ModResearch mod, string subtype, IList<BlockId> members, string backupFolder, DateTime now)
        {
            if (mod.ReadOnly) return Workshop;
            subtype = (subtype ?? "").Trim();
            if (subtype.Length == 0) return "The group needs a name.";
            if (mod.FindGroup(subtype) != null) return "The mod already has a research group named " + subtype + ".";
            if (members == null) members = new List<BlockId>();
            try
            {
                Work work = new Work(mod);
                List<string> expected = work.SaysBefore();
                int at = work.Open(mod.FileForGroups());
                expected.Add(GroupSays(subtype, members, new List<BlockId>()));
                work.Set(at, work.Now[at].WithGroup(subtype, members));
                return work.Commit(expected, backupFolder, now);
            }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
            catch (InvalidDataException e) { return e.Message; }
        }

        /// <summary>
        /// Takes a research group out of the mod. A group of the game that it replaced is
        /// then the game's own again.
        /// </summary>
        public static string RemoveGroup(ModResearch mod, string subtype, string backupFolder, DateTime now)
        {
            if (mod.ReadOnly) return Workshop;
            ModGroupRef target = mod.FindGroup(subtype);
            if (target == null) return "The mod has no research group named " + subtype + ".";
            try
            {
                Work work = new Work(mod);
                List<string> expected = work.SaysBefore();
                int at = work.Open(target.File.Path);
                ResearchDocument doc = work.Now[at];
                ResearchGroup group = doc.FindGroup(subtype);
                expected.Remove(GroupSays(group.Subtype, group.Members, group.LeftOut));
                work.Set(at, doc.WithoutGroup(group));
                return work.Commit(expected, backupFolder, now);
            }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
            catch (InvalidDataException e) { return e.Message; }
        }

        /// <summary>The line <see cref="ResearchDocument.Says"/> has for a group.</summary>
        static string GroupSays(string subtype, IList<BlockId> members, IList<BlockId> leftOut)
        {
            return "group " + subtype + " = " + Join(members) + " ; left out " + Join(leftOut);
        }

        static string Join(IList<BlockId> ids)
        {
            List<string> keys = new List<string>();
            foreach (BlockId id in ids) keys.Add(id.ToString());
            return string.Join(",", keys.ToArray());
        }

        static void Backup(string modFolder, string file, string backupFolder, DateTime now)
        {
            string to = Saver.BackupPath(backupFolder, modFolder, file, now);
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            int n = 1;
            string free = to;
            while (File.Exists(free)) free = to + " (" + (++n).ToString(CultureInfo.InvariantCulture) + ")";
            File.Copy(file, free);
        }
    }
}
