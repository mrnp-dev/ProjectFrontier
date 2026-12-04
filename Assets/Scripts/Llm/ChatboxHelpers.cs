using System;
using System.Collections.Generic;
using System.Text;
using ProjectFrontier.Net;
using ProjectFrontier.Social;
using UnityEngine;

namespace ProjectFrontier.Llm
{
    /// <summary>
    /// Pure presentation helpers for the hybrid chatbox UI (#14): mood styling, quick-reply slot
    /// selection, typing animation text, relationship delta badges, and mobile keyboard lift math.
    /// Lives in ProjectFrontier.Llm so EditMode unit tests can exercise it without a scene.
    /// </summary>
    public static class ChatboxHelpers
    {
        public const int MinVisibleChips = 2;
        public const int MaxVisibleChips = 3;
        public const int MaxGreetingChars = 220;
        public const float DefaultFallbackKeyboardFraction = 0.38f;
        public const float TopViewportMargin = 16f;

        public readonly struct MoodVisual
        {
            public readonly string MoodKey;
            public readonly string Label;
            public readonly string BadgeHex;
            public readonly string TextHex;

            public MoodVisual(string moodKey, string label, string badgeHex, string textHex)
            {
                MoodKey = moodKey;
                Label = label;
                BadgeHex = badgeHex;
                TextHex = textHex;
            }
        }

        public static MoodVisual GetMoodVisual(string rawMood)
        {
            string mood = LlmMoods.Normalize(rawMood);
            return mood switch
            {
                "happy" => new MoodVisual("happy", "HAPPY", "#4E7A4A", "#F4ECD8"),
                "proud" => new MoodVisual("proud", "PROUD", "#F0B94D", "#F4ECD8"),
                "amused" => new MoodVisual("amused", "AMUSED", "#3E9B95", "#F4ECD8"),
                "annoyed" => new MoodVisual("annoyed", "ANNOYED", "#E07A2F", "#F4ECD8"),
                "angry" => new MoodVisual("angry", "ANGRY", "#D9534F", "#F4ECD8"),
                "sad" => new MoodVisual("sad", "SAD", "#4B5D82", "#F4ECD8"),
                "shy" => new MoodVisual("shy", "SHY", "#8E3B4A", "#F4ECD8"),
                "flirty" => new MoodVisual("flirty", "FLIRTY", "#C95F42", "#F4ECD8"),
                "suspicious" => new MoodVisual("suspicious", "SUSPICIOUS", "#6E4B35", "#F4ECD8"),
                _ => new MoodVisual(LlmMoods.Neutral, "NEUTRAL", "#4A4F55", "#F4ECD8")
            };
        }

        public static Color ParseHex(string hex, Color fallback)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : fallback;
        }

