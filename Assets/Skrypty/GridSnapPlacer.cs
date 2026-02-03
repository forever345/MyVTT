using UnityEngine;
using System.Collections.Generic;

public class GridSnapPlacer : MonoBehaviour
{
    [Header("References")]
    public Camera cam;                 // zostaw puste -> znajdzie Main Camera
    public Collider ground;            // przypnij Plane/Pod³ogê (Collider)

    [Header("Grid")]
    public float cellSize = 1f;
    public Vector2Int minTile = new Vector2Int(-10, -10);
    public Vector2Int maxTile = new Vector2Int(10, 10);
    public bool useBounds = false;

    [Header("Origin siatki (jak w GridOverlayLines)")]
    [Tooltip("Jeœli ustawione, origin = X/Z tego obiektu.")]
    public Transform gridAnchor;
    [Tooltip("Fallback gdy anchor pusty: rêczny origin (X,Z).")]
    public Vector2 originWorld = Vector2.zero;

    [Header("Prefabs")]
    public GameObject tokenPrefab;     // jeœli przypiêty, u¿yjê go
    [Tooltip("Gdy tokenPrefab puste: wczyta Assets/Resources/<to>.prefab, np. Prefabs/Tokens/Token")]
    public string tokenResourcePath = "Prefabs/Tokens/Token";

    [Header("Highlight (podgl¹d kafla)")]
    public float lineWidth = 0.03f;

    [Header("Move")]
    public float pickLiftY = 0.15f;    // lekkie „podniesienie” przy zaznaczeniu

    // --- stan ---
    Vector2Int? selectedTile = null;
    GameObject selectedToken = null;
    Vector3 selectedOriginalPos;
    bool HasSelection => selectedToken != null;

    LineRenderer hl;
    Dictionary<Vector2Int, GameObject> occupied = new();
    float groundY;

    void Start()
    {
        if (!cam) cam = Camera.main;
        if (!ground)
        {
            Debug.LogWarning("GridSnapPlacer: ground (Collider) nie ustawiony.");
        }
        else
        {
            groundY = ground.bounds.min.y; // zwykle 0 dla Plane
        }

        // Podœwietlenie kafla (LineRenderer)
        var go = new GameObject("TileHighlight");
        hl = go.AddComponent<LineRenderer>();
        hl.positionCount = 5;               // 4 rogi + domkniêcie
        hl.useWorldSpace = true;
        hl.loop = false;
        hl.widthMultiplier = lineWidth;
        hl.material = new Material(Shader.Find("Sprites/Default")); // unlit
        hl.startColor = hl.endColor = new Color(1f, 0.9f, 0.2f, 1f);
        hl.enabled = false;

        EnsureTokenPrefabLoaded();
    }

