using ProjectFrontier.Farm;
using ProjectFrontier.Guild;
using ProjectFrontier.Net;
using ProjectFrontier.TouchInput;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectFrontier
{
    /// <summary>
    /// Tabbed Pause / Settings card (#197 step 6). Re-parents the controls the scene builder already created
    /// (presets, sliders, custom toggles, RESUME/RESTART/TITLE, goal text) into four tab pages inside a safe-area root,
    /// styled with <see cref="UiKit"/>. Tab sets, layout sizes and the footer label come from <see cref="PauseMenuRules"/>.
    /// Everything is built once; text is rewritten only when the menu opens, a tab changes, or the graphics preset changes.
    /// No per-frame work (no Update).
    /// </summary>
    public sealed class PauseMenuView : MonoBehaviour
    {
        private const int TabKinds = 4;

        private FrontierShellUI _shell;
        private RectTransform _safe, _card, _pages, _tabBar;
        private SafeAreaFitter _safeFitter;
        private bool _fitting;
        private readonly RectTransform[] _page = new RectTransform[TabKinds];
        private readonly Button[] _tabButton = new Button[TabKinds];
        private readonly Image[] _tabImage = new Image[TabKinds];
        private readonly TextMeshProUGUI[] _tabLabel = new TextMeshProUGUI[TabKinds];
        private TextMeshProUGUI _footerLabel, _guildText, _perfLabel;
        private RectTransform _customGroup;
        private bool _built;
        private bool _fromHome;
        private PauseTab _tab = PauseTab.Resume;

        /// <summary>Left-hand layout toggle, in the Settings page right column. The shell wires its click.</summary>
        public Button LeftHandButton { get; private set; }
        /// <summary>Two-tap SIGN OUT button on the Account page. The shell wires its click.</summary>
        public Button SignOutButton { get; private set; }
        public AccountSection Account { get; private set; }
        public PauseTab CurrentTab => _tab;

        /// <summary>Builds the view over the existing scene controls. Call once from <see cref="FrontierShellUI"/>.Start.</summary>
        public static PauseMenuView Build(FrontierShellUI shell)
        {
            if (shell == null || shell.pauseRoot == null || shell.presetLowButton == null) return null;
            var v = shell.pauseRoot.GetComponent<PauseMenuView>();
            if (v == null) v = shell.pauseRoot.AddComponent<PauseMenuView>();
            if (!v._built) v.BuildInternal(shell);
            return v;
        }

        // ------------------------------------------------------------------ build

        private static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static TextMeshProUGUI NewText(string name, RectTransform parent, float size, TextAlignmentOptions align)
        {
            var rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            UiKit.ApplyFont(t);
            t.fontSize = size;
            t.alignment = align;
            t.color = FrontierPalette.InkDark;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        private static void StyleButtonLabel(Button b, UiButtonStyle style, float minSize = 13f, float maxSize = 22f)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>(true);
            if (t == null) return;
            t.color = style == UiButtonStyle.Secondary ? FrontierPalette.CreamParchment : Color.white;
            t.enableAutoSizing = true;
            t.fontSizeMin = minSize;
            t.fontSizeMax = maxSize;
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private Button CloneButton(string name, string label, UiButtonStyle style, RectTransform parent, float x, float y, float w)
        {
            GameObject c = Instantiate(_shell.presetLowButton.gameObject, parent);
            c.name = name;
            c.SetActive(true);
            var b = c.GetComponent<Button>();
            b.onClick.RemoveAllListeners();
            Place((RectTransform)c.transform, x, y, w, PauseMenuRules.ButtonHeight);
            UiKit.StyleButton(b, style, true);
            StyleButtonLabel(b, style);
            var t = c.GetComponentInChildren<TextMeshProUGUI>(true);
            if (t != null) t.text = label;
            return b;
        }

        private void Restyle(Button b, RectTransform parent, float x, float y, float w, UiButtonStyle style)
        {
            b.transform.SetParent(parent, false);
            Place((RectTransform)b.transform, x, y, w, PauseMenuRules.ButtonHeight);
            UiKit.StyleButton(b, style, true);
            StyleButtonLabel(b, style);
        }

        private void BuildInternal(FrontierShellUI shell)
        {
            _shell = shell;
            UiKit.Prewarm();
            float colW = PauseMenuRules.ColumnWidth;
            float half = (colW - PauseMenuRules.Gap) * 0.5f;
            float rowH = PauseMenuRules.ButtonHeight;
            float rowStep = rowH + PauseMenuRules.Gap;

            // Card inside a safe-area root; the scrim stays full-screen behind it.
            _card = (RectTransform)shell.presetLowButton.transform.parent;
            _safe = UiKit.SafeRoot(shell.pauseRoot.transform, "PauseSafeRoot");
            _safeFitter = _safe.GetComponent<SafeAreaFitter>();
            _card.SetParent(_safe, false);
            _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0.5f, 0.5f);
            _card.anchoredPosition = Vector2.zero;
            _card.sizeDelta = new Vector2(PauseMenuRules.CardWidth, PauseMenuRules.CardHeight);
            var cardImg = _card.GetComponent<Image>();
            if (cardImg != null) UiKit.StylePanel(cardImg, false);

            var oldTitle = _card.Find("PauseTitle");
            if (oldTitle != null) oldTitle.gameObject.SetActive(false);

            // Tab bar and pages.
            _tabBar = NewRect("PauseTabs", _card);
            Place(_tabBar, PauseMenuRules.Pad, PauseMenuRules.Pad, PauseMenuRules.ContentWidth, rowH);
            for (int i = 0; i < TabKinds; i++) BuildTab((PauseTab)i);

            _pages = NewRect("PausePages", _card);
            Place(_pages, PauseMenuRules.Pad, PauseMenuRules.Pad + rowH + PauseMenuRules.Gap, PauseMenuRules.ContentWidth, PauseMenuRules.ContentHeight);
            for (int i = 0; i < TabKinds; i++)
            {
                _page[i] = NewRect("Page_" + PauseMenuRules.TabLabel((PauseTab)i), _pages);
                Place(_page[i], 0f, 0f, PauseMenuRules.ContentWidth, PauseMenuRules.ContentHeight);
            }

            BuildResumePage();
            BuildSettingsPage(half, rowStep);
            BuildAccountPage();
            BuildQuitPage();
            BuildFooter();

            _built = true;
            SetCustomExpanded(_customGroup != null && _customGroup.gameObject.activeSelf);
        }

        private void BuildTab(PauseTab tab)
        {
            int i = (int)tab;
            var rt = NewRect("Tab_" + PauseMenuRules.TabLabel(tab), _tabBar);
            var img = rt.gameObject.AddComponent<Image>();
            UiKit.StyleTab(img, false);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            b.colors = colors;
            var label = NewText("Label", rt, 24f, TextAlignmentOptions.Center);
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(6f, 4f); label.rectTransform.offsetMax = new Vector2(-6f, -4f);
            label.enableAutoSizing = true; label.fontSizeMin = 14f; label.fontSizeMax = 24f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = PauseMenuRules.TabLabel(tab);
            b.onClick.AddListener(() => { SynthAudioManager.Instance?.PlayUiClick(); SelectTab(tab); });
            _tabButton[i] = b; _tabImage[i] = img; _tabLabel[i] = label;
        }

        private void BuildResumePage()
        {
            RectTransform page = _page[(int)PauseTab.Resume];
            var goal = _shell.goalText;
            if (goal != null)
            {
                goal.rectTransform.SetParent(page, false);
                Place(goal.rectTransform, 0f, 8f, PauseMenuRules.ContentWidth, 48f);
                goal.color = FrontierPalette.InkDark;
                goal.alignment = TextAlignmentOptions.Center;
                goal.enableAutoSizing = true;
                goal.fontSizeMin = 16f; goal.fontSizeMax = 32f;
                UiKit.ApplyFont(goal);
            }
            _guildText = NewText("GuildSummary", page, 26f, TextAlignmentOptions.Center);
            Place(_guildText.rectTransform, 0f, 88f, PauseMenuRules.ContentWidth, 150f);
            _guildText.enableAutoSizing = true; _guildText.fontSizeMin = 16f; _guildText.fontSizeMax = 26f;
            _guildText.lineSpacing = 12f;
        }

        private void BuildSettingsPage(float half, float rowStep)
        {
            RectTransform page = _page[(int)PauseTab.Settings];
            float colW = PauseMenuRules.ColumnWidth;
            float rightX = colW + PauseMenuRules.Pad;

            // Left column: 2x2 presets, details, sliders.
            Restyle(_shell.presetLowButton, page, 0f, 0f, half, UiButtonStyle.Secondary);
            Restyle(_shell.presetMedButton, page, half + PauseMenuRules.Gap, 0f, half, UiButtonStyle.Secondary);
            Restyle(_shell.presetHighButton, page, 0f, rowStep, half, UiButtonStyle.Secondary);
            Restyle(_shell.presetCustomButton, page, half + PauseMenuRules.Gap, rowStep, half, UiButtonStyle.Secondary);

            float y = 2f * PauseMenuRules.ButtonHeight + PauseMenuRules.Gap + PauseMenuRules.Gap;
            var details = _shell.presetDetailsText;
            if (details != null)
            {
                details.rectTransform.SetParent(page, false);
                Place(details.rectTransform, 0f, y, colW, 2f * PauseMenuRules.TextRow);
                details.color = FrontierPalette.InkDark;
                details.alignment = TextAlignmentOptions.Center;
                details.textWrappingMode = TextWrappingModes.Normal;
                details.enableAutoSizing = true; details.fontSizeMin = 12f; details.fontSizeMax = 17f;
                UiKit.ApplyFont(details);
            }
            y += 2f * PauseMenuRules.TextRow + PauseMenuRules.Gap;
            PlaceSlider(_shell.musicSlider, page, 0f, y, colW);
            y += PauseMenuRules.SliderRow + PauseMenuRules.Gap;
            PlaceSlider(_shell.sfxSlider, page, 0f, y, colW);

            // Right column: custom 2x2 (only while CUSTOM), left-hand toggle, perf overlay toggle.
            if (_shell.customGraphicsGroup != null)
            {
                _customGroup = (RectTransform)_shell.customGraphicsGroup.transform;
                _customGroup.SetParent(page, false);
                Place(_customGroup, rightX, 0f, colW, 2f * PauseMenuRules.ButtonHeight + PauseMenuRules.Gap);
                Restyle(_shell.customFpsButton, _customGroup, 0f, 0f, half, UiButtonStyle.Secondary);
                Restyle(_shell.customLightsButton, _customGroup, half + PauseMenuRules.Gap, 0f, half, UiButtonStyle.Secondary);
                Restyle(_shell.customPostFxButton, _customGroup, 0f, rowStep, half, UiButtonStyle.Secondary);
                Restyle(_shell.customParticlesButton, _customGroup, half + PauseMenuRules.Gap, rowStep, half, UiButtonStyle.Secondary);
            }
            LeftHandButton = CloneButton("LeftHandLayoutButton", "LEFT-HAND LAYOUT: OFF", UiButtonStyle.Secondary, page, rightX, 0f, colW);
            var perf = CloneButton("PerfOverlayButton", "PERF OVERLAY: OFF", UiButtonStyle.Secondary, page, rightX, 0f, colW);
            _perfLabel = perf.GetComponentInChildren<TextMeshProUGUI>(true);
            perf.onClick.AddListener(OnPerfPressed);
            _perfButton = perf;
        }

        private Button _perfButton;

        private static void PlaceSlider(Slider s, RectTransform page, float x, float y, float w)
        {
            if (s == null) return;
            var group = (RectTransform)s.transform.parent;
            group.SetParent(page, false);
            Place(group, x, y, w, PauseMenuRules.SliderRow);
            foreach (var t in group.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                t.color = FrontierPalette.InkDark;
                UiKit.ApplyFont(t);
            }
            if (s.fillRect != null && s.fillRect.TryGetComponent(out Image fill)) fill.color = FrontierPalette.FrontierTeal;
            if (s.handleRect != null && s.handleRect.TryGetComponent(out Image handle)) handle.color = FrontierPalette.HearthGold;
        }

        private void BuildAccountPage()
        {
            RectTransform page = _page[(int)PauseTab.Account];
            Account = AccountSection.Create(_shell.presetLowButton, page);
            float x = (PauseMenuRules.ContentWidth - PauseMenuRules.ColumnWidth) * 0.5f;
            // Pinned to the bottom of the page: SIGN OUT sits a full section gap below the conflict buttons.
            SignOutButton = CloneButton("SignOutButton", SignOutRules.IdleLabel, UiButtonStyle.Secondary, page, x,
                PauseMenuRules.ContentHeight - PauseMenuRules.ButtonHeight, PauseMenuRules.ColumnWidth);
        }

        private void BuildQuitPage()
        {
            RectTransform page = _page[(int)PauseTab.Quit];
            float x = (PauseMenuRules.ContentWidth - PauseMenuRules.ColumnWidth) * 0.5f;
            if (_shell.pauseRestartButton != null)
            {
                Restyle(_shell.pauseRestartButton, page, x, 0f, PauseMenuRules.ColumnWidth, UiButtonStyle.Danger);
                SetLabel(_shell.pauseRestartButton, "RESTART RUN");
            }
            if (_shell.pauseTitleButton != null)
            {
                Restyle(_shell.pauseTitleButton, page, x, PauseMenuRules.ButtonHeight + PauseMenuRules.SectionGap, PauseMenuRules.ColumnWidth, UiButtonStyle.Secondary);
                SetLabel(_shell.pauseTitleButton, "RETURN TO TITLE");
            }
        }

        private void BuildFooter()
        {
            var b = _shell.resumeButton;
            if (b == null) return;
            b.transform.SetParent(_card, false);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-PauseMenuRules.Pad, PauseMenuRules.Pad);
            rt.sizeDelta = new Vector2(PauseMenuRules.ColumnWidth * 0.6f, PauseMenuRules.ButtonHeight);
            UiKit.StyleButton(b, UiButtonStyle.Primary, true);
            StyleButtonLabel(b, UiButtonStyle.Primary, 16f, 24f);
            _footerLabel = b.GetComponentInChildren<TextMeshProUGUI>(true);
            if (_footerLabel != null) _footerLabel.text = PauseMenuRules.FooterLabel(false);
        }

        private static void SetLabel(Button b, string text)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>(true);
            if (t != null) t.text = text;
        }

        // ------------------------------------------------------------------ open / close

        private void OnEnable()
        {
            if (_built) Opened();
        }

        private void OnDisable()
        {
            if (_built) Closed();
        }

        private void Opened()
        {
            _fromHome = _shell.HomeSettingsOpen;
            ResetArmed();
            LayoutTabs();
            if (_footerLabel != null) _footerLabel.text = PauseMenuRules.FooterLabel(_fromHome);
            FitCard();
            _tab = (PauseTab)(-1);
            SelectTab(PauseMenuRules.DefaultTab(_fromHome));
        }

        private void Closed()
        {
            ResetArmed();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_built && isActiveAndEnabled) FitCard();
        }

        private void FitCard()
        {
            if (_fitting || _safe == null || _card == null) return;
            _fitting = true;
            try
            {
                if (_safeFitter != null) _safeFitter.Refresh(force: true);
                Canvas.ForceUpdateCanvases();
                Rect r = _safe.rect;
                if (r.width > 0f && r.height > 0f)
                {
                    float s = PauseMenuRules.FitScale(r.width, r.height);
                    _card.localScale = new Vector3(s, s, 1f);
                }
            }
            finally { _fitting = false; }
        }

        private void LayoutTabs()
        {
            int n = PauseMenuRules.TabCount(_fromHome);
            float w = (PauseMenuRules.ContentWidth - (n - 1) * PauseMenuRules.Gap) / n;
            for (int i = 0; i < TabKinds; i++)
            {
                var tab = (PauseTab)i;
                bool on = PauseMenuRules.IsAvailable(tab, _fromHome);
                _tabButton[i].gameObject.SetActive(on);
                if (!on) continue;
                int idx = PauseMenuRules.IndexOf(_fromHome, tab);
                Place((RectTransform)_tabButton[i].transform, idx * (w + PauseMenuRules.Gap), 0f, w, PauseMenuRules.ButtonHeight);
            }
        }

        /// <summary>Switches tab. Armed confirms (SIGN OUT, LOAD PLAY GAMES SAVE) are cleared whenever the tab changes.</summary>
        public void SelectTab(PauseTab tab)
        {
            tab = PauseMenuRules.Clamp(tab, _fromHome);
            if (PauseMenuRules.ShouldResetConfirms(_tab, tab)) ResetArmed();
            _tab = tab;
            for (int i = 0; i < TabKinds; i++)
            {
                bool active = i == (int)tab;
                _page[i].gameObject.SetActive(active);
                UiKit.StyleTab(_tabImage[i], active);
                _tabLabel[i].color = active ? FrontierPalette.InkDark : FrontierPalette.CreamParchment;
            }
            switch (tab)
            {
                case PauseTab.Resume: RefreshGuildSummary(); break;
                case PauseTab.Settings: RefreshPerfLabel(); break;
                case PauseTab.Account:
                    if (Account != null) Account.OnShown();
                    if (SignOutButton != null) SignOutButton.gameObject.SetActive(LocalPlayRules.ShowSignOut(PlayerAuthentication.SignedOutByUser));   // #191
                    break;
            }
        }

        private void ResetArmed()
        {
            _shell?.ResetSignOutArm();
            if (Account != null) Account.ResetArmed();
        }

        // ------------------------------------------------------------------ content

        /// <summary>Called by the shell when the graphics preset changes: the right column collapses when CUSTOM is off.</summary>
        public void SetCustomExpanded(bool expanded)
        {
            if (LeftHandButton == null || _perfButton == null) return;
            float rowStep = PauseMenuRules.ButtonHeight + PauseMenuRules.Gap;
            float y = expanded ? 2f * PauseMenuRules.ButtonHeight + PauseMenuRules.Gap + PauseMenuRules.Pad : 0f;
            RectTransform a = (RectTransform)LeftHandButton.transform;
            RectTransform b = (RectTransform)_perfButton.transform;
            a.anchoredPosition = new Vector2(a.anchoredPosition.x, -y);
            b.anchoredPosition = new Vector2(b.anchoredPosition.x, -(y + rowStep));
        }

        private void RefreshGuildSummary()
        {
            if (_guildText == null) return;
            var state = FrontierGuildManager.Instance != null ? FrontierGuildManager.Instance.State : null;
            if (state == null) { _guildText.text = "GUILD: NOT STARTED"; return; }
            var inv = FrontierFarmManager.Instance != null ? FrontierFarmManager.Instance.Inventory : null;
            int ready = state.CountReadyToTurnIn(inv);
            string rank = GuildCatalog.GetRankShortLabel(state.Rank);
            string xp = state.Rank == GuildRank.Vanguard
                ? state.GuildXp + " XP (MAX)"
                : state.GuildXp + "/" + GuildCatalog.GetNextRankXpThreshold(state.Rank) + " XP";
            _guildText.text = "GUILD RANK: " + rank + "\n" + xp + "\nBOUNTIES: " + state.ActiveBounties.Count + "/" + GuildState.MaxActiveBounties
                + " ACTIVE · " + ready + " READY";
        }

        private void RefreshPerfLabel()
        {
            if (_perfLabel == null) return;
            var po = PerfOverlay.Instance;
            _perfLabel.text = po != null && po.Visible ? "PERF OVERLAY: ON" : "PERF OVERLAY: OFF";
        }

        private void OnPerfPressed()
        {
            SynthAudioManager.Instance?.PlayUiClick();
            var po = PerfOverlay.Instance;
            if (po != null) po.Visible = !po.Visible;
            RefreshPerfLabel();
        }
    }
}
