using ProjectFrontier;
using ProjectFrontier.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Account rows on the Pause/Settings ACCOUNT tab (#188 slice 2, laid out by #197 step 6): Guest / Play Games status,
/// LINK button, and the save-conflict choice with an explicit two-tap confirm.
/// Built once into the page it is given; text is set only on open or state change, no per-frame work.
/// Buttons use the shared UiKit styling and the 48 dp touch height from <see cref="PauseMenuRules"/>.
/// </summary>
public sealed class AccountSection : MonoBehaviour
{
    private const string LoadIdleLabel = "LOAD PLAY GAMES SAVE";

    private Button _link, _keep, _load;
    private TextMeshProUGUI _status, _linkLabel, _keepLabel, _loadLabel;
    private RectTransform _statusRect;
    private float _confirmUntil;
    private bool _busy;
    private bool _conflict;
    private Coroutine _confirmReset;

    /// <summary>Builds the section into <paramref name="page"/>; <paramref name="template"/> is cloned for each button.</summary>
    public static AccountSection Create(Button template, RectTransform page)
    {
        var go = new GameObject("AccountSection", typeof(RectTransform));
        go.transform.SetParent(page, false);
        var s = go.AddComponent<AccountSection>();
        s.Build(template, page);
        return s;
    }

    private void Build(Button template, RectTransform page)
    {
        _status = MakeText(page);
        _statusRect = _status.rectTransform;
        float rowW = PauseMenuRules.ColumnWidth;
        float rowX = (PauseMenuRules.ContentWidth - rowW) * 0.5f;
        float h = PauseMenuRules.ButtonHeight;
        float linkY = PauseMenuRules.TextRow + PauseMenuRules.Gap;
        float keepY = linkY + 2f * PauseMenuRules.TextRow + PauseMenuRules.Gap;   // conflict status is three rows tall
        float loadY = keepY + h + PauseMenuRules.Gap;

        _link = MakeButton(template, page, "AccountLinkButton", rowX, linkY, rowW, h, UiButtonStyle.Primary, OnLink, out _linkLabel);
        _keep = MakeButton(template, page, "AccountKeepButton", rowX, keepY, rowW, h, UiButtonStyle.Secondary, OnKeep, out _keepLabel);
        _load = MakeButton(template, page, "AccountLoadButton", rowX, loadY, rowW, h, UiButtonStyle.Danger, OnLoad, out _loadLabel);
        _keepLabel.text = "KEEP THIS PHONE'S GAME";
        _loadLabel.text = LoadIdleLabel;
        ShowConflict(false);
        Refresh(null);
    }

    private static TextMeshProUGUI MakeText(RectTransform page)
    {
        var go = new GameObject("AccountStatus", typeof(RectTransform));
        go.transform.SetParent(page, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        UiKit.ApplyFont(t);
        t.fontSize = 22f;
        t.enableAutoSizing = true; t.fontSizeMin = 14f; t.fontSizeMax = 22f;
        t.alignment = TextAlignmentOptions.Center; t.color = FrontierPalette.InkDark; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Truncate;
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(PauseMenuRules.ContentWidth, PauseMenuRules.TextRow);
        return t;
    }

    private static Button MakeButton(Button template, RectTransform page, string name, float x, float y, float w, float h,
        UiButtonStyle style, UnityEngine.Events.UnityAction click, out TextMeshProUGUI label)
    {
        GameObject c = Instantiate(template.gameObject, page);
        c.name = name;
        c.SetActive(true);
        var b = c.GetComponent<Button>();
        var rt = (RectTransform)c.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        b.onClick.RemoveAllListeners(); b.onClick.AddListener(click);
        UiKit.StyleButton(b, style, true);
        label = c.GetComponentInChildren<TextMeshProUGUI>(true);
        label.color = style == UiButtonStyle.Secondary ? FrontierPalette.CreamParchment : Color.white;
        label.enableAutoSizing = true; label.fontSizeMin = 14f; label.fontSizeMax = 22f;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return b;
    }

    /// <summary>Called when the ACCOUNT tab is shown: refreshes the status line unless a conflict message is on screen.</summary>
    public void OnShown()
    {
        if (!_conflict) Refresh(null);
    }

    /// <summary>Drops an armed LOAD confirm (tab switch, Pause close). Leaves the conflict view as it is.</summary>
    public void ResetArmed()
    {
        _confirmUntil = 0f;
        if (_confirmReset != null) { StopCoroutine(_confirmReset); _confirmReset = null; }
        if (_loadLabel != null) _loadLabel.text = LoadIdleLabel;
    }

    private void ShowConflict(bool on)
    {
        _conflict = on;
        _keep.gameObject.SetActive(on); _load.gameObject.SetActive(on);
        _link.gameObject.SetActive(!on);
        float rows = on ? 3f : 1f;   // the conflict message needs three rows; the normal status one
        _statusRect.sizeDelta = new Vector2(PauseMenuRules.ContentWidth, rows * PauseMenuRules.TextRow + (rows - 1f) * 0f);
        ResetArmed();
    }

    private void Refresh(string message)
    {
        bool linked = PlayGamesLinker.Get().IsLinked;
        bool signedOut = PlayerAuthentication.SignedOutByUser;   // #191: signed-out local play
        _status.text = message ?? LocalPlayRules.AccountStatus(linked, signedOut);
        _linkLabel.text = AccountLinkRules.ButtonLabel(linked);
        _link.interactable = LocalPlayRules.LinkEnabled(linked, _busy, signedOut);
    }

    private async void OnLink()
    {
        if (_busy) return;
        SynthAudioManager.Instance?.PlayUiClick();
        _busy = true; _link.interactable = false;
        LinkOutcome o = await PlayGamesLinker.Get().LinkAsync();
        _busy = false;
        if (this == null) return;
        if (o == LinkOutcome.ConflictAlreadyLinked) { ShowConflict(true); Refresh(AccountLinkRules.Message(o)); return; }
        Refresh(AccountLinkRules.Message(o));
    }

    private void OnKeep()
    {
        if (_busy) return;
        SynthAudioManager.Instance?.PlayUiClick();
        ShowConflict(false);
        Refresh(AccountLinkRules.Message(LinkOutcome.Cancelled));
    }

    private System.Collections.IEnumerator ResetConfirm()
    {
        yield return new WaitForSecondsRealtime(SignOutRules.ConfirmWindowSeconds);
        _confirmUntil = 0f;
        _confirmReset = null;
        if (_loadLabel != null) _loadLabel.text = LoadIdleLabel;
    }

    private async void OnLoad()
    {
        if (_busy) return;
        SynthAudioManager.Instance?.PlayUiClick();
        bool confirmed = _confirmUntil > 0f && Time.unscaledTime <= _confirmUntil;
        ConflictAction a = AccountLinkRules.Resolve(ConflictChoice.LoadLinked, confirmed);
        if (a == ConflictAction.AskConfirm)
        {
            _confirmUntil = Time.unscaledTime + SignOutRules.ConfirmWindowSeconds;
            _loadLabel.text = AccountLinkRules.ArmedReplaceLabel;
            if (_confirmReset != null) StopCoroutine(_confirmReset);
            _confirmReset = StartCoroutine(ResetConfirm());
            return;
        }
        _busy = true;
        bool ok = await PlayGamesLinker.Get().BackupAndSwitchAsync();
        _busy = false;
        if (this == null) return;
        a = AccountLinkRules.AfterBackup(a, ok);
        ShowConflict(false);
        Refresh(AccountLinkRules.MessageAfterSwitch(a));
    }
}
