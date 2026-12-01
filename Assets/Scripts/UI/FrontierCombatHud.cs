using ProjectFrontier.Combat;
using ProjectFrontier.TouchInput;
using System;
using System.Collections.Generic;
using ProjectFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectFrontier
{
    /// <summary>
    /// Runtime-built combat HUD for the Frontier Ruins (#22), inserted into the shell HUD's touch safe area so modals
    /// still cover it: ATTACK (hold to keep swinging), DODGE and SALVE buttons next to the interact button, an HP bar,
    /// a boss bar, a "Lyra comes along" toggle at the ruins gate, and pooled screen-space damage numbers (crisp at any
    /// resolution, unlike world-space text on the 480x270 pixel camera). No allocation per frame.
    /// The whole cluster can be mirrored to the lower-left for the optional left-hand layout (#159).
    /// </summary>
    public sealed class FrontierCombatHud : MonoBehaviour
    {
        private const int NumberPoolSize = 16;
        private const float NumberSeconds = 0.75f;

        public static FrontierCombatHud Instance { get; private set; }

        public CombatPressButton Attack { get; private set; }
        public CombatPressButton Dodge { get; private set; }
        public CombatPressButton Potion { get; private set; }
        public Button LyraToggle { get; private set; }
        /// <summary>Reserved anchors for up to four weapon skill buttons (#94), laid out by <see cref="CombatButtonLayout"/>.</summary>
        public RectTransform[] SkillSlots { get; private set; }
        public CombatPressButton[] SkillButtons { get; private set; }
        private int _shownSkillCount = -1;

        private RectTransform _numbersRoot;
        private GameObject _combatButtons, _hpRoot, _bossRoot, _lyraRoot;
        private AttackMode _shownAttackMode;
        private RectTransform _interactRect;
        private Vector2 _interactAnchorMin, _interactAnchorMax, _interactPivot, _interactPos, _interactSize;
        private Vector2 _interactRightAnchorMin, _interactRightAnchorMax, _interactRightPivot, _interactRightPos, _interactRightSize;
        private bool _interactMoved, _interactSavedLeftHand, _leftHand;
        private readonly List<SlotPlacement> _slotPlacements = new List<SlotPlacement>(8);
        private Image _hpFill, _bossFill, _potionImage;
        private TextMeshProUGUI _attackText, _hpText, _bossText, _potionText, _lyraText;
        private TMP_FontAsset _font;
        private Material _fontMat;
        private int _shownHp = -1, _shownMax = -1, _shownPotions = -1;
        private bool _shownLyra;
        private string _shownBossName;

        private struct SlotPlacement
        {
            public RectTransform Rect;
            public CombatSlot Slot;
        }

        /// <summary>True while the TALK button is parked in the combat Interact slot.</summary>
        public bool InteractParked => _interactMoved;

        private sealed class Number
        {
            public TextMeshProUGUI Text;
            public Vector3 World;
            public float Age;
        }

        private PrewarmedPool<Number> _numberPool;
        private readonly Number[] _liveNumbers = new Number[NumberPoolSize];
        private int _liveCount;

        public static FrontierCombatHud Build(FrontierShellUI shell)
        {
            if (shell == null || shell.hudRoot == null) return null;
            var go = new GameObject("CombatHud", typeof(RectTransform));
            var hud = go.AddComponent<FrontierCombatHud>();
            hud.Construct(shell);
            return hud;
        }

        private void Construct(FrontierShellUI shell)
        {
            Instance = this;
            _leftHand = FrontierShellUI.LeftHandLayoutEnabled;
            Transform hudRoot = shell.hudRoot.transform;
            Transform safe = hudRoot.Find("TouchSafeArea");
            if (safe == null) safe = hudRoot;
            if (shell.hudInteractButton != null)
            {
                _interactRect = shell.hudInteractButton.GetComponent<RectTransform>();
                _interactRightAnchorMin = _interactRect.anchorMin;
                _interactRightAnchorMax = _interactRect.anchorMax;
                _interactRightPivot = _interactRect.pivot;
                _interactRightPos = _interactRect.anchoredPosition;
                _interactRightSize = _interactRect.sizeDelta;
                if (_leftHand)
                {
                    // The shell already mirrored TALK; convert its current placement back to the right-hand home.
                    _interactRightAnchorMin = new Vector2(1f, 0f);
                    _interactRightAnchorMax = new Vector2(1f, 0f);
                    _interactRightPivot = new Vector2(1f, 0f);
                    _interactRightPos = new Vector2(-_interactRect.anchoredPosition.x, _interactRect.anchoredPosition.y);
                }
            }
            if (shell.hudInteractLabel != null)
            {
                _font = shell.hudInteractLabel.font;
                _fontMat = shell.hudInteractLabel.fontSharedMaterial;
            }

            var rt = (RectTransform)transform;
            rt.SetParent(safe, false);
            Stretch(rt);
            // Right after the interact button: later siblings (chatbox, farm and guild modals) still win raycasts.
            Transform interact = safe.Find("TouchInteractButton");
            if (interact != null) rt.SetSiblingIndex(interact.GetSiblingIndex() + 1);

            Sprite panel = PixelArtFactory.GetUiPanelSprite();
            Sprite solid = PixelArtFactory.GetSolidUiSprite();

            _combatButtons = new GameObject("CombatButtons", typeof(RectTransform));
            _combatButtons.transform.SetParent(rt, false);
            Stretch((RectTransform)_combatButtons.transform);
            // Layout comes from the pure CombatButtonLayout table (#92); #93/#94 reuse these slots.
            Attack = MakeButton(_combatButtons.transform, "AttackButton", panel, "ATTACK", 20f, FrontierPalette.Terracotta, CombatSlot.Attack, out _attackText);
            Dodge = MakeButton(_combatButtons.transform, "DodgeButton", panel, "DODGE", 15f, FrontierPalette.ElderIndigo, CombatSlot.Dodge, out _);
            Potion = MakeButton(_combatButtons.transform, "PotionButton", panel, "SALVE", 14f, FrontierPalette.HerbOlive, CombatSlot.Potion, out _potionText);
            // Weapon skill buttons (#94): four pooled-once buttons in the reserved slots, shown by SkillBarRules.
            SkillButtons = new CombatPressButton[CombatButtonLayout.SkillSlotCount];
            SkillSlots = new RectTransform[CombatButtonLayout.SkillSlotCount];
            for (int i = 0; i < SkillSlots.Length; i++)
            {
                SkillButtons[i] = MakeButton(_combatButtons.transform, "SkillButton" + (i + 1), panel, SkillBarRules.Label(i), 13f,
                    FrontierPalette.ElderIndigo, CombatButtonLayout.SkillSlot(i), out _);
                SkillSlots[i] = (RectTransform)SkillButtons[i].transform;
                SkillButtons[i].gameObject.SetActive(false);
            }
            _potionImage = Potion.GetComponent<Image>();

            // HP bar under the goal card (top-left).
            _hpRoot = MakeBar(hudRoot, "PlayerHpBar", panel, solid, new Vector2(0f, 1f), new Vector2(24f, -136f), new Vector2(330f, 34f), FrontierPalette.DuskAlert, out _hpFill, out _hpText);
            // Boss bar (top-centre).
            _bossRoot = MakeBar(hudRoot, "BossHpBar", panel, solid, new Vector2(0.5f, 1f), new Vector2(-260f, -90f), new Vector2(520f, 40f), FrontierPalette.VeteranMoss, out _bossFill, out _bossText);

            // "Lyra comes along" toggle, shown at the ruins gate when she's willing.
            var lyraGo = new GameObject("LyraToggle", typeof(RectTransform), typeof(Image), typeof(Button));
            lyraGo.transform.SetParent(rt, false);
            var lyraImg = lyraGo.GetComponent<Image>();
            lyraImg.sprite = panel;
            lyraImg.type = Image.Type.Sliced;
            lyraImg.color = FrontierPalette.RivalViolet;
            ApplySlot((RectTransform)lyraGo.transform, CombatSlot.Companion, _leftHand);
            _slotPlacements.Add(new SlotPlacement { Rect = (RectTransform)lyraGo.transform, Slot = CombatSlot.Companion });
            LyraToggle = lyraGo.GetComponent<Button>();
            LyraToggle.targetGraphic = lyraImg;
            _lyraText = MakeText(lyraGo.transform, "Label", "LYRA: COMING", 15f, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            Stretch(_lyraText.rectTransform, 6f, 4f);
            _lyraRoot = lyraGo;

            // Damage numbers: a non-raycast layer over the world, under the buttons.
            var numbersGo = new GameObject("DamageNumbers", typeof(RectTransform));
            numbersGo.transform.SetParent(hudRoot, false);
            _numbersRoot = (RectTransform)numbersGo.transform;
            Stretch(_numbersRoot);
            _numbersRoot.SetAsFirstSibling();
            _numberPool = new PrewarmedPool<Number>(CreateNumber, n => n.Text.gameObject.SetActive(true), n => n.Text.gameObject.SetActive(false),
                NumberPoolSize, NumberPoolSize);

            _combatButtons.SetActive(false);
            _hpRoot.SetActive(false);
            _bossRoot.SetActive(false);
            _lyraRoot.SetActive(false);
        }

        public void SetCombatVisible(bool visible)
        {
            if (_combatButtons.activeSelf != visible) _combatButtons.SetActive(visible);
            if (_hpRoot.activeSelf != visible) _hpRoot.SetActive(visible);
            if (!visible) SetBoss(false, null, 0f);
            MoveInteract(visible);
            ToolbarHud.SetCombatVisible(visible);
        }

        /// <summary>Mirrors every placed combat rect (and a parked TALK button) to the requested hand (#159).</summary>
        public void SetLeftHand(bool leftHand)
        {
            _leftHand = leftHand;
            for (int i = 0; i < _slotPlacements.Count; i++)
            {
                SlotPlacement p = _slotPlacements[i];
                ApplySlot(p.Rect, p.Slot, leftHand);
            }
            if (_interactMoved && _interactRect != null) ApplySlot(_interactRect, CombatSlot.Interact, leftHand);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>While combat shows, park the TALK button in its own slot so it cannot cover Attack/Dodge; restore on hide. Only acts on a state change.</summary>
        private void MoveInteract(bool combat)
        {
            if (_interactRect == null || _interactMoved == combat) return;
            _interactMoved = combat;
            if (combat)
            {
                _interactAnchorMin = _interactRect.anchorMin; _interactAnchorMax = _interactRect.anchorMax; _interactPivot = _interactRect.pivot;
                _interactPos = _interactRect.anchoredPosition; _interactSize = _interactRect.sizeDelta;
                _interactSavedLeftHand = _leftHand;
                ApplySlot(_interactRect, CombatSlot.Interact, _leftHand);
            }
            else if (_interactSavedLeftHand == _leftHand)
            {
                _interactRect.anchorMin = _interactAnchorMin; _interactRect.anchorMax = _interactAnchorMax; _interactRect.pivot = _interactPivot;
                _interactRect.anchoredPosition = _interactPos; _interactRect.sizeDelta = _interactSize;
            }
            else
            {
                PlaceInteractHome(_leftHand);
            }
        }

        /// <summary>Puts TALK back at its scene home, mirrored when the hand changed while it was parked.</summary>
        private void PlaceInteractHome(bool leftHand)
        {
            if (_interactRect == null) return;
            if (!leftHand)
            {
                _interactRect.anchorMin = _interactRightAnchorMin;
                _interactRect.anchorMax = _interactRightAnchorMax;
                _interactRect.pivot = _interactRightPivot;
                _interactRect.anchoredPosition = _interactRightPos;
                _interactRect.sizeDelta = _interactRightSize;
                return;
            }

            float rightOffset = -_interactRightPos.x;
            float width = _interactRightSize.x;
            float leftEdgeRight = CombatButtonLayout.CanvasWidth - rightOffset - width;
            float mirrored = LeftHandLayout.MirrorLeftEdge(leftEdgeRight, width, true);
            _interactRect.anchorMin = Vector2.zero;
            _interactRect.anchorMax = Vector2.zero;
            _interactRect.pivot = Vector2.zero;
            _interactRect.anchoredPosition = new Vector2(mirrored, _interactRightPos.y);
            _interactRect.sizeDelta = _interactRightSize;
        }

        public void SetHp(int hp, int max)
        {
            if (hp == _shownHp && max == _shownMax) return;
            _shownHp = hp;
            _shownMax = max;
            _hpFill.fillAmount = max > 0 ? (float)hp / max : 0f;
            _hpText.SetText("HP {0} / {1}", hp, max);
        }

        /// <summary>Relabels the multifunction Attack button (#93). Only touches the text on a mode change.</summary>
        public void SetAttackMode(AttackMode mode)
        {
            if (mode == _shownAttackMode) return;
            _shownAttackMode = mode;
            if (_attackText != null) _attackText.SetText(AttackContext.Label(mode));
        }

        /// <summary>Shows only as many skill buttons as the weapon has skills (max 4). Acts only on a change.</summary>
        public void SetSkillCount(int skillCount)
        {
            int n = SkillBarRules.VisibleCount(skillCount);
            if (n == _shownSkillCount) return;
            _shownSkillCount = n;
            for (int i = 0; i < SkillButtons.Length; i++) SkillButtons[i].gameObject.SetActive(SkillBarRules.IsVisible(i, n));
        }

        public void SetPotionCount(int count)
        {
            if (count == _shownPotions) return;
            _shownPotions = count;
            _potionText.SetText("SALVE x{0}", count);
            _potionImage.color = count > 0 ? FrontierPalette.HerbOlive : FrontierPalette.ForgeSoot;
        }

        public void SetBoss(bool show, string name, float fraction)
        {
            if (_bossRoot.activeSelf != show) _bossRoot.SetActive(show);
            if (!show) return;
            _bossFill.fillAmount = Mathf.Clamp01(fraction);
            if (!ReferenceEquals(name, _shownBossName))
            {
                _shownBossName = name;
                _bossText.text = name;
            }
        }

        public void SetLyraToggle(bool visible, bool coming)
        {
            if (_lyraRoot.activeSelf != visible) _lyraRoot.SetActive(visible);
            if (!visible || coming == _shownLyra && _lyraText.text.Length > 0) return;
            _shownLyra = coming;
            _lyraText.text = coming ? "LYRA: COMING" : "LYRA: STAYING";
        }

        /// <summary>Floating number at a world position, e.g. damage dealt.</summary>
        public void ShowNumber(Vector3 world, int value, Color color) => Show(world, "{0}", value, color);

        /// <summary>Floating text with one number; <paramref name="format"/> must be a cached string (TMP SetText, no allocation).</summary>
        public void Show(Vector3 world, string format, int value, Color color)
        {
            Number n = _liveCount < NumberPoolSize ? _numberPool.Get() : null;
            if (n == null)
            {
                // Reuse the oldest one rather than allocate.
                n = _liveNumbers[0];
                for (int i = 1; i < _liveCount; i++) _liveNumbers[i - 1] = _liveNumbers[i];
                _liveCount--;
            }
            n.World = world;
            n.Age = 0f;
            n.Text.color = color;
            n.Text.SetText(format, value);
            _liveNumbers[_liveCount++] = n;
            Place(n);
        }

        private void LateUpdate()
        {
            if (_liveCount == 0) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = _liveCount - 1; i >= 0; i--)
            {
                Number n = _liveNumbers[i];
                n.Age += dt;
                if (n.Age >= NumberSeconds)
                {
                    _numberPool.Release(n);
                    _liveNumbers[i] = _liveNumbers[_liveCount - 1];
                    _liveNumbers[--_liveCount] = null;
                    continue;
                }
                Place(n);
            }
        }

        private void Place(Number n)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            float t = n.Age / NumberSeconds;
            Vector3 world = n.World + new Vector3(0f, 0.9f * Ease.OutCubic(t), 0f);
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_numbersRoot, screen, null, out Vector2 local))
                n.Text.rectTransform.anchoredPosition = local;
            Color c = n.Text.color;
            c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            n.Text.color = c;
            float s = t < 0.15f ? 1f + (0.15f - t) * 2.5f : 1f;
            n.Text.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        private Number CreateNumber()
        {
            var text = MakeText(_numbersRoot, "Number", "0", 26f, Color.white, TextAlignmentOptions.Center);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            text.rectTransform.sizeDelta = new Vector2(320f, 40f);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return new Number { Text = text };
        }

        // ------------------------------------------------------------------ building helpers

        /// <summary>Places a rect from the layout table. Right-hand: bottom-right anchor and pivot. Left-hand (#159): bottom-left.</summary>
        private static void ApplySlot(RectTransform r, CombatSlot slot, bool leftHand)
        {
            CombatButtonLayout.SlotRect s = CombatButtonLayout.Get(slot);
            if (!leftHand)
            {
                SetRect(r, new Vector2(1f, 0f), new Vector2(-s.Right, s.Bottom), new Vector2(s.Width, s.Height));
                return;
            }
            SetRect(r, new Vector2(0f, 0f), new Vector2(LeftHandLayout.CombatLeftEdge(s.Right, s.Width, true), s.Bottom),
                new Vector2(s.Width, s.Height));
        }

        private CombatPressButton MakeButton(Transform parent, string name, Sprite sprite, string label, float size, Color color,
            CombatSlot slot, out TextMeshProUGUI text)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            ApplySlot((RectTransform)go.transform, slot, _leftHand);
            _slotPlacements.Add(new SlotPlacement { Rect = (RectTransform)go.transform, Slot = slot });
            text = MakeText(go.transform, "Label", label, size, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, 6f, 4f);
            return go.AddComponent<CombatPressButton>();
        }

        private GameObject MakeBar(Transform parent, string name, Sprite panel, Sprite solid, Vector2 anchor, Vector2 pos, Vector2 dims,
            Color fillColor, out Image fill, out TextMeshProUGUI text)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var bg = go.GetComponent<Image>();
            bg.sprite = panel;
            bg.type = Image.Type.Sliced;
            bg.color = FrontierPalette.WithAlpha(FrontierPalette.SlatePanel, 0.92f);
            bg.raycastTarget = false;
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = dims;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(go.transform, false);
            fill = fillGo.GetComponent<Image>();
            fill.sprite = solid;
            fill.color = fillColor;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;
            fill.raycastTarget = false;
            Stretch((RectTransform)fillGo.transform, 5f, 5f);

            text = MakeText(go.transform, "Label", string.Empty, 16f, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, 8f, 2f);
            return go;
        }

        private TextMeshProUGUI MakeText(Transform parent, string name, string value, float size, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (_font != null) t.font = _font;
            if (_fontMat != null) t.fontSharedMaterial = _fontMat;
            t.text = value;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private static void SetRect(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        private static void Stretch(RectTransform r, float padX = 0f, float padY = 0f)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = new Vector2(padX, padY);
            r.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
