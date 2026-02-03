using System;
using System.Collections.Generic;
using UnityEngine;

public class DTOValuesEndpoint : MonoBehaviour, IActorValueEndpoint
{
    [Header("Binding")]
    public string actorId;
    [Tooltip("Jakie klucze synchronizujemy (np. HP, MaxHP, Initiative, Name...)")]
    public List<string> keys = new List<string>();

    public event Action<IActorValueEndpoint, string, string, ValueOrigin> OnValueChanged;

    public string ActorId => actorId;

    void OnEnable()
    {
#if UNITY_2022_3_OR_NEWER
        var bridge = FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
        var bridge = FindObjectOfType<ActorValueBridge>();
#endif
        bridge?.TryRegister(this);
    }

    void OnDisable()
    {
#if UNITY_2022_3_OR_NEWER
        var bridge = FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
        var bridge = FindObjectOfType<ActorValueBridge>();
#endif
        bridge?.TryUnregister(this);
    }

    public bool CanAccept(string key)
        => !string.IsNullOrWhiteSpace(key) && (keys == null || keys.Count == 0 || keys.Contains(key));

    public string ReadValue(string key)
    {
        if (!CanAccept(key) || string.IsNullOrWhiteSpace(actorId)) return null;
        var dto = GameState.Instance?.FindActorDTOByName(actorId);
        if (dto == null) return null;

        if (dto.sheetValues != null && dto.sheetValues.TryGetValue(key, out var v))
            return v;

        // fallback z prymitywów
        if (key == "HP") return dto.hp.ToString();
        if (key == "MaxHP") return dto.hpMax.ToString();
        if (key == "Initiative") return dto.initiative.ToString();
        if (key == "Name") return dto.actorName;

        return null;
    }

    public string GetValue(string key) => ReadValue(key);

    public void WriteValue(string key, string value, ValueOrigin origin)
    {
        // deleguj do SetValue (alias bez origin)
        SetValue(key, value);
    }

    public void SetValue(string key, string value)
    {
        if (!CanAccept(key) || string.IsNullOrWhiteSpace(actorId)) return;

        var gs = GameState.Instance;
        if (gs == null) return;

        gs.TouchActorDTO(actorId, dto =>
        {
            dto.sheetValues ??= new Dictionary<string, string>(StringComparer.Ordinal);
            dto.sheetValues[key] = value ?? "";

            // mapowanie znanych kluczy na prymitywy:
            if (key == "HP" && int.TryParse(value, out var hp)) dto.hp = hp;
            else if (key == "MaxHP" && int.TryParse(value, out var hpMax)) dto.hpMax = hpMax;
            else if ((key == "Initiative" || key == "Init") && int.TryParse(value, out var init)) dto.initiative = init;
            else if (key == "Name" && !string.IsNullOrWhiteSpace(value)) dto.actorName = value;
        });

        gs.SaveSession();

        // jeśli to lokalna zmiana (z DTO), możesz wysłać event, ale zwykle mostek pcha do DTO,
        // a DTO nie musi „odbijac” — zależnie od architektury:
        OnValueChanged?.Invoke(this, key, value, ValueOrigin.DTO);
    }
}
