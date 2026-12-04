using NUnit.Framework;
using ProjectFrontier.Net;
using ProjectFrontier.Social;
using UnityEngine;

namespace ProjectFrontier.Llm.Tests
{
    /// <summary>Pure layout and helper tests for the UiKit bottom-docked dialogue box (#211).</summary>
    public class ChatboxKitLayoutTests
    {
        private const float CanvasH = 720f;

        [Test]
        public void TouchTargets_AreAtLeastMinTouch()
        {
            Assert.GreaterOrEqual(ChatboxHelpers.RowHeight, UiKitMetrics.MinTouch);
            Assert.GreaterOrEqual(ChatboxHelpers.CloseSize, UiKitMetrics.MinTouch);
        }

        [Test]
        public void BoxHeight_ShrinksWithMode_AndMatchesParts()
        {
            float full = ChatboxHelpers.BoxHeight(ChatboxHelpers.ChatboxLayoutMode.Full);
            float compact = ChatboxHelpers.BoxHeight(ChatboxHelpers.ChatboxLayoutMode.Compact);
            float minimal = ChatboxHelpers.BoxHeight(ChatboxHelpers.ChatboxLayoutMode.Minimal);
            Assert.Greater(full, compact);
            Assert.Greater(compact, minimal);
            Assert.AreEqual(compact + ChatboxHelpers.RowHeight + ChatboxHelpers.BoxGap, full, 0.001f);
        }

        [Test]
        public void ChooseLayout_FollowsAvailableHeight()
        {
            float full = ChatboxHelpers.BoxHeight(ChatboxHelpers.ChatboxLayoutMode.Full);
            float compact = ChatboxHelpers.BoxHeight(ChatboxHelpers.ChatboxLayoutMode.Compact);
            Assert.AreEqual(ChatboxHelpers.ChatboxLayoutMode.Full, ChatboxHelpers.ChooseLayout(full));
            Assert.AreEqual(ChatboxHelpers.ChatboxLayoutMode.Compact, ChatboxHelpers.ChooseLayout(full - 1f));
            Assert.AreEqual(ChatboxHelpers.ChatboxLayoutMode.Compact, ChatboxHelpers.ChooseLayout(compact));
            Assert.AreEqual(ChatboxHelpers.ChatboxLayoutMode.Minimal, ChatboxHelpers.ChooseLayout(compact - 1f));
            Assert.AreEqual(ChatboxHelpers.ChatboxLayoutMode.Minimal, ChatboxHelpers.ChooseLayout(0f));
        }

        [Test]
        public void ChipsHiddenWhenKeyboardLeavesNoRoom_ButInputRowStillFits()
        {
            float rest = ChatboxHelpers.RestingBottom(0f);

            // No keyboard: chips shown.
            Assert.AreEqual(ChatboxHelpers.ChatboxLayoutMode.Full,
                ChatboxHelpers.ChooseLayout(ChatboxHelpers.AvailableHeight(CanvasH, rest, 0f, false)));

            // Tall keyboard (360 canvas units): chips drop, the portrait + text + input row stay.
            float kb = ChatboxHelpers.KeyboardCanvasHeight(360f, 1f, CanvasH);
            float avail = ChatboxHelpers.AvailableHeight(CanvasH, rest, kb, true);
            var mode = ChatboxHelpers.ChooseLayout(avail);
            Assert.AreEqual(ChatboxHelpers.ChatboxLayoutMode.Compact, mode);
            Assert.IsFalse(ChatboxHelpers.ChipsVisible(mode));
            Assert.LessOrEqual(ChatboxHelpers.BoxHeight(mode), avail);
        }

