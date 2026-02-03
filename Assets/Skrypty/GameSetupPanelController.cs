using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class GameSetupPanelController : MonoBehaviour
{
    [Header("UI Manager")]
    public UIManager ui;
    public string panelId = "GameSetupPanel";

    [Header("Systems")]
    public ActorsRegistry registry;
    public InitiativeBarController initiativeBar;
    // tu mo¿esz podpi¹æ GridOverlayLines / inne kontrolery sto³u, gdy bêd¹ gotowe

    [Header("UI – Initiative Rules")]
    public Toggle highestOnLeft;
    public Toggle randomizeTies;
    public Toggle autoRollOnStart;

    [Header("UI – Table")]
    public TMP_InputField cellSize;
    public Image gridColorPreview;
    public Slider tokenScale;

    [Header("UI – Meta")]
    public TMP_InputField sessionTitle;
    public TMP_InputField notes;

    SessionData _session = new SessionData();

    void OnEnable() => LoadIntoUI();

    // ===== Buttons =====
    public void OnApply()
    {
        ReadFromUI();
        JsonIO.Save("SaveGame.json", _session);
        ApplyLive();
    }

    public void OnOK()
    {
        OnApply();
        if (ui) ui.Close(panelId);
    }

    public void OnCancel()
    {
        // rollback UI? -> LoadIntoUI();
        if (ui) ui.Close(panelId);
    }

    // ===== Internals =====
    void LoadIntoUI()
    {
        _session = JsonIO.Load<SessionData>("SaveGame.json") ?? new SessionData();

        // 1) Aktorzy – zsynchronizuj Registry -> jeœli chcesz wczytaæ z zapisu:
        /*
        if (registry)
        {
            // proste podejœcie: wyczyœæ i wstaw wg _session.actors
            if (registry.clearOnSync) registry.ClearAll(); // jeœli masz tak¹ flagê/metodê
            foreach (var dto in _session.actors)
            {
                var spr = (!string.IsNullOrEmpty(dto.portraitPath)) ? Resources.Load<Sprite>(dto.portraitPath) : null;
                registry.SpawnActor(dto.name, dto.hp, dto.hpMax, spr);
            }
        }*/

        // 2) Initiative Rules
        if (highestOnLeft) highestOnLeft.isOn = _session.rules.highestOnLeft;
        if (randomizeTies) randomizeTies.isOn = _session.rules.randomizeTies;
        if (autoRollOnStart) autoRollOnStart.isOn = _session.rules.autoRollOnStart;

        // 3) Table
        if (cellSize) cellSize.text = _session.table.cellSize.ToString("0.###");
        if (gridColorPreview) gridColorPreview.color = _session.table.gridColor;
        if (tokenScale) tokenScale.value = _session.table.tokenScale;

        // 4) Meta
        if (sessionTitle) sessionTitle.text = _session.title;
        if (notes) notes.text = _session.notes;

        // 5) Na ¿ywo podaj regu³y do paska (opcjonalnie)
        if (initiativeBar) initiativeBar.highestOnLeft = _session.rules.highestOnLeft;
        if (initiativeBar) initiativeBar.RefreshSortWithRandomTies();
    }

    void ReadFromUI()
    {
        // rules
        if (highestOnLeft) _session.rules.highestOnLeft = highestOnLeft.isOn;
        if (randomizeTies) _session.rules.randomizeTies = randomizeTies.isOn;
        if (autoRollOnStart) _session.rules.autoRollOnStart = autoRollOnStart.isOn;

        // table
        if (cellSize && float.TryParse(cellSize.text, out var cs)) _session.table.cellSize = Mathf.Max(0.1f, cs);
        if (gridColorPreview) _session.table.gridColor = gridColorPreview.color;
        if (tokenScale) _session.table.tokenScale = tokenScale.value;

        // meta
        if (sessionTitle) _session.title = sessionTitle.text;
        if (notes) _session.notes = notes.text;

        // actors -> DTO z registry (proste zrzucenie)
        _session.actors = ReadActorsFromRegistry();
    }

    void ApplyLive()
    {
        // Przeka¿ regu³y do paska inicjatywy
        if (initiativeBar)
        {
            initiativeBar.highestOnLeft = _session.rules.highestOnLeft;
            initiativeBar.RefreshSortWithRandomTies();
        }

        // Tu mo¿esz zastosowaæ parametry sto³u (grid, token scale) jeœli masz te systemy gotowe.
        // Np. GridOverlayLines.cellSize = _session.table.cellSize;
    }

    List<ActorDTO> ReadActorsFromRegistry()
    {
        var outList = new List<ActorDTO>();
        if (registry == null || registry.actors == null) return outList;

        foreach (var a in registry.actors)
        {
            if (a == null) continue;
            outList.Add(new ActorDTO
            {
                actorName = a.actorName,
                hp = a.hp,
                hpMax = a.hpMax,
                portraitPath = null,             // <— NA RAZIE nie zapisujemy œcie¿ki
                sheetsFolder = a.sheetResourceFolder
            });
        }
        return outList;
    }

    // === Groups API for ManageGroupsPanel ===
    public System.Collections.Generic.List<GroupDTO> GetGroupsCopy()
    {
        return (_session != null && _session.groups != null)
            ? new System.Collections.Generic.List<GroupDTO>(_session.groups)
            : new System.Collections.Generic.List<GroupDTO>();
    }

    public void ApplyGroupsFrom(System.Collections.Generic.List<GroupDTO> groups)
    {
        if (_session == null) _session = new SessionData();
        _session.groups = (groups != null) ? groups : new System.Collections.Generic.List<GroupDTO>();

        // Jeœli masz gdzieœ wizualizacjê grup w GameSetup, mo¿esz j¹ tu odœwie¿yæ:
        // RebuildGroupsUI();
    }


}
