using UnityEngine;

public static class UserPrefsStore
{
    public static UserPrefs Current { get; private set; } = new UserPrefs();

    // Domyœlny katalog zapisu prefsów – jak dot¹d
    static string PrefsFile =>
#if UNITY_EDITOR
        System.IO.Path.Combine(PathConfig.ProjectSavesRoot, "UserPrefs.json");
#else
        System.IO.Path.Combine(Application.persistentDataPath, "UserPrefs.json");
#endif

    public static void Load()
    {
        var loaded = JsonIO.Load<UserPrefs>(PrefsFile);
        Current = loaded ?? new UserPrefs();
        // Nie nadpisujemy pól œcie¿ek – PathConfig zapewni domyœlne “on the fly”
    }

    public static void Save()
    {
        JsonIO.Save(PrefsFile, Current);
    }
}
