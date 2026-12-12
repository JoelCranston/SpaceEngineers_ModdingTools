using System;

namespace VariantGroupEditor.Core
{
    /// <summary>
    /// A block as a variant group names it: type and subtype. The game takes the type with or
    /// without "MyObjectBuilder_" in front, so it is kept without and written with.
    /// </summary>
    public struct BlockId : IEquatable<BlockId>
    {
        public const string Prefix = "MyObjectBuilder_";

        public readonly string Type;
        public readonly string Subtype;

        public BlockId(string type, string subtype)
        {
            type = (type ?? "").Trim();
            if (type.StartsWith(Prefix, StringComparison.Ordinal)) type = type.Substring(Prefix.Length);
            Type = type;
            Subtype = (subtype ?? "").Trim();
        }

        public string LongType { get { return Prefix + Type; } }

        public bool Equals(BlockId other)
        {
            return string.Equals(Type, other.Type, StringComparison.Ordinal)
                && string.Equals(Subtype, other.Subtype, StringComparison.Ordinal);
        }

        public override bool Equals(object obj) { return obj is BlockId && Equals((BlockId)obj); }

        public override int GetHashCode()
        {
            return (Type ?? "").GetHashCode() * 397 ^ (Subtype ?? "").GetHashCode();
        }

        /// <summary>"LandingGear/LargeBlockLandingGear", the way the game's block categories write it.</summary>
        public override string ToString() { return Type + "/" + Subtype; }

        public static bool TryParse(string text, out BlockId id)
        {
            id = default(BlockId);
            if (text == null) return false;
            int slash = text.IndexOf('/');
            if (slash <= 0) return false;
            id = new BlockId(text.Substring(0, slash), text.Substring(slash + 1));
            return id.Type.Length > 0;
        }
    }
}