        [Test]
        public void ResolvedBox_NeverClipsTopEdge_WithKeyboard()
        {
            foreach (float kbPx in new[] { 0f, 200f, 360f, 520f })
            {
                float kb = ChatboxHelpers.KeyboardCanvasHeight(kbPx, 1f, CanvasH);
                float rest = ChatboxHelpers.RestingBottom(0f);
                var mode = ChatboxHelpers.ChooseLayout(ChatboxHelpers.AvailableHeight(CanvasH, rest, kb, true));
                float h = ChatboxHelpers.BoxHeight(mode);
                float y = ChatboxHelpers.ComputeKeyboardLiftY(rest, h, CanvasH, kbPx, 1f, true);
                Assert.LessOrEqual(y + h, CanvasH, "kb=" + kbPx);
                Assert.GreaterOrEqual(y, rest, "kb=" + kbPx);
            }
        }

        [Test]
        public void KeyboardCanvasHeight_ConvertsPixels_AndFallsBack()
        {
            Assert.AreEqual(300f, ChatboxHelpers.KeyboardCanvasHeight(600f, 2f, CanvasH), 0.001f);
            Assert.AreEqual(CanvasH * ChatboxHelpers.DefaultFallbackKeyboardFraction, ChatboxHelpers.KeyboardCanvasHeight(0f, 2f, CanvasH), 0.001f);
            Assert.AreEqual(100f, ChatboxHelpers.KeyboardCanvasHeight(100f, 0f, CanvasH), 0.001f, "bad scale treated as 1");
        }

        [Test]
        public void LiftY_ExactValue_WhenKeyboardFits()
        {
            // 300 canvas units of keyboard + 10 gap, box 264 tall on 720: 310 + 264 + 16 <= 720, no clamp.
            Assert.AreEqual(310f, ChatboxHelpers.ComputeKeyboardLiftY(12f, 264f, 720f, 600f, 2f, true), 0.001f);
            Assert.AreEqual(12f, ChatboxHelpers.ComputeKeyboardLiftY(12f, 264f, 720f, 600f, 2f, false), 0.001f);
        }

        [Test]
        public void SafeInsets_Notch20x9_LandscapeSidesOnly()
        {
            // 2400x1080 screen, 20:9, notch on the left and gesture bar below: 132 px left, 66 px right, 40 px bottom.
            float cw = 720f * 2400f / 1080f;
            ChatboxHelpers.SafeInsets(new Rect(132f, 40f, 2400f - 132f - 66f, 1080f - 40f), 2400f, 1080f, cw, 720f, out float l, out float r, out float b);
            Assert.AreEqual(132f / 2400f * cw, l, 0.01f);
            Assert.AreEqual(66f / 2400f * cw, r, 0.01f);
            Assert.AreEqual(40f / 1080f * 720f, b, 0.01f);
        }

        [Test]
        public void SafeInsets_EmptyRect_IsZero()
        {
            ChatboxHelpers.SafeInsets(new Rect(0f, 0f, 0f, 0f), 1920f, 1080f, 1280f, 720f, out float l, out float r, out float b);
            Assert.AreEqual(0f, l + r + b);
        }

        [Test]
        public void BoxPlacement_StaysInsideSafeArea_On16x9AndNotch()
        {
            // 16:9, no notch: box capped at max width, centred.
            ChatboxHelpers.ComputeBoxPlacement(1280f, 0f, 0f, ChatboxHelpers.SideMargin, ChatboxHelpers.MaxBoxWidth, out float cx, out float w);
            Assert.AreEqual(1100f, w, 0.001f);
            Assert.AreEqual(0f, cx, 0.001f);

            // 20:9 notch: canvas 1600 wide, 100 left / 40 right inset. Box edges must stay inside the safe rect.
            ChatboxHelpers.ComputeBoxPlacement(1600f, 100f, 40f, ChatboxHelpers.SideMargin, ChatboxHelpers.MaxBoxWidth, out cx, out w);
            float left = 800f + cx - w * 0.5f;
            float right = 800f + cx + w * 0.5f;
            Assert.GreaterOrEqual(left, 100f + ChatboxHelpers.SideMargin - 0.001f);
            Assert.LessOrEqual(right, 1600f - 40f - ChatboxHelpers.SideMargin + 0.001f);
        }

        [Test]
        public void BoxPlacement_TinyCanvas_WidthNeverNegative()
        {
            ChatboxHelpers.ComputeBoxPlacement(10f, 100f, 100f, 12f, 1100f, out _, out float w);
            Assert.AreEqual(0f, w);
        }

