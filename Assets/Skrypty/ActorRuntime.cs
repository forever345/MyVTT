using UnityEngine;

[DisallowMultipleComponent]
public class ActorRuntime : MonoBehaviour
{
    [Header("Actor Data")]
    public string actorName = "New Actor";
    public int hp = 10;
    public int hpMax = 10;
    public Sprite portrait;

    [Header("Sheets")]
    [Tooltip("Folder w Resources, np. \"Sheets/Alia\". Gdy ustawiony, strony ³aduj¹ siê automatycznie.")]
    public string sheetResourceFolder = "";   // np. "Sheets/Alia"
    [Tooltip("Rêcznie przypisane strony arkusza (jeœli podane, maj¹ pierwszeñstwo przed folderem).")]
    public Sprite[] sheetPages;

    [Header("Registry (optional)")]
    [Tooltip("Opcjonalnie jawne przypiêcie rejestru. Jeœli puste, znajdziemy pierwszy w scenie.")]
    public ActorsRegistry registry;

    void OnEnable()
    {
        if (!registry)
        {
            // Unity 2022.3+: preferowany FindFirstObjectByType
#if UNITY_2022_3_OR_NEWER
            registry = FindFirstObjectByType<ActorsRegistry>();
#else
            registry = FindObjectOfType<ActorsRegistry>();
#endif
        }
        if (registry) registry.RegisterRuntime(this);
        ClampHP();
    }

    void OnDisable()
    {
        if (!registry)
        {
#if UNITY_2022_3_OR_NEWER
            registry = FindFirstObjectByType<ActorsRegistry>();
#else
            registry = FindObjectOfType<ActorsRegistry>();
#endif
        }
        if (registry) registry.UnregisterRuntime(this);
    }

    void OnValidate()
    {
        ClampHP();
    }

    void ClampHP()
    {
        hpMax = Mathf.Max(1, hpMax);
        hp = Mathf.Clamp(hp, 0, hpMax);
    }

    /// <summary>Opcjonalny helper do bezpiecznej zmiany HP/Max z jednego miejsca.</summary>
    public void SetHP(int newHP, int newMax)
    {
        hpMax = Mathf.Max(1, newMax);
        hp = Mathf.Clamp(newHP, 0, hpMax);
    }

    /// <summary>Konwersja na model u¿ywany przez UI (ActorBar/Sheet).</summary>
    public ActorBarController.ActorInfo ToActorInfo()
    {
        var info = new ActorBarController.ActorInfo
        {
            actorName = string.IsNullOrWhiteSpace(actorName) ? gameObject.name : actorName,
            hp = hp,
            hpMax = hpMax,
            portrait = portrait,
            sheetPages = sheetPages,                 // v1: jeœli przypiête rêcznie — trafi¹ do panelu
            sheetResourceFolder = sheetResourceFolder
        };
        return info;
    }
}
