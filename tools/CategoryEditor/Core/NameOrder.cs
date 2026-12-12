using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CategoryEditor.Core
{
    /// <summary>
    /// The order of the build menu. The game keeps the categories it shows in a
    /// SortedDictionary by their Name with the default comparer, and its main thread runs
    /// with the invariant culture (MyInitializer), so the order is the invariant culture's
    /// order of the names, whatever language Windows or the game is set to. A few names are
    /// put in front of all others by hand (MyGuiScreenToolbarConfigBase.m_forcedCategoryOrder).
    /// </summary>
    public static class NameOrder
    {
        /// <summary>Names the game's screen puts first, in this order. Only "Weapons" and "Tools" could be a mod's block category.</summary>
        public static readonly string[] Forced =
        {
            "ShipWeapons", "ShipTools", "Weapons", "Tools", "CharacterWeapons", "CharacterTools", "CharacterAnimations", "Groups"
        };

        /// <summary>Names the game uses itself outside its category file.</summary>
        public static readonly string[] Reserved = { "Groups", "NonPublic", "VoxelHands" };

        static readonly CompareInfo Invariant = CultureInfo.InvariantCulture.CompareInfo;

        public static int ForcedRank(string name)
        {
            for (int i = 0; i < Forced.Length; i++)
            {
                if (string.Equals(Forced[i], name, StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        /// <summary>The game's own comparison of two names.</summary>
        public static int CompareNames(string a, string b)
        {
            return Invariant.Compare(a, b, CompareOptions.None);
        }

        /// <summary>Which of two categories the menu lists first.</summary>
        public static int Compare(string a, string b)
        {
            int fa = ForcedRank(a), fb = ForcedRank(b);
            if (fa >= 0 || fb >= 0)
            {
                if (fa >= 0 && fb >= 0) return fa.CompareTo(fb);
                return fa >= 0 ? -1 : 1;
            }
            return CompareNames(a, b);
        }
    }

    /// <summary>
    /// Finds a name for a category that is to stand between two others. The menu has no
    /// order of its own: a category is where its name sorts, so moving one means renaming
    /// its key. The player never sees the key.
    /// </summary>
    public static class NameMaker
    {
        /// <summary>
        /// A short word out of what the menu shows for the category: its letters and digits.
        /// It ends the made name, so the file still says which category it is.
        /// </summary>
        public static string Tag(string shown)
        {
            StringBuilder sb = new StringBuilder();
            bool upper = true;
            foreach (char ch in shown ?? "")
            {
                if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
                {
                    sb.Append(upper ? char.ToUpperInvariant(ch) : ch);
                    upper = false;
                }
                else
                {
                    upper = true;
                }
                if (sb.Length >= 32) break;
            }
            return sb.Length == 0 ? "Category" : sb.ToString();
        }

        static bool Plain(char ch)
        {
            return (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9');
        }

        /// <summary>
        /// A name that sorts behind <paramref name="prev"/> and in front of
        /// <paramref name="next"/> (either may be null: no neighbour on that side), is not in
        /// <paramref name="taken"/> and is none of the names the game treats in a special way.
        /// Null when there is no room, which takes two names that differ in nothing but
        /// punctuation.
        ///
        /// Only letters, digits and "_" are added: those sort the same under .NET Framework
        /// and under .NET 10, which order a few other signs differently.
        /// </summary>
        public static string Between(string prev, string next, string tag, ICollection<string> taken)
        {
            tag = string.IsNullOrEmpty(tag) ? "Category" : tag;
            for (int n = 1; n <= 50; n++)
            {
                string t = n == 1 ? tag : tag + n.ToString(CultureInfo.InvariantCulture);
                foreach (string candidate in Candidates(prev, next, t))
                {
                    if (Fits(prev, candidate, next) && Free(candidate, taken)) return candidate;
                }
            }
            return null;
        }

        static IEnumerable<string> Candidates(string prev, string next, string tag)
        {
            // The plain word, when it happens to sort there.
            yield return tag;

            if (prev != null)
            {
                // Behind prev: prev with something added. It is in front of next as long as
                // next does not start with prev.
                yield return prev + "_" + tag;
            }

            if (next != null)
            {
                // In front of next: next's start up to its first letter or digit after what it
                // shares with prev, then "_", which sorts in front of every letter and digit.
                int from = 0;
                if (prev != null && next.StartsWith(prev, StringComparison.OrdinalIgnoreCase)) from = prev.Length;
                for (int i = from; i < next.Length; i++)
                {
                    if (!Plain(next[i])) continue;
                    yield return next.Substring(0, i) + "_" + tag;
                    break;
                }
            }
        }

        public static bool Fits(string prev, string name, string next)
        {
            if (prev != null && NameOrder.CompareNames(prev, name) >= 0) return false;
            if (next != null && NameOrder.CompareNames(name, next) >= 0) return false;
            return true;
        }

        static bool Free(string name, ICollection<string> taken)
        {
            if (NameOrder.ForcedRank(name) >= 0) return false;
            foreach (string r in NameOrder.Reserved)
            {
                if (string.Equals(r, name, StringComparison.OrdinalIgnoreCase)) return false;
            }
            if (taken == null) return true;
            foreach (string t in taken)
            {
                // Not even a name that differs in case only: too easy to mix up.
                if (string.Equals(t, name, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }
    }
}
