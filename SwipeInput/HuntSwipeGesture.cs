using System.Collections.Generic;
using UnityEngine;

public enum HuntSwipeEventKind { Swipe, HoldStart, HoldEnd, Tap, Repeat }

public struct HuntSwipeEvent
{
    public HuntSwipeEventKind kind;
    public Vector2 dir;
}

public class HuntSwipeGesture
{
    public float threshold = 0.035f;
    public float holdTime = 0.12f;
    public float holdCancelSlop = 0.01f;
    public float repeatInterval;

    public readonly List<HuntSwipeEvent> Events = new List<HuntSwipeEvent>();
    public bool IsDown { get; private set; }
    public bool IsHolding { get; private set; }
    public Vector2 HeldDir => IsDown && swiped ? lastDir : Vector2.zero;
    public Vector2 PressPos => pressPos;
    public Vector2 CurPos => cur;
    public int PressId { get; private set; }

    Vector2 anchor, cur, lastDir;
    float held, repeatT;
    bool swiped, noHold;
    Vector2 pressPos;

    public bool IsGuardPending => IsDown && !swiped && !IsHolding && !noHold;

    public static Vector2 Snap4(Vector2 d)
    {
        if (d.sqrMagnitude < 1e-10f) return Vector2.zero;
        return Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? new Vector2(Mathf.Sign(d.x), 0f) : new Vector2(0f, Mathf.Sign(d.y));
    }

    public void Press(Vector2 pos)
    {
        if (IsDown) return;
        IsDown = true;
        PressId++;
        IsHolding = false;
        swiped = false;
        noHold = false;
        held = 0f;
        anchor = cur = pressPos = pos;
        lastDir = Vector2.zero;
    }

    public void Move(Vector2 pos)
    {
        if (!IsDown) return;
        cur = pos;
        if (!swiped && !IsHolding && (cur - pressPos).magnitude > holdCancelSlop) noHold = true;
        CheckSwipe();
    }

    public void Release()
    {
        if (!IsDown) return;
        CheckSwipe();
        IsDown = false;
        if (IsHolding)
        {
            IsHolding = false;
            Add(HuntSwipeEventKind.HoldEnd, Vector2.zero);
        }
        else if (!swiped) Add(HuntSwipeEventKind.Tap, Vector2.zero);
    }

    public void Cancel()
    {
        if (IsHolding) Add(HuntSwipeEventKind.HoldEnd, Vector2.zero);
        IsDown = IsHolding = false;
    }

    public void Tick(float dt)
    {
        if (IsDown && swiped && repeatInterval > 0f && lastDir != Vector2.zero)
        {
            repeatT -= dt;
            if (repeatT <= 0f)
            {
                repeatT = repeatT < -repeatInterval ? repeatInterval : repeatT + repeatInterval;
                Add(HuntSwipeEventKind.Repeat, lastDir);
            }
            return;
        }
        if (!IsDown || IsHolding || swiped || noHold) return;
        held += dt;
        if (held < holdTime) return;
        IsHolding = true;
        Add(HuntSwipeEventKind.HoldStart, Vector2.zero);
    }

    void CheckSwipe()
    {
        Vector2 d = cur - anchor;
        if (d.magnitude < threshold) return;
        anchor = cur;
        Vector2 dir = Snap4(d);
        if (dir == lastDir) return;
        bool turning = swiped && repeatInterval > 0f;
        lastDir = dir;
        swiped = true;
        if (IsHolding)
        {
            IsHolding = false;
            Add(HuntSwipeEventKind.HoldEnd, Vector2.zero);
        }
        if (turning) return;
        repeatT = repeatInterval;
        Add(HuntSwipeEventKind.Swipe, dir);
    }

    void Add(HuntSwipeEventKind kind, Vector2 dir) => Events.Add(new HuntSwipeEvent { kind = kind, dir = dir });
}
