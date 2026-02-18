using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CompendiumPanelController : MonoBehaviour
{
    [Header("Core / Panel")]
    [SerializeField] private UIPanel panel;
    [SerializeField] private GameObject backdrop;

    [Header("Header")]
    [SerializeField] private GameObject loadingSpinner;
    [SerializeField] private TMP_Text title;
    [SerializeField] private Button btnClose;

    [Header("Body / Main Page Viewport")]
    [SerializeField] private Image pageImage;

    [Header("Footer / Pager")]
    [SerializeField] private Button btnPrev;
    [SerializeField] private TMP_InputField inpPageCounter;
    [SerializeField] private Button btnNext;

    [Header("Helpers")]
    [SerializeField] private SheetZoomController zoomController;

    // --- Runtime ---
    private int page = 1;
    private int pageCount = 1;
    private bool isLoading = false;

    // ================= PUBLIC API =================

    public void Open()
    {
        panel?.Show(true);
        page = 1;
        pageCount = 1;
        ApplyHeaderText("Compendium (no PDF backend)");
        UpdatePagerUI();
        ShowPlaceholderPage();
    }

    public void Close()
    {
        panel?.Show(false);
    }

    public void Next() => GoToPage(page + 1);
    public void Prev() => GoToPage(page - 1);

    public void ResetZoom() => zoomController?.ResetZoom();

    public void GoToPage(int p)
    {
        p = Mathf.Clamp(p, 1, pageCount);
        page = p;
        UpdatePagerUI();
    }

    // ================= UNITY =================

    private void Awake()
    {
        BindUI();
        UpdatePagerUI();
    }

    // ================= UI =================

    private void BindUI()
    {
        if (btnClose) btnClose.onClick.AddListener(Close);
        if (btnPrev) btnPrev.onClick.AddListener(Prev);
        if (btnNext) btnNext.onClick.AddListener(Next);

        if (inpPageCounter)
            inpPageCounter.onSubmit.AddListener(OnSubmitPageCounter);
    }

    private void OnSubmitPageCounter(string text)
    {
        if (int.TryParse(text, out var p))
            GoToPage(p);
        else
            UpdatePagerUI();
    }

    private void UpdatePagerUI()
    {
        if (inpPageCounter)
            inpPageCounter.text = page.ToString();

        if (btnPrev)
            btnPrev.interactable = page > 1;

        if (btnNext)
            btnNext.interactable = page < pageCount;
    }

    private void ApplyHeaderText(string t)
    {
        if (title) title.text = t ?? "";
    }

    private void ShowPlaceholderPage()
    {
        if (!pageImage) return;

        // tworzymy prostą teksturę placeholder
        Texture2D tex = new Texture2D(512, 512);
        Color fill = new Color(0.15f, 0.15f, 0.18f);

        for (int y = 0; y < tex.height; y++)
            for (int x = 0; x < tex.width; x++)
                tex.SetPixel(x, y, fill);

        tex.Apply();

        Sprite sprite = Sprite.Create(
            tex,
            new Rect(0, 0, tex.width, tex.height),
            new Vector2(0.5f, 0.5f)
        );

        pageImage.sprite = sprite;
    }
}
