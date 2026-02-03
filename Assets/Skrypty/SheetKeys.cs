public static class SheetKeys
{
    public const string HP = "HP";
    public const string MaxHP = "MaxHP";
    public const string Initiative = "Initiative";
    public const string Init = "Init";
    public const string Portrait = "Portrait";
    public const string Name = "Name";
    public const string SheetsFolder = "SheetsFolder";   // <<< NOWE

    public static string Normalize(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return key;

        var original = key.Trim();
        var compact = original.ToLowerInvariant()
                              .Replace("-", "")
                              .Replace("_", "");

        // HP
        if (compact == "hp") return HP;

        // MaxHP
        if (compact == "maxhp" || compact == "hpmax" || compact == "maximalhp" || compact == "maxhealth" || compact == "hpmaximum")
            return MaxHP;

        // Initiative / Init
        if (compact == "initiative" || compact == "init" || compact == "initiativevalue")
            return Initiative;

        // Portrait
        if (compact == "portrait" || compact == "avatar" || compact == "face")
            return Portrait;

        // Name
        if (compact == "name" || compact == "actorname" || compact == "displayname")
            return Name;

        // SheetsFolder – obsłuż kilka wariantów
        if (compact == "sheetsfolder"
         || compact == "sheetfolder"
         || compact == "sheets"
         || compact == "sheetspath"
         || compact == "sheetresourcefolder"
         || compact == "sheetresource")
            return SheetsFolder;

        // Nieznane – zostaw oryginał
        return original;
    }
}
