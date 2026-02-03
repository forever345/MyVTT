using UnityEngine;

[DefaultExecutionOrder(-1000)]
public class TempActorsBootstrap : MonoBehaviour
{
    [Tooltip("Czyœci _GameSaves/TempActors przy starcie sceny.")]
    public bool cleanOnStart = true;

    void Awake()
    {
        if (cleanOnStart)
            PathConfig.CleanTempActorsRoot();
    }
}