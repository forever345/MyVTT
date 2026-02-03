using UnityEngine;
using System;

[RequireComponent(typeof(Rigidbody))]
public class DiceResult : MonoBehaviour
{
    [Serializable]
    public struct Face
    {
        public Transform marker;  // child: np. Face_1
        public int value;         // np. 1
    }

    [Header("Setup")]
    public int sides = 6;
    public Face[] faces;          // przypnij Face_1..Face_n (up = normal ścianki)
    public RollLog rollLog;       // opcjonalnie – znajdziemy automatem, jeśli puste

    [Header("Detection thresholds")]
    [Tooltip("Minimalna prędkość liniowa uznająca, że kość została 'rzuczona'")]
    public float armLinearSpeed = 0.2f;
    [Tooltip("Kość uznajemy za spoczynek gdy prędkości < progów przez ten czas")]
    public float settleTime = 0.15f;
    public float settleLinearSpeed = 0.05f;     // m/s
    public float settleAngularSpeedDeg = 5f;    // deg/s
    [Tooltip("Minimalny dot(face.up, up), by uznać wynik (mniejsze = 'cocked')")]
    [Range(0.0f, 1.0f)] public float flatThresholdDot = 0.92f;

    Rigidbody rb;
    bool armed;           // czy kość jest „uzbrojona” (rzucana)
    float stillTimer;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (rollLog == null)
        {
#if UNITY_2023_1_OR_NEWER
            rollLog = UnityEngine.Object.FindFirstObjectByType<RollLog>(FindObjectsInactive.Exclude);
#else
            rollLog = UnityEngine.Object.FindObjectOfType<RollLog>();
#endif
        }
    }

    void OnEnable()
    {
        armed = false;
        stillTimer = 0f;
    }

    /// <summary>Wołaj po spawnie/rzucie/zwolnieniu drag – uzbraja kość.</summary>
    public void NotifyThrown()
    {
        armed = true;
        stillTimer = 0f;
    }

    void Update()
    {
        if (!rb) return;

#if UNITY_6000_0_OR_NEWER
        Vector3 lv = rb.linearVelocity;
#else
        Vector3 lv = rb.velocity;
#endif
        Vector3 av = rb.angularVelocity;
        float avDeg = av.magnitude * Mathf.Rad2Deg;

        // Auto-uzbrojenie, jeśli prędkość przekroczyła próg (gdyby ktoś zapomniał zawołać NotifyThrown)
        if (!armed && lv.magnitude >= armLinearSpeed)
            armed = true;

        if (!armed) return;

        // Spoczynek: prędkości poniżej progów przez settleTime
        if (lv.magnitude < settleLinearSpeed && avDeg < settleAngularSpeedDeg)
        {
            stillTimer += Time.deltaTime;
            if (stillTimer >= settleTime)
            {
                EvaluateAndReport();
                armed = false;
            }
        }
        else
        {
            stillTimer = 0f;
        }
    }

    void EvaluateAndReport()
    {
        if (faces == null || faces.Length == 0)
        {
            Debug.LogWarning($"[DiceResult] {name}: brak skonfigurowanych 'faces'.");
            return;
        }

        int bestIndex = -1;
        float bestDot = -1f;

        for (int i = 0; i < faces.Length; i++)
        {
            var f = faces[i];
            if (!f.marker) continue;

            float d = Vector3.Dot(f.marker.up, Vector3.up);
            if (d > bestDot)
            {
                bestDot = d;
                bestIndex = i;
            }
        }

        if (bestIndex < 0) return;

        var best = faces[bestIndex];
        if (bestDot < flatThresholdDot)
        {
            // „cocked” – stoi na krawędzi; możesz potraktować jako reroll albo policzyć mimo wszystko
            Debug.Log($"[DiceResult] {name}: niepewny wynik (dot={bestDot:F2}), przyjmuję: {best.value}");
        }

        if (rollLog) rollLog.Add($"1d{sides}", best.value, null, "(phys)");
        onResult?.Invoke(best.value);
    }

    public event Action<int> onResult;
}