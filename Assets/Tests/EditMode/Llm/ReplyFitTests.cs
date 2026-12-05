using System;
using NUnit.Framework;

namespace ProjectFrontier.Llm.Tests
{
    /// <summary>Reply text layout choice (#223): fit by auto-size, scroll at the minimum size, never ellipsis-cut.</summary>
    public class ReplyFitTests
    {
        // Rough wrapped-height model: average glyph width 0.5em, line height 1.2em.
        private static Func<float, float> Model(int chars, float width) => size =>
        {
            float perLine = Math.Max(1f, (float)Math.Floor(width / (size * 0.5f)));
            float lines = (float)Math.Ceiling(chars / perLine);
            return lines * size * 1.2f;
        };

        private static float Body(ChatboxHelpers.ChatboxLayoutMode m) => ChatboxHelpers.BodyHeight(m);

        [Test]
        public void ShortReply_UsesTheLargestSize_AndDoesNotScroll()
        {
            var fit = ReplyFitRules.Choose(Body(ChatboxHelpers.ChatboxLayoutMode.Full), Model(40, 400f));
            Assert.AreEqual(ReplyFitRules.MaxFont, fit.FontSize);
            Assert.IsFalse(fit.Scrolls);
        }

        [Test]
        public void MediumReply_ShrinksToFit_WithoutScrolling()
        {
            // Too tall at 20 pt but fits at a smaller size.
            float vh = 70f;
            Func<float, float> h = Model(110, 300f);
            Assert.Greater(h(ReplyFitRules.MaxFont), vh);
            var fit = ReplyFitRules.Choose(vh, h);
            Assert.IsFalse(fit.Scrolls);
            Assert.Less(fit.FontSize, ReplyFitRules.MaxFont);
            Assert.GreaterOrEqual(fit.FontSize, ReplyFitRules.MinFont);
            Assert.LessOrEqual(h(fit.FontSize), vh);
            Assert.AreEqual(vh, fit.ContentHeight, 0.001f);
        }

        [Test]
        public void ChosenSize_IsTheLargestThatFits()
        {
            float vh = 70f;
            Func<float, float> h = Model(110, 300f);
            var fit = ReplyFitRules.Choose(vh, h);
            if (fit.FontSize < ReplyFitRules.MaxFont)
                Assert.Greater(h(fit.FontSize + ReplyFitRules.FontStep), vh, "next size up must not fit");
        }

        [Test]
        public void LongReply_287Chars_ScrollsAtMinimumSize_AndKeepsAllText()
        {
            // The #223 case: 287 chars in the smallest body area.
            foreach (var mode in new[] { ChatboxHelpers.ChatboxLayoutMode.Minimal, ChatboxHelpers.ChatboxLayoutMode.Compact, ChatboxHelpers.ChatboxLayoutMode.Full })
            {
                float vh = Body(mode);
                Func<float, float> h = Model(287, 340f);
                var fit = ReplyFitRules.Choose(vh, h);
                Assert.IsTrue(fit.Scrolls, mode.ToString());
                Assert.AreEqual(ReplyFitRules.MinFont, fit.FontSize, mode.ToString());
                Assert.AreEqual(h(ReplyFitRules.MinFont), fit.ContentHeight, 0.001f, "content holds the whole reply");
                Assert.Greater(fit.ContentHeight, vh);
            }
        }

        [Test]
        public void NarrowAndWideColumns_AlwaysFitOrScroll_NeverTruncate()
        {
            // Text column widths from a notched 20:9 phone to a wide 16:9 one, in the keyboard-up Minimal body.
            foreach (float width in new[] { 220f, 300f, 420f, 600f })
            foreach (int chars in new[] { 20, 150, 287, 600 })
            {
                float vh = Body(ChatboxHelpers.ChatboxLayoutMode.Minimal);
                Func<float, float> h = Model(chars, width);
                var fit = ReplyFitRules.Choose(vh, h);
                float needed = h(fit.FontSize);
                Assert.IsTrue(fit.Scrolls || needed <= vh, "w=" + width + " chars=" + chars);
                Assert.GreaterOrEqual(fit.ContentHeight, Math.Min(needed, Math.Max(needed, vh)) - 0.001f, "content holds the whole text");
                if (fit.Scrolls) Assert.AreEqual(needed, fit.ContentHeight, 0.001f);
            }
        }

        [Test]
        public void ExactFit_DoesNotScroll()
        {
            var fit = ReplyFitRules.Choose(100f, size => 100f);
            Assert.IsFalse(fit.Scrolls);
            Assert.AreEqual(ReplyFitRules.MaxFont, fit.FontSize);
        }

        [Test]
        public void OnePixelOver_AtMinimum_Scrolls()
        {
            var fit = ReplyFitRules.Choose(100f, size => 101f);
            Assert.IsTrue(fit.Scrolls);
            Assert.AreEqual(ReplyFitRules.MinFont, fit.FontSize);
            Assert.AreEqual(101f, fit.ContentHeight, 0.001f);
        }

        [Test]
        public void DegenerateInput_IsSafe()
        {
            Assert.IsFalse(ReplyFitRules.Choose(0f, size => 10f).Scrolls);
            Assert.IsFalse(ReplyFitRules.Choose(-5f, size => 10f).Scrolls);
            Assert.IsFalse(ReplyFitRules.Choose(50f, null).Scrolls);
            var swapped = ReplyFitRules.Choose(50f, size => 10f, maxFont: 10f, minFont: 14f);
            Assert.AreEqual(14f, swapped.FontSize);
            Assert.DoesNotThrow(() => ReplyFitRules.Choose(50f, size => 10f, step: 0f));
        }

        [Test]
        public void HeightProbe_IsCalledAFewTimesAtMost_NotPerPixel()
        {
            int calls = 0;
            ReplyFitRules.Choose(10f, size => { calls++; return 1000f; });
            Assert.LessOrEqual(calls, (int)((ReplyFitRules.MaxFont - ReplyFitRules.MinFont) / ReplyFitRules.FontStep) + 2);
        }

        [Test]
        public void MoreCue_ShowsOnlyWhileTextRemainsBelow()
        {
            Assert.IsFalse(ReplyFitRules.MoreBelow(false, 300f, 60f, 0f), "not scrollable");
            Assert.IsTrue(ReplyFitRules.MoreBelow(true, 300f, 60f, 0f), "at top");
            Assert.IsTrue(ReplyFitRules.MoreBelow(true, 300f, 60f, 100f), "middle");
            Assert.IsFalse(ReplyFitRules.MoreBelow(true, 300f, 60f, 240f), "at bottom");
            Assert.IsFalse(ReplyFitRules.MoreBelow(true, 300f, 60f, 239.5f), "within a pixel of the bottom");
        }

        [Test]
        public void BodyArea_IsPositive_InEveryMode()
        {
            foreach (ChatboxHelpers.ChatboxLayoutMode m in Enum.GetValues(typeof(ChatboxHelpers.ChatboxLayoutMode)))
                Assert.Greater(ChatboxHelpers.BodyHeight(m), 0f, m.ToString());
        }
    }
}
