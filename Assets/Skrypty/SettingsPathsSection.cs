using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SettingsPathsSection : MonoBehaviour
{
    [Header("UI")]
    public TMP_Dropdown ddmTarget;     // 0 = Character Templates, 1 = Actor Sheets
    public TMP_InputField inputPath;
    public Button btnReveal;
    public Button btnReset;

    // Wewnêtrzna enumeracja tylko do mapowania indeksów dropdowna
    private const int IDX_TEMPLATES = 0;
    private const int IDX_ACTOR_SHEETS = 1;

    // Bufor aktualnie za³adowanych preferencji (wypychany z SettingsPanelController.RefreshUIFromPrefs)
    private UserPrefs _lastLoaded;

    void OnEnable()
    {
        EnsureDropdownOptions();
        WireButtons();
        // Gdy panel w³¹czy siê przed RefreshUIFromPrefs, nic nie rób — UI odœwie¿y siê potem
        if (_lastLoaded != null) RefreshFromPrefsForCurrentTarget();
    }

    // ==== API wywo³ywane z SettingsPanelController ====

    // Uzupe³nij UI na podstawie prefs (SettingsPanelController wo³a to przy otwieraniu okna)
    public void RefreshUIFromPrefs(UserPrefs prefs)
    {
        _lastLoaded = prefs ?? new UserPrefs();

        // Fallbacki do domyœlnych œcie¿ek jeœli puste
        if (string.IsNullOrWhiteSpace(_lastLoaded.characterTemplatesDir))
            _lastLoaded.characterTemplatesDir = PathConfig.DefaultCharacterTemplatesDirFullPath;
        if (string.IsNullOrWhiteSpace(_lastLoaded.actorSheetsDir))
            _lastLoaded.actorSheetsDir = PathConfig.DefaultActorSheetsDirFullPath;

        EnsureDropdownOptions();
        RefreshFromPrefsForCurrentTarget();
    }

    // Zbierz TYLKO bie¿¹c¹ edytowan¹ œcie¿kê z UI i wpisz do prefs
    public void PushUIToPrefs(UserPrefs prefs)
    {
        if (prefs == null || inputPath == null || ddmTarget == null) return;

        string txt = inputPath.text ?? "";

        if (ddmTarget.value == IDX_TEMPLATES)
            prefs.characterTemplatesDir = txt;
        else
            prefs.actorSheetsDir = txt;

        // (opcjonalnie) upewnij siê, ¿e folder istnieje
        if (!string.IsNullOrWhiteSpace(txt))
            PathConfig.EnsureFolder(txt);

        // zaktualizuj bufor, by prze³¹czanie opcji nie traci³o zmian
        _lastLoaded = prefs;
    }

    // ==== UI wiring ====

    void EnsureDropdownOptions()
    {
        if (!ddmTarget) return;

        ddmTarget.onValueChanged.RemoveListener(OnTargetChanged);

        // Jeœli brak opcji – wstaw
        if (ddmTarget.options == null || ddmTarget.options.Count == 0)
        {
            ddmTarget.options = new System.Collections.Generic.List<TMP_Dropdown.OptionData>
            {
                new TMP_Dropdown.OptionData("Character Templates"),
                new TMP_Dropdown.OptionData("Actor Sheets")
            };
            ddmTarget.value = 0;
            ddmTarget.RefreshShownValue();
        }

        ddmTarget.onValueChanged.AddListener(OnTargetChanged);
    }

    void WireButtons()
    {
        if (btnReveal)
        {
            btnReveal.onClick.RemoveAllListeners();
            btnReveal.onClick.AddListener(() =>
            {
                var p = CurrentPathString();
                if (!string.IsNullOrWhiteSpace(p))
                {
                    PathConfig.EnsureFolder(p);
                    PathConfig.RevealInExplorer(p);
                }
            });
        }

        if (btnReset)
        {
            btnReset.onClick.RemoveAllListeners();
            btnReset.onClick.AddListener(() =>
            {
                if (_lastLoaded == null) _lastLoaded = new UserPrefs();

                if (ddmTarget && ddmTarget.value == IDX_TEMPLATES)
                    _lastLoaded.characterTemplatesDir = PathConfig.DefaultCharacterTemplatesDirFullPath;
                else
                    _lastLoaded.actorSheetsDir = PathConfig.DefaultActorSheetsDirFullPath;

                RefreshFromPrefsForCurrentTarget();
            });
        }
    }

    void OnTargetChanged(int _)
    {
        RefreshFromPrefsForCurrentTarget();
    }

    // ==== Helpers ====

    void RefreshFromPrefsForCurrentTarget()
    {
        if (_lastLoaded == null || inputPath == null || ddmTarget == null) return;

        string currentPath = (ddmTarget.value == IDX_TEMPLATES)
            ? _lastLoaded.characterTemplatesDir
            : _lastLoaded.actorSheetsDir;

        if (string.IsNullOrWhiteSpace(currentPath))
        {
            currentPath = (ddmTarget.value == IDX_TEMPLATES)
                ? PathConfig.DefaultCharacterTemplatesDirFullPath
                : PathConfig.DefaultActorSheetsDirFullPath;
        }

        inputPath.SetTextWithoutNotify(PathConfig.NormalizeSlashes(currentPath));
    }

    string CurrentPathString()
    {
        if (inputPath == null) return null;
        return PathConfig.NormalizeSlashes(inputPath.text ?? "");
    }
}
