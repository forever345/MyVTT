// ActorStoreExt.cs
using System;
using System.Collections.Generic;
using UnityEngine;

public static class ActorStoreExt
{
    public static bool TryGet(this IActorStore store, string actor, string key, out string value)
    {
        value = null;
        var dto = store?.Find(actor);
        if (dto?.sheetValues == null) return false;
        return dto.sheetValues.TryGetValue(key, out value);
    }

    public static void Set(this IActorStore store, string actor, string key, string value)
    {
        if (store == null || string.IsNullOrWhiteSpace(actor) || string.IsNullOrWhiteSpace(key)) return;

        store.Touch(actor, dto =>
        {
            dto.actorName ??= actor;

            dto.sheetValues ??= new Dictionary<string, string>(StringComparer.Ordinal);
            dto.sheetValues[key] = value ?? string.Empty;

            // prymitywy zsynchronizowane z arkusza
            if (key == "MaxHP" && int.TryParse(value, out var vmax))
            {
                dto.hpMax = Mathf.Max(1, vmax);
                dto.hp = Mathf.Clamp(dto.hp, 0, dto.hpMax);
            }
            else if (key == "HP" && int.TryParse(value, out var vhp))
            {
                dto.hp = Mathf.Clamp(vhp, 0, Mathf.Max(1, dto.hpMax));
            }
            else if ((key == "Initiative" || key == "Init") && int.TryParse(value, out var vinit))
            {
                dto.initiative = vinit;
            }
        });
    }

    public static Dictionary<string, string> SnapshotValues(this IActorStore store, string actor)
    {
        var dto = store?.Find(actor);
        return dto?.sheetValues != null
            ? new Dictionary<string, string>(dto.sheetValues)
            : new Dictionary<string, string>();
    }

    public static List<FieldRecord> SnapshotLayout(this IActorStore store, string actor)
    {
        var dto = store?.Find(actor);
        return dto?.sheetLayoutRecords != null
            ? new List<FieldRecord>(dto.sheetLayoutRecords)
            : new List<FieldRecord>();
    }
}
