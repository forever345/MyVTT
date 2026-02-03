using UnityEngine;

public class Token : MonoBehaviour
{
    [Header("Meta")]
    public string displayName = "Token";
    public Vector2Int sizeInTiles = new Vector2Int(1, 1); // na przysz³oœæ (boss 2x2 itd.)

    [Header("Visual")]
    public Renderer tintRenderer;     // przypnij renderer dziecka (Cylinder/Cube)
    public Color tint = Color.white;
    public GameObject highlightRing;  // opcjonalny child (np. cienki cylinder/quad)

    MaterialPropertyBlock _mpb;

    void Awake()
    {
        if (tintRenderer)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            tintRenderer.GetPropertyBlock(_mpb);
            // próba pod "_BaseColor" (URP) i fallback na "_Color"
            if (tintRenderer.sharedMaterial && tintRenderer.sharedMaterial.HasProperty("_BaseColor"))
                _mpb.SetColor("_BaseColor", tint);
            else
                _mpb.SetColor("_Color", tint);
            tintRenderer.SetPropertyBlock(_mpb);
        }
        if (highlightRing) highlightRing.SetActive(false);
    }

    public void SetHighlighted(bool on)
    {
        if (highlightRing) highlightRing.SetActive(on);
    }
}