using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public class GridOverlayLines : MonoBehaviour
{
    //Flaga do przebudowy
#if UNITY_EDITOR
    bool _editorRebuildPending = false;
#endif

    [Header("èrÛd≥o rozmiaru sto≥u")]
    [Tooltip("MeshRenderer p≥aszczyzny/pod≥ogi (na jego bounds zbudujemy siatkÍ).")]
    public Renderer floorRenderer;

    [Header("Siatka")]
    [Min(0.01f)] public float cellSize = 1f;
    public Color lineColor = new Color(1f, 1f, 1f, 0.25f);
    public float yOffset = 0.01f;
    public int maxLinesPerAxis = 4096;

    [Header("Origin siatki")]
    [Tooltip("Jeúli ustawione, siatka wyrÛwnuje siÍ do X/Z tego obiektu.")]
    public Transform gridAnchor;
    [Tooltip("Jeúli anchor nie ustawiony ñ rÍczny origin (X,Z) w úwiecie.")]
    public Vector2 originWorld = Vector2.zero;

    [Header("Auto przebudowa")]
    public bool autoRebuild = true;
    public float changeEpsilon = 0.001f;

    [Header("Wygenerowane obiekty")]
    public Transform generatedRoot;

    // runtime
    readonly List<Object> _generated = new();
    Bounds _lastBounds; bool _hasLast;
    float _lastCell;
    Vector2 _lastOrigin;

    void OnEnable()
    {
        EnsureRoot();
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            // w edytorze: od≥Ûø przebudowÍ do Update
            _editorRebuildPending = true;
            return;
        }
#endif
        Rebuild(); // w Play Mode rysuj normalnie
    }

    void OnDisable() => ClearGenerated();

    void Update()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying && _editorRebuildPending)
        {
            _editorRebuildPending = false;
            // bezpieczne odúwieøenie poza OnValidate/Awake
            ForceRebuild(); // albo: ClearGenerated(); Rebuild();
                            // opcjonalnie return; jeúli nie chcesz dalej liczyÊ autoRebuild w tej klatce
        }
