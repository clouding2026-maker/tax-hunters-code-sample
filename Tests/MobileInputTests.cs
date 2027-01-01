using NUnit.Framework;
using UnityEngine;

public class MobileInputTests
{
    [Test]
    public void Press_GuardAfterHoldTime_MovingCancelsGuard()
    {
        var c = new HuntConfig();
        var g = new HuntSwipeGesture { threshold = c.swipeThreshold, holdTime = c.swipeHoldTime, holdCancelSlop = c.guardCancelSlop };
        g.Press(Vector2.zero);
        g.Tick(0.05f);
        Assert.IsTrue(g.IsGuardPending, "누른 직후 = 가드/스와이프 모름");
        Assert.IsFalse(g.IsHolding);
        g.Tick(0.06f);
        Assert.IsTrue(g.IsHolding, "멈춰 있으면 가드");
        g.Release();
        Assert.IsFalse(g.Events.Exists(ev => ev.kind == HuntSwipeEventKind.Tap), "탭 공격 없음");

        g.Events.Clear();
        g.Press(Vector2.zero);
        g.Move(new Vector2(0.015f, 0f));
        Assert.IsFalse(g.IsGuardPending);
        g.Tick(0.3f);
        Assert.IsFalse(g.IsHolding, "움직인 터치는 가드 안 됨");
    }

    [Test]
    public void QuickSwipe_NeverFlashesGuard()
    {
        var c = new HuntConfig();
        Assert.Greater(c.swipeHoldTime, 0f, "0이면 이동할 때마다 방패가 눌림");
        var g = new HuntSwipeGesture { threshold = c.swipeThreshold, holdTime = c.swipeHoldTime, holdCancelSlop = c.guardCancelSlop };
        g.Press(Vector2.zero);
        g.Tick(0.016f);
        g.Move(new Vector2(0f, 0.03f));
        g.Tick(0.3f);
        Assert.IsFalse(g.Events.Exists(ev => ev.kind == HuntSwipeEventKind.HoldStart), "누르자마자 끈 스와이프 = 가드 없음");
        Assert.IsTrue(g.Events.Exists(ev => ev.kind == HuntSwipeEventKind.Swipe));
    }

    [Test]
    public void ShortDrag_IsSwipe()
    {
        var c = new HuntConfig();
        var g = new HuntSwipeGesture { threshold = c.swipeThreshold, holdTime = c.swipeHoldTime };
        g.Press(Vector2.zero);
        g.Move(new Vector2(0.03f, 0f));
        Assert.AreEqual(HuntSwipeEventKind.Swipe, g.Events[0].kind);
        Assert.AreEqual(Vector2.right, g.Events[0].dir);
    }

    [Test]
    public void MobileFrameRate_AtLeast60()
    {
        Assert.AreEqual(60, HuntFrameRate.MobileTarget(30));
        Assert.AreEqual(60, HuntFrameRate.MobileTarget(60));
        Assert.AreEqual(60, HuntFrameRate.MobileTarget(120), "고주사율 폰도 60 고정");
    }

    [Test]
    public void HoldRepeat_ExactRate_At60fps()
    {
        var g = new HuntSwipeGesture { threshold = 0.025f, holdTime = 0f, repeatInterval = 0.2f };
        g.Press(Vector2.zero);
        g.Move(new Vector2(0f, 0.05f));
        for (int i = 0; i < 121; i++) g.Tick(1f / 60f);
        int repeats = g.Events.FindAll(e => e.kind == HuntSwipeEventKind.Repeat).Count;
        Assert.AreEqual(10, repeats, "2초 = 0.2초 간격 10번");
    }
}
