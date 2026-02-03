using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[ExecuteAlways]
[RequireComponent(typeof(Rigidbody))]
public class CupColliderBuilder : MonoBehaviour
{
    public enum BottomMode { Box, UseMeshFromChild }

    [Header("Shape (inner)")]
    [Min(3)] public int segments = 12;
    [Min(0.001f)] public float radius = 0.40f;
    [Min(0.001f)] public float height = 0.60f;

    [Header("Thickness")]
    [Min(0.001f)] public float wallThickness = 0.02f;
    [Min(0.001f)] public float bottomThickness = 0.02f;

    [Header("Bottom")]
    public BottomMode bottomMode = BottomMode.Box;
    [Tooltip("Gdy UseMeshFromChild: wska¿ MeshFilter dna (np. BottomDisc).")]
    public MeshFilter bottomMeshSource;

    [Header("Behaviour")]
    [Tooltip("Automatyczna przebudowa w trybie edycji (bezpiecznie, od³o¿ona do Update).")]
    public bool autoRebuildInEditMode = true;
    [Tooltip("Automatyczna przebudowa w Play/po w³¹czeniu obiektu.")]
    public bool autoRebuildInPlayMode = true;

    [Header("Debug")]
    public bool showGizmos = false;

    const string RootName = "_CupColliders";
    const string WallsRootName = "_Walls";
    const string BottomName = "_Bottom";

    bool _pendingRebuild;

    void OnEnable()
    {
        EnsureRigidBody();
        // NIC nie budujemy tu bezpoœrednio – tylko „flaga”.
        if (Application.isPlaying ? autoRebuildInPlayMode : autoRebuildInEditMode)
            _pendingRebuild = true;
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        EnsureRigidBody();

        segments = Mathf.Max(3, segments);
        radius = Mathf.Max(0.001f, radius);
        height = Mathf.Max(0.001f, height);
        wallThickness = Mathf.Clamp(wallThickness, 0.001f, radius * 0.5f);
        bottomThickness = Mathf.Max(0.001f, bottomThickness);

        // NIC nie niszcz/nie instancjuj tutaj – tylko zaznacz do przebudowy
        if (isActiveAndEnabled)
            _pendingRebuild = true;
    }
#endif

    void Update()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying && _pendingRebuild)
        {
            _pendingRebuild = false;
            DoClearGenerated();
            DoRebuild();
            return;
        }
#endif
        if (Application.isPlaying && _pendingRebuild)
        {
            _pendingRebuild = false;
            DoClearGenerated();
            DoRebuild();
        }
    }

    [ContextMenu("Rebuild Colliders")]
    public void Rebuild() { _pendingRebuild = true; }

    [ContextMenu("Clear Generated")]
    public void ClearGenerated() { DoClearGenerated(); }

    void EnsureRigidBody()
    {
        var rb = GetComponent<Rigidbody>();
        if (!rb) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = true;
    }

    Transform GetOrCreateRoot()
    {
        var root = transform.Find(RootName);
        if (!root)
        {
            var go = new GameObject(RootName);
            go.transform.SetParent(transform, false);
            root = go.transform;
        }
        return root;
    }

    void DoClearGenerated()
    {
        // Usuwamy TYLKO nasz kontener – nie ruszamy CupVisual/BottomDisc
        var root = transform.Find(RootName);
        if (root) SafeDestroy(root.gameObject);
    }

    void DoRebuild()
    {
        var genRoot = GetOrCreateRoot();

        // ŒCIANY (pierœcieñ BoxColliderów)
        var wallsRoot = new GameObject(WallsRootName);
        wallsRoot.transform.SetParent(genRoot, false);

        float chord = 2f * radius * Mathf.Sin(Mathf.PI / segments);
        float wallY = height * 0.5f;

        for (int i = 0; i < segments; i++)
        {
            float a = (i / (float)segments) * Mathf.PI * 2f;
            Vector3 rDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 tDir = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));

            var w = new GameObject($"Wall_{i:00}");
            w.transform.SetParent(wallsRoot.transform, false);
            w.transform.position = transform.position
                                 + rDir * (radius - wallThickness * 0.5f)
                                 + Vector3.up * wallY;
            w.transform.rotation = Quaternion.LookRotation(tDir, Vector3.up);

            var bc = w.AddComponent<BoxCollider>();
            bc.size = new Vector3(wallThickness, height, chord);
        }

        // DNO
        if (bottomMode == BottomMode.Box)
        {
            float inner = Mathf.Max(0.001f, radius - wallThickness * 0.5f);
            var bottomGO = new GameObject(BottomName);
            bottomGO.transform.SetParent(genRoot, false);
            bottomGO.transform.localPosition = new Vector3(0f, bottomThickness * 0.5f, 0f);
            var bcBottom = bottomGO.AddComponent<BoxCollider>();
            bcBottom.size = new Vector3(inner * 2f, bottomThickness, inner * 2f);
        }
        else // UseMeshFromChild
        {
            if (!bottomMeshSource || !bottomMeshSource.sharedMesh)
            {
                Debug.LogWarning("[CupColliderBuilder] BottomMode=UseMeshFromChild, ale nie ustawiono Bottom Mesh Source.", this);
            }
            else
            {
                var mc = bottomMeshSource.GetComponent<MeshCollider>();
                if (!mc) mc = bottomMeshSource.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = bottomMeshSource.sharedMesh;
                mc.convex = true;
#if UNITY_2020_2_OR_NEWER
                mc.cookingOptions = MeshColliderCookingOptions.EnableMeshCleaning
                                  | MeshColliderCookingOptions.WeldColocatedVertices
                                  | MeshColliderCookingOptions.UseFastMidphase;
#endif
            }
        }
    }

    static void SafeDestroy(Object o)
    {
        if (!o) return;
#if UNITY_EDITOR
        if (!Application.isPlaying) Object.DestroyImmediate(o);
        else Object.Destroy(o);
#else
        Object.Destroy(o);
#endif
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        if (!showGizmos) return;
        Gizmos.color = new Color(0f, 1f, 1f, 0.3f);
        int n = Mathf.Max(12, segments);
        Vector3 prev = Vector3.zero;
        for (int i = 0; i <= n; i++)
        {
            float a = (i / (float)n) * Mathf.PI * 2f;
            Vector3 p = transform.position + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            if (i > 0) Gizmos.DrawLine(prev, p);
            prev = p;
        }
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * height);
    }
#endif
}