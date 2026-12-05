using System;

namespace ProjectFrontier.Llm
{
    /// <summary>
    /// How the NPC reply text is laid out in its box (#223). Chosen design: fit by auto-sizing from MaxFont down to MinFont;
    /// if the text still does not fit at MinFont, it stays at MinFont and the reply area scrolls. The text is never ellipsis-cut.
    /// Pure so the choice is unit tested without TextMeshPro.
    /// </summary>
    public static class ReplyFitRules
    {
        public const float MaxFont = 20f;
        public const float MinFont = 13f;
        public const float FontStep = 1f;

        public readonly struct Fit
        {
            public readonly float FontSize;
            public readonly float ContentHeight;
            public readonly bool Scrolls;

            public Fit(float fontSize, float contentHeight, bool scrolls)
            {
                FontSize = fontSize;
                ContentHeight = contentHeight;
                Scrolls = scrolls;
            }
        }

        /// <summary>
        /// Largest size in [minFont, maxFont] whose wrapped height fits <paramref name="viewportHeight"/>; otherwise minFont with
        /// the full content height and Scrolls = true. <paramref name="heightAt"/> returns the wrapped text height for a font size.
        /// Called once per reply, never per frame.
        /// </summary>
        public static Fit Choose(float viewportHeight, Func<float, float> heightAt,
            float maxFont = MaxFont, float minFont = MinFont, float step = FontStep)
        {
            if (heightAt == null || viewportHeight <= 0f) return new Fit(minFont, Math.Max(0f, viewportHeight), false);
            if (step <= 0f) step = 1f;
            if (maxFont < minFont) maxFont = minFont;

            for (float size = maxFont; size > minFont; size -= step)
            {
                float h = heightAt(size);
                if (h <= viewportHeight) return new Fit(size, viewportHeight, false);
            }

            float atMin = heightAt(minFont);
            if (atMin <= viewportHeight) return new Fit(minFont, viewportHeight, false);
            return new Fit(minFont, atMin, true);
        }

        /// <summary>Scroll offset of the "more below" cue: shown while scrolled less than the full overflow.</summary>
        public static bool MoreBelow(bool scrolls, float contentHeight, float viewportHeight, float scrolledY)
            => scrolls && scrolledY < contentHeight - viewportHeight - 1f;
    }
}
