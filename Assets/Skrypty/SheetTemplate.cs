using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "VTT/Sheets/Template", fileName = "SheetTemplate")]
public class SheetTemplate : ScriptableObject
{
    public List<FieldDef> fields = new();
}

[Serializable]
public enum SheetFieldType { Text, Number, Checkbox }

[Serializable]
public class FieldDef
{
    public string key;                 // unikalny klucz, np. "attrs.str"
    public SheetFieldType type = SheetFieldType.Text;

    // Znormalizowany prostok¹t na stronie (0..1) wzglêdem Page
    public Vector2 normPos = new Vector2(0.5f, 0.5f);  // œrodek
    public Vector2 normSize = new Vector2(0.2f, 0.05f); // szer x wys

    // Wygl¹d / default
    public string defaultText = "";
    public bool defaultBool = false;
    public int defaultNumber = 0;
}
