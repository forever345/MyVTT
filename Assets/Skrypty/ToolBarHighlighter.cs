using UnityEngine;
using UnityEngine.UI;

public class ToolBarHighlighter : MonoBehaviour
{
    public Image btnPlace;
    public Image btnErase;
    public Image btnMove;
    public Image btnGrab;

    public Color active = new Color(0.95f, 0.80f, 0.20f, 1f); // np. ¿ó³tawy
    public Color inactive = new Color(0.25f, 0.25f, 0.25f, 1f); // ciemne t³o

    Tool last = (Tool)999;

    void Start() { Refresh(); }
    void Update() { if (ToolState.Current != last) { Refresh(); last = ToolState.Current; } }

    void Refresh()
    {
        Set(btnPlace, Tool.Place);
        Set(btnErase, Tool.Erase);
        Set(btnMove, Tool.MoveToken);
        Set(btnGrab, Tool.GrabDice);
    }

    void Set(Image img, Tool tool)
    {
        if (!img) return;
        img.color = (ToolState.Current == tool) ? active : inactive;
    }
}