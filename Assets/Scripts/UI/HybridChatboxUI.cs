using System;
using System.Threading.Tasks;
using ProjectFrontier.Llm;
using ProjectFrontier.Net;
using ProjectFrontier.Social;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectFrontier
{
    /// <summary>
    /// Touch-first hybrid NPC conversation UI (#14, PRD pillar 2):
    /// speaker name, pixel-art portrait, color-coded mood badge, standing and delta indicator,
    /// 2-3 contextual quick-reply chips per NPC turn, free-text input bar with mobile soft-keyboard
    /// lift handling, and an animated waiting/typing state during LLM calls.
    /// </summary>
    public class HybridChatboxUI : MonoBehaviour
    {
        [Header("Panel & Keyboard Lift")]
        public RectTransform panelRect;
        public float restingBottomY = 18f;
        [Tooltip("Editor/PlayMode test hook: simulates mobile soft-keyboard height in screen pixels when > 0.")]
        public float simulatedKeyboardPixelHeight;

        [Header("Header & Speaker")]
        public TextMeshProUGUI speakerNameText;
        public TextMeshProUGUI standingBadgeText;
        public TextMeshProUGUI deltaToastText;
        public Image moodBadgeBackground;
        public TextMeshProUGUI moodBadgeText;
        public Button shopButton;
        public TextMeshProUGUI shopButtonLabel;
        public Button closeButton;

        [Header("Portrait")]
        public RectTransform portraitRoot;
        public Image portraitFrameImage;
        public Image portraitBodyImage;
        public Image portraitHeadImage;
        public Image portraitMoodBarImage;

        [Header("Dialogue Body & Status")]
        public TextMeshProUGUI playerEchoText;
        public TextMeshProUGUI dialogueBodyText;
        public TextMeshProUGUI statusHintText;

        [Header("Quick-Reply Chips (2-3)")]
        public Button[] quickReplyButtons = Array.Empty<Button>();
        public TextMeshProUGUI[] quickReplyLabels = Array.Empty<TextMeshProUGUI>();

        [Header("Free-Text Input Bar")]
        public TMP_InputField messageInputField;
        public TextMeshProUGUI inputPlaceholderText;
        public Button sendButton;
        public TextMeshProUGUI sendButtonLabel;

        public bool IsOpen { get; private set; }
        public bool IsWaitingForReply { get; private set; }
        public VillageNpc ActiveNpc => _activeNpc;
        public string CurrentMood { get; private set; } = LlmMoods.Neutral;
        public string[] CurrentQuickReplies { get; private set; } = Array.Empty<string>();
        public LlmTurnResult LastTurnResult { get; private set; }

        public event Action<LlmTurnResult> ReplyRendered;

        private VillageNpc _activeNpc;
        private Canvas _parentCanvas;
        private RectTransform _canvasRect;
        private int _conversationEpoch;
        private float _waitingStartedAt;
        private float _portraitPulseTimer;
        private float _deltaToastTimer;
        // Text sits on the cream kit panel (#211): dark ink for the reply, timber for the waiting line, readable gain/loss toasts.
        private static readonly Color BodyInk = FrontierPalette.InkDark;
        private static readonly Color TypingInk = FrontierPalette.TimberDark;
        private static readonly Color ToastGain = FrontierPalette.MeadowMoss;
        private static readonly Color ToastLoss = FrontierPalette.DuskAlert;
        private static readonly Color StatusInk = FrontierPalette.ForgeSoot;
        private Color _deltaToastBaseColor = ToastGain;
        private bool _wired;

        // Kit layout state (#211). Layout is recomputed only when one of these inputs changes, never per frame.
        private bool _kitBuilt;

        // Reply area (#223): auto-sizes to fit; if it still does not fit at the minimum size it scrolls. Never ellipsis-cut.
        private RectTransform _replyViewport;
        private RectTransform _replyContent;
        private ScrollRect _replyScroll;
        private Image _replyMoreCue;
        private ReplyFitRules.Fit _replyFit;
        private ChatboxHelpers.ChatboxLayoutMode _mode = ChatboxHelpers.ChatboxLayoutMode.Full;
        private float _boxWidth;
        private float _lastCanvasW, _lastCanvasH, _lastKbCanvas;
        private bool _lastKbVisible;
        private Rect _lastSafeArea;
        private bool _shopWanted;
        private int _typingDots;
        private Image _panelImage;
        private Image _namePlate;
        private Image _standingBg;
        private Image _portraitBackdrop;
        private Image _portraitArt;
        private TextMeshProUGUI _portraitInitial;
        private Color _moodColor = FrontierPalette.ForgeSoot;
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> PortraitCache = new System.Collections.Generic.Dictionary<string, Sprite>();

        private void Awake()
        {
            EnsureWired();
        }

        private void EnsureWired()
        {
            if (_wired) return;
            _wired = true;

            if (panelRect == null) panelRect = GetComponent<RectTransform>();
            _parentCanvas = GetComponentInParent<Canvas>();
            if (_parentCanvas != null) _canvasRect = _parentCanvas.GetComponent<RectTransform>();

            if (closeButton != null)
                closeButton.onClick.AddListener(HandleCloseClicked);

            if (shopButton != null)
                shopButton.onClick.AddListener(HandleShopClicked);

            if (sendButton != null)
                sendButton.onClick.AddListener(HandleSendClicked);

            if (quickReplyButtons != null)
            {
                for (int i = 0; i < quickReplyButtons.Length; i++)
                {
                    int slot = i;
                    if (quickReplyButtons[slot] != null)
                        quickReplyButtons[slot].onClick.AddListener(() => SelectQuickReply(slot));
                }
            }

            if (messageInputField != null)
            {
                messageInputField.characterLimit = TurnPromptBuilder.MaxPlayerMessageChars;
                messageInputField.lineType = TMP_InputField.LineType.SingleLine;
                messageInputField.shouldHideMobileInput = true;
                messageInputField.resetOnDeActivation = false;
                messageInputField.restoreOriginalTextOnEscape = false;
                messageInputField.onValueChanged.AddListener(_ => RefreshInputControls());
                messageInputField.onSubmit.AddListener(HandleInputSubmitted);
            }

            BuildKit();
        }

        public void OpenForNpc(VillageNpc npc)
        {
            EnsureWired();
            if (npc == null) return;

            bool sameNpcAlreadyOpen = IsOpen && _activeNpc == npc;
            if (sameNpcAlreadyOpen) return;

            _conversationEpoch++;
            _activeNpc = npc;
            IsOpen = true;
            IsWaitingForReply = false;
            LastTurnResult = null;
            _portraitPulseTimer = 0.25f;
            _deltaToastTimer = 0f;

            if (!gameObject.activeSelf) gameObject.SetActive(true);

            if (speakerNameText != null)
            {
                string role = string.IsNullOrWhiteSpace(npc.RoleTitle) ? string.Empty : $" · {npc.RoleTitle.ToUpperInvariant()}";
                speakerNameText.text = npc.DisplayName.ToUpperInvariant() + role;
            }
            RefreshStandingBadge();
            if (shopButton != null)
            {
                bool isPip = string.Equals(npc.NpcId, "pip", StringComparison.OrdinalIgnoreCase);
                bool isAldric = string.Equals(npc.NpcId, "aldric", StringComparison.OrdinalIgnoreCase);
                _shopWanted = isPip || isAldric;
                shopButton.gameObject.SetActive(_shopWanted);
                if (isPip || isAldric)
                {
                    TextMeshProUGUI lbl = shopButtonLabel != null ? shopButtonLabel : shopButton.GetComponentInChildren<TextMeshProUGUI>();
                    if (lbl != null) lbl.text = isAldric ? "GUILD" : "SHOP";
                }
            }
            if (deltaToastText != null) deltaToastText.text = string.Empty;

            ApplyPortrait(npc);
            ApplyMood(LlmMoods.Neutral);

            if (playerEchoText != null) playerEchoText.text = string.Empty;
            SetReply(BuildGreeting(npc), BodyInk);
            UpdateStatusHint(usedFallback: false);
            ShowHeardRumorToast(npc);

            string[] starters = npc.persona != null ? npc.persona.GetStarterQuickReplies() : TurnResponseParser.DefaultQuickReplies;
            int slotCount = quickReplyButtons != null && quickReplyButtons.Length > 0 ? quickReplyButtons.Length : ChatboxHelpers.MaxVisibleChips;
            ApplyQuickReplies(ChatboxHelpers.SelectChips(starters, TurnResponseParser.DefaultQuickReplies, slotCount));
            SetChipsInteractable(true);

            if (messageInputField != null)
            {
                messageInputField.SetTextWithoutNotify(string.Empty);
                messageInputField.interactable = true;
            }
            if (inputPlaceholderText != null)
            {
                inputPlaceholderText.text = $"Say something to {npc.DisplayName}...";
            }
            RefreshInputControls();
            RefreshKitLayout(true);
            SnapPanelToRestingPosition();
        }

        public void Close()
        {
            if (!IsOpen && !gameObject.activeSelf) return;
            _conversationEpoch++;
            IsOpen = false;
            IsWaitingForReply = false;
            _activeNpc = null;
            simulatedKeyboardPixelHeight = 0f;

            if (messageInputField != null)
            {
                messageInputField.DeactivateInputField();
                messageInputField.SetTextWithoutNotify(string.Empty);
            }
            SnapPanelToRestingPosition();
            gameObject.SetActive(false);
        }

        public void SelectQuickReply(int index)
        {
            if (!IsOpen || IsWaitingForReply || CurrentQuickReplies == null) return;
            if (index < 0 || index >= CurrentQuickReplies.Length) return;
            SubmitPlayerMessage(CurrentQuickReplies[index]);
        }

        public void SubmitPlayerMessage(string rawText)
        {
            if (!IsOpen || IsWaitingForReply || _activeNpc == null) return;
            // Online-only (#37/#48): while "Reconnecting..." holds the game, hardware Enter/Send must not start a turn.
            if (FrontierGameLoop.Instance != null && FrontierGameLoop.Instance.ConnectionHold) return;
            if (string.IsNullOrWhiteSpace(rawText)) return;
            string trimmed = rawText.Trim();
            if (trimmed.Length == 0) return;

            if (messageInputField != null)
            {
                messageInputField.SetTextWithoutNotify(string.Empty);
                messageInputField.DeactivateInputField();
            }

            SynthAudioManager.Instance?.PlayUiClick();
            _ = SendTurnAsync(trimmed, _conversationEpoch);
        }

        private async Task SendTurnAsync(string playerText, int epoch)
        {
            VillageNpc npc = _activeNpc;
            if (npc == null) return;

            IsWaitingForReply = true;
            _waitingStartedAt = Time.unscaledTime;

            if (playerEchoText != null)
                playerEchoText.text = ChatboxHelpers.FormatPlayerEcho(playerText);

            SetReply(ChatboxHelpers.FormatTypingIndicator(npc.DisplayName, 0f), TypingInk);

            if (statusHintText != null)
                statusHintText.text = "WAITING FOR REPLY...";

            SetChipsInteractable(false);
            RefreshInputControls();

            LlmTurnResult result = null;
            var llm = FrontierLlmManager.Instance;
            if (llm != null && npc.persona != null)
            {
                try
                {
                    result = await llm.SendPlayerMessageAsync(npc.persona, playerText);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Chatbox] Turn failed: {e.Message}");
                }
            }
            else
            {
                string fallbackJson = MockLlmProvider.Respond(playerText);
                result = TurnResponseParser.Parse(fallbackJson, npc.persona?.GetStarterQuickReplies());
                result.NpcId = npc.NpcId;
                result.ProviderName = MockLlmProvider.ProviderName;
            }

            if (this == null || !IsOpen || epoch != _conversationEpoch) return;

            IsWaitingForReply = false;
            if (result == null)
            {
                SetReply(TurnResponseParser.SilentLine, BodyInk);
                SetChipsInteractable(true);
                RefreshInputControls();
                UpdateStatusHint(usedFallback: true);
                return;
            }

            LastTurnResult = result;
            SetReply(result.Dialogue, BodyInk);

            ApplyMood(result.Mood);
            _portraitPulseTimer = 0.28f;
            RefreshStandingBadge();
            ShowDeltaToast(result.AppliedDeltas.IsZero ? result.Deltas : result.AppliedDeltas);

            string[] starters = npc.persona != null ? npc.persona.GetStarterQuickReplies() : TurnResponseParser.DefaultQuickReplies;
            int slotCount = quickReplyButtons != null && quickReplyButtons.Length > 0 ? quickReplyButtons.Length : ChatboxHelpers.MaxVisibleChips;
            ApplyQuickReplies(ChatboxHelpers.SelectChips(result.QuickReplies, starters, slotCount));
            SetChipsInteractable(true);
            RefreshInputControls();
            UpdateStatusHint(result.UsedFallbackProvider);
            ReplyRendered?.Invoke(result);
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (IsWaitingForReply && dialogueBodyText != null && _activeNpc != null)
            {
                float elapsed = Time.unscaledTime - _waitingStartedAt;
                int dots = ChatboxHelpers.TypingDotCount(elapsed);
                if (dots != _typingDots)
                {
                    _typingDots = dots;
                    dialogueBodyText.text = ChatboxHelpers.FormatTypingIndicator(_activeNpc.DisplayName, elapsed);
                }
            }
            else
            {
                _typingDots = 0;
            }

            RefreshKitLayout(force: false);
            UpdatePortraitPulse();
            UpdateDeltaToastFade();
            UpdateMobileKeyboardLift();
        }

        private void UpdatePortraitPulse()
        {
            if (portraitRoot == null) return;
            if (_portraitPulseTimer > 0f)
            {
                _portraitPulseTimer = Mathf.Max(0f, _portraitPulseTimer - Time.unscaledDeltaTime);
                float t = _portraitPulseTimer / 0.28f;
                float scale = 1f + Mathf.Sin(t * Mathf.PI) * 0.08f;
                portraitRoot.localScale = new Vector3(scale, scale, 1f);
            }
            else if (IsWaitingForReply)
            {
                float pulse = 1f + 0.025f * Mathf.Sin(Time.unscaledTime * 6f);
                portraitRoot.localScale = new Vector3(pulse, pulse, 1f);
            }
            else if (portraitRoot.localScale != Vector3.one)
            {
                portraitRoot.localScale = Vector3.one;
            }
        }

        private void UpdateDeltaToastFade()
        {
            if (deltaToastText == null || _deltaToastTimer <= 0f) return;
            _deltaToastTimer = Mathf.Max(0f, _deltaToastTimer - Time.unscaledDeltaTime);
            float alpha = _deltaToastTimer < 0.8f ? Mathf.Clamp01(_deltaToastTimer / 0.8f) : 1f;
            deltaToastText.color = FrontierPalette.WithAlpha(_deltaToastBaseColor, alpha);
            if (_deltaToastTimer <= 0f) deltaToastText.text = string.Empty;
        }

        private void UpdateMobileKeyboardLift()
        {
            if (panelRect == null) return;
            if (_parentCanvas == null) _parentCanvas = GetComponentInParent<Canvas>();
            if (_canvasRect == null && _parentCanvas != null) _canvasRect = _parentCanvas.GetComponent<RectTransform>();

            bool keyboardVisible;
            float kbPixels;
            ReadKeyboard(out keyboardVisible, out kbPixels);

            float canvasHeight = _canvasRect != null && _canvasRect.rect.height > 1f ? _canvasRect.rect.height : 720f;
            float scaleFactor = _parentCanvas != null && _parentCanvas.scaleFactor > 0.01f ? _parentCanvas.scaleFactor : 1f;
            float panelHeight = panelRect.rect.height > 1f ? panelRect.rect.height : panelRect.sizeDelta.y;

            float targetY = ChatboxHelpers.ComputeKeyboardLiftY(
                restingBottomY,
                panelHeight,
                canvasHeight,
                kbPixels,
                scaleFactor,
                keyboardVisible);

            Vector2 pos = panelRect.anchoredPosition;
            float nextY = Mathf.Lerp(pos.y, targetY, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            if (Mathf.Abs(nextY - targetY) < 0.25f) nextY = targetY;
            panelRect.anchoredPosition = new Vector2(pos.x, nextY);
        }

        private void SnapPanelToRestingPosition()
        {
            if (panelRect == null) return;
            Vector2 pos = panelRect.anchoredPosition;
            panelRect.anchoredPosition = new Vector2(pos.x, restingBottomY);
        }

        // ------------------------------------------------------------------------------------------------------------
        // UiKit dialogue box (#211). The scene-built widgets keep their field references; at wiring time they are re-parented
        // straight under the panel, re-skinned with UiKit and positioned by pure math in ChatboxHelpers (safe area, keyboard).
        // Layout is recomputed only when canvas size, safe area, keyboard or chip/shop state changes, never per frame.
        // ------------------------------------------------------------------------------------------------------------

        private static readonly string[] RetiredContainers = { "ChatboxBacking", "HeaderRow", "ContentRow", "QuickReplyRow", "InputRow" };

        private void BuildKit()
        {
            if (_kitBuilt || panelRect == null) return;
            _kitBuilt = true;

            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            _panelImage = panelRect.GetComponent<Image>();
            if (_panelImage != null) UiKit.StylePanel(_panelImage);

            // Name plate sits behind the speaker text (created first so adopted widgets draw above it).
            _namePlate = NewKitImage("NamePlate", panelRect);
            UiKit.StylePanel(_namePlate, dark: true);

            _standingBg = standingBadgeText != null ? standingBadgeText.transform.parent.GetComponent<Image>() : null;
            if (_standingBg == moodBadgeBackground) _standingBg = null;
            _portraitBackdrop = portraitBodyImage != null && portraitBodyImage.transform.parent != null
                ? portraitBodyImage.transform.parent.GetComponent<Image>() : null;

            Adopt(speakerNameText);
            if (_standingBg != null) Adopt(_standingBg); else Adopt(standingBadgeText);
            Adopt(moodBadgeBackground);
            Adopt(deltaToastText);
            Adopt(playerEchoText);
            Adopt(dialogueBodyText);
            BuildReplyScroll();
            Adopt(statusHintText);
            Adopt(portraitRoot);
            if (quickReplyButtons != null)
                for (int i = 0; i < quickReplyButtons.Length; i++) Adopt(quickReplyButtons[i]);
            Adopt(shopButton);
            Adopt(messageInputField);
            Adopt(sendButton);
            Adopt(closeButton);

            for (int i = 0; i < RetiredContainers.Length; i++)
            {
                Transform t = panelRect.Find(RetiredContainers[i]);
                if (t != null) t.gameObject.SetActive(false);
            }

            // Portrait art slot (Resources/Portraits/<npcId>) and the initial shown when no art exists at all.
            if (_portraitBackdrop != null)
            {
                _portraitArt = NewKitImage("PortraitArt", _portraitBackdrop.transform);
                _portraitArt.preserveAspect = true;
                _portraitArt.enabled = false;
                Stretch(_portraitArt.rectTransform);

                var go = new GameObject("PortraitInitial", typeof(RectTransform), typeof(TextMeshProUGUI));
                go.transform.SetParent(_portraitBackdrop.transform, false);
                _portraitInitial = go.GetComponent<TextMeshProUGUI>();
                _portraitInitial.alignment = TextAlignmentOptions.Center;
                _portraitInitial.color = FrontierPalette.CreamParchment;
                _portraitInitial.raycastTarget = false;
                UiKit.ApplyFont(_portraitInitial);
                Stretch(_portraitInitial.rectTransform);
                go.SetActive(false);
            }

            // Skin.
            if (speakerNameText != null) UiKit.ApplyFont(speakerNameText);
            if (standingBadgeText != null) UiKit.ApplyFont(standingBadgeText);
            if (moodBadgeText != null) UiKit.ApplyFont(moodBadgeText);
            if (deltaToastText != null) UiKit.ApplyFont(deltaToastText);
            if (statusHintText != null) { UiKit.ApplyFont(statusHintText); statusHintText.color = StatusInk; }
            if (playerEchoText != null) { UiKit.ApplyFont(playerEchoText); playerEchoText.color = TypingInk; }
            if (dialogueBodyText != null)
            {
                UiKit.ApplyFont(dialogueBodyText);
                dialogueBodyText.color = BodyInk;
                dialogueBodyText.enableAutoSizing = false;   // sized by ReplyFitRules in RefitReply (#223)
                dialogueBodyText.fontSize = ReplyFitRules.MaxFont;
                dialogueBodyText.overflowMode = TextOverflowModes.Overflow;
            }
            if (quickReplyButtons != null)
                for (int i = 0; i < quickReplyButtons.Length; i++)
                    if (quickReplyButtons[i] != null) UiKit.StyleButton(quickReplyButtons[i], UiButtonStyle.Secondary, false);
            if (quickReplyLabels != null)
                for (int i = 0; i < quickReplyLabels.Length; i++)
                    if (quickReplyLabels[i] != null)
                    {
                        quickReplyLabels[i].enableAutoSizing = true;
                        quickReplyLabels[i].fontSizeMin = 12f;
                        quickReplyLabels[i].fontSizeMax = 17f;
                    }
            if (shopButton != null) UiKit.StyleButton(shopButton, UiButtonStyle.Primary, false);
            if (sendButton != null) UiKit.StyleButton(sendButton, UiButtonStyle.Primary, false);
            if (closeButton != null) UiKit.StyleButton(closeButton, UiButtonStyle.Danger, false);
            if (messageInputField != null)
            {
                Image inputImg = messageInputField.GetComponent<Image>();
                if (inputImg != null) UiKit.StyleSlot(inputImg, false);
                if (messageInputField.textComponent != null) UiKit.ApplyFont(messageInputField.textComponent);
                if (inputPlaceholderText != null) UiKit.ApplyFont(inputPlaceholderText);
            }
        }

        private void SetReply(string text, Color color)
        {
            if (dialogueBodyText == null) return;
            dialogueBodyText.text = text;
            dialogueBodyText.color = color;
            RefitReply();
        }

        // Wraps the scene-built body text in a masked scroll viewport (runtime only; the scene builder is untouched).
        private void BuildReplyScroll()
        {
            if (dialogueBodyText == null || _replyViewport != null) return;

            var vgo = new GameObject("ReplyViewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image), typeof(ScrollRect));
            vgo.transform.SetParent(panelRect, false);
            _replyViewport = (RectTransform)vgo.transform;
            Image hit = vgo.GetComponent<Image>();   // transparent, but catches the drag
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;

            var cgo = new GameObject("ReplyContent", typeof(RectTransform));
            cgo.transform.SetParent(_replyViewport, false);
            _replyContent = (RectTransform)cgo.transform;
            _replyContent.anchorMin = new Vector2(0f, 1f);
            _replyContent.anchorMax = new Vector2(1f, 1f);
            _replyContent.pivot = new Vector2(0.5f, 1f);
            _replyContent.anchoredPosition = Vector2.zero;
            _replyContent.sizeDelta = Vector2.zero;

            dialogueBodyText.transform.SetParent(_replyContent, false);
            Stretch(dialogueBodyText.rectTransform);
            dialogueBodyText.raycastTarget = false;

            _replyScroll = vgo.GetComponent<ScrollRect>();
            _replyScroll.horizontal = false;
            _replyScroll.vertical = false;
            _replyScroll.movementType = ScrollRect.MovementType.Clamped;
            _replyScroll.scrollSensitivity = 24f;
            _replyScroll.viewport = _replyViewport;
            _replyScroll.content = _replyContent;
            _replyScroll.onValueChanged.AddListener(_ => UpdateReplyMoreCue());

            // Thin gold line along the bottom edge while there is more text below.
            _replyMoreCue = NewKitImage("ReplyMoreCue", _replyViewport);
            _replyMoreCue.color = FrontierPalette.HearthGold;
            RectTransform cue = _replyMoreCue.rectTransform;
            cue.anchorMin = new Vector2(0f, 0f);
            cue.anchorMax = new Vector2(1f, 0f);
            cue.pivot = new Vector2(0.5f, 0f);
            cue.sizeDelta = new Vector2(0f, 3f);
            cue.anchoredPosition = Vector2.zero;
            _replyMoreCue.gameObject.SetActive(false);
        }

        // Once per reply or layout change, never per frame.
        private void RefitReply()
        {
            if (dialogueBodyText == null || _replyViewport == null) return;
            Rect r = _replyViewport.rect;
            if (r.width <= 1f || r.height <= 1f) return;   // not laid out yet; ApplyKitLayout calls us again

            TextMeshProUGUI t = dialogueBodyText;
            string text = t.text;
            float w = r.width;
            _replyFit = ReplyFitRules.Choose(r.height, size =>
            {
                t.fontSize = size;
                return t.GetPreferredValues(text, w, 0f).y;
            });
            t.fontSize = _replyFit.FontSize;

            _replyContent.sizeDelta = new Vector2(0f, _replyFit.ContentHeight);
            _replyContent.anchoredPosition = Vector2.zero;   // back to the top
            _replyScroll.StopMovement();
            _replyScroll.vertical = _replyFit.Scrolls;
            UpdateReplyMoreCue();
        }

        private void UpdateReplyMoreCue()
        {
            if (_replyMoreCue == null || _replyViewport == null) return;
            bool more = ReplyFitRules.MoreBelow(_replyFit.Scrolls, _replyFit.ContentHeight, _replyViewport.rect.height, _replyContent.anchoredPosition.y);
            ShowIf(_replyMoreCue, more);
        }

        private void Adopt(Component c)
        {
            if (c != null && c.transform.parent != panelRect) c.transform.SetParent(panelRect, false);
        }

        private static Image NewKitImage(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>Places a widget by its bottom-left corner inside the panel (box-local canvas units).</summary>
        private static void Place(Component c, float x, float y, float w, float h, float pivotXY = 0f)
        {
            if (c == null) return;
            var rt = c.transform as RectTransform;
            if (rt == null) return;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(pivotXY, pivotXY);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x + w * pivotXY, y + h * pivotXY);
        }

        private static void ShowIf(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }

        private void ReadKeyboard(out bool visible, out float pixels)
        {
            bool native = TouchScreenKeyboard.visible ||
                (messageInputField != null && messageInputField.touchScreenKeyboard != null && messageInputField.touchScreenKeyboard.active);
            visible = native || simulatedKeyboardPixelHeight > 1f;
            pixels = simulatedKeyboardPixelHeight > 1f ? simulatedKeyboardPixelHeight : TouchScreenKeyboard.area.height;
        }

        private void RefreshKitLayout(bool force)
        {
            if (!_kitBuilt || panelRect == null) return;
            if (_parentCanvas == null) _parentCanvas = GetComponentInParent<Canvas>();
            if (_canvasRect == null && _parentCanvas != null) _canvasRect = _parentCanvas.GetComponent<RectTransform>();

            float cw = _canvasRect != null && _canvasRect.rect.width > 1f ? _canvasRect.rect.width : (float)UiKitMetrics.ReferenceWidth;
            float ch = _canvasRect != null && _canvasRect.rect.height > 1f ? _canvasRect.rect.height : (float)UiKitMetrics.ReferenceHeight;
            float scale = _parentCanvas != null && _parentCanvas.scaleFactor > 0.01f ? _parentCanvas.scaleFactor : 1f;

            bool kbVisible;
            float kbPixels;
            ReadKeyboard(out kbVisible, out kbPixels);
            float kbCanvas = kbVisible ? ChatboxHelpers.KeyboardCanvasHeight(kbPixels, scale, ch) : 0f;
            Rect safe = Screen.safeArea;

            if (!force && Mathf.Approximately(cw, _lastCanvasW) && Mathf.Approximately(ch, _lastCanvasH)
                && Mathf.Approximately(kbCanvas, _lastKbCanvas) && kbVisible == _lastKbVisible && safe == _lastSafeArea)
                return;
            _lastCanvasW = cw; _lastCanvasH = ch; _lastKbCanvas = kbCanvas; _lastKbVisible = kbVisible; _lastSafeArea = safe;

            float insetL, insetR, insetB;
            ChatboxHelpers.SafeInsets(safe, Screen.width, Screen.height, cw, ch, out insetL, out insetR, out insetB);
            float centerX, width;
            ChatboxHelpers.ComputeBoxPlacement(cw, insetL, insetR, ChatboxHelpers.SideMargin, ChatboxHelpers.MaxBoxWidth, out centerX, out width);
            restingBottomY = ChatboxHelpers.RestingBottom(insetB);
            _boxWidth = width;
            _mode = ChatboxHelpers.ChooseLayout(ChatboxHelpers.AvailableHeight(ch, restingBottomY, kbCanvas, kbVisible));
            ApplyKitLayout(centerX);
        }

        private void ApplyKitLayout(float centerX)
        {
            float w = _boxWidth;
            var mode = _mode;
            float p = ChatboxHelpers.PortraitSize(mode);
            float h = ChatboxHelpers.BoxHeight(mode);
            float pad = ChatboxHelpers.BoxPadding;
            float gap = ChatboxHelpers.BoxGap;
            float row = ChatboxHelpers.RowHeight;

            panelRect.sizeDelta = new Vector2(w, h);
            panelRect.anchoredPosition = new Vector2(centerX, panelRect.anchoredPosition.y);

            // Input row.
            Place(messageInputField, pad, pad, Mathf.Max(0f, w - 2f * pad - ChatboxHelpers.SendWidth - gap), row);
            Place(sendButton, w - pad - ChatboxHelpers.SendWidth, pad, ChatboxHelpers.SendWidth, row);

            // Chips row (Full layout only), shop/guild button at its right end.
            bool chipsOn = ChatboxHelpers.ChipsVisible(mode);
            float chipsY = pad + row + gap;
            int active = 0;
            if (quickReplyButtons != null)
                for (int i = 0; i < quickReplyButtons.Length; i++) if (ChipHasText(i)) active++;
            bool shopOn = _shopWanted && chipsOn;
            float chipW = ChatboxHelpers.ChipWidth(w, active, shopOn);
            int slot = 0;
            if (quickReplyButtons != null)
                for (int i = 0; i < quickReplyButtons.Length; i++)
                {
                    Button b = quickReplyButtons[i];
                    if (b == null) continue;
                    bool on = chipsOn && ChipHasText(i);
                    ShowIf(b, on);
                    if (!on) continue;
                    Place(b, pad + slot * (chipW + gap), chipsY, chipW, row);
                    slot++;
                }
            if (shopButton != null)
            {
                ShowIf(shopButton, shopOn);
                Place(shopButton, w - pad - ChatboxHelpers.ShopWidth, chipsY, ChatboxHelpers.ShopWidth, row);
            }

            // Portrait square, top-left.
            float py = h - pad - p;
            Place(portraitRoot, pad, py, p, p, 0.5f);
            if (portraitBodyImage != null)
            {
                var brt = portraitBodyImage.rectTransform;
                brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
                brt.sizeDelta = new Vector2(p * 0.56f, p * 0.56f);
                brt.anchoredPosition = new Vector2(0f, -p * 0.144f);
            }
            if (portraitHeadImage != null)
            {
                var hrt = portraitHeadImage.rectTransform;
                hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 0.5f);
                hrt.sizeDelta = new Vector2(p * 0.56f, p * 0.56f);
                hrt.anchoredPosition = new Vector2(0f, p * 0.154f);
            }
            if (_portraitInitial != null) _portraitInitial.fontSize = p * 0.45f;

            // Close button, top-right.
            Place(closeButton, w - pad - ChatboxHelpers.CloseSize, h - pad - ChatboxHelpers.CloseSize, ChatboxHelpers.CloseSize, ChatboxHelpers.CloseSize);

            // Text column beside the portrait: header, echo, body, footer.
            float colX = ChatboxHelpers.TextColumnLeft(mode);
            float colW = ChatboxHelpers.TextColumnWidth(w, mode);
            float hy = h - pad - ChatboxHelpers.HeaderHeight;
            float plateW = ChatboxHelpers.NamePlateWidth(colW);
            Place(_namePlate, colX, hy, plateW, ChatboxHelpers.HeaderHeight);
            Place(speakerNameText, colX + 10f, hy, Mathf.Max(0f, plateW - 20f), ChatboxHelpers.HeaderHeight);
            Place(_standingBg != null ? (Component)_standingBg : standingBadgeText, colX + plateW + gap, hy, ChatboxHelpers.BadgeWidth, ChatboxHelpers.HeaderHeight);
            Place(moodBadgeBackground, colX + plateW + gap + ChatboxHelpers.BadgeWidth + gap, hy, ChatboxHelpers.BadgeWidth, ChatboxHelpers.HeaderHeight);

            bool echoOn = ChatboxHelpers.EchoVisible(mode);
            ShowIf(playerEchoText, echoOn);
            Place(playerEchoText, colX, hy - ChatboxHelpers.HeaderGap - ChatboxHelpers.EchoHeight, colW, ChatboxHelpers.EchoHeight);
            Place(_replyViewport != null ? (Component)_replyViewport : dialogueBodyText, colX, py + ChatboxHelpers.StatusHeight, colW, ChatboxHelpers.BodyHeight(mode));
            RefitReply();
            Place(deltaToastText, colX, py, colW * 0.6f, ChatboxHelpers.StatusHeight);
            Place(statusHintText, colX + colW * 0.6f, py, colW * 0.4f, ChatboxHelpers.StatusHeight);
        }

        private bool ChipHasText(int i)
            => CurrentQuickReplies != null && i < CurrentQuickReplies.Length && !string.IsNullOrWhiteSpace(CurrentQuickReplies[i]);

        private void ApplyPortrait(VillageNpc npc)
        {
            // Swappable slot (#211): Resources/Portraits/<npcId> wins; otherwise the NPC's procedural head/body, else an initial.
            Sprite art = LoadPortrait(npc.NpcId);
            bool hasArt = art != null;
            if (_portraitArt != null)
            {
                _portraitArt.sprite = art;
                _portraitArt.enabled = hasArt;
            }

            bool proc = false;
            if (portraitBodyImage != null)
            {
                portraitBodyImage.sprite = npc.PortraitBodySprite;
                portraitBodyImage.enabled = !hasArt && portraitBodyImage.sprite != null;
                proc |= portraitBodyImage.enabled;
            }
            if (portraitHeadImage != null)
            {
                portraitHeadImage.sprite = npc.PortraitHeadSprite;
                portraitHeadImage.enabled = !hasArt && portraitHeadImage.sprite != null;
                proc |= portraitHeadImage.enabled;
            }
            if (_portraitInitial != null)
            {
                _portraitInitial.gameObject.SetActive(!hasArt && !proc);
                _portraitInitial.text = ChatboxHelpers.PortraitInitial(npc.DisplayName);
            }
            if (_portraitBackdrop != null)
                _portraitBackdrop.color = ChatboxHelpers.PortraitPlateColor(npc.AccentColor, _moodColor);
        }

        /// <summary>Portrait sprite from Resources/Portraits/&lt;npcId&gt;; null when absent. Misses are cached too, so Resources is hit once per id.</summary>
        private static Sprite LoadPortrait(string npcId)
        {
            string path = ChatboxHelpers.PortraitResourcePath(npcId);
            if (path == null) return null;
            if (PortraitCache.TryGetValue(path, out Sprite cached)) return cached;
            Sprite s = Resources.Load<Sprite>(path);
            PortraitCache[path] = s;
            return s;
        }

        private void ApplyMood(string rawMood)
        {
            ChatboxHelpers.MoodVisual mv = ChatboxHelpers.GetMoodVisual(rawMood);
            CurrentMood = mv.MoodKey;
            Color badgeColor = ChatboxHelpers.ParseHex(mv.BadgeHex, FrontierPalette.ForgeSoot);
            Color labelColor = ChatboxHelpers.ReadableTextOn(badgeColor, FrontierPalette.InkDark, FrontierPalette.CreamParchment);

            if (moodBadgeBackground != null) moodBadgeBackground.color = badgeColor;
            if (moodBadgeText != null)
            {
                moodBadgeText.text = mv.Label;
                moodBadgeText.color = labelColor;
            }
            if (portraitMoodBarImage != null) portraitMoodBarImage.color = badgeColor;

            // Mood tint (#211): the cream panel and the placeholder portrait plate lean toward the mood colour.
            _moodColor = badgeColor;
            if (_panelImage != null) _panelImage.color = ChatboxHelpers.PanelTint(badgeColor);
            if (_portraitBackdrop != null && _activeNpc != null)
                _portraitBackdrop.color = ChatboxHelpers.PortraitPlateColor(_activeNpc.AccentColor, badgeColor);
        }

        private void RefreshStandingBadge()
        {
            if (standingBadgeText == null || _activeNpc == null) return;
            var social = FrontierSocialManager.Instance;
            RelationshipState state = social != null ? social.Get(_activeNpc.NpcId).State : RelationshipState.Neutral;
            ChatboxHelpers.StandingVisual sv = ChatboxHelpers.GetStandingVisual(state);
            standingBadgeText.text = sv.Label;
            Color standingColor = ChatboxHelpers.ParseHex(sv.BadgeHex, FrontierPalette.ForgeSoot);
            if (_standingBg != null) _standingBg.color = standingColor;
            standingBadgeText.color = ChatboxHelpers.ReadableTextOn(standingColor, FrontierPalette.InkDark, FrontierPalette.CreamParchment);
        }

        /// <summary>Scripted greeting, opened by a 0-token gossip line when this villager heard a rumor (#16).</summary>
        private static string BuildGreeting(VillageNpc npc)
        {
            string greeting = ChatboxHelpers.FormatGreeting(npc.DialogueLines);
            var social = FrontierSocialManager.Instance;
            string gossip = social != null ? social.GetGossipGreeting(npc.NpcId, DisplayNameOf) : null;
            return string.IsNullOrEmpty(gossip) ? greeting : ChatboxHelpers.FormatGreeting(new[] { gossip, greeting });
        }

        /// <summary>Shows who the villager heard about you from and how it moved their view of you.</summary>
        private void ShowHeardRumorToast(VillageNpc npc)
        {
            var social = FrontierSocialManager.Instance;
            Rumor heard = social != null ? social.GetTopHeardRumor(npc.NpcId) : null;
            if (heard == null || deltaToastText == null) return;
            string source = DisplayNameOf(heard.sourceId).ToUpperInvariant();
            _deltaToastBaseColor = heard.valence < 0f ? ToastLoss : ToastGain;
            // Compact so it fits the toast slot beside the badges: "VIA BRAM · T-2 A-2".
            string summary = string.Empty;
            if (heard.appliedTrust != 0) summary += " T" + heard.appliedTrust.ToString("+0;-0");
            if (heard.appliedAffection != 0) summary += " A" + heard.appliedAffection.ToString("+0;-0");
            deltaToastText.text = summary.Length == 0 ? "VIA " + source : "VIA " + source + " ·" + summary;
            deltaToastText.color = _deltaToastBaseColor;
            _deltaToastTimer = 4.5f;
        }

        private static string DisplayNameOf(string npcId)
        {
            foreach (var other in VillageNpc.AllNpcs)
                if (other != null && other.NpcId == npcId) return other.DisplayName;
            return npcId;
        }

        private void ShowDeltaToast(AxisDeltas deltas)
        {
            if (deltaToastText == null) return;
            string summary = ChatboxHelpers.FormatDeltaSummary(deltas);
            if (string.IsNullOrEmpty(summary)) return;
            int net = deltas.trust + deltas.affection + deltas.respect;
            _deltaToastBaseColor = net < 0 ? ToastLoss : ToastGain;
            deltaToastText.text = summary;
            deltaToastText.color = _deltaToastBaseColor;
            _deltaToastTimer = 3.5f;
        }

        private void ApplyQuickReplies(string[] chips)
        {
            CurrentQuickReplies = chips ?? Array.Empty<string>();
            if (quickReplyButtons == null) return;
            for (int i = 0; i < quickReplyButtons.Length; i++)
            {
                Button btn = quickReplyButtons[i];
                if (btn == null) continue;
                bool hasChip = i < CurrentQuickReplies.Length && !string.IsNullOrWhiteSpace(CurrentQuickReplies[i]);
                btn.gameObject.SetActive(hasChip);
                if (hasChip && quickReplyLabels != null && i < quickReplyLabels.Length && quickReplyLabels[i] != null)
                {
                    quickReplyLabels[i].text = CurrentQuickReplies[i];
                }
            }
        }

        private void SetChipsInteractable(bool interactable)
        {
            if (quickReplyButtons == null) return;
            for (int i = 0; i < quickReplyButtons.Length; i++)
            {
                Button btn = quickReplyButtons[i];
                if (btn == null) continue;
                btn.interactable = interactable; // kit buttons dim through the Button's disabled tint
            }
        }

        private void RefreshInputControls()
        {
            bool hasText = messageInputField != null && !string.IsNullOrWhiteSpace(messageInputField.text);
            if (messageInputField != null) messageInputField.interactable = !IsWaitingForReply;
            if (sendButton != null)
            {
                bool canSend = !IsWaitingForReply && hasText;
                sendButton.interactable = canSend;
            }
            if (sendButtonLabel != null)
            {
                sendButtonLabel.text = IsWaitingForReply ? "..." : "SEND";
            }
        }

        private void UpdateStatusHint(bool usedFallback)
        {
            if (statusHintText == null) return;
            // Online-only (#37): a reply from built-in lines during a short drop stays quiet (no "offline mode" label);
            // long drops are handled by the "Reconnecting..." overlay. Dev builds without an AI key say so.
            var llm = FrontierLlmManager.Instance;
            bool noAiConfigured = llm == null || !llm.IsOnlineProvider;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (noAiConfigured)
            {
                statusHintText.text = "DEV: BUILT-IN LINES (NO AI KEY)";
                statusHintText.color = StatusInk;
                return;
            }
#endif
            statusHintText.text = string.Empty;
        }

        private void HandleSendClicked()
        {
            if (messageInputField == null) return;
            SubmitPlayerMessage(messageInputField.text);
        }

        private void HandleInputSubmitted(string submittedText)
        {
            SubmitPlayerMessage(submittedText);
        }

        private void HandleShopClicked()
        {
            bool isAldric = _activeNpc != null && string.Equals(_activeNpc.NpcId, "aldric", StringComparison.OrdinalIgnoreCase);
            if (isAldric && FrontierGuildUI.Instance != null)
            {
                FrontierGuildUI.Instance.Open(GuildModalTab.Board);
            }
            else if (!isAldric && FrontierFarmUI.Instance != null)
            {
                FrontierFarmUI.Instance.Open(FarmModalTab.PipShop);
            }
            else
            {
                HandleCloseClicked();
            }
        }

        private void HandleCloseClicked()
        {
            SynthAudioManager.Instance?.PlayUiClick();
            if (FrontierGameLoop.Instance != null)
                FrontierGameLoop.Instance.CloseDialogue();
            else
                Close();
        }
    }
}
