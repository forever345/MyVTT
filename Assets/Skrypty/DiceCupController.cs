using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class DiceCupController : MonoBehaviour
{
    [Header("References")]
    public Camera cam; // puste -> Camera.main

    [Header("Inner size (for spawns)")]
    public float innerRadius = 0.40f;
    public float innerHeight = 0.60f;

    [Header("Move (Shift + LPM na kubku)")]
    public float moveLerp = 20f;     // smoothing celu w Update
    public float heightStep = 0.2f;  // scroll (bez clampów)

    [Header("Tilt & Shake (LPM na kubku, bez Shift)")]
    public float degPerPixel = 0.15f;
    public float shakeMetersPerPixel = 0.003f;

    [Header("Physics follow (FixedUpdate)")]
    public float posLerp = 20f;  // jak szybko RB goni targetPos
    public float rotLerp = 20f;  // jak szybko RB goni targetRot

    Rigidbody rb;
    Vector3 lastMousePos;

    bool dragging;
    bool draggingShift; // stan Shift w momencie startu drag

    // cele ruchu (liczone w Update)
    Vector3 targetPos;
    Quaternion targetRot;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        if (!cam) cam = Camera.main;

        // zbuduj œcianki/dno
        EnsureColliders();

        // init targetów
        targetPos = transform.position;
        targetRot = transform.rotation;
    }

    void Update()
    {
        if (!cam) cam = Camera.main;
        if (!cam) return;

        bool shiftNow = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        // Start drag – tylko gdy klik w kube³ek (jego kolidery)
        if (Input.GetMouseButtonDown(0))
        {
            if (RayHitsThisCup(out _))
            {
                dragging = true;
                draggingShift = shiftNow;
                lastMousePos = Input.mousePosition;
            }
        }

        // Drag update – liczymy targetPos/targetRot (bez bezpoœredniego ruszania transform)
        if (dragging)
        {
            if (draggingShift)
            {
                // przesuwanie po p³aszczyŸnie na obecnej wysokoœci Y
                var plane = new Plane(Vector3.up, new Vector3(0f, targetPos.y, 0f));
                var ray = cam.ScreenPointToRay(Input.mousePosition);
                if (plane.Raycast(ray, out float enter))
                {
                    Vector3 desired = ray.GetPoint(enter);
                    // wyg³adzamy target (opcjonalnie)
                    targetPos = (moveLerp <= 0f)
                        ? desired
                        : Vector3.Lerp(targetPos, desired, Time.deltaTime * moveLerp);
                }

                // scroll = zmiana wysokoœci BEZ clampów
                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.0001f)
                {
                    targetPos.y += scroll * heightStep;
                }
            }
            else
            {
                // tilt + shake
                Vector3 m = Input.mousePosition;
                Vector2 dp = (Vector2)(m - lastMousePos);
                lastMousePos = m;

                float rollDeg = -dp.x * degPerPixel;
                targetRot = Quaternion.AngleAxis(rollDeg, cam.transform.forward) * targetRot;

                targetPos += Vector3.up * (dp.y * shakeMetersPerPixel);
            }

            if (Input.GetMouseButtonUp(0))
            {
                dragging = false;
            }
        }
    }

    void FixedUpdate()
    {
        // „fizyczny” follow – p³ynnie goni targety
        Vector3 p = Vector3.Lerp(rb.position, targetPos, posLerp * Time.fixedDeltaTime);
        Quaternion r = Quaternion.Slerp(rb.rotation, targetRot, rotLerp * Time.fixedDeltaTime);
        rb.MovePosition(p);
        rb.MoveRotation(r);
    }

    bool RayHitsThisCup(out RaycastHit hit)
    {
        var ray = cam.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out hit, 1000f, ~0, QueryTriggerInteraction.Ignore))
            return hit.transform && hit.transform.IsChildOf(transform);
        return false;
    }

    public void EnsureColliders()
    {
        var builder = GetComponent<CupColliderBuilder>();
        if (!builder) builder = gameObject.AddComponent<CupColliderBuilder>();

        builder.radius = Mathf.Max(0.05f, (builder.radius <= 0f) ? innerRadius : builder.radius);
        builder.height = Mathf.Max(0.05f, (builder.height <= 0f) ? innerHeight : builder.height);
        builder.segments = Mathf.Max(12, builder.segments);
        builder.wallThickness = (builder.wallThickness <= 0f) ? 0.02f : builder.wallThickness;
        builder.bottomThickness = (builder.bottomThickness <= 0f) ? 0.02f : builder.bottomThickness;

        if (builder.bottomMode == CupColliderBuilder.BottomMode.UseMeshFromChild && builder.bottomMeshSource == null)
        {
            var disc = transform.Find("CupVisual/BottomDisc");
            if (disc && disc.TryGetComponent(out MeshFilter mf))
                builder.bottomMeshSource = mf;
        }

        if (!builder.enabled) builder.enabled = true;
        builder.Rebuild();
    }

    public Vector3 RandomPointInside()
    {
        Vector2 r = Random.insideUnitCircle * (innerRadius * 0.85f);
        float y = Mathf.Lerp(0.1f, innerHeight * 0.8f, Random.value);
        return transform.position + new Vector3(r.x, y, r.y);
    }
}