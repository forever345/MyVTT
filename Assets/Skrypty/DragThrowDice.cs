using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class DragThrowDice : MonoBehaviour
{
    public float throwMultiplier = 10f; // siła zależna od prędkości „ciągnięcia”
    public float upImpulse = 2f;        // dodatkowy podrzut przy puszczeniu
    public float torqueImpulse = 6f;    // obrót przy puszczeniu

    [Header("Camera-relative drag-follow")]
    [Tooltip("Jak mocno wygładzać podążanie (0 = sztywno, 20 = szybki lerp).")]
    public float followLerp = 20f;
    [Tooltip("Metry przesunięcia wzdłuż cam.forward na 'klik' scrolla.")]
    public float scrollStep = 0.4f;
    public float minDepth = 0.2f;
    public float maxDepth = 10f;

    Rigidbody rb;
    bool dragging;
    Plane dragPlane;                     // płaszczyzna prostopadła do kamery na stałej głębokości
    float dragDepth;                     // dystans wzdłuż cam.forward (metry)
    Queue<(Vector3 p, float t)> samples = new();

    Camera cam;
    Vector3 startPos; Quaternion startRot;

    void Awake() { rb = GetComponent<Rigidbody>(); }
    void Start() { startPos = transform.position; startRot = transform.rotation; }

    void Update()
    {
        if (ToolState.Current != Tool.GrabDice) return;
        if (!cam) cam = Camera.main;
        if (!cam) return;

        if (Input.GetMouseButtonDown(0) && RayHitsThis(cam))
            BeginDrag();

        if (dragging)
        {
            // Scroll = zmiana głębokości
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.0001f)
            {
                dragDepth = Mathf.Clamp(dragDepth + scroll * scrollStep, minDepth, maxDepth);
                UpdateDragPlane(); // przesuń płaszczyznę na nową głębokość
            }

            // Pozycja kursora na płaszczyźnie przeciągania
            Vector3 target = MouseOnDragPlane(cam, dragPlane, transform.position);

            // lerp (0 = bez wygładzania)
            if (followLerp <= 0f) transform.position = target;
            else transform.position = Vector3.Lerp(transform.position, target, Time.deltaTime * followLerp);

            Sample(transform.position);

            if (Input.GetMouseButtonUp(0))
                EndDrag();
        }
    }

    void BeginDrag()
    {
        cam = cam ? cam : Camera.main;
        if (!cam) return;

        dragging = true;

#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = Vector3.zero;
#else
        rb.velocity = Vector3.zero;
#endif
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;

        samples.Clear();

        // wylicz głębokość wzdłuż osi kamery
        Vector3 camToDice = transform.position - cam.transform.position;
        dragDepth = Mathf.Clamp(Mathf.Abs(Vector3.Dot(camToDice, cam.transform.forward)), minDepth, maxDepth);

        UpdateDragPlane(); // ustaw płaszczyznę
        // ustaw od razu kość pod kursorem (na płaszczyźnie)
        Vector3 startOnPlane = MouseOnDragPlane(cam, dragPlane, transform.position);
        transform.position = startOnPlane;

        Sample(transform.position);
    }

    void UpdateDragPlane()
    {
        // Płaszczyzna prostopadła do kamery, przechodząca przez punkt w odległości dragDepth
        Vector3 planePoint = cam.transform.position + cam.transform.forward * dragDepth;
        dragPlane = new Plane(-cam.transform.forward, planePoint);
    }

    void EndDrag()
    {
        dragging = false;

        rb.isKinematic = false; // najpierw odmroź
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = Vector3.zero;
#else
    rb.velocity = Vector3.zero;
#endif
        rb.angularVelocity = Vector3.zero;

        Vector3 v = AverageVelocity(0.12f);
        rb.AddForce(v * throwMultiplier + Vector3.up * upImpulse, ForceMode.Impulse);
        rb.AddTorque(Random.onUnitSphere * torqueImpulse, ForceMode.Impulse);

        // KLUCZ: uzbrój wynik po puszczeniu
        if (TryGetComponent(out DiceResult dr))
            dr.NotifyThrown();

        samples.Clear();
    }

    public void ResetDice()
    {
        StopAllCoroutines();
        dragging = false;

        rb.isKinematic = true;
        transform.SetPositionAndRotation(startPos, startRot);
        rb.isKinematic = false;
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = Vector3.zero;
#else
        rb.velocity = Vector3.zero;
#endif
        rb.angularVelocity = Vector3.zero;
        rb.Sleep();
    }

    bool RayHitsThis(Camera c)
    {
        var ray = c.ScreenPointToRay(Input.mousePosition);
        return Physics.Raycast(ray, out var hit, 1000f) && hit.rigidbody == rb;
    }

    static Vector3 MouseOnDragPlane(Camera c, Plane plane, Vector3 fallback)
    {
        var ray = c.ScreenPointToRay(Input.mousePosition);
        if (!plane.Raycast(ray, out float enter))
        {
            // awaryjnie odwróć normalną
            var p2 = new Plane(-plane.normal, plane.ClosestPointOnPlane(fallback));
            if (!p2.Raycast(c.ScreenPointToRay(Input.mousePosition), out enter)) return fallback;
        }
        return ray.GetPoint(enter);
    }

    void Sample(Vector3 p)
    {
        float t = Time.time;
        samples.Enqueue((p, t));
        while (samples.Count > 0 && t - samples.Peek().t > 0.2f)
            samples.Dequeue();
    }

    Vector3 AverageVelocity(float window)
    {
        if (samples.Count < 2) return Vector3.zero;
        var arr = samples.ToArray();
        float tNow = Time.time, t0 = tNow - window;

        Vector3 pOld = arr[0].p; float tOld = arr[0].t;
        for (int i = 1; i < arr.Length; i++)
            if (arr[i].t < t0) { pOld = arr[i].p; tOld = arr[i].t; } else break;

        Vector3 pNow = arr[^1].p; float t1 = arr[^1].t;
        float dt = Mathf.Max(0.001f, t1 - tOld);
        return (pNow - pOld) / dt;
    }
}