using System.IO;
using System.Threading.Tasks;
using ProjectFrontier;
using ProjectFrontier.Farm;
using ProjectFrontier.Net;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Save slots screen (#148) shown by PLAY/CONTINUE: three slots (name, day), NEW GAME into an empty slot, LOAD, and DELETE with a
/// confirm step. Slot 1 is the pre-slots save. Rows are built once; text is only rewritten when the panel opens or a slot changes.
/// Switching to another slot sets SaveSlots.Active and reloads the scene (managers read it once in Awake); Home then auto-starts.
/// </summary>
public sealed class SaveSlotsPanel : MonoBehaviour
{
    private static readonly string[] BaseFiles =
    {
        FrontierFarmManager.LocalFileName, FrontierGuildManager.LocalFileName, FrontierSocialManager.LocalFileName
    };
    private static readonly string[] BaseKeys =
    {
        FrontierFarmManager.CloudKey, FrontierGuildManager.CloudKey, FrontierSocialManager.CloudKey
    };

    private int _loadedSlot;
    private System.Action _onStartLoaded;
    private readonly TextMeshProUGUI[] _info = new TextMeshProUGUI[SaveSlots.Count];
    private readonly TextMeshProUGUI[] _action = new TextMeshProUGUI[SaveSlots.Count];
    private readonly Button[] _actionBtn = new Button[SaveSlots.Count];
    private readonly Button[] _deleteBtn = new Button[SaveSlots.Count];
    private readonly bool[] _exists = new bool[SaveSlots.Count];
    private GameObject _confirm;
    private TextMeshProUGUI _confirmText, _message;
    private int _pendingDelete;
    private bool _busy;
    private CharacterCreationPanel _creation;
    private int _creatingSlot;

    public bool IsOpen => gameObject.activeSelf;
    public bool CreationOpen => _creation != null && _creation.IsOpen;

    public static SaveSlotsPanel Create(Transform parent, int loadedSlot, System.Action startLoaded)
    {
        var go = new GameObject("SaveSlotsPanel", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = FrontierPalette.WithAlpha(FrontierPalette.InkDark, MenuStageRules.PanelScrimAlpha);   // translucent: the menu stage backdrop shows through (#208)
        UiKit.Prewarm();
        var p = go.AddComponent<SaveSlotsPanel>();
        p._loadedSlot = loadedSlot; p._onStartLoaded = startLoaded;
        p.Build();
        p._creation = CharacterCreationPanel.Create(parent, p.OnCreated);
        go.SetActive(false);
        return p;
    }

    /// <summary>Reads slot files once (existence + day) so Home can label PLAY/CONTINUE.</summary>
    public static bool AnyProgressOnDisk()
    {
        var e = new bool[SaveSlots.Count];
        for (int i = 0; i < e.Length; i++) e[i] = File.Exists(SlotPath(BaseFiles[0], i + 1));
        return SaveSlots.AnyProgress(e);
    }

    private static string SlotPath(string baseFile, int slot) => Path.Combine(Application.persistentDataPath, SaveSlots.LocalFile(baseFile, slot));

    /// <summary>Signed-out PLAY (#191): continue or create the local-only slot; slots 1..3 are never shown or touched.</summary>
    public void PlayLocal()
    {
        int slot = SaveSlots.LocalSlot;
        bool exists = File.Exists(SlotPath(BaseFiles[0], slot));
        if (exists) { _onStartLoaded?.Invoke(); return; }
        _creatingSlot = slot;
        _creation.Open();
    }

    public static bool LocalSlotExists() => File.Exists(SlotPath(BaseFiles[0], SaveSlots.LocalSlot));

    public void Open() { Refresh(); _message.text = string.Empty; _confirm.SetActive(false); gameObject.SetActive(true); transform.SetAsLastSibling(); }

    /// <summary>Back: closes the confirm step first, then the panel. Returns false when nothing was open.</summary>
    public bool Back()
    {
        if (_creation != null && _creation.Back()) return true;
        if (!IsOpen) return false;
        if (_busy) return true;
        if (_confirm.activeSelf) _confirm.SetActive(false); else gameObject.SetActive(false);
        return true;
    }

    private void Build()
    {
        Sprite solid = PixelArtFactory.GetSolidUiSprite();
        Text("Title", new Vector2(0.5f, 0.9f), new Vector2(600f, 50f), 34f, "SELECT SAVE SLOT");
        for (int i = 0; i < SaveSlots.Count; i++)
        {
            int slot = i + 1;
            float y = 0.74f - i * 0.17f;
            var card = new GameObject("SlotCard" + slot, typeof(RectTransform), typeof(Image));
            card.transform.SetParent(transform, false);
            var cr = (RectTransform)card.transform; cr.anchorMin = cr.anchorMax = new Vector2(0.5f, y); cr.pivot = new Vector2(0.5f, 0.5f); cr.sizeDelta = new Vector2(980f, 100f);
            var ci = card.GetComponent<Image>(); UiKit.StylePanel(ci, dark: true); ci.raycastTarget = false;
            Text("SlotName" + slot, new Vector2(0.22f, y), new Vector2(200f, 40f), 26f, SaveSlots.Title(slot));
            _info[i] = Text("SlotInfo" + slot, new Vector2(0.40f, y), new Vector2(240f, 40f), 24f, string.Empty);
            _actionBtn[i] = Button("Action" + slot, solid, new Vector2(0.60f, y), new Vector2(190f, UiKitMetrics.MinTouch), new Color(0.30f, 0.62f, 0.55f, 0.95f), out _action[i], 22f, null, UiButtonStyle.Primary);
            _actionBtn[i].onClick.AddListener(() => OnAction(slot));
            _deleteBtn[i] = Button("Delete" + slot, solid, new Vector2(0.76f, y), new Vector2(130f, UiKitMetrics.MinTouch), new Color(0.55f, 0.22f, 0.22f, 0.95f), out var dl, 20f, null, UiButtonStyle.Danger);
            dl.text = "DELETE";
            _deleteBtn[i].onClick.AddListener(() => AskDelete(slot));
        }
        Button back = Button("Back", solid, new Vector2(0.5f, 0.12f), new Vector2(240f, UiKitMetrics.MinTouch), new Color(0.16f, 0.18f, 0.26f, 0.9f), out var bl, 22f);
        bl.text = "BACK";
        back.onClick.AddListener(() => Back());
        _message = Text("Message", new Vector2(0.5f, 0.22f), new Vector2(760f, 34f), 20f, string.Empty);

        _confirm = new GameObject("Confirm", typeof(RectTransform), typeof(Image));
        _confirm.transform.SetParent(transform, false);
        var crt = (RectTransform)_confirm.transform;
        crt.anchorMin = new Vector2(0.5f, 0.5f); crt.anchorMax = new Vector2(0.5f, 0.5f); crt.sizeDelta = new Vector2(620f, 240f);
        UiKit.StylePanel(_confirm.GetComponent<Image>());
        _confirmText = Text("ConfirmText", new Vector2(0.5f, 0.68f), new Vector2(580f, 90f), 24f, string.Empty, _confirm.transform, true);
        _confirmText.color = FrontierPalette.InkDark;
        Button yes = Button("Yes", solid, new Vector2(0.3f, 0.25f), new Vector2(200f, UiKitMetrics.MinTouch), new Color(0.55f, 0.22f, 0.22f, 0.95f), out var yl, 22f, _confirm.transform, UiButtonStyle.Danger);
        yl.text = "DELETE";
        yes.onClick.AddListener(ConfirmDelete);
        Button no = Button("No", solid, new Vector2(0.7f, 0.25f), new Vector2(200f, UiKitMetrics.MinTouch), new Color(0.16f, 0.18f, 0.26f, 0.9f), out var nl, 22f, _confirm.transform);
        nl.text = "CANCEL";
        no.onClick.AddListener(() => _confirm.SetActive(false));
        _confirm.SetActive(false);
    }

    private void Refresh()
    {
        for (int i = 0; i < SaveSlots.Count; i++)
        {
            int slot = i + 1;
            string path = SlotPath(BaseFiles[0], slot);
            bool exists = File.Exists(path);
            int day = 1;
            if (exists)
            {
                try { var d = JsonUtility.FromJson<FarmSaveData>(File.ReadAllText(path)); if (d != null) day = d.lastDay; }
                catch (System.Exception) { /* unreadable: still shown as used, day 1 */ }
            }
            _exists[i] = exists;
            _info[i].text = SaveSlots.Describe(exists, day);
            _action[i].text = SaveSlots.ActionLabel(exists);
            _deleteBtn[i].gameObject.SetActive(exists);
        }
    }

    private void OnAction(int slot)
    {
        if (_busy) return;
        SynthAudioManager.Instance?.PlayUiClick();
        if (!_exists[slot - 1]) { _creatingSlot = slot; _creation.Open(); return; }   // NEW GAME: character creation first (#149)
        if (!SaveSlots.NeedsReload(_loadedSlot, slot)) { _onStartLoaded?.Invoke(); return; }
        SwitchTo(slot);
    }

    private void OnCreated(string name, int look)
    {
        int slot = _creatingSlot;
        _creation.Close();
        if (!SaveSlots.NeedsReload(_loadedSlot, slot))
        {
            FrontierFarmManager.Instance?.SetProfile(name, look);   // loaded slot is empty: apply to the live farm and save
            _onStartLoaded?.Invoke();
            return;
        }
        SaveSlots.PendingName = name; SaveSlots.PendingLook = look;   // read once by the next Farm Awake
        SwitchTo(slot);
    }

    private static void SwitchTo(int slot)
    {
        SaveSlots.Active = SaveSlots.Clamp(slot);
        SaveSlots.AutoStartAfterReload = true;
        Time.timeScale = 1f;
        Scene s = SceneManager.GetActiveScene();
        SceneManager.LoadScene(s.buildIndex >= 0 ? s.buildIndex : 0);
    }

    private void AskDelete(int slot)
    {
        if (_busy) return;
        SynthAudioManager.Instance?.PlayUiClick();
        _pendingDelete = slot;
        _confirmText.text = "Delete " + SaveSlots.Title(slot) + "?\nThis removes the save, including its cloud copy.";
        _confirm.SetActive(true);
    }

    private async void ConfirmDelete()
    {
        if (_busy) return;
        _busy = true;
        _confirm.SetActive(false);
        int slot = _pendingDelete;
        if (slot == _loadedSlot) SaveSlots.SaveBlockedSlot = slot;   // pause/quit must not re-save the slot being deleted
        _message.text = "Deleting...";
        bool ok = true;
        for (int i = 0; i < BaseKeys.Length && ok; i++)
            ok = await PlayerSave.DeleteAsync(SaveSlots.CloudKey(BaseKeys[i], slot));
        if (!ok)
        {
            if (SaveSlots.SaveBlockedSlot == slot) SaveSlots.SaveBlockedSlot = 0;
            _message.text = "Couldn't reach the servers. Delete didn't finish: try again.";   // local files kept; some cloud keys may already be gone
            _busy = false;
            return;
        }
        for (int i = 0; i < BaseFiles.Length; i++)
        {
            try { string f = SlotPath(BaseFiles[i], slot); if (File.Exists(f)) File.Delete(f); }
            catch (System.Exception e) { Debug.LogWarning("[Slots] delete failed: " + e.Message); }
        }
        IntroHintsHud.ClearSlot(slot);   // drop the deleted slot's first-run hint progress (#185)
        _busy = false;
        if (slot == _loadedSlot) { SaveSlots.Active = slot; SaveSlots.AutoStartAfterReload = false; Reload(); return; }
        Refresh();
        _message.text = SaveSlots.Title(slot) + " deleted.";
    }

    private static void Reload()
    {
        Scene s = SceneManager.GetActiveScene();
        SceneManager.LoadScene(s.buildIndex >= 0 ? s.buildIndex : 0);
    }

    private TextMeshProUGUI Text(string name, Vector2 anchor, Vector2 size, float font, string text, Transform parent = null, bool wrap = false)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent != null ? parent : transform, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = font; t.alignment = TextAlignmentOptions.Center; t.color = Color.white; t.raycastTarget = false; t.text = text;
        t.enableWordWrapping = wrap;
        UiKit.ApplyFont(t);
        var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = size;
        return t;
    }

    private Button Button(string name, Sprite solid, Vector2 anchor, Vector2 size, Color color, out TextMeshProUGUI label, float font, Transform parent = null, UiButtonStyle style = UiButtonStyle.Secondary)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(UnityEngine.UI.Button));
        go.transform.SetParent(parent != null ? parent : transform, false);
        var img = go.GetComponent<Image>(); img.sprite = solid; img.color = color;
        var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = size;
        label = Text("Label", Vector2.zero, size, font, string.Empty, go.transform);
        var lr = label.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
        var btn = go.GetComponent<UnityEngine.UI.Button>();
        UiKit.StyleButton(btn, style, false);
        return btn;
    }
}
