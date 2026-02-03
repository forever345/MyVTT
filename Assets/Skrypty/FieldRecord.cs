using UnityEngine;

[System.Serializable]
public class FieldRecord
{
    public string id;
    public string type;
    public string text;
    public Vector2 anchoredPosition;
    public Vector2 sizeDelta;
    public Vector2 anchorMin;
    public Vector2 anchorMax;
    public Vector2 pivot;
    public int fontSize;
    public bool interactable;
    public bool readOnly;
    public string textWrappingMode; // "Normal", "NoWrap", "PreserveWhitespace" itp.
    public string materialName;
    public int pageIndex; // numer strony, do której nale¿y rekord
}
