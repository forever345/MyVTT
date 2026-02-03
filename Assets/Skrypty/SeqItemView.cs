using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SeqItemView : MonoBehaviour
{
    [Header("Refs")]
    public Image icon;
    public TMP_Text label;

    // dane, które chcesz przenieœæ z lewego panelu (np. nazwa/ID/œcie¿ka)
    [HideInInspector] public string sourceId;

    public void Setup(Sprite sprite, string title, string id = null)
    {
        if (icon) { icon.sprite = sprite; icon.preserveAspect = true; }
        if (label) { label.text = title ?? ""; }
        sourceId = id;
    }
}