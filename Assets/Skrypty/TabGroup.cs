using UnityEngine;
using UnityEngine.UI;

public class TabGroup : MonoBehaviour
{
    public Button btnLibrary, btnCompendium;
    public GameObject viewLibrary, viewCompendium;

    void Awake()
    {
        if (btnLibrary) btnLibrary.onClick.AddListener(() => SetTab(true));
        if (btnCompendium) btnCompendium.onClick.AddListener(() => SetTab(true));
        SetTab(true);
    }

    void SetTab(bool lib)
    {
        if (viewLibrary) viewLibrary.SetActive(lib);
        if (viewCompendium) viewCompendium.SetActive(!lib);
        if (btnLibrary) btnLibrary.interactable = !lib;
        if (btnCompendium) btnCompendium.interactable = lib;
    }
}