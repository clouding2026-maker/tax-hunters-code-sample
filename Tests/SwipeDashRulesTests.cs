using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class SwipeDashRulesTests
{
    const float Hold = 0.15f, Dead = 0.02f;

    static bool PressWaitDrag(float wait, float dx, int id = 1)
    {
        var t = new HuntSwipeDashTracker();
        var press = Vector2.zero;
        t.Tick(true, id, press, press, 0.016f, Hold, Dead);
        float dt = 0.01f;
        for (float s = 0f; s < wait - 1e-4f; s += dt) t.Tick(true, id, press, press, dt, Hold, Dead);
        t.Tick(true, id, press, new Vector2(dx, 0f), 0.016f, Hold, Dead);
        return t.armed;
    }

    [Test]
    public void ShortHoldThenMove_IsOneCell_LongHold_IsDash()
    {
        Assert.IsFalse(PressWaitDrag(0.1f, 0.05f), "0.15초 전에 끌면 1칸");
        Assert.IsTrue(PressWaitDrag(0.2f, 0.05f), "0.15초 이상 누르고 끌면 대시");
        Assert.IsFalse(HuntSwipeDashRules.IsDash(0.149f, Hold));
        Assert.IsTrue(HuntSwipeDashRules.IsDash(0.15f, Hold));
    }

    [Test]
    public void JitterInsideDeadZone_IsNotMovement()
    {
        Assert.IsFalse(HuntSwipeDashRules.LeftDeadZone(Vector2.zero, new Vector2(0.015f, 0.01f), Dead), "데드존 안 흔들림");
        Assert.IsTrue(HuntSwipeDashRules.LeftDeadZone(Vector2.zero, new Vector2(0.025f, 0f), Dead));

        var t = new HuntSwipeDashTracker();
        t.Tick(true, 1, Vector2.zero, Vector2.zero, 0.016f, Hold, Dead);
        for (int i = 0; i < 20; i++)
            t.Tick(true, 1, Vector2.zero, new Vector2(i % 2 == 0 ? 0.012f : -0.012f, 0.005f), 0.01f, Hold, Dead);
        Assert.IsTrue(t.ready, "데드존 안에서 흔들어도 준비됨");
        Assert.IsTrue(t.ShowReady);
        t.Tick(true, 1, Vector2.zero, new Vector2(0.05f, 0f), 0.016f, Hold, Dead);
        Assert.IsTrue(t.armed, "벗어나는 순간 대시");
    }

    [Test]
    public void ReleaseWithoutMoving_NotArmed_NewPressResets()
    {
        var t = new HuntSwipeDashTracker();
        t.Tick(true, 1, Vector2.zero, Vector2.zero, 0.016f, Hold, Dead);
        for (int i = 0; i < 30; i++) t.Tick(true, 1, Vector2.zero, Vector2.zero, 0.01f, Hold, Dead);
        Assert.IsTrue(t.ready);
        t.Tick(false, 1, Vector2.zero, Vector2.zero, 0.01f, Hold, Dead);
        Assert.IsFalse(t.armed, "움직이지 않고 떼면 아무 일 없음");
        Assert.IsFalse(t.ShowReady);
        t.Tick(true, 2, Vector2.zero, Vector2.zero, 0.01f, Hold, Dead);
        Assert.IsFalse(t.ready, "새 터치는 처음부터");
    }

    [Test]
    public void ReachCells_StopsBeforeBlocked()
    {
        var blocked = new HashSet<Vector2Int> { new Vector2Int(3, 0) };
        System.Func<Vector2Int, bool> can = c => c.x >= 0 && c.x < 6 && !blocked.Contains(c);
        Assert.AreEqual(3, HuntSwipeDashRules.ReachCells(new Vector2Int(-1, 0), Vector2Int.right, 3, can), "빈 길 = 최대 3칸");
        Assert.AreEqual(2, HuntSwipeDashRules.ReachCells(new Vector2Int(0, 0), Vector2Int.right, 3, can), "기둥 바로 앞에서 멈춤");
        Assert.AreEqual(1, HuntSwipeDashRules.ReachCells(new Vector2Int(1, 0), Vector2Int.right, 3, can));
        Assert.AreEqual(0, HuntSwipeDashRules.ReachCells(new Vector2Int(2, 0), Vector2Int.right, 3, can), "바로 앞이 막힘 = 0칸");
        Assert.AreEqual(1, HuntSwipeDashRules.ReachCells(new Vector2Int(4, 0), Vector2Int.right, 3, can), "판 끝");
    }

    [Test]
    public void Default_GuardOn_DashOff()
    {
        Assert.IsTrue(new HuntConfig().swipeHoldGuardOn, "기본: 스와이프 누르고 있기 = 가드 (대시 꺼짐)");
    }
}