#endif

        if (!autoRebuild) return;

        var b = GetFloorBounds();
        bool boundsChanged = !_hasLast || BoundsChanged(_lastBounds, b, changeEpsilon);
        bool paramsChanged = !Mathf.Approximately(_lastCell, cellSize);

        if (boundsChanged || paramsChanged)
        {
            Rebuild();
            _lastBounds = b; _hasLast = true;
            _lastCell = cellSize;
        }
    }

    Vector2 GetOrigin()
    {
        if (gridAnchor) return new Vector2(gridAnchor.position.x, gridAnchor.position.z);
        return originWorld;
    }

    [ContextMenu("Rebuild Grid Now")]
    [ContextMenu("Rebuild Grid Now")]
    public void Rebuild()
    {
        EnsureRoot();
        ClearGenerated();

        if (!floorRenderer && !TryAutoFindFloor())
        {
            Debug.LogWarning($"{nameof(GridOverlayLines)}: Brak floorRenderer. Przypnij MeshRenderer pod≥ogi.");
            return;
        }
        if (cellSize <= 0.0001f)
        {
            Debug.LogWarning($"{nameof(GridOverlayLines)}: cellSize musi byÊ > 0.");
            return;
        }

        var b = floorRenderer.bounds;

        // origin z anchor albo rÍczny
        Vector2 org = gridAnchor ? new Vector2(gridAnchor.position.x, gridAnchor.position.z) : originWorld;
        float ox = org.x, oz = org.y;

        // Zakresy wyrÛwnane do originu
        float minX = Mathf.Floor((b.min.x - ox) / cellSize) * cellSize + ox;
        float maxX = Mathf.Ceil((b.max.x - ox) / cellSize) * cellSize + ox;
        float minZ = Mathf.Floor((b.min.z - oz) / cellSize) * cellSize + oz;
        float maxZ = Mathf.Ceil((b.max.z - oz) / cellSize) * cellSize + oz;

        int xLines = Mathf.Clamp(Mathf.CeilToInt((maxX - minX) / cellSize) + 1, 0, maxLinesPerAxis);
        int zLines = Mathf.Clamp(Mathf.CeilToInt((maxZ - minZ) / cellSize) + 1, 0, maxLinesPerAxis);
        if (xLines <= 1 && zLines <= 1) return;

        float y = b.min.y + yOffset;

        // <<< KLUCZ >>>: rysujemy w LOKALNYCH wspÛ≥rzÍdnych generatedRoot
        var toLocal = (generatedRoot ? generatedRoot.worldToLocalMatrix : transform.worldToLocalMatrix);
        Vector3 L(float x, float z) => toLocal.MultiplyPoint3x4(new Vector3(x, y, z));

        int segments = xLines + zLines;
        int vertCount = segments * 2;
        var vertices = new Vector3[vertCount];
        var indices = new int[vertCount];

        int vi = 0;

        // Linie rÛwnoleg≥e do Z (sta≥e X)
        for (int i = 0; i < xLines; i++)
        {
            float x = minX + i * cellSize;
            vertices[vi + 0] = L(x, minZ);
            vertices[vi + 1] = L(x, maxZ);
            indices[vi + 0] = vi + 0;
            indices[vi + 1] = vi + 1;
            vi += 2;
        }

        // Linie rÛwnoleg≥e do X (sta≥e Z)
        for (int i = 0; i < zLines; i++)
        {
            float z = minZ + i * cellSize;
            vertices[vi + 0] = L(minX, z);
            vertices[vi + 1] = L(maxX, z);
            indices[vi + 0] = vi + 0;
            indices[vi + 1] = vi + 1;
            vi += 2;
        }

        var meshGO = new GameObject("GridMesh", typeof(MeshFilter), typeof(MeshRenderer));
        meshGO.transform.SetParent(generatedRoot, false);

        var mf = meshGO.GetComponent<MeshFilter>();
        var mr = meshGO.GetComponent<MeshRenderer>();

        var mesh = new Mesh();
#if UNITY_2017_3_OR_NEWER
        if (vertCount > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
#endif
        mesh.name = "Grid_Lines_Mesh";
        mesh.vertices = vertices;
        mesh.SetIndices(indices, MeshTopology.Lines, 0, calculateBounds: true);
        mf.sharedMesh = mesh;

        var mat = CreateLineMaterial(lineColor);
        mr.sharedMaterial = mat;

        Register(mesh);
        Register(mat);
        Register(meshGO);
    }

    [ContextMenu("Clear Generated Now")]
    public void ClearGenerated()
    {
        foreach (var o in _generated)
            if (o) SafeDestroy(o);
        _generated.Clear();

        if (generatedRoot)
        {
            var toDel = new List<Transform>();
            foreach (Transform t in generatedRoot) toDel.Add(t);
            foreach (var t in toDel) SafeDestroy(t.gameObject);
        }
    }

    void EnsureRoot()
    {
        if (!generatedRoot)
        {
            var go = new GameObject("LinesRoot");
            go.transform.SetParent(transform, false);
            generatedRoot = go.transform;
        }
    }

    void Register(Object o) { if (o) _generated.Add(o); }

    bool TryAutoFindFloor()
    {
        var rend = GetComponentInChildren<Renderer>();
        if (!rend) rend = GetComponentInParent<Renderer>();
        if (rend) { floorRenderer = rend; return true; }
        return false;
    }

    Bounds GetFloorBounds()
    {
        if (floorRenderer) return floorRenderer.bounds;
        return new Bounds(transform.position, Vector3.one);
    }

    static bool BoundsChanged(Bounds a, Bounds b, float eps)
    {
        return (a.center - b.center).sqrMagnitude > eps * eps
            || (a.size - b.size).sqrMagnitude > eps * eps;
    }

    static void SafeDestroy(Object o)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying) Object.DestroyImmediate(o);
        else Object.Destroy(o);
#else
        Object.Destroy(o);
#endif
    }

    Material CreateLineMaterial(Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        Material m;
        if (s)
        {
            m = new Material(s);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
        else
        {
            s = Shader.Find("Unlit/Color");
            m = s ? new Material(s) : new Material(Shader.Find("Sprites/Default"));
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
        m.renderQueue = (int)RenderQueue.Transparent;
        m.enableInstancing = true;
        return m;
    }

    [ContextMenu("Force Rebuild (Clear + Rebuild)")]
    public void ForceRebuild()
    {
        _hasLast = false;
        ClearGenerated();
        Rebuild();
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (!isActiveAndEnabled) return;
        // nie niszcz/nie instancjuj tutaj ó tylko zasygnalizuj
        _editorRebuildPending = true;
    }
#endif
}