using System.Linq;
using UnityEngine;

#if UNITY_EDITOR
[ExecuteAlways]
#endif
public class DiceCubeAutoPlace : MonoBehaviour
{
    public BoxCollider source;                 // BoxCollider koœci (lokalne size/center)
    public Transform face1, face2, face3, face4, face5, face6; // przypnij markery
    public float surfaceEpsilon = 0f;          // ewentualne „wysuniêcie” na zewn¹trz (0–0.01)

    [ContextMenu("Place Faces From BoxCollider")]
    public void Place()
    {
        if (!source) source = GetComponentInChildren<BoxCollider>();
        if (!source) { Debug.LogError("DiceCubeAutoPlace: brak BoxCollidera"); return; }

        var c = source.center;
        var h = source.size * 0.5f;

        Place(face1, c + new Vector3(0, h.y, 0), Vector3.up);
        Place(face6, c + new Vector3(0, -h.y, 0), Vector3.down);
        Place(face2, c + new Vector3(h.x, 0, 0), Vector3.right);
        Place(face5, c + new Vector3(-h.x, 0, 0), Vector3.left);
        Place(face3, c + new Vector3(0, 0, h.z), Vector3.forward);
        Place(face4, c + new Vector3(0, 0, -h.z), Vector3.back);

        Debug.Log("DiceCubeAutoPlace: ustawiono markery.");
    }

    void Place(Transform t, Vector3 localPos, Vector3 localNormal)
    {
        if (!t) return;
        t.localPosition = localPos + localNormal * surfaceEpsilon;
        // marker.up = normal œcianki
        t.localRotation = Quaternion.FromToRotation(Vector3.up, localNormal);
        t.localScale = Vector3.one; // opcjonalnie
    }
}