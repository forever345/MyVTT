using UnityEngine;

public enum Tool { Place, Erase, MoveToken, GrabDice }

public class ToolState : MonoBehaviour
{
    public static Tool Current = Tool.Place;
    public void SetPlace() => Current = Tool.Place;
    public void SetErase() => Current = Tool.Erase;
    public void SetMoveToken() => Current = Tool.MoveToken;
    public void SetGrabDice() => Current = Tool.GrabDice;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) SetPlace();
        if (Input.GetKeyDown(KeyCode.Alpha2)) SetErase();
        if (Input.GetKeyDown(KeyCode.Alpha3)) SetMoveToken();
        if (Input.GetKeyDown(KeyCode.Alpha4)) SetGrabDice();
    }
}