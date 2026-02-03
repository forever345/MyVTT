using System;
using UnityEngine;

public class GameState : MonoBehaviour, IActorStore
{
    public static GameState Instance { get; private set; }

    public static string SessionFileAbs =>
    System.IO.Path.Combine(PathConfig.SavesRootFullPath, "Session.json");

    [Header("Active session (loaded/saved to JSON)")]
    public SessionData session = new SessionData();

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        // (opcjonalnie) DontDestroyOnLoad(gameObject);

        UserPrefsStore.Load(); // <-- wczytaj UserPrefs.json na start
                               // (opcjonalnie) DontDestroyOnLoad(gameObject);
    }

    public ActorDTO Find(string actorName) =>
        GameState.Instance?.FindActorDTOByName(actorName);

    public void Touch(string actorName, Action<ActorDTO> mutator) =>
        GameState.Instance?.TouchActorDTO(actorName, mutator);

    public ActorDTO FindActorDTOByName(string actorName)
    {
        if (session?.actors == null) return null;
        return session.actors.Find(a => a != null && a.actorName == actorName);
    }

    public void TouchActorDTO(string actorName, System.Action<ActorDTO> mutator)
    {
        if (mutator == null) return;
        var dto = FindActorDTOByName(actorName);
        if (dto == null)
        {
            dto = new ActorDTO { actorName = actorName };
            session.actors.Add(dto);
        }
        mutator(dto);
    }

    public void RenameActorDTO(string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName)) return;

        var dto = FindActorDTOByName(oldName);
        if (dto != null)
            dto.actorName = newName;
    }

    public void SaveSession()
    {
        JsonIO.SaveAbs(SessionFileAbs, session);
    }

    public void LoadSession()
    {
        var s = JsonIO.LoadAbs<SessionData>(SessionFileAbs);
        if (s != null) session = s;
    }

    public void RemoveActorDTO(string actorName)
    {
        if (session?.actors == null || string.IsNullOrWhiteSpace(actorName)) return;
        session.actors.RemoveAll(a => a != null && a.actorName == actorName);
    }
}
