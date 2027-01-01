using System;
using UnityEngine;

public static class HuntSwipeDashRules
{
    public static bool LeftDeadZone(Vector2 press, Vector2 cur, float deadZone)
        => (cur - press).sqrMagnitude > deadZone * deadZone;

    public static bool IsDash(float heldBeforeLeave, float holdTime) => heldBeforeLeave >= holdTime;

    public static int ReachCells(Vector2Int from, Vector2Int d, int maxCells, Func<Vector2Int, bool> canEnter)
    {
        if (d == Vector2Int.zero || canEnter == null) return 0;
        int n = 0;
        var c = from;
        while (n < maxCells)
        {
            c += d;
            if (!canEnter(c)) break;
            n++;
        }
        return n;
    }
}

public struct HuntSwipeDashTracker
{
    public bool down, fresh, left, ready, armed;
    public int pressId;
    public float held;

    public bool Tick(bool isDown, int id, Vector2 press, Vector2 cur, float dt, float holdTime, float deadZone)
    {
        if (isDown && (!down || id != pressId))
        {
            down = true; fresh = true; left = ready = armed = false;
            pressId = id; held = 0f;
        }
        else if (!isDown && !down) { armed = false; return false; }

        bool justReady = false;
        if (!left)
        {
            if (HuntSwipeDashRules.LeftDeadZone(press, cur, deadZone)) { left = true; armed = ready; }
            else if (isDown)
            {
                if (!fresh) held += dt;
                if (!ready && HuntSwipeDashRules.IsDash(held, holdTime)) { ready = true; justReady = true; }
            }
        }
        fresh = false;
        if (!isDown) { down = false; ready = false; }
        return justReady;
    }

    public bool ShowReady => down && ready && (!left || armed);

    public void Reset() { down = fresh = left = ready = armed = false; held = 0f; }
}
