namespace ProjectFrontier.Net
{
    public enum NameCheck { Ok, Empty, TooShort, TooLong, BadCharacter }

    /// <summary>
    /// Character creation rules (#149). Pure, no engine types. Name: trimmed, 2..12 characters, letters/digits plus space, hyphen
    /// and apostrophe, at least one letter or digit; the name is stored on the farm save (optional field) and shown by #143.
    /// Look: one of <see cref="LookCount"/> placeholder appearances; unknown/old values fall back to 0.
    /// </summary>
    public static class PlayerProfileRules
    {
        public const int MinNameLength = 2;
        public const int MaxNameLength = 12;
        public const int LookCount = 4;
        public const string DefaultName = "Farmer";

        private static readonly string[] LookNames = { "Tan", "Sky", "Sage", "Lilac" };

        public static string Trim(string name) => name == null ? string.Empty : name.Trim();

        public static NameCheck Check(string name)
        {
            string n = Trim(name);
            if (n.Length == 0) return NameCheck.Empty;
            bool hasAlnum = false;
            for (int i = 0; i < n.Length; i++)
            {
                char c = n[i];
                if (char.IsLetterOrDigit(c)) { hasAlnum = true; continue; }
                if (c == ' ' || c == '-' || c == '\'') continue;
                return NameCheck.BadCharacter;
            }
            if (!hasAlnum) return NameCheck.BadCharacter;
            if (n.Length < MinNameLength) return NameCheck.TooShort;
            if (n.Length > MaxNameLength) return NameCheck.TooLong;
            return NameCheck.Ok;
        }

        public static bool IsValid(string name) => Check(name) == NameCheck.Ok;

        public static string Message(NameCheck c)
        {
            switch (c)
            {
                case NameCheck.Empty: return "Enter a name";
                case NameCheck.TooShort: return "Name needs at least 2 letters";
                case NameCheck.TooLong: return "Name can be at most 12 characters";
                case NameCheck.BadCharacter: return "Use letters, numbers, space, - or '";
                default: return string.Empty;
            }
        }

        /// <summary>Name to show/store: valid trimmed names pass through, anything else (old saves: null) becomes the default.</summary>
        public static string NameOrDefault(string saved) => IsValid(saved) ? Trim(saved) : DefaultName;

        /// <summary>True when a saved/cloud name is present (cloud restore should adopt it); old copies without one are not.</summary>
        public static bool HasProfile(string saved) => !string.IsNullOrEmpty(saved);

        public static int ClampLook(int look) => look < 0 || look >= LookCount ? 0 : look;

        /// <summary>Steps the look index by <paramref name="delta"/> with wraparound inside [0, LookCount - 1]. Out-of-range inputs clamp to 0 first.</summary>
        public static int StepLook(int current, int delta)
        {
            int baseLook = ClampLook(current);
            int offset = delta % LookCount;
            return (baseLook + offset + LookCount) % LookCount;
        }

        /// <summary>Human-readable label for a look index; unknown values fall back to look 0.</summary>
        public static string LookName(int look) => LookNames[ClampLook(look)];

        /// <summary>Live preview caption while typing: trimmed text when non-empty, otherwise <see cref="DefaultName"/>.</summary>
        public static string PreviewName(string input)
        {
            string trimmed = Trim(input);
            return trimmed.Length > 0 ? trimmed : DefaultName;
        }
    }
}
