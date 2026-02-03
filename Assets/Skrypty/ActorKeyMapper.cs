public static class ActorKeyMapper
{
    public static bool TryReadPrimitive(ActorDTO dto, string key, out string value)
    {
        value = null;
        if (dto == null || string.IsNullOrWhiteSpace(key)) return false;

        key = SheetKeys.Normalize(key);

        if (key == SheetKeys.HP) { value = dto.hp.ToString(); return true; }
        if (key == SheetKeys.MaxHP) { value = dto.hpMax.ToString(); return true; }
        if (key == SheetKeys.Initiative) { value = dto.initiative.ToString(); return true; }
        if (key == SheetKeys.Name) { value = dto.actorName ?? string.Empty; return true; }
        if (key == SheetKeys.Portrait) { value = dto.portraitPath ?? string.Empty; return true; }

        return false;
    }

    // (opcjonalnie) jeœli masz zapis prymitywów – tu celowo NIE zapisujemy Name,
    // ¿eby nie robiæ rename przez overlay. Portrait, HP, MaxHP, Initiative – tak.
    public static bool TryWritePrimitive(ActorDTO dto, string key, string v)
    {
        if (dto == null || string.IsNullOrWhiteSpace(key)) return false;

        key = SheetKeys.Normalize(key);

        if (key == SheetKeys.HP && int.TryParse(v, out var hp))
        {
            dto.hp = UnityEngine.Mathf.Clamp(hp, 0, System.Math.Max(1, dto.hpMax));
            return true;
        }
        if (key == SheetKeys.MaxHP && int.TryParse(v, out var mx))
        {
            dto.hpMax = System.Math.Max(1, mx);
            dto.hp = UnityEngine.Mathf.Clamp(dto.hp, 0, dto.hpMax);
            return true;
        }
        if (key == SheetKeys.Initiative && int.TryParse(v, out var init))
        {
            dto.initiative = init; return true;
        }
        if (key == SheetKeys.Portrait)
        {
            dto.portraitPath = v ?? string.Empty; return true;
        }

        // Name celowo pomijamy (read-only z SSOT)
        return false;
    }
}