        [Test]
        public void RestingBottom_ClearsGestureBar()
        {
            Assert.AreEqual(ChatboxHelpers.BottomMargin, ChatboxHelpers.RestingBottom(0f), 0.001f);
            Assert.AreEqual(ChatboxHelpers.BottomMargin + 30f, ChatboxHelpers.RestingBottom(30f), 0.001f);
            Assert.AreEqual(ChatboxHelpers.BottomMargin, ChatboxHelpers.RestingBottom(-5f), 0.001f);
        }

        [Test]
        public void BodyHeight_IsPortraitMinusHeaderEchoAndFooter()
        {
            var full = ChatboxHelpers.ChatboxLayoutMode.Full;
            var min = ChatboxHelpers.ChatboxLayoutMode.Minimal;
            Assert.IsTrue(ChatboxHelpers.EchoVisible(full));
            Assert.IsFalse(ChatboxHelpers.EchoVisible(min));
            float fullExpected = ChatboxHelpers.PortraitFull - (ChatboxHelpers.HeaderHeight + ChatboxHelpers.HeaderGap + ChatboxHelpers.EchoHeight + ChatboxHelpers.StatusHeight);
            Assert.AreEqual(fullExpected, ChatboxHelpers.BodyHeight(full), 0.001f);
            Assert.Greater(ChatboxHelpers.BodyHeight(min), 0f);
            Assert.Greater(ChatboxHelpers.BodyHeight(full), 0f);
        }

        [Test]
        public void TextColumn_ReservesCloseButton_AndNamePlateKeepsMinimum()
        {
            var full = ChatboxHelpers.ChatboxLayoutMode.Full;
            float left = ChatboxHelpers.TextColumnLeft(full);
            Assert.AreEqual(ChatboxHelpers.BoxPadding + ChatboxHelpers.PortraitFull + ChatboxHelpers.PortraitToTextGap, left, 0.001f);
            float colW = ChatboxHelpers.TextColumnWidth(1000f, full);
            Assert.AreEqual(1000f - left - ChatboxHelpers.BoxPadding - ChatboxHelpers.CloseSize - ChatboxHelpers.BoxGap, colW, 0.001f);
            Assert.AreEqual(0f, ChatboxHelpers.TextColumnWidth(50f, full));
            Assert.AreEqual(ChatboxHelpers.MinNamePlateWidth, ChatboxHelpers.NamePlateWidth(10f), 0.001f);
            float wide = ChatboxHelpers.NamePlateWidth(800f);
            Assert.AreEqual(800f - 2f * (ChatboxHelpers.BadgeWidth + ChatboxHelpers.BoxGap), wide, 0.001f);
        }

        [Test]
        public void ChipWidth_SharesRow_ExactlyAndHandlesShopAndZero()
        {
            float row = 1000f - 2f * ChatboxHelpers.BoxPadding;
            float w3 = ChatboxHelpers.ChipWidth(1000f, 3, false);
            Assert.AreEqual(row, 3f * w3 + 2f * ChatboxHelpers.BoxGap, 0.001f);
            float w3Shop = ChatboxHelpers.ChipWidth(1000f, 3, true);
            Assert.AreEqual(row - ChatboxHelpers.ShopWidth - ChatboxHelpers.BoxGap, 3f * w3Shop + 2f * ChatboxHelpers.BoxGap, 0.001f);
            Assert.AreEqual(0f, ChatboxHelpers.ChipWidth(1000f, 0, false));
            Assert.AreEqual(0f, ChatboxHelpers.ChipWidth(100f, 3, true), "never negative");
        }

        [Test]
        public void TypingDotCount_CyclesOneToThree_AndClampsNegative()
        {
            Assert.AreEqual(1, ChatboxHelpers.TypingDotCount(0f));
            Assert.AreEqual(2, ChatboxHelpers.TypingDotCount(0.4f));
            Assert.AreEqual(3, ChatboxHelpers.TypingDotCount(0.8f));
            Assert.AreEqual(1, ChatboxHelpers.TypingDotCount(1.1f));
            Assert.AreEqual(1, ChatboxHelpers.TypingDotCount(-3f));
            Assert.AreEqual("Pip is thinking...", ChatboxHelpers.FormatTypingIndicator("Pip", 0.8f));
        }