        /// <summary>
        /// Joins a villager's scripted greeting lines into a single compact 1-2 sentence block
        /// that stays readable on mobile screens.
        /// </summary>
        public static string FormatGreeting(string[] greetingLines)
        {
            if (greetingLines == null || greetingLines.Length == 0) return TurnResponseParser.SilentLine;
            var sb = new StringBuilder(160);
            foreach (var raw in greetingLines)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(raw.Trim());
            }
            if (sb.Length == 0) return TurnResponseParser.SilentLine;
            string joined = sb.ToString();
            if (joined.Length <= MaxGreetingChars) return joined;
            return TurnResponseParser.CleanDialogue(joined);
        }

        /// <summary>
        /// Guarantees 2-3 non-empty, deduplicated quick-reply chips per NPC turn.
        /// Pads from fallback chips if the model returned fewer than 2.
        /// </summary>
        public static string[] SelectChips(string[] replies, string[] fallback = null, int maxSlots = MaxVisibleChips)
        {
            int cap = Math.Clamp(maxSlots, MinVisibleChips, MaxVisibleChips);
            string[] cleaned = TurnResponseParser.CleanQuickReplies(replies, fallback);
            var list = new List<string>(cap);
            AddUnique(list, cleaned, cap);
            if (list.Count < MinVisibleChips)
            {
                AddUnique(list, fallback, cap);
                AddUnique(list, TurnResponseParser.DefaultQuickReplies, cap);
            }
            return list.ToArray();
        }

        private static void AddUnique(List<string> dest, string[] source, int cap)
        {
            if (source == null) return;
            foreach (var raw in source)
            {
                if (dest.Count >= cap) break;
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string t = raw.Trim();
                if (t.Length > TurnResponseParser.MaxQuickReplyChars)
                    t = t.Substring(0, TurnResponseParser.MaxQuickReplyChars).TrimEnd() + "...";
                bool exists = false;
                foreach (var existing in dest)
                {
                    if (string.Equals(existing, t, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
                }
                if (!exists) dest.Add(t);
            }
        }

        /// <summary>1..3 dots for the waiting animation. The UI rewrites the text only when this changes (no per-frame string allocs).</summary>
        public static int TypingDotCount(float elapsedSeconds) =>
            ((int)Math.Floor(Math.Max(0f, elapsedSeconds) / 0.35f) % 3) + 1;

        public static string FormatTypingIndicator(string speakerName, float elapsedSeconds)
        {
            string name = string.IsNullOrWhiteSpace(speakerName) ? "Villager" : speakerName.Trim();
            return name + " is thinking" + new string('.', TypingDotCount(elapsedSeconds));
        }

        public static string FormatPlayerEcho(string playerText, int maxChars = 64)
        {
            string clean = TurnPromptBuilder.SanitizePlayerMessage(playerText);
            if (clean == "...") return string.Empty;
            int limit = Math.Max(16, maxChars);
            if (clean.Length > limit) clean = clean.Substring(0, limit - 3).TrimEnd() + "...";
            return $"YOU: \"{clean}\"";
        }

        public static string FormatDeltaSummary(AxisDeltas d)
        {
            if (d.IsZero) return string.Empty;
            var parts = new List<string>(3);
            if (d.trust != 0) parts.Add(FormatSigned(d.trust, "TRUST"));
            if (d.affection != 0) parts.Add(FormatSigned(d.affection, "AFFECTION"));
            if (d.respect != 0) parts.Add(FormatSigned(d.respect, "RESPECT"));
            return string.Join(" · ", parts);
        }

        private static string FormatSigned(int value, string label) =>
            value > 0 ? $"+{value} {label}" : $"{value} {label}";

        /// <summary>
        /// Computes the bottom-anchored Y position for the chatbox panel when a mobile soft keyboard
        /// is visible, converting keyboard pixels into Canvas units and clamping so the panel never
        /// clips off the top edge of the screen.
        /// </summary>
        public static float ComputeKeyboardLiftY(
            float restingBottomY,
            float panelHeight,
            float canvasHeight,
            float keyboardPixelHeight,
            float canvasScaleFactor,
            bool keyboardVisible)
        {
            if (!keyboardVisible) return restingBottomY;

            float keyboardCanvasHeight = KeyboardCanvasHeight(keyboardPixelHeight, canvasScaleFactor, canvasHeight);
            float desiredY = Math.Max(restingBottomY, keyboardCanvasHeight + KeyboardGap);
            float maxY = Math.Max(restingBottomY, canvasHeight - panelHeight - TopViewportMargin);
            return Math.Min(desiredY, maxY);
        }

        /// <summary>Keyboard height in canvas units; a visible keyboard that reports no height uses a fraction of the canvas.</summary>
        public static float KeyboardCanvasHeight(float keyboardPixelHeight, float canvasScaleFactor, float canvasHeight)
        {
            float safeScale = canvasScaleFactor > 0.01f ? canvasScaleFactor : 1f;
            return keyboardPixelHeight > 1f ? keyboardPixelHeight / safeScale : canvasHeight * DefaultFallbackKeyboardFraction;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Bottom-docked dialogue box (#211). Pure numbers so the layout is EditMode-testable. Canvas units (1280x720 ref).
        // ------------------------------------------------------------------------------------------------------------

        /// <summary>Full: portrait + text + quick-reply chips + input. Compact (keyboard up): chips hidden. Minimal: smaller portrait too.</summary>
        public enum ChatboxLayoutMode { Full, Compact, Minimal }

        public const float KeyboardGap = 10f;
        public const float BoxPadding = 12f;
        public const float BoxGap = UiKitMetrics.Gap;
        public const float RowHeight = UiKitMetrics.MinTouch;      // chips and input row: 48 dp touch minimum
        public const float HeaderHeight = 34f;
        public const float HeaderGap = 4f;
        public const float EchoHeight = 22f;
        public const float StatusHeight = 16f;
        public const float BadgeWidth = 112f;
        public const float CloseSize = UiKitMetrics.MinTouch;
        public const float SendWidth = 150f;
        public const float ShopWidth = 150f;
        public const float PortraitFull = 148f;
        public const float PortraitMinimal = 100f;
        public const float PortraitToTextGap = 12f;
        public const float BottomMargin = 12f;
        public const float SideMargin = 12f;
        public const float MaxBoxWidth = 1100f;

        public static float PortraitSize(ChatboxLayoutMode mode) => mode == ChatboxLayoutMode.Minimal ? PortraitMinimal : PortraitFull;

        public static bool ChipsVisible(ChatboxLayoutMode mode) => mode == ChatboxLayoutMode.Full;

        /// <summary>The player's echoed line is dropped in the smallest layout so the reply keeps room.</summary>
        public static bool EchoVisible(ChatboxLayoutMode mode) => mode != ChatboxLayoutMode.Minimal;

        /// <summary>Height left for the reply text beside the portrait (below the name plate and, when shown, the echo line; above the footer line that carries the delta toast and status hint).</summary>
        public static float BodyHeight(ChatboxLayoutMode mode)
        {
            float used = HeaderHeight + HeaderGap + (EchoVisible(mode) ? EchoHeight : 0f) + StatusHeight;
            return Math.Max(0f, PortraitSize(mode) - used);
        }

        /// <summary>Total box height: padding, portrait/text section, optional chips row, input row.</summary>
        public static float BoxHeight(ChatboxLayoutMode mode)
        {
            float h = BoxPadding + PortraitSize(mode) + BoxGap + RowHeight + BoxPadding;
            if (ChipsVisible(mode)) h += RowHeight + BoxGap;
            return h;
        }

        /// <summary>Picks the richest layout whose box fits in <paramref name="availableHeight"/> (Minimal when nothing fits).</summary>
        public static ChatboxLayoutMode ChooseLayout(float availableHeight)
        {
            if (availableHeight >= BoxHeight(ChatboxLayoutMode.Full)) return ChatboxLayoutMode.Full;
            if (availableHeight >= BoxHeight(ChatboxLayoutMode.Compact)) return ChatboxLayoutMode.Compact;
            return ChatboxLayoutMode.Minimal;
        }

        /// <summary>
        /// Height the box may use: above the keyboard (plus the lift gap) when it is up, else above the resting bottom,
        /// always below the top viewport margin. Matches what <see cref="ComputeKeyboardLiftY"/> can place without clipping.
        /// </summary>
        public static float AvailableHeight(float canvasHeight, float restingBottomY, float keyboardCanvasHeight, bool keyboardVisible)
        {
            float bottom = keyboardVisible ? Math.Max(restingBottomY, keyboardCanvasHeight + KeyboardGap) : restingBottomY;
            return Math.Max(0f, canvasHeight - bottom - TopViewportMargin);
        }

        /// <summary>Safe-area insets in canvas units (left, right, bottom) from a screen-pixel safe rect; zeros for an empty or degenerate rect.</summary>
        public static void SafeInsets(Rect safeArea, float screenWidth, float screenHeight, float canvasWidth, float canvasHeight,
            out float left, out float right, out float bottom)
        {
            left = right = bottom = 0f;
            if (screenWidth <= 0f || screenHeight <= 0f || safeArea.width <= 0f || safeArea.height <= 0f) return;
            left = Math.Max(0f, safeArea.xMin / screenWidth * canvasWidth);
            right = Math.Max(0f, (screenWidth - safeArea.xMax) / screenWidth * canvasWidth);
            bottom = Math.Max(0f, safeArea.yMin / screenHeight * canvasHeight);
        }

        /// <summary>
        /// Horizontal box placement for a bottom-centre anchored box: width (capped at <paramref name="maxWidth"/>, never negative)
        /// and the x offset from the canvas centre so the box sits inside the safe area, not the raw canvas.
        /// </summary>
        public static void ComputeBoxPlacement(float canvasWidth, float insetLeft, float insetRight, float margin, float maxWidth,
            out float centerOffsetX, out float width)
        {
            float l = Math.Max(0f, insetLeft) + margin;
            float r = Math.Max(0f, insetRight) + margin;
            width = Math.Max(0f, Math.Min(maxWidth, canvasWidth - l - r));
            centerOffsetX = (l - r) * 0.5f;
        }

        /// <summary>Resting bottom offset: the bottom margin above the safe-area bottom inset (gesture bar).</summary>
        public static float RestingBottom(float bottomInset) => Math.Max(0f, bottomInset) + BottomMargin;

        public const float MinNamePlateWidth = 100f;

        /// <summary>Width of each quick-reply chip: the chip row (inside padding) shared evenly, minus the shop button when shown.</summary>
        public static float ChipWidth(float boxWidth, int slots, bool shopVisible)
        {
            if (slots < 1) return 0f;
            float row = boxWidth - 2f * BoxPadding - (shopVisible ? ShopWidth + BoxGap : 0f);
            return Math.Max(0f, (row - (slots - 1) * BoxGap) / slots);
        }
        public const float PanelTintStrength = 0.18f;

        /// <summary>Left edge (box-local x) of the text column that sits beside the portrait square.</summary>
        public static float TextColumnLeft(ChatboxLayoutMode mode) => BoxPadding + PortraitSize(mode) + PortraitToTextGap;

        /// <summary>Width of the text column; the right-hand close button (touch-sized) is reserved so text never runs under it.</summary>
        public static float TextColumnWidth(float boxWidth, ChatboxLayoutMode mode)
            => Math.Max(0f, boxWidth - TextColumnLeft(mode) - BoxPadding - CloseSize - BoxGap);

        /// <summary>Name plate takes what the standing and mood badges leave of the header.</summary>
        public static float NamePlateWidth(float columnWidth)
        {
            float fixedWidth = 2f * (BadgeWidth + BoxGap);
            return Math.Max(MinNamePlateWidth, columnWidth - fixedWidth);
        }

        /// <summary>Panel tint: white nudged toward the mood colour so the cream panel reads the mood without losing contrast.</summary>
        public static Color PanelTint(Color mood)
        {
            Color c = Color.Lerp(Color.white, mood, PanelTintStrength);
            c.a = 1f;
            return c;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Portrait slot (#211): Resources/Portraits/<npcId> sprite when art exists, else a coloured plate with an initial.
        // ------------------------------------------------------------------------------------------------------------

        public const string PortraitResourceFolder = "Portraits";
        public const float MoodTintStrength = 0.30f;

        /// <summary>Resources path for an NPC id's portrait, or null for an empty or path-like id (never loads outside the folder).</summary>
        public static string PortraitResourcePath(string npcId)
        {
            if (string.IsNullOrWhiteSpace(npcId)) return null;
            string id = npcId.Trim().ToLowerInvariant();
            if (id.IndexOf('/') >= 0 || id.IndexOf('\\') >= 0 || id.Contains("..")) return null;
            return PortraitResourceFolder + "/" + id;
        }

        /// <summary>One uppercase letter or digit for the placeholder plate ("?" when the name has none).</summary>
        public static string PortraitInitial(string displayName)
        {
            if (!string.IsNullOrEmpty(displayName))
            {
                foreach (char c in displayName)
                    if (char.IsLetterOrDigit(c)) return char.ToUpperInvariant(c).ToString();
            }
            return "?";
        }

        /// <summary>Placeholder plate colour: the NPC accent nudged toward the mood colour; opaque.</summary>
        public static Color PortraitPlateColor(Color accent, Color mood)
        {
            Color c = Color.Lerp(accent, mood, MoodTintStrength);
            c.a = 1f;
            return c;
        }

        /// <summary>Dark or light text, whichever reads better on <paramref name="background"/> (perceived luminance).</summary>
        public static Color ReadableTextOn(Color background, Color dark, Color light)
        {
            float lum = 0.2126f * background.r + 0.7152f * background.g + 0.0722f * background.b;
            return lum > 0.55f ? dark : light;
        }

        public readonly struct StandingVisual
        {
            public readonly string Label;
            public readonly string BadgeHex;

            public StandingVisual(string label, string badgeHex)
            {
                Label = label;
                BadgeHex = badgeHex;
            }
        }

        public static StandingVisual GetStandingVisual(RelationshipState state)
        {
            return state switch
            {
                RelationshipState.Enemy => new StandingVisual("ENEMY", "#D9534F"),
                RelationshipState.Friend => new StandingVisual("FRIEND", "#4E7A4A"),
                RelationshipState.Lover => new StandingVisual("LOVER", "#8E3B4A"),
                _ => new StandingVisual("NEUTRAL", "#4A4F55")
            };
        }
    }
}
