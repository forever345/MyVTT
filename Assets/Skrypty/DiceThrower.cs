using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class DiceThrower : MonoBehaviour
{
    public Rigidbody rb;
    public float forwardForce = 6f;   // si�a w prz�d (np. nad stolikiem)
    public float upForce = 3f;        // si�a do g�ry (podrzucenie)
    public float torqueForce = 8f;    // si�a obrotu
    public bool useMouseClick = true; // przy klikni�ciu mysz�
    public bool useSpaceKey = true;   // przy wci�ni�ciu spacji

    void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        if (useMouseClick && Input.GetMouseButtonDown(0)) ThrowRandom();
        if (useSpaceKey && Input.GetKeyDown(KeyCode.Space)) ThrowRandom();
    }

    public void ThrowRandom()
    {
        // upewnij si�, �e fizyka dzia�a
        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        // wektor si�y: w prz�d wzgl�dem kamery + g�ra
        Vector3 forward = Camera.main ? Camera.main.transform.forward : Vector3.forward;
        Vector3 force = forward * forwardForce + Vector3.up * upForce;
        rb.AddForce(force, ForceMode.Impulse);

        // dodaj losowy moment obrotowy (turlanie)
        Vector3 randomTorque = new Vector3(
            Random.Range(-1f, 1f),
            Random.Range(-1f, 1f),
            Random.Range(-1f, 1f)
        ).normalized * torqueForce;
        rb.AddTorque(randomTorque, ForceMode.Impulse);
    }
}
