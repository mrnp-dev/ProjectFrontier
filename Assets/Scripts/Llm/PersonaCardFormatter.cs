using System.Text;

namespace ProjectFrontier.Llm
{
    /// <summary>
    /// Renders a villager's persona card for the system prompt. Pure C# so EditMode tests can measure the token
    /// cost of the shipped persona assets (#36); <c>NpcPersona.ToPromptCard()</c> calls this.
    /// </summary>
    public static class PersonaCardFormatter
    {
        /// <summary>
        /// Estimated-token ceiling for one persona card. The whole turn must fit
        /// <see cref="TurnPromptBuilder.DefaultInputBudget"/>; the shipped cards are ~120-170 (Aldric is the longest).
        /// </summary>
        public const int MaxCardTokens = 180;

        public static string Build(string displayName, string roleTitle, string personality, string speechStyle,
            string[] knowledge, string[] opinions, string[] hooks)
        {
            var sb = new StringBuilder(512);
            sb.Append("You are ").Append(displayName).Append(", ").Append(roleTitle).Append(" of Oakhaven.");
            if (!string.IsNullOrWhiteSpace(personality)) sb.Append(' ').Append(personality.Trim());
            sb.Append('\n');
            sb.Append("Speech: ").Append(speechStyle).Append('\n');
            AppendList(sb, "Knows: ", knowledge);
            AppendList(sb, "Thinks: ", opinions);
            AppendList(sb, "Story: ", hooks);
            return sb.ToString();
        }

        private static void AppendList(StringBuilder sb, string label, string[] items)
        {
            if (items == null) return;
            bool any = false;
            foreach (string item in items)
            {
                if (string.IsNullOrWhiteSpace(item)) continue;
                sb.Append(any ? "; " : label).Append(item.Trim());
                any = true;
            }
            if (any) sb.Append('\n');
        }
    }
}
