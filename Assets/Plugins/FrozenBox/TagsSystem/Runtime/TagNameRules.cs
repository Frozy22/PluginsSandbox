using System.Collections.Generic;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Tag names must be usable as C# identifiers in generated code: ASCII letters, digits and '_',
    /// not starting with a digit, not a C# keyword and not a name reserved by the generator.
    /// </summary>
    public static class TagNameRules
    {
        public const char PathSeparator = '.';

        private static readonly HashSet<string> Keywords = new()
        {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class",
            "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event",
            "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if",
            "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new", "null",
            "object", "operator", "out", "override", "params", "private", "protected", "public", "readonly",
            "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct",
            "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe",
            "ushort", "using", "virtual", "void", "volatile", "while",
        };

        // Members of generated tag groups and object members that a tag name would hide.
        private static readonly HashSet<string> Reserved = new()
        {
            "Tag", "Self", "Value", "Source", "SourceId", "Mask", "Subtree", "Index", "Data", "Component",
            "Equals", "GetHashCode", "ToString", "GetType", "Finalize", "MemberwiseClone",
        };

        public static bool IsValid(string? name) => Validate(name) == null;

        /// <summary>ASCII C# identifier that is not a keyword; generator-reserved tag names are allowed.</summary>
        public static bool IsIdentifier(string? name)
        {
            if (string.IsNullOrEmpty(name) || name![0] is >= '0' and <= '9' || Keywords.Contains(name)) return false;
            foreach (var c in name)
            {
                if (!(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_')) return false;
            }

            return true;
        }

        /// <summary>
        /// Turns any text into a valid name: invalid characters become '_', a leading digit gets a '_' prefix,
        /// keywords and reserved names get a '_' suffix, an empty name becomes <paramref name="fallback"/>.
        /// Sibling uniqueness is not checked here.
        /// </summary>
        public static string Sanitize(string? name, string fallback = "NewTag")
        {
            if (string.IsNullOrEmpty(name)) return fallback;

            var chars = name!.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                var c = chars[i];
                if (!(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_')) chars[i] = '_';
            }

            var result = new string(chars);
            if (result.Trim('_').Length == 0) result = fallback;
            while (result.StartsWith("__")) result = result.Substring(1);
            if (result[0] is >= '0' and <= '9') result = "_" + result;
            if (Keywords.Contains(result) || Reserved.Contains(result)) result += "_";
            return result;
        }

        /// <summary>Returns null for a valid name, otherwise a message for the user.</summary>
        public static string? Validate(string? name)
        {
            if (string.IsNullOrEmpty(name)) return "Name is empty.";

            var first = name![0];
            if (first is >= '0' and <= '9') return "Name must not start with a digit.";

            foreach (var c in name)
            {
                var valid = c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_';
                if (!valid) return $"Character '{c}' is not allowed. Use A-Z, a-z, 0-9 and '_'.";
            }

            if (name.StartsWith("__")) return "Names starting with '__' are reserved.";
            if (Keywords.Contains(name)) return $"'{name}' is a C# keyword.";
            if (Reserved.Contains(name)) return $"'{name}' is reserved by the tags code generator.";
            return null;
        }
    }
}
