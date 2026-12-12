// Finds System types that the game does not allow in mod scripts.
//
//   dotnet run --project tools/WhitelistCheck -- <ModCheck.dll>
//
// "dotnet build tools/ModCheck" runs this on its own output, so there is normally no
// need to start it by hand. Exit code 1 when a type is not allowed.
//
// Why: the game checks every mod script against a whitelist while compiling it
// (SpaceEngineers.Game.MySpaceGameDefaultIlChecker). One type that is not on it, for
// example System.Comparison<T>, and the whole mod fails to compile in game with
// "The type or member ... is prohibited". The compiler does not know that list, so
// ModCheck alone lets such a type through.
//
// What it does: it reads the compiled mods and lists the types they refer to that come
// from the .NET libraries, then compares them with the lists below, which are copied
// from the decompiled game.
//
// What it does not do:
// - Game types (Sandbox, VRage, SpaceEngineers) are not checked. Stay with the
//   namespaces the README lists as known good.
// - Single members the game forbids on an allowed type are not checked.
// - It sees the compiled code, the game looks at the source. A type that only shows up
//   in the signature of a called method (IFormatProvider in ToString) is fine in game,
//   so those are let through here even where writing them out would be refused.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace WhitelistCheck
{
    internal static class Program
    {
        // Namespaces the game allows as a whole (AllowNamespaceOfTypes, for mods).
        static readonly string[] AllowedNamespaces =
        {
            "System.Collections",
            "System.Collections.Generic",
            "System.Collections.Concurrent",
            "System.Collections.Immutable",
            "System.Globalization",
            "System.Linq",
            "System.Text",
            "System.Text.RegularExpressions",
            "System.Timers",
        };

        // Types the game allows one by one (AllowTypes, for mods).
        static readonly string[] AllowedTypes =
        {
            "System.Object", "System.IDisposable", "System.String", "System.StringComparison", "System.Math",
            "System.Enum", "System.Int32", "System.Int16", "System.Int64", "System.UInt32", "System.UInt16",
            "System.UInt64", "System.Double", "System.Single", "System.Boolean", "System.Char", "System.Byte",
            "System.SByte", "System.Decimal", "System.DateTime", "System.TimeSpan", "System.Array",
            "System.NullReferenceException", "System.ArgumentException", "System.ArgumentNullException",
            "System.InvalidOperationException", "System.FormatException", "System.Exception",
            "System.DivideByZeroException", "System.InvalidCastException", "System.NotSupportedException",
            "System.Nullable`1", "System.StringComparer", "System.IEquatable`1", "System.IComparable",
            "System.IComparable`1", "System.BitConverter", "System.FlagsAttribute", "System.Random",
            "System.Convert", "System.StringSplitOptions", "System.DateTimeKind", "System.MidpointRounding",
            "System.EventArgs", "System.Buffer", "System.Guid", "System.Version", "System.ObsoleteAttribute",
            "System.SerializableAttribute", "System.Delegate",
            "System.IO.BinaryReader", "System.IO.BinaryWriter", "System.IO.Stream", "System.IO.TextReader",
            "System.IO.TextWriter", "System.IO.Path", "System.IO.FileNotFoundException",
            "System.ComponentModel.DefaultValueAttribute", "System.ComponentModel.INotifyPropertyChanged",
            "System.ComponentModel.INotifyPropertyChanging", "System.ComponentModel.PropertyChangedEventArgs",
            "System.ComponentModel.PropertyChangedEventHandler", "System.ComponentModel.PropertyChangingEventArgs",
            "System.ComponentModel.PropertyChangingEventHandler",
            "System.Diagnostics.Stopwatch", "System.Diagnostics.ConditionalAttribute", "System.Diagnostics.TraceEventType",
            "System.Runtime.CompilerServices.RuntimeHelpers",
            "System.Runtime.InteropServices.StructLayoutAttribute", "System.Runtime.InteropServices.LayoutKind",
            "System.Runtime.InteropServices.GuidAttribute", "System.Runtime.InteropServices.ComVisibleAttribute",
            "System.Threading.Monitor", "System.Threading.AutoResetEvent", "System.Threading.ManualResetEvent",
            "System.Threading.Interlocked",
            "System.Xml.Serialization.XmlElementAttribute", "System.Xml.Serialization.XmlAttributeAttribute",
            "System.Xml.Serialization.XmlArrayAttribute", "System.Xml.Serialization.XmlArrayItemAttribute",
            "System.Xml.Serialization.XmlAnyAttributeAttribute", "System.Xml.Serialization.XmlAnyElementAttribute",
            "System.Xml.Serialization.XmlEnumAttribute", "System.Xml.Serialization.XmlIgnoreAttribute",
            "System.Xml.Serialization.XmlIncludeAttribute", "System.Xml.Serialization.XmlRootAttribute",
            "System.Xml.Serialization.XmlTextAttribute", "System.Xml.Serialization.XmlTypeAttribute",
        };

        // Types the compiler brings in by itself, or that only appear in the signatures
        // of allowed members. The game never sees them written in a script.
        static readonly string[] CompilerTypes =
        {
            "System.ValueType", "System.Void", "System.Type", "System.RuntimeTypeHandle", "System.RuntimeFieldHandle",
            "System.MulticastDelegate", "System.IAsyncResult", "System.AsyncCallback", "System.Attribute",
            "System.AttributeUsageAttribute", "System.AttributeTargets", "System.ParamArrayAttribute",
            "System.IFormatProvider", "System.IntPtr",
            "System.Diagnostics.DebuggableAttribute", "System.Diagnostics.DebuggableAttribute+DebuggingModes",
            "System.Diagnostics.DebuggerBrowsableAttribute", "System.Diagnostics.DebuggerBrowsableState",
            "System.Diagnostics.DebuggerHiddenAttribute", "System.Diagnostics.DebuggerDisplayAttribute",
            "System.Diagnostics.DebuggerStepThroughAttribute",
            "System.Reflection.DefaultMemberAttribute",
            "System.Runtime.Versioning.TargetFrameworkAttribute",
            // Marks a game property or parameter that hands out a read-only reference
            // (MyPositionComponentBase.LocalMatrixRef, which Camera Position reads).
            "System.Runtime.InteropServices.InAttribute",
        };

        // Types the game refuses as a whole but where it allows single members, or where
        // the compiler calls a member for code that names nothing of the type. Any other
        // member of these types is refused.
        // - MemberInfo.Name: allowed (AllowMembers in MySpaceGameDefaultIlChecker), and
        //   what GetType().Name calls (the Touch Screen API files in Improved Radio
        //   Spectrometry).
        // A generic method is written with its number of type parameters: CreateInstance`1.
        // - Activator.CreateInstance<T>(): what the compiler makes of `new T()` with a
        //   `new()` constraint. The game checks the symbols written in the source
        //   (WhitelistDiagnosticAnalyzer), and `new T()` names no Activator, so it is fine
        //   in game (DefinitionExtensionsAPI.cs). Written out by hand it would be refused,
        //   which this check cannot tell apart.
        static readonly Dictionary<string, string[]> AllowedMembers = new Dictionary<string, string[]>
        {
            { "System.Reflection.MemberInfo", new[] { "get_Name" } },
            { "System.Activator", new[] { "CreateInstance`1" } },
        };

        static int Main(string[] args)
        {
            if (args.Length != 1 || !File.Exists(args[0]))
            {
                Console.WriteLine("usage: WhitelistCheck <ModCheck.dll>   (build tools/ModCheck first)");
                return 2;
            }

            SortedSet<string> refused = new SortedSet<string>(StringComparer.Ordinal);
            int checkedTypes = 0;
            using (FileStream stream = File.OpenRead(args[0]))
            using (PEReader pe = new PEReader(stream))
            {
                MetadataReader reader = pe.GetMetadataReader();
                foreach (TypeReferenceHandle handle in reader.TypeReferences)
                {
                    string assembly, ns, name;
                    Describe(reader, handle, out assembly, out ns, out name);
                    if (!IsDotNet(assembly, ns))
                        continue;
                    checkedTypes++;
                    if (!IsAllowed(ns, name) && !AllowedMembers.ContainsKey(ns + "." + name))
                        refused.Add(ns + "." + name);
                }

                // Members used of the types that are only allowed in part.
                foreach (MemberReferenceHandle handle in reader.MemberReferences)
                {
                    MemberReference member = reader.GetMemberReference(handle);
                    if (member.Parent.Kind != HandleKind.TypeReference)
                        continue;
                    string assembly, ns, name;
                    Describe(reader, (TypeReferenceHandle)member.Parent, out assembly, out ns, out name);
                    string[] members;
                    if (!IsDotNet(assembly, ns) || !AllowedMembers.TryGetValue(ns + "." + name, out members))
                        continue;
                    string memberName = reader.GetString(member.Name);
                    BlobReader signature = reader.GetBlobReader(member.Signature);
                    SignatureHeader header = signature.ReadSignatureHeader();
                    if (header.Kind == SignatureKind.Method && header.IsGeneric)
                        memberName += "`" + signature.ReadCompressedInteger();
                    if (Array.IndexOf(members, memberName) < 0)
                        refused.Add(ns + "." + name + "." + memberName);
                }
            }

            if (refused.Count == 0)
            {
                Console.WriteLine("WhitelistCheck: " + checkedTypes + " System types used by the mods, all allowed in game.");
                return 0;
            }

            foreach (string type in refused)
                Console.WriteLine("WhitelistCheck: error: " + Readable(type) + " is not on the game's list of allowed types and members. A mod that uses it fails to compile in game.");
            Console.WriteLine("WhitelistCheck: search the mod scripts for the type and use an allowed one in its place.");
            Console.WriteLine("WhitelistCheck: if the game does allow it (see MySpaceGameDefaultIlChecker), add it to tools/WhitelistCheck/Program.cs.");
            return 1;
        }

        // Namespace, name (outer+inner for nested types) and assembly of a referenced type.
        static void Describe(MetadataReader reader, TypeReferenceHandle handle, out string assembly, out string ns, out string name)
        {
            TypeReference type = reader.GetTypeReference(handle);
            name = reader.GetString(type.Name);
            while (type.ResolutionScope.Kind == HandleKind.TypeReference)
            {
                type = reader.GetTypeReference((TypeReferenceHandle)type.ResolutionScope);
                name = reader.GetString(type.Name) + "+" + name;
            }
            ns = reader.GetString(type.Namespace);
            assembly = type.ResolutionScope.Kind == HandleKind.AssemblyReference
                ? reader.GetString(reader.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope).Name)
                : "";
        }

        // Only the .NET libraries are looked at. The game's own DLLs have their own rules.
        static bool IsDotNet(string assembly, string ns)
        {
            bool library = assembly == "mscorlib" || assembly == "netstandard" || assembly == "System"
                || assembly.StartsWith("System.", StringComparison.Ordinal);
            return library && (ns == "System" || ns.StartsWith("System.", StringComparison.Ordinal));
        }

        static bool IsAllowed(string ns, string name)
        {
            if (Array.IndexOf(AllowedNamespaces, ns) >= 0)
                return true;

            // A nested type goes with the type it is in.
            int plus = name.IndexOf('+');
            string outer = ns + "." + (plus >= 0 ? name.Substring(0, plus) : name);
            string full = ns + "." + name;
            if (Array.IndexOf(AllowedTypes, outer) >= 0 || Array.IndexOf(CompilerTypes, full) >= 0)
                return true;

            // System.Action and System.Func with any number of type arguments.
            if (ns == "System" && (name == "Action" || name.StartsWith("Action`", StringComparison.Ordinal) || name.StartsWith("Func`", StringComparison.Ordinal)))
                return true;

            // Attributes the compiler puts on what it generates.
            return ns == "System.Runtime.CompilerServices" && name.EndsWith("Attribute", StringComparison.Ordinal);
        }

        // "System.Comparison`1" reads better as "System.Comparison<T>".
        static string Readable(string type)
        {
            int tick = type.IndexOf('`');
            return tick < 0 ? type : type.Substring(0, tick) + "<T>";
        }
    }
}