        [Test]
        public void PortraitResourcePath_IsSwappableSlot_AndRejectsTraversal()
        {
            Assert.AreEqual("Portraits/pip", ChatboxHelpers.PortraitResourcePath("pip"));
            Assert.AreEqual("Portraits/aldric", ChatboxHelpers.PortraitResourcePath("  Aldric "));
            Assert.IsNull(ChatboxHelpers.PortraitResourcePath(""));
            Assert.IsNull(ChatboxHelpers.PortraitResourcePath(null));
            Assert.IsNull(ChatboxHelpers.PortraitResourcePath("../secret"));
            Assert.IsNull(ChatboxHelpers.PortraitResourcePath("a/b"));
            Assert.IsNull(ChatboxHelpers.PortraitResourcePath("a\\b"));
        }

        [Test]
        public void PortraitInitial_FirstLetterOrQuestionMark()
        {
            Assert.AreEqual("P", ChatboxHelpers.PortraitInitial("pip"));
            Assert.AreEqual("A", ChatboxHelpers.PortraitInitial("  Aldric"));
            Assert.AreEqual("7", ChatboxHelpers.PortraitInitial("-7th"));
            Assert.AreEqual("?", ChatboxHelpers.PortraitInitial(""));
            Assert.AreEqual("?", ChatboxHelpers.PortraitInitial(null));
            Assert.AreEqual("?", ChatboxHelpers.PortraitInitial("..."));
        }

        [Test]
        public void MoodTint_IsOpaque_AndMovesTowardMood()
        {
            Color mood = new Color(0.85f, 0.33f, 0.31f, 0.2f);
            Color panel = ChatboxHelpers.PanelTint(mood);
            Assert.AreEqual(1f, panel.a);
            Assert.Less(panel.g, 1f);
            Assert.Greater(panel.g, mood.g);
            Assert.AreEqual(Color.white.r, ChatboxHelpers.PanelTint(Color.white).r, 0.001f);

            Color plate = ChatboxHelpers.PortraitPlateColor(new Color(0.2f, 0.4f, 0.6f, 0.1f), mood);
            Assert.AreEqual(1f, plate.a);
            Assert.AreEqual(Mathf.Lerp(0.2f, 0.85f, ChatboxHelpers.MoodTintStrength), plate.r, 0.001f);
        }

        [Test]
        public void ReadableTextOn_PicksContrastingInk()
        {
            Color dark = Color.black, light = Color.white;
            Assert.AreEqual(dark, ChatboxHelpers.ReadableTextOn(Color.white, dark, light));
            Assert.AreEqual(light, ChatboxHelpers.ReadableTextOn(Color.black, dark, light));
            Assert.AreEqual(light, ChatboxHelpers.ReadableTextOn(ChatboxHelpers.ParseHex("#D9534F", Color.gray), dark, light));
        }

        [Test]
        public void StandingVisual_CoversEveryState_WithDistinctColours()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (RelationshipState s in System.Enum.GetValues(typeof(RelationshipState)))
            {
                var v = ChatboxHelpers.GetStandingVisual(s);
                Assert.IsFalse(string.IsNullOrEmpty(v.Label), s.ToString());
                Assert.IsTrue(v.BadgeHex.StartsWith("#"), s.ToString());
                seen.Add(v.Label);
            }
            Assert.AreEqual(System.Enum.GetValues(typeof(RelationshipState)).Length, seen.Count, "each state has its own label");
            Assert.AreEqual("ENEMY", ChatboxHelpers.GetStandingVisual(RelationshipState.Enemy).Label);
            Assert.AreEqual("FRIEND", ChatboxHelpers.GetStandingVisual(RelationshipState.Friend).Label);
        }
    }
}
