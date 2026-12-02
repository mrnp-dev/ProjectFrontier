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
        if (shell.titleStartButton != null) shell.titleStartButton.gameObject.SetActive(false); // replaced by PLAY below
        Sprite solid = PixelArtFactory.GetSolidUiSprite();

        _play = MakeButton("PlayButton", solid, new Vector2(0.5f, 0.34f), new Vector2(360f, 72f), 30f, new Color(0.30f, 0.62f, 0.55f, 0.95f), out _playLabel);
        _play.onClick.AddListener(OnPlay);
        _slots = SaveSlotsPanel.Create(transform, SaveSlots.Active, ShowMap);
        _map = MapSelectPanel.Create(transform, OnAreaPicked, OnMapBack);
        _autoStart = SaveSlots.AutoStartAfterReload; SaveSlots.AutoStartAfterReload = false;
        Button settings = MakeButton("SettingsButton", solid, new Vector2(0.5f, 0.22f), new Vector2(360f, 60f), 22f, new Color(0.16f, 0.18f, 0.26f, 0.9f), out var sl);
        sl.text = "SETTINGS";
        settings.onClick.AddListener(() => { SynthAudioManager.Instance?.PlayUiClick(); _shell.OpenSettingsFromHome(); });
        Button quit = MakeButton("QuitButton", solid, new Vector2(0.5f, 0.12f), new Vector2(360f, 60f), 22f, new Color(0.16f, 0.18f, 0.26f, 0.9f), out var ql);
        ql.text = "QUIT";
        quit.onClick.AddListener(DoQuit);
        _signIn = MakeButton("SignInButton", solid, new Vector2(0.5f, 0.32f), new Vector2(360f, 60f), 22f, new Color(0.2f, 0.34f, 0.3f, 0.95f), out TextMeshProUGUI sil);
        sil.text = LocalPlayRules.SignInLabel;
        _signIn.onClick.AddListener(OnSignIn);
        _signIn.gameObject.SetActive(false);   // shown only while signed out (#191)

        _status = MakeText("StatusText", new Vector2(0.5f, 0.44f), new Vector2(760f, 34f), 20f, TextAlignmentOptions.Center);
        _hint = MakeText("QuitHint", new Vector2(0.5f, 0.04f), new Vector2(520f, 30f), 18f, TextAlignmentOptions.Center);
        _hint.text = HomeScreenRules.QuitHint;
        _hint.gameObject.SetActive(false);
        TextMeshProUGUI ver = MakeText("VersionText", new Vector2(1f, 0f), new Vector2(240f, 26f), 16f, TextAlignmentOptions.Right);
        var vr = ver.rectTransform; vr.pivot = new Vector2(1f, 0f); vr.anchoredPosition = new Vector2(-16f, 12f);
        ver.text = "v" + Application.version;   // built once
        Refresh(force: true);
    }

    private void OnEnable() { if (_shell != null) Refresh(force: true); }

    private void Update()
    {
        if (Time.unscaledTime >= _nextPoll) { _nextPoll = Time.unscaledTime + 0.5f; Refresh(force: false); }
        if (_hint.gameObject.activeSelf && Time.unscaledTimeAsDouble > _hintUntil) _hint.gameObject.SetActive(false);
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) OnBack();   // Android back arrives as Escape
    }

    private void OnBack()
    {
        if (_map != null && _map.Back()) return;
        if (_slots != null && _slots.Back()) { _shownProgress = -1; Refresh(force: true); return; }
        if (_shell.CloseHomeSettings()) return;
        double now = Time.unscaledTimeAsDouble;
        if (HomeScreenRules.OnBack(ref _lastBack, now) == HomeBackResult.Quit) { DoQuit(); return; }
        _hint.text = HomeScreenRules.QuitHint;
        _hintUntil = now + HomeScreenRules.BackQuitWindowSeconds;
        _hint.gameObject.SetActive(true);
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
        _hint.gameObject.SetActive(true);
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
        go.transform.SetParent(transform, false);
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
        go.transform.SetParent(parent != null ? parent : transform, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = font; t.alignment = align; t.color = Color.white; t.raycastTarget = false;
        var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = Vector2.zero; rt.sizeDelta = size;
        return t;
    }
}