    void Update()
    {
        if (!cam || !ground) return;

        PurgeNulls(); // usuñ wpisy po skasowanych tokenach

        if (!RayToGround(out Vector3 hit))
        {
            hl.enabled = false;
            return;
        }

        Vector2Int tile = WorldToTile(hit); // anchor-aware
        if (useBounds)
        {
            tile.x = Mathf.Clamp(tile.x, minTile.x, maxTile.x);
            tile.y = Mathf.Clamp(tile.y, minTile.y, maxTile.y);
        }

        Vector3 center = TileCenter(tile);  // anchor-aware
        DrawSquare(center, cellSize);
        hl.enabled = true;

        if (Input.GetMouseButtonDown(0))
        {
            switch (ToolState.Current)
            {
                case Tool.Place:
                    if (!occupied.ContainsKey(tile))
                    {
                        var prefab = GetTokenPrefab();
                        if (!prefab)
                        {
                            Debug.LogError($"GridSnapPlacer: Brak tokenPrefab oraz nie znaleziono Resources/{tokenResourcePath}.prefab");
                            break;
                        }
                        occupied[tile] = Instantiate(prefab, center, Quaternion.identity);
                    }
                    break;

                case Tool.Erase:
                    if (occupied.TryGetValue(tile, out var tokE) && tokE)
                    {
                        Destroy(tokE);
                        occupied.Remove(tile);
                    }
                    break;

                case Tool.MoveToken:
                    if (!HasSelection)
                    {
                        // klik na token -> zaznacz
                        if (occupied.TryGetValue(tile, out var tokM) && tokM)
                        {
                            selectedToken = tokM;
                            selectedTile = tile;
                            selectedOriginalPos = tokM.transform.position;
                            selectedToken.transform.position += Vector3.up * pickLiftY;
                            SetHighlight(selectedToken, true); // ON
                        }
                    }
                    else
                    {
                        // mamy zaznaczony token
                        if (!occupied.ContainsKey(tile)) // wolny kafel -> przenieœ
                        {
                            occupied.Remove(selectedTile.Value);
                            occupied[tile] = selectedToken;
                            selectedToken.transform.position = center; // snap
                            SetHighlight(selectedToken, false); // OFF
                            selectedToken = null; selectedTile = null;
                        }
                        else
                        {
                            // zajêty lub klik w to samo miejsce -> anuluj
                            selectedToken.transform.position = selectedOriginalPos;
                            SetHighlight(selectedToken, false); // OFF
                            selectedToken = null; selectedTile = null;
                        }
                    }
                    break;
            }
        }

        // Anuluj przenoszenie (PPM lub Esc)
        if (ToolState.Current == Tool.MoveToken && HasSelection &&
           (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape)))
        {
            selectedToken.transform.position = selectedOriginalPos;
            SetHighlight(selectedToken, false); // OFF
            selectedToken = null; selectedTile = null;
        }
    }

    // --- helpers ---

    Vector2 GetOrigin()
    {
        if (gridAnchor) return new Vector2(gridAnchor.position.x, gridAnchor.position.z);
        return originWorld;
    }

    void EnsureTokenPrefabLoaded()
    {
        if (tokenPrefab) return;
        if (!string.IsNullOrWhiteSpace(tokenResourcePath))
            tokenPrefab = Resources.Load<GameObject>(tokenResourcePath);
    }

    GameObject GetTokenPrefab()
    {
        if (tokenPrefab) return tokenPrefab;
        EnsureTokenPrefabLoaded();
        return tokenPrefab;
    }

    void PurgeNulls()
    {
        if (occupied.Count == 0) return;
        var toRemove = ListPool<Vector2Int>.Get();
        foreach (var kv in occupied)
            if (!kv.Value) toRemove.Add(kv.Key);
        for (int i = 0; i < toRemove.Count; i++)
            occupied.Remove(toRemove[i]);
        ListPool<Vector2Int>.Release(toRemove);
    }

    bool RayToGround(out Vector3 hitPoint)
    {
        var ray = cam.ScreenPointToRay(Input.mousePosition);
        var hits = Physics.RaycastAll(ray, 1000f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (var h in hits)
        {
            if (!ground || h.collider == ground)
            {
                hitPoint = h.point;
                return true;
            }
        }
        hitPoint = default;
        return false;
    }

    // --- anchor-aware konwersje ---
    Vector2Int WorldToTile(Vector3 world)
    {
        var org = GetOrigin();
        int tx = Mathf.FloorToInt((world.x - org.x) / cellSize);
        int ty = Mathf.FloorToInt((world.z - org.y) / cellSize);
        return new Vector2Int(tx, ty);
    }

    Vector3 TileCenter(Vector2Int tile)
    {
        var org = GetOrigin();
        float x = org.x + (tile.x + 0.5f) * cellSize;
        float z = org.y + (tile.y + 0.5f) * cellSize;
        return new Vector3(x, groundY, z);
    }

    void DrawSquare(Vector3 center, float size)
    {
        float h = size * 0.5f;
        Vector3 a = new Vector3(center.x - h, groundY + 0.01f, center.z - h);
        Vector3 b = new Vector3(center.x - h, groundY + 0.01f, center.z + h);
        Vector3 c = new Vector3(center.x + h, groundY + 0.01f, center.z + h);
        Vector3 d = new Vector3(center.x + h, groundY + 0.01f, center.z - h);
        hl.SetPositions(new Vector3[] { a, b, c, d, a });
    }

    // --- bardzo prosty highlight tokena ---
    void SetHighlight(GameObject token, bool on)
    {
        if (!token) return;
        var ring = token.transform.Find("HighlightRing"); // opcjonalne dziecko w prefabie
        if (ring) { ring.gameObject.SetActive(on); return; }

        // Fallback: delikatny tint renderera
        var rend = token.GetComponentInChildren<Renderer>();
        if (!rend) return;
        var mpb = new MaterialPropertyBlock();
        rend.GetPropertyBlock(mpb);
        Color colOn = new Color(1f, 0.85f, 0.2f, 1f);
        if (rend.sharedMaterial && rend.sharedMaterial.HasProperty("_BaseColor"))
            mpb.SetColor("_BaseColor", on ? colOn : Color.white);
        else
            mpb.SetColor("_Color", on ? colOn : Color.white);
        rend.SetPropertyBlock(mpb);
    }
}

/// <summary>Prosty pool list, ¿eby unikn¹æ GC alloc w PurgeNulls.</summary>
static class ListPool<T>
{
    static readonly Stack<List<T>> pool = new();
    public static List<T> Get() => pool.Count > 0 ? pool.Pop() : new List<T>(8);
    public static void Release(List<T> list) { list.Clear(); pool.Push(list); }
}