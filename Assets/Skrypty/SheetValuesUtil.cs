using System;
using System.Collections.Generic;
using UnityEngine;

public static class SheetValuesUtil
{
    // Zbiera wartości w kolejności: overlay → dto.sheetValues → runtime → domyślne
    public static Dictionary<string, string> CollectValues(
        ActorRuntime runtime,
        ActorDTO dto,
        SheetOverlayController overlay = null,
        int? defaultHp = null,
        int? defaultHpMax = null,
        int? defaultInitiative = null)
    {
        var dst = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // 1) OVERLAY
        if (overlay && overlay.gameObject.activeInHierarchy)
        {
            try
            {
                var ov = overlay.ReadValues();
                if (ov != null) MergeOverwrite(dst, ov);
            }
            catch { /* ignore */ }
        }

        // 2) DTO
        if (dto?.sheetValues != null && dto.sheetValues.Count > 0)
            MergeIfMissing(dst, dto.sheetValues);

        // 3) RUNTIME (HP/MaxHP/Initiative/Name)
        if (runtime)
        {
            TryPutIfMissing(dst, "HP", ReadInt(runtime, "hp", "HP")?.ToString());
            TryPutIfMissing(dst, "MaxHP", ReadInt(runtime, "hpMax", "HPMax")?.ToString());
            TryPutIfMissing(dst, "Name", ReadString(runtime, "displayName", "actorName") ?? runtime.name);
            TryPutIfMissing(dst, "Initiative", ReadInt(runtime, "initiative", "Initiative")?.ToString());
        }

        // 4) DTO liczby (jeśli trzymasz)
        if (dto != null)
        {
            TryPutIfMissing(dst, "HP", dto.hp.ToString());
            TryPutIfMissing(dst, "MaxHP", Mathf.Max(1, dto.hpMax).ToString());
            // Jeśli dodasz kiedyś Initiative w DTO — dopisz tu.
        }

        // 5) DEFAULTS
        TryPutIfMissing(dst, "HP", defaultHp?.ToString());
        TryPutIfMissing(dst, "MaxHP", defaultHpMax?.ToString());
        TryPutIfMissing(dst, "Initiative", defaultInitiative?.ToString());

        // sanity: MaxHP ≥ 1, HP w [0..MaxHP]
        if (!dst.TryGetValue("MaxHP", out var hpMaxStr) || !int.TryParse(hpMaxStr, out var hpMax) || hpMax < 1)
            dst["MaxHP"] = "1";

        if (!dst.TryGetValue("HP", out var hpStr) || !int.TryParse(hpStr, out var hp))
            dst["HP"] = "0";
        else
            dst["HP"] = Mathf.Clamp(hp, 0, int.Parse(dst["MaxHP"])).ToString();

        return dst;
    }

    // ===== helpers =====

    static void MergeOverwrite(Dictionary<string, string> dst, Dictionary<string, string> src)
    {
        foreach (var kv in src) dst[kv.Key] = kv.Value ?? "";
    }

    static void MergeIfMissing(Dictionary<string, string> dst, Dictionary<string, string> src)
    {
        foreach (var kv in src) if (!dst.ContainsKey(kv.Key)) dst[kv.Key] = kv.Value ?? "";
    }

    static void TryPutIfMissing(Dictionary<string, string> dst, string key, string val)
    {
        if (string.IsNullOrEmpty(key) || val == null) return;
        if (!dst.ContainsKey(key)) dst[key] = val;
    }

    static int? ReadInt(object obj, params string[] names)
    {
        if (obj == null) return null;
        var t = obj.GetType();
        foreach (var n in names)
        {
            try
            {
                var f = t.GetField(n) ?? t.GetField("_" + n);
                if (f != null) return (int)f.GetValue(obj);
                var p = t.GetProperty(n);
                if (p != null) return (int)p.GetValue(obj, null);
            }
            catch { }
        }
        return null;
    }

    static string ReadString(object obj, params string[] names)
    {
        if (obj == null) return null;
        var t = obj.GetType();
        foreach (var n in names)
        {
            try
            {
                var f = t.GetField(n) ?? t.GetField("_" + n);
                if (f != null) return f.GetValue(obj) as string;
                var p = t.GetProperty(n);
                if (p != null) return p.GetValue(obj, null) as string;
            }
            catch { }
        }
        return null;
    }
}
