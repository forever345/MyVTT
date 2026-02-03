using UnityEngine;

public interface IActorValueSinkPull
{
    /// <summary>
    /// Poproœ sink, aby sam odczyta³ aktualn¹ wartoœæ z SSOT (store) i odœwie¿y³ UI.
    /// </summary>
    void PullFromStore(string actorId, string key, IActorStore store);
}
