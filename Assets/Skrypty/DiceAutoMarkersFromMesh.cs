using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generuje/aktualizuje markery Face_1..Face_N na úrodku kaødej úciany
/// i ustawia ich oú Y (up) zgodnie z normalnπ úciany.
/// Dzia≥a w Edit i Play. Wymagana koúÊ wypuk≥a, pivot w úrodku.
/// </summary>
[ExecuteAlways]
public class DiceAutoMarkersFromMesh : MonoBehaviour
{
    [Header("èrÛd≥o siatki (jeden z nich)")]
    public MeshFilter meshFilter;
    public MeshCollider meshCollider;

    [Header("Parametry grupowania úcian")]
    [Tooltip("Maks. rÛønica kierunku normalnych w stopniach, by uznaÊ trÛjkπty za jednπ úcianÍ.")]
    [Range(0.1f, 10f)] public float normalMergeAngleDeg = 3f;

    [Tooltip("Maks. rÛønica odleg≥oúci od úrodka (w jednostkach lokalnych) wzd≥uø normalnej, by uznaÊ trÛjkπty za jednπ úcianÍ.")]
    [Range(0.0001f, 0.02f)] public float planeMergeDistance = 0.002f;

    [Header("Pozycjonowanie markerÛw")]
    [Tooltip("OdsuniÍcie markera od p≥aszczyzny úciany na zewnπtrz (jednostki lokalne).")]
    [Range(0f, 0.05f)] public float outwardOffset = 0.01f;

    [Tooltip("Czy usuwaÊ istniejπce dzieci Face_* przed generowaniem.")]
    public bool clearExisting = false;

    [ContextMenu("Generate Markers From Mesh")]
    public void GenerateFromMesh()
    {
        var mesh = GetMesh();
        if (mesh == null)
        {
            Debug.LogWarning($"[{name}] Brak MeshFilter/MeshCollider albo brak Mesh.");
            return;
        }

        // Dane siatki w przestrzeni lokalnej obiektu
        var verts = mesh.vertices;
        var tris = mesh.triangles;

        float cosThresh = Mathf.Cos(normalMergeAngleDeg * Mathf.Deg2Rad);

        // Zbiornik úcian
        var faces = new List<FaceCluster>();

        // Przejdü po trÛjkπtach, policz normalne i centroidy
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 v0 = verts[tris[i]];
            Vector3 v1 = verts[tris[i + 1]];
            Vector3 v2 = verts[tris[i + 2]];

            Vector3 e1 = v1 - v0;
            Vector3 e2 = v2 - v0;
            Vector3 cross = Vector3.Cross(e1, e2);
            float area2 = cross.magnitude; // 2 * pole
            if (area2 < 1e-7f) continue;   // degenerat

            Vector3 n = cross.normalized;  // normalna (powinna byÊ na zewnπtrz)
            Vector3 c = (v0 + v1 + v2) / 3f;
            float d = Vector3.Dot(c, n);   // odleg≥oúÊ p≥aszczyzny (lokalna)

            // SprÛbuj dopasowaÊ do istniejπcej úciany
            bool merged = false;
            for (int f = 0; f < faces.Count; f++)
            {
                var fc = faces[f];
                // Kierunek zbliøony?
                float dir = Vector3.Dot(n, fc.normal);
                if (dir < cosThresh) continue;

                // P≥aszczyzna podobnie odsuniÍta?
                if (Mathf.Abs(d - fc.planeDistance) > planeMergeDistance) continue;

                // Scal: suma pÛl i centroidÛw waøonych polem
                fc.areaSum += area2 * 0.5f;
                fc.centroidWeighted += c * (area2 * 0.5f);
                // Uúrednij normalnπ (stabilniej dla wielotrianglowych úcian)
                fc.normal = (fc.normal * fc.samples + n).normalized;
                fc.samples++;
                faces[f] = fc;
                merged = true;
                break;
            }

            if (!merged)
            {
                faces.Add(new FaceCluster
                {
                    normal = n,
                    planeDistance = d,
                    areaSum = area2 * 0.5f,
                    centroidWeighted = c * (area2 * 0.5f),
                    samples = 1
                });
            }
        }

        if (faces.Count == 0)
        {
            Debug.LogWarning($"[{name}] Nie wykryto øadnych úcian (sprawdü mesh).");
            return;
        }

        // Opcjonalne czyszczenie istniejπcych markerÛw
        if (clearExisting)
        {
            var toDelete = new List<Transform>();
            foreach (Transform ch in transform)
                if (ch.name.StartsWith("Face_"))
                    toDelete.Add(ch);
            foreach (var t in toDelete)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) DestroyImmediate(t.gameObject);
                else Destroy(t.gameObject);
#else
                DestroyImmediate(t.gameObject);
#endif
            }
        }

        // UtwÛrz/aktualizuj markery Face_i
        for (int i = 0; i < faces.Count; i++)
        {
            var fc = faces[i];
            Vector3 centroid = fc.centroidWeighted / Mathf.Max(fc.areaSum, 1e-7f);
            Vector3 n = fc.normal.normalized;

            // SprÛbuj znaleüÊ istniejπcy marker Face_i
            string faceName = $"Face_{i + 1}";
            Transform marker = transform.Find(faceName);
            if (marker == null)
            {
                var go = new GameObject(faceName);
                marker = go.transform;
                marker.SetParent(transform, false);
            }

            marker.localPosition = centroid + n * outwardOffset;
            marker.localRotation = Quaternion.FromToRotation(Vector3.up, n);
            marker.localScale = Vector3.one;
        }

        Debug.Log($"[{name}] Wygenerowano/odúwieøono markery úcian: {faces.Count}.");
    }

    Mesh GetMesh()
    {
        if (meshFilter != null && meshFilter.sharedMesh != null)
            return meshFilter.sharedMesh;
        if (meshCollider != null && meshCollider.sharedMesh != null)
            return meshCollider.sharedMesh;
        // SprÛbuj automatycznie
        var mf = GetComponent<MeshFilter>();
        if (mf && mf.sharedMesh) return mf.sharedMesh;
        var mc = GetComponent<MeshCollider>();
        if (mc && mc.sharedMesh) return mc.sharedMesh;
        return null;
    }

    struct FaceCluster
    {
        public Vector3 normal;
        public float planeDistance;
        public float areaSum;
        public Vector3 centroidWeighted;
        public int samples;
    }
}