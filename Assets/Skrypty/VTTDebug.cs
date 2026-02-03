using UnityEngine;

public static class VTTDebug
{
    // Jedna globalna flaga – tym sterujesz ca³¹ „szyn¹” logów z poni¿szych patchy.
    public static bool UI_TRACE = true;

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    public static void Log(string msg)
    {
        if (UI_TRACE) Debug.Log(msg);
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    public static void Warn(string msg)
    {
        if (UI_TRACE) Debug.LogWarning(msg);
    }
}
