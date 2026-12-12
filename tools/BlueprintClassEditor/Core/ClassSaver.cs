using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using VariantGroupEditor.Core;

namespace BlueprintClassEditor.Core
{
    /// <summary>
    /// Writes changes into a mod's files of blueprint class entries. Before that it checks
    /// that every file is still the one that was read, works the change out in the text,
    /// reads the changed text back and compares it with what was wanted, and saves a copy
    /// of each file as it was outside the mod (a copy inside the mod would be uploaded
    /// with it, and one named .sbc inside Data would be read by the game). Nothing is
    /// written when anything is wrong. A call gives back null, or what went wrong.
    /// </summary>
    public static class ClassSaver
    {
        const string Workshop = "This mod comes from the Workshop, and Steam writes over its files. "
            + "Copy the mod into your Mods folder to change it.";

        /// <summary>The files a save touches: each as it was read, and as it is to be.</summary>
        sealed class Work
        {
            readonly ModClasses mod;
            public readonly List<ClassDocument> Before = new List<ClassDocument>();
            public readonly List<ClassDocument> Now = new List<ClassDocument>();

            public Work(ModClasses mod)
            {
                this.mod = mod;
                foreach (ClassDocument doc in mod.Files)
                {
                    Before.Add(doc);
                    Now.Add(doc);
                }
            }

            /// <summary>The place of a file in the lists. A file the mod's lists do not have yet is read or made.</summary>
            public int Open(string path)
            {
                for (int i = 0; i < Now.Count; i++)
                {
                    if (string.Equals(Now[i].Path, path, StringComparison.OrdinalIgnoreCase)) return i;
                }
                ClassDocument doc = File.Exists(path) ? ClassDocument.Load(path) : ClassDocument.New(path);
                Before.Add(doc);
                Now.Add(doc);
                return Now.Count - 1;
            }

            public void Set(int i, string text)
            {
                if (Now[i].Problem != null)
                {
                    throw new InvalidDataException("The file is not well formed, so it is not changed: " + Now[i].Problem + "\n" + Now[i].Path);
                }
                if (!string.Equals(text, Now[i].Text, StringComparison.Ordinal)) Now[i] = Now[i].With(text);
            }

            public List<string> Says(List<ClassDocument> docs)
            {
                List<string> all = new List<string>();
                foreach (ClassDocument doc in docs) all.AddRange(doc.Says());
                all.Sort(StringComparer.Ordinal);
                return all;
            }

