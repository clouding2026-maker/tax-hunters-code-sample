using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class HuntSwipePad : MonoBehaviour, IPointerDownHandler, IInitializePotentialDragHandler, IDragHandler, IPointerUpHandler
{
    public readonly HuntSwipeGesture Gesture = new HuntSwipeGesture();
    int pointerId = int.MinValue;

    public int? HeldPointerId => pointerId != int.MinValue ? pointerId : (int?)null;

    void OnDisable()
    {
        Gesture.Cancel();
        pointerId = int.MinValue;
    }

    static Vector2 Norm(Vector2 screen) => screen / Mathf.Max(1f, Screen.height);

    public void OnPointerDown(PointerEventData e)
    {
        if (Gesture.IsDown) return;
        pointerId = e.pointerId;
        Gesture.Press(Norm(e.position));
    }

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId != pointerId) return;
        Gesture.Move(Norm(e.position));
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != pointerId) return;
        Gesture.Move(Norm(e.position));
        Gesture.Release();
        pointerId = int.MinValue;
    }
}
