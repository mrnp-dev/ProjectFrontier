using ProjectFrontier;
using ProjectFrontier.Net;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Home screen buttons (#147), built at runtime under the existing title root: PLAY/CONTINUE, SETTINGS, QUIT, version text and a
/// connection status line. Play stays gated by the online-only startup gate (FrontierGameLoop.StartRun re-checks it).
/// Android back: first press shows a hint, second press quits. Polls two enums twice a second and only writes text on change.
/// </summary>
public sealed class HomeScreenHud : MonoBehaviour
{
    private FrontierShellUI _shell;
    private TextMeshProUGUI _status, _playLabel, _hint;
    private GameObject _notice;
    private Button _play, _signIn;
    private bool _shownSignedOut, _signInBusy;
    private ConnectionState _shownState = (ConnectionState)(-1);
    private StartupBlockReason _shownReason = (StartupBlockReason)(-1);
    private int _shownProgress = -1;
    private SaveSlotsPanel _slots;
    private bool _autoStart;
    private MapSelectPanel _map;
    private double _lastBack = -1, _hintUntil = -1;
    private float _nextPoll;
    private RectTransform _content;      // Home buttons/texts; hidden whenever another page is shown (#194)
    private MenuPage _page = (MenuPage)(-1);

    public static HomeScreenHud Create(FrontierShellUI shell)
    {
        var go = new GameObject("HomeScreenHud", typeof(RectTransform));
        go.transform.SetParent(shell.titleRoot.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var hud = go.AddComponent<HomeScreenHud>();
        hud.Build(shell);
        return hud;
    }

    private void Build(FrontierShellUI shell)
    {
        _shell = shell;
        var cgo = new GameObject("HomeContent", typeof(RectTransform), typeof(ProjectFrontier.TouchInput.SafeAreaFitter));
        cgo.transform.SetParent(transform, false);
        _content = (RectTransform)cgo.transform;
        _content.anchorMin = Vector2.zero; _content.anchorMax = Vector2.one; _content.offsetMin = _content.offsetMax = Vector2.zero;
        if (shell.titleStartButton != null) shell.titleStartButton.gameObject.SetActive(false); // replaced by PLAY below
        UiKit.Prewarm();
        Sprite solid = PixelArtFactory.GetSolidUiSprite();
        StyleTitleArt(shell);
        _play = MakeButton("PlayButton", solid, new Vector2(0.5f, HomeScreenRules.PlayAnchorY), new Vector2(380f, HomeScreenRules.PlayHeight), 34f, Color.white, out _playLabel);
        UiKit.StyleButton(_play, UiButtonStyle.Primary);
        MenuArt.ApplyButtonFrame(_play.GetComponent<Image>());
        _play.onClick.AddListener(OnPlay);
        _slots = SaveSlotsPanel.Create(transform, SaveSlots.Active, ShowMap);
        _map = MapSelectPanel.Create(transform, OnAreaPicked, OnMapBack);
        _autoStart = SaveSlots.AutoStartAfterReload; SaveSlots.AutoStartAfterReload = false;
        Button settings = MakeButton("SettingsButton", solid, new Vector2(0.5f, HomeScreenRules.SettingsAnchorY), new Vector2(380f, HomeScreenRules.SecondaryHeight), 26f, Color.white, out var sl);
        UiKit.StyleButton(settings, UiButtonStyle.Secondary);
        MenuArt.ApplyButtonFrame(settings.GetComponent<Image>());
        sl.text = "SETTINGS";
        settings.onClick.AddListener(() => { SynthAudioManager.Instance?.PlayUiClick(); _shell.OpenSettingsFromHome(); });
        Button quit = MakeButton("QuitButton", solid, new Vector2(0.5f, HomeScreenRules.QuitAnchorY), new Vector2(380f, HomeScreenRules.SecondaryHeight), 26f, Color.white, out var ql);
        UiKit.StyleButton(quit, UiButtonStyle.Secondary);
        MenuArt.ApplyButtonFrame(quit.GetComponent<Image>());
        ql.text = "QUIT";
        quit.onClick.AddListener(DoQuit);
        _signIn = MakeButton("SignInButton", solid, new Vector2(1f, 1f), new Vector2(HomeScreenRules.SignInWidth, HomeScreenRules.SignInHeight), 22f, Color.white, out TextMeshProUGUI sil);
        UiKit.StyleButton(_signIn, UiButtonStyle.Secondary);
        MenuArt.ApplyButtonFrame(_signIn.GetComponent<Image>());
        var sr = (RectTransform)_signIn.transform;
        sr.pivot = new Vector2(1f, 1f); sr.anchoredPosition = new Vector2(-HomeScreenRules.SignInMargin, -HomeScreenRules.SignInMargin);   // top-right corner of the safe area
        sil.text = LocalPlayRules.SignInLabel;
        _signIn.onClick.AddListener(OnSignIn);
        _signIn.gameObject.SetActive(false);   // shown only while signed out (#191)

        var chip = new GameObject("StatusChip", typeof(RectTransform), typeof(Image));
        chip.transform.SetParent(_content, false);
        var cr = (RectTransform)chip.transform; cr.anchorMin = cr.anchorMax = new Vector2(0.5f, HomeScreenRules.StatusAnchorY); cr.pivot = new Vector2(0.5f, 0.5f); cr.anchoredPosition = Vector2.zero; cr.sizeDelta = new Vector2(HomeScreenRules.StatusWidth, HomeScreenRules.StatusHeight);
        var ci = chip.GetComponent<Image>(); UiKit.StylePanel(ci, dark: true); ci.raycastTarget = false;
        _status = MakeText("StatusText", Vector2.zero, Vector2.zero, 16f, TextAlignmentOptions.Center, chip.transform);
        var str = _status.rectTransform; str.anchorMin = Vector2.zero; str.anchorMax = Vector2.one; str.offsetMin = new Vector2(HomeScreenRules.StatusPadX, HomeScreenRules.StatusPadY); str.offsetMax = new Vector2(-HomeScreenRules.StatusPadX, -HomeScreenRules.StatusPadY);
        _status.enableAutoSizing = true; _status.fontSizeMin = 11f; _status.fontSizeMax = 16f;
        _notice = new GameObject("NoticeChip", typeof(RectTransform), typeof(Image));   // sign-in failure + "press back again": its own slot, clear of QUIT/PLAY/SIGN IN/status (#207)
        _notice.transform.SetParent(_content, false);
        var nr = (RectTransform)_notice.transform; nr.anchorMin = nr.anchorMax = new Vector2(0.5f, HomeScreenRules.NoticeAnchorY); nr.pivot = new Vector2(0.5f, 0.5f);
        nr.anchoredPosition = Vector2.zero; nr.sizeDelta = new Vector2(HomeScreenRules.NoticeWidth, HomeScreenRules.NoticeHeight);
        var ni = _notice.GetComponent<Image>(); UiKit.StylePanel(ni, dark: true); ni.raycastTarget = false;
        _hint = MakeText("QuitHint", Vector2.zero, new Vector2(HomeScreenRules.NoticeWidth, HomeScreenRules.NoticeHeight), 18f, TextAlignmentOptions.Center, _notice.transform);
        var hr = _hint.rectTransform; hr.anchorMin = Vector2.zero; hr.anchorMax = Vector2.one; hr.offsetMin = hr.offsetMax = Vector2.zero;
        _hint.text = HomeScreenRules.QuitHint;
        _notice.SetActive(false);
        TextMeshProUGUI ver = MakeText("VersionText", new Vector2(1f, 0f), new Vector2(240f, 26f), 16f, TextAlignmentOptions.Right);
        var vr = ver.rectTransform; vr.pivot = new Vector2(1f, 0f); vr.anchoredPosition = new Vector2(-16f, 12f);
        ver.text = "v" + Application.version;   // built once
        Refresh(force: true);
    }

    private void OnEnable() { if (_shell != null) Refresh(force: true); }

    private void LateUpdate() => ApplyPage();

    private void OnDisable()
    {
        // The title is hidden when a run starts: restore the Home page visuals so the next title shows them.
        if (_page == (MenuPage)(-1) || _shell == null || _shell.titleRoot == null) return;
        _page = MenuPage.Home;
        if (_content != null) _content.gameObject.SetActive(true);
        Transform title = _shell.titleRoot.transform;
        for (int i = 0; i < title.childCount; i++)
        {
            Transform c = title.GetChild(i);
            if (c != transform && c.GetComponent<Button>() == null) c.gameObject.SetActive(TitleArtShown(c.name, true));
        }
        _page = (MenuPage)(-1);
    }

    /// <summary>One page at a time: derive it from what is open (pure MenuPages.Resolve) and hide Home content and the title art when another page is up. Writes only on change.</summary>
    private void ApplyPage()
    {
        MenuPage p = MenuPages.Resolve(false, _shell != null && _shell.HomeSettingsOpen,
            _slots != null && _slots.CreationOpen, _map != null && _map.IsOpen, _slots != null && _slots.IsOpen);
        if (p == _page) return;
        _page = p;
        bool home = MenuPages.HomeContentVisible(p);
        if (_content != null) _content.gameObject.SetActive(home);
        Transform title = _shell.titleRoot.transform;
        for (int i = 0; i < title.childCount; i++)
        {
            Transform c = title.GetChild(i);
            if (c == transform) continue;
            if (c.GetComponent<Button>() != null) continue;   // the replaced start button stays off
            c.gameObject.SetActive(TitleArtShown(c.name, home));   // the logo plank belongs to the Home page only; the old world scrim never shows (the stage replaces it)
        }
    }

    private const string ScrimName = "TitleScrim", CardName = "TitleCard";

    private static bool TitleArtShown(string childName, bool home) => home && childName != ScrimName;

    /// <summary>
    /// Re-lays the scene's title art at runtime (no scene regen, #208): the world scrim is dropped (the sky backdrop replaces it) and the
    /// TitleCard becomes the logo plank at the top centre. The menu_logo art slot, when supplied, replaces the placeholder title text.
    /// </summary>
    private static void StyleTitleArt(FrontierShellUI shell)
    {
        Transform title = shell.titleRoot.transform;
        Transform scrim = title.Find(ScrimName);
        if (scrim != null) scrim.gameObject.SetActive(false);
        Transform card = title.Find(CardName);
        if (card == null) return;
        var rt = (RectTransform)card;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, HomeScreenRules.BannerAnchorY);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(HomeScreenRules.BannerWidth, HomeScreenRules.BannerHeight);
        var img = card.GetComponent<Image>();
        if (img != null) { UiKit.StylePanel(img, dark: true); MenuArt.ApplyPanelFrame(img); }
        foreach (Transform t in card)
        {
            var tr = (RectTransform)t;
            tr.sizeDelta = new Vector2(HomeScreenRules.BannerWidth - 40f, tr.sizeDelta.y);
        }
        Sprite logo = MenuArt.Load(MenuStageRules.ArtLogo);
        if (logo == null) return;
        foreach (Transform t in card) t.gameObject.SetActive(false);   // art replaces the text placeholder
        var lg = new GameObject("LogoArt", typeof(RectTransform), typeof(Image));
        lg.transform.SetParent(card, false);
        var lr = (RectTransform)lg.transform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = new Vector2(16f, 12f); lr.offsetMax = new Vector2(-16f, -12f);
        var li = lg.GetComponent<Image>(); li.sprite = logo; li.preserveAspect = true; li.raycastTarget = false;
    }

    private void Update()
    {
        if (Time.unscaledTime >= _nextPoll) { _nextPoll = Time.unscaledTime + 0.5f; Refresh(force: false); }
        if (_notice.activeSelf && Time.unscaledTimeAsDouble > _hintUntil) _notice.SetActive(false);
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) OnBack();   // Android back arrives as Escape
    }

    private void OnBack()
    {
        // BACK goes one step (MenuPages.Back): creation -> slots, map -> slots, slots -> home. Panels implement their own step.
        if (_map != null && _map.Back()) return;
        if (_slots != null && _slots.Back()) { _shownProgress = -1; Refresh(force: true); return; }
        if (_shell.CloseHomeSettings()) return;
        double now = Time.unscaledTimeAsDouble;
        if (HomeScreenRules.OnBack(ref _lastBack, now) == HomeBackResult.Quit) { DoQuit(); return; }
        _hint.text = HomeScreenRules.QuitHint;
        _hintUntil = now + HomeScreenRules.BackQuitWindowSeconds;
        _notice.SetActive(true);
    }

    private void OnPlay()
    {
        SynthAudioManager.Instance?.PlayUiClick();
        var net = FrontierConnectionManager.Instance;
        if (net != null && !net.CanStartGameplay) return;   // online-only gate: no slot screen until it passes
        if (PlayerAuthentication.SignedOutByUser) { _slots.PlayLocal(); return; }   // #191: offline, local-only slot
        _slots.Open();
    }

    private async void OnSignIn()
    {
        if (_signInBusy) return;
        _signInBusy = true;
        SynthAudioManager.Instance?.PlayUiClick();
        var net = FrontierConnectionManager.Instance;
        PlayerAuthentication.ClearSignedOut();
        StartupBlockReason r = net != null ? await net.RunStartupCheckAsync() : StartupBlockReason.SignInFailed;
        if (this == null) return;
        if (r == StartupBlockReason.None && FrontierLiveManager.IsSignedInNow())
        {
            // Same player ID (the login was kept): back to the signed-in slot; the local slot stays on disk.
            SaveSlots.Active = LocalPlayRules.SlotFor(false, SaveSlots.RememberedSignedSlot);
            SaveSlots.AutoStartAfterReload = false;
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEngine.SceneManagement.SceneManager.LoadScene(s.buildIndex >= 0 ? s.buildIndex : 0);
            return;
        }
        PlayerAuthentication.SignOut();   // sign-in failed: stay in local play
        _ = net?.RunStartupCheckAsync();
        _hint.text = LocalPlayRules.SignInFailedMessage;
        _notice.SetActive(true);
        _hintUntil = Time.unscaledTimeAsDouble + 3.0;
        _signInBusy = false;
    }

    private void OnMapBack() { _slots.Open(); }   // Open() refreshes rows so a just-created slot shows

    private void ShowMap()
    {
        _slots.gameObject.SetActive(false);
        _map.Open();
    }

    private void OnAreaPicked(string id)
    {
        FrontierFarmManager.Instance?.SetLastArea(id);
        StartRun();
    }

    private void StartRun()
    {
        _slots.gameObject.SetActive(false);
        SaveSlots.SaveBlockedSlot = 0;
        FrontierGameLoop.Instance?.StartRun();   // refuses while the startup gate has not passed
    }

    private static void DoQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();   // OnApplicationQuit on the managers saves
#endif
    }

    private void Refresh(bool force)
    {
        var net = FrontierConnectionManager.Instance;
        ConnectionState state = net != null && net.Monitor != null ? net.Monitor.State : ConnectionState.Checking;
        StartupBlockReason reason = net != null && net.Monitor != null ? net.Monitor.BlockReason : StartupBlockReason.None;
        bool signedOut = PlayerAuthentication.SignedOutByUser;
        if (force || state != _shownState || reason != _shownReason || signedOut != _shownSignedOut)
        {
            _shownState = state; _shownReason = reason; _shownSignedOut = signedOut;
            if (_signIn != null) _signIn.gameObject.SetActive(signedOut);
            _status.text = HomeScreenRules.Status(state, reason, PlayerAuthentication.SignedOutByUser);
            _status.color = HomeScreenRules.CanPlay(state) ? new Color(0.65f, 0.9f, 0.7f) : new Color(1f, 0.75f, 0.5f);
            _play.interactable = HomeScreenRules.CanPlay(state) || signedOut;
        }
        if (force || _shownProgress < 0)
        {
            int progress = (signedOut ? SaveSlotsPanel.LocalSlotExists() : SaveSlotsPanel.AnyProgressOnDisk()) ? 1 : 0;   // file existence checks only on open/enable, not every poll
            if (progress != _shownProgress) { _shownProgress = progress; _playLabel.text = HomeScreenRules.PlayLabel(progress == 1); }
        }
        if (_autoStart && (HomeScreenRules.CanPlay(state) || signedOut)) { _autoStart = false; ShowMap(); }
    }

    private Button MakeButton(string name, Sprite solid, Vector2 anchor, Vector2 size, float font, Color color, out TextMeshProUGUI label)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(_content, false);
        var img = go.GetComponent<Image>(); img.sprite = solid; img.color = color;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = Vector2.zero; rt.sizeDelta = size;
        label = MakeText("Label", Vector2.zero, size, font, TextAlignmentOptions.Center, go.transform);
        var lr = label.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
        label.raycastTarget = false;
        return go.GetComponent<Button>();
    }

    private TextMeshProUGUI MakeText(string name, Vector2 anchor, Vector2 size, float font, TextAlignmentOptions align, Transform parent = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent != null ? parent : _content, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = font; t.alignment = align; t.color = Color.white; t.raycastTarget = false;
        UiKit.ApplyFont(t);
        var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = Vector2.zero; rt.sizeDelta = size;
        return t;
    }
}