            /// <summary>Checks and writes. <paramref name="expected"/> is what all the files together are to say.</summary>
            public string Commit(List<string> expected, string backupFolder, DateTime now)
            {
                expected.Sort(StringComparer.Ordinal);
                List<string> got = Says(Now);
                if (got.Count != expected.Count) return "The changed files would not read back as wanted.\nNothing was written.";
                for (int i = 0; i < got.Count; i++)
                {
                    if (got[i] != expected[i]) return "The changed files would not read back as wanted (" + got[i] + ").\nNothing was written.";
                }

                List<int> changed = new List<int>();
                for (int i = 0; i < Now.Count; i++)
                {
                    if (string.Equals(Now[i].Text, Before[i].Text, StringComparison.Ordinal)) continue;
                    string xml = SbcDocument.XmlProblem(Now[i].Text);
                    if (xml != null) return "The changed file would not be valid XML: " + xml + "\n" + Now[i].Path + "\nNothing was written.";
                    if (Before[i].OnDisk)
                    {
                        if (!File.Exists(Before[i].Path)
                            || !string.Equals(ClassDocument.Load(Before[i].Path).Text, Before[i].Text, StringComparison.Ordinal))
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

        /// <summary>Sets, for each name, the classes the mod's entries put it into (none: no entry) and the "on purpose" note.</summary>
        public static string Save(ModClasses mod, IList<KeyChange> changes, string backupFolder, DateTime now)
        {
            if (mod.ReadOnly) return Workshop;
            if (changes.Count == 0) return null;
            try
            {
                Work work = new Work(mod);
                List<string> expected = work.Says(work.Before);

                foreach (KeyChange change in changes)
                {
                    string key = change.Key;
                    List<string> wanted = new List<string>();
                    foreach (string cls in change.Classes)
                    {
                        if (cls.Length > 0 && !wanted.Contains(cls)) wanted.Add(cls);
                    }
                    bool note = change.OnPurpose && wanted.Count == 0 && ClassDocument.CanNote(key);

                    string entryEnd = " = " + key, noteLine = "note " + key;
                    expected.RemoveAll(delegate(string line)
                    {
                        return line == noteLine || (line.StartsWith("entry ", StringComparison.Ordinal) && line.EndsWith(entryEnd, StringComparison.Ordinal));
                    });
                    foreach (string cls in wanted) expected.Add("entry " + cls + entryEnd);
                    if (note) expected.Add(noteLine);

                    // The mod's entries for the name, one at a time: a text changes under the others.
                    while (true)
                    {
                        List<string> present = new List<string>();
                        int at = -1;
                        EntryRef odd = null;
                        for (int i = 0; i < work.Now.Count && odd == null; i++)
                        {
                            foreach (EntryRef e in work.Now[i].EntriesFor(key))
                            {
                                if (e.TypeId.Length > 0) continue;
                                if (wanted.Contains(e.Class) && !present.Contains(e.Class)) { present.Add(e.Class); continue; }
                                at = i;
                                odd = e;
                                break;
                            }
                        }
                        if (odd == null) break;
                        // Counted before the odd one was met, so look at all of them again for what is still wanted.
                        string need = null;
                        foreach (string cls in wanted)
                        {
                            if (!Has(work.Now, key, cls)) { need = cls; break; }
                        }
                        ClassDocument doc = work.Now[at];
                        work.Set(at, need != null && odd.ClassStart >= 0 ? doc.WithClass(odd, need) : doc.Without(odd.Start, odd.End));
                    }

                    foreach (string cls in wanted)
                    {
                        if (Has(work.Now, key, cls)) continue;
                        // Behind the mod's last entry for the same name, or where the mod keeps such entries.
                        int at = -1;
                        EntryRef last = null;
                        for (int i = 0; i < work.Now.Count; i++)
                        {
                            List<EntryRef> entries = work.Now[i].EntriesFor(key);
                            if (entries.Count > 0 && work.Now[i].Problem == null) { at = i; last = entries[entries.Count - 1]; }
                        }
                        if (last == null) at = work.Open(ModClasses.FileForEntries(work.Now, mod.Mod.DataFolder, mod.Mod.Folder, key));
                        work.Set(at, work.Now[at].WithLine(ClassDocument.EntryLine(cls, key), last));
                    }

                    bool noted = false;
                    for (int i = 0; i < work.Now.Count; i++)
                    {
                        while (true)
                        {
                            NoteRef have = work.Now[i].NoteFor(key);
                            if (have == null) break;
                            if (note && !noted) { noted = true; break; }
                            work.Set(i, work.Now[i].Without(have.Start, have.End));
                        }
                    }
                    if (note && !noted)
                    {
                        int at = work.Open(ModClasses.FileForEntries(work.Now, mod.Mod.DataFolder, mod.Mod.Folder, key));
                        work.Set(at, work.Now[at].WithLine(ClassDocument.NoteLine(key), null));
                    }
                }
                return work.Commit(expected, backupFolder, now);
            }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
            catch (InvalidDataException e) { return e.Message; }
        }

        static bool Has(List<ClassDocument> docs, string key, string cls)
        {
            foreach (ClassDocument doc in docs)
            {
                foreach (EntryRef e in doc.EntriesFor(key))
                {
                    if (e.Class == cls && e.TypeId.Length == 0) return true;
                }
            }
            return false;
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
