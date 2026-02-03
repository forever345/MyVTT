using System;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class UserPrefs
{
    public string language = "en";
    public string theme = "dark";
    public bool autoSave = true;
    public float masterVolume = 0.8f;
    public float musicVolume = 0.6f;
    public float sfxVolume = 0.8f;

    public float gridCellSizePref = 1f;
    public Color gridColorPref = Color.white;

    // NOWE – ścieżki
    public string characterTemplatesDir; // np. .../_GameSaves/CharacterTemplates
    public string actorSheetsDir;        // np. .../_GameSaves/Sheets
}

[Serializable]
public class SessionData
{
    public string title = "New Session";

    public List<ActorDTO> actors = new();

    // >>> DODANE: lista grup w sesji
    public List<GroupDTO> groups = new();

    public InitiativeRules rules = new();
    public TableConfig table = new();
    public string notes = "";
}

[Serializable]
public class ActorDTO
{
    public string actorName;       // zamiast name
    public int hp;
    public int hpMax;
    public int initiative;

    // ścieżki do serializacji
    public string portraitPath;
    public string sheetsFolder;

    // runtime wartości
    [NonSerialized] public Sprite portrait;
    [NonSerialized] public Sprite[] sheetPages;
    [NonSerialized] public string sheetResourceFolder;

    // NOWE: wartości pól i layout
    public Dictionary<string, string> sheetValues = new();
    public List<FieldRecord> sheetLayoutRecords;
}


[Serializable]
public class InitiativeRules
{
    public bool highestOnLeft = true;
    public bool randomizeTies = true;
    public bool autoRollOnStart = false;
}

[Serializable]
public class TableConfig
{
    public float cellSize = 1f;
    public Color gridColor = Color.white;
    public float tokenScale = 1f;
}

[Serializable]
public class GroupDTO
{
    public string id;
    public string name = "Group";
    public Color color = Color.cyan;
    public List<string> members = new(); // ← listujemy po NAZWACH aktorów (MVP)
}

[Serializable]
public class ActorInfo
{
    public string actorName;
    public int hp;
    public int hpMax;
    public Sprite portrait;
    public string sheetResourceFolder;
    public Sprite[] sheetPages;
}

[Serializable]
public class ActorManifest
{
    public int version = 1;
    public string actorName;
    public string templateName;      // gdy layoutMode == "template"
    public string layoutMode;        // "template" | "snapshot"
    public string portrait;          // "assets/portrait.png" (ścieżka względna)
    public List<string> pages;       // np. ["assets/sheets/page_001.png", ...]
    public string notes;             // opcjonalnie
}