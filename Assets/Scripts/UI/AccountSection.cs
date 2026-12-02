using ProjectFrontier;
using ProjectFrontier.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Account rows in Pause/Settings (#188 slice 2): Guest / Play Games status, LINK button, conflict choice with explicit confirm.
/// Built once from the existing button style; text is set only on state change, no per-frame work.
/// </summary>
public sealed class AccountSection : MonoBehaviour
{
    private Button _link, _keep, _load;
    private TextMeshProUGUI _status, _linkLabel, _keepLabel, _loadLabel;
    private float _confirmUntil;
    private bool _busy;
    private Coroutine _confirmReset;

    public static AccountSection Create(Button template, float top)
    {
        Transform parent = template.transform.parent;
        var go = new GameObject("AccountSection", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<AccountSection>();
        s.Build(template, top);
        return s;
    }

    private void Build(Button template, float top)
    {
        _status = MakeText(template, top);
        _link = MakeButton(template, top - 28f, out _linkLabel, OnLink);
        _keep = MakeButton(template, top - 84f, out _keepLabel, OnKeep);
        _load = MakeButton(template, top - 134f, out _loadLabel, OnLoad);
        _keepLabel.text = "KEEP THIS PHONE'S GAME";
        _loadLabel.text = "LOAD PLAY GAMES SAVE";
        ShowConflict(false);
        Refresh(null);
    }

    private TextMeshProUGUI MakeText(Button template, float y)
    {
        var go = new GameObject("AccountStatus", typeof(RectTransform));
        go.transform.SetParent(transform.parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        var src = template.GetComponentInChildren<TextMeshProUGUI>(true);
        if (src != null) { t.font = src.font; t.fontSize = Mathf.Max(10f, src.fontSize * 0.8f); }
        t.alignment = TextAlignmentOptions.Center; t.color = Color.white; t.raycastTarget = false;
        t.enableWordWrapping = true;
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, y); rt.sizeDelta = new Vector2(340f, 28f);
        return t;
    }

    private Button MakeButton(Button template, float y, out TextMeshProUGUI label, UnityEngine.Events.UnityAction click)
    {
        GameObject c = Instantiate(template.gameObject, transform.parent);
        c.name = "AccountButton";
        var b = c.GetComponent<Button>();
        var rt = (RectTransform)c.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, y); rt.sizeDelta = new Vector2(340f, 46f);
        label = c.GetComponentInChildren<TextMeshProUGUI>(true);
        b.onClick.RemoveAllListeners(); b.onClick.AddListener(click);
        return b;
    }

    private void ShowConflict(bool on)
    {
        _keep.gameObject.SetActive(on); _load.gameObject.SetActive(on);
        _link.gameObject.SetActive(!on);
        _confirmUntil = 0f;
        if (_confirmReset != null) { StopCoroutine(_confirmReset); _confirmReset = null; }
        if (_loadLabel != null) _loadLabel.text = "LOAD PLAY GAMES SAVE";
    }

    private void Refresh(string message)
    {
        bool linked = PlayGamesLinker.Get().IsLinked;
        _status.text = message ?? AccountLinkRules.AccountLabel(linked);
        _linkLabel.text = AccountLinkRules.ButtonLabel(linked);
        _link.interactable = !linked && !_busy;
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
        if (_loadLabel != null) _loadLabel.text = "LOAD PLAY GAMES SAVE";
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
