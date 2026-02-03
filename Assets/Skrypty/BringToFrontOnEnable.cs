using UnityEngine;

public class BringToFrontOnEnable : MonoBehaviour
{
    void OnEnable()
    {
        transform.SetAsLastSibling(); // zawsze nad innymi modalami
    }
}