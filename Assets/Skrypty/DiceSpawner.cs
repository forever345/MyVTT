using System.Collections.Generic;
using UnityEngine;

public class DiceSpawner : MonoBehaviour
{
    [System.Serializable]
    public enum DiceId { D4, D6, D8, D10, D12, D20 }

    [System.Serializable]
    public struct DiceEntry
    {
        public DiceId id;
        public int count;
    }

    [Header("Spawn (Transform opcjonalny)")]
    public Transform spawnPoint;                 // możesz zostawić puste, gdy używasz SpawnPoolAt(...)
    public Vector3 throwDir = new Vector3(0.6f, 1f, 0.5f);
    public float throwForce = 4f;
    public float randomSpin = 6f;
    public float spawnSpread = 0.12f;            // rozrzut startowy w płaszczyźnie
    public float spawnLift = 0.05f;              // lekkie uniesienie

    // ścieżki względem Assets/Resources/
    static readonly Dictionary<DiceId, string> PathById = new()
    {
        { DiceId.D4,  "Prefabs/Dice/D4"  },
        { DiceId.D6,  "Prefabs/Dice/D6"  },
        { DiceId.D8,  "Prefabs/Dice/D8"  },
        { DiceId.D10, "Prefabs/Dice/D10" },
        { DiceId.D12, "Prefabs/Dice/D12" },
        { DiceId.D20, "Prefabs/Dice/D20" },
    };

    // — ostatni spawn, używany przez ResetAllToSpawn —
    private Vector3 _lastSpawnPos;
    private Quaternion _lastSpawnRot = Quaternion.identity;
    private bool _hasLastSpawn;

    [SerializeField] private bool _debugLogs = false; // włącz w Inspectorze, jeśli chcesz logi

    private void SetLastSpawn(Vector3 pos, Quaternion rot)
    {
        _lastSpawnPos = pos;
        _lastSpawnRot = rot;
        _hasLastSpawn = true;
        if (_debugLogs) Debug.Log($"[DiceSpawner#{GetInstanceID()}] SetLastSpawn pos={pos} rot={rot.eulerAngles}");
    }

    // ===== standardowy spawn używający spawnPoint (jeśli ustawiony) =====
    public void SpawnPool(IEnumerable<DiceEntry> pool)
    {
        if (pool == null) return;
        foreach (var e in pool)
        {
            for (int i = 0; i < e.count; i++)
                SpawnOne(e.id);
        }
    }

    public GameObject SpawnOne(DiceId id)
    {
        Vector3 basePos = spawnPoint ? spawnPoint.position : transform.position;
        Quaternion rot = spawnPoint ? spawnPoint.rotation : Quaternion.identity;
        SetLastSpawn(basePos, rot);
        return SpawnOneAt(id, basePos);
    }

    // ===== wariant „na współrzędnych” (bez obiektu w hierarchii) =====
    public void SpawnPoolAt(IEnumerable<DiceEntry> pool, Vector3 basePos)
    {
        SetLastSpawn(basePos, Quaternion.identity);
        if (pool == null) return;
        foreach (var e in pool)
        {
            for (int i = 0; i < e.count; i++)
                SpawnOneAt(e.id, basePos);
        }
    }

    public GameObject SpawnOneAt(DiceId id, Vector3 basePos)
    {
        if (!PathById.TryGetValue(id, out var path))
        {
            Debug.LogError($"[DiceSpawner] Brak mapowania dla {id}");
            return null;
        }

        var prefab = Resources.Load<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogError($"[DiceSpawner] Nie znaleziono prefaba: Assets/Resources/{path}.prefab");
            return null;
        }

        // lekki rozrzut
        Vector2 r = Random.insideUnitCircle * spawnSpread;
        var pos = basePos + new Vector3(r.x, spawnLift, r.y);
        var rot = Random.rotation;

        var go = Instantiate(prefab, pos, rot);

        // rzut + „twardsza” fizyka
        if (go.TryGetComponent<Rigidbody>(out var rb))
        {
            // tryb kolizji (CCD)
            // ContinuousDynamic jest OK dla dynamic RB; Speculative też bywa dobre
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            // solver
            rb.solverIterations = Mathf.Max(rb.solverIterations, 12);
            rb.solverVelocityIterations = Mathf.Max(rb.solverVelocityIterations, 12);

#if UNITY_2019_3_OR_NEWER
            rb.maxDepenetrationVelocity = Mathf.Max(rb.maxDepenetrationVelocity, 20f);
#endif
            rb.maxAngularVelocity = Mathf.Max(rb.maxAngularVelocity, 50f);

#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = Vector3.zero;
#else
        rb.velocity = Vector3.zero;
#endif
            rb.angularVelocity = Vector3.zero;

            rb.AddForce(throwDir.normalized * throwForce, ForceMode.Impulse);
            rb.AddTorque(Random.onUnitSphere * randomSpin, ForceMode.Impulse);
        }

        if (go.TryGetComponent<DiceResult>(out var dr))
            dr.NotifyThrown();

        return go;
    }

    public void ResetAllToSpawn(bool includeInactive = false)
    {
        Vector3 pos = spawnPoint ? spawnPoint.position : (_hasLastSpawn ? _lastSpawnPos : transform.position);
        Quaternion rot = spawnPoint ? spawnPoint.rotation : (_hasLastSpawn ? _lastSpawnRot : Quaternion.identity);
        if (_debugLogs) Debug.Log($"[DiceSpawner#{GetInstanceID()}] RESET → pos={pos} rot={rot.eulerAngles} hasLast={_hasLastSpawn}");

        // — pobieranie wszystkich kości (zgodnie z wersją Unity) —
#if UNITY_2023_1_OR_NEWER
        var allDice = includeInactive
            ? Object.FindObjectsByType<DiceResult>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            : Object.FindObjectsByType<DiceResult>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
#else
        var allDice = Object.FindObjectsOfType<DiceResult>();
#endif

        foreach (var d in allDice)
        {
            var rb = d.GetComponent<Rigidbody>();
            if (rb)
            {
                // — zerowanie prędkości (zgodnie z wersją Unity) —
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = Vector3.zero;
#else
                rb.velocity = Vector3.zero;
#endif
                rb.angularVelocity = Vector3.zero;
            }

            d.transform.SetPositionAndRotation(pos, rot);

            if (rb) rb.Sleep();
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (_hasLastSpawn)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(_lastSpawnPos + Vector3.up * 0.1f, 0.1f);
        }
    }
#endif

    public void ClearAllDice(bool includeInactive = false)
    {
#if UNITY_2023_1_OR_NEWER
        var dice = Object.FindObjectsByType<DiceResult>(
            includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
#else
    var dice = Object.FindObjectsOfType<DiceResult>();
#endif
        foreach (var d in dice)
            if (d) Destroy(d.gameObject);
    }

    public void ClearAllDiceAndCups(bool includeInactive = false)
    {
        ClearAllDice(includeInactive);

#if UNITY_2023_1_OR_NEWER
        var cups = Object.FindObjectsByType<DiceCupController>(
            includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
#else
    var cups = Object.FindObjectsOfType<DiceCupController>();
#endif
        foreach (var c in cups)
            if (c) Destroy(c.gameObject);
    }

    public void SpawnPoolInCup(IEnumerable<DiceEntry> pool, DiceCupController cup)
    {
        if (pool == null || !cup) return;
        foreach (var e in pool)
        {
            for (int i = 0; i < e.count; i++)
            {
                var basePos = cup.RandomPointInside();
                SpawnOneAt(e.id, basePos);
            }
        }
    }
}