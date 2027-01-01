using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class HuntFxPool
{
    const float ForceReleaseDelay = 1f;

    class Item
    {
        public Transform root;
        public SortingGroup group;
        public ParticleSystem[] all;
        public float[] baseSpeed;
        public float age;
        public bool stopped;
        public float tailHold, tailMul = 1f;
    }

    bool tailOn;
    float tailHold, tailMul = 1f;
    Item last;

    public void SetAfterglow(bool on, float hold, float timeMul)
    {
        tailOn = on;
        tailHold = Mathf.Max(0f, hold);
        tailMul = Mathf.Clamp(timeMul, 0.05f, 1f);
    }

    readonly GameObject prefab;
    readonly Transform parent;
    readonly int sortingOrder;
    readonly Stack<Item> free = new Stack<Item>();
    readonly List<Item> active = new List<Item>();
    readonly Quaternion baseRot;
    readonly Vector3 baseScale;

    public GameObject Prefab => prefab;
    public int ActiveCount => active.Count;
    public int FreeCount => free.Count;
    public int SortingOrder => sortingOrder;

    public HuntFxPool(GameObject prefab, Transform parent, int sortingOrder, int prewarm)
    {
        this.prefab = prefab;
        this.parent = parent;
        this.sortingOrder = sortingOrder;
        if (prefab != null)
        {
            baseRot = prefab.transform.localRotation;
            baseScale = prefab.transform.localScale;
        }
        for (int i = 0; i < prewarm; i++)
        {
            var it = Create();
            if (it != null) free.Push(it);
        }
    }

    Item Create()
    {
        if (prefab == null) return null;
        var go = Object.Instantiate(prefab, parent);
        go.name = prefab.name;
        if (!go.TryGetComponent(out SortingGroup sg)) sg = go.AddComponent<SortingGroup>();
        sg.sortingOrder = sortingOrder;
        var all = go.GetComponentsInChildren<ParticleSystem>(true);
        if (all.Length == 0) { Object.Destroy(go); return null; }
        var speeds = new float[all.Length];
        for (int i = 0; i < all.Length; i++)
        {
            var main = all[i].main;
            main.playOnAwake = false;
            main.stopAction = ParticleSystemStopAction.None;
            speeds[i] = main.simulationSpeed;
        }
        go.SetActive(false);
        return new Item { root = go.transform, group = sg, all = all, baseSpeed = speeds };
    }

    public void Play(Vector3 pos, float zRot, float scale) => Play(pos, zRot, new Vector3(scale, scale, scale));

    public Transform Play(Vector3 pos, float zRot, Vector3 scale)
    {
        Item it = null;
        while (free.Count > 0) { it = free.Pop(); if (it.root != null) break; it = null; }
        if (it == null) it = Create();
        if (it == null) return null;
        it.root.position = pos;
        it.root.rotation = Quaternion.Euler(0f, 0f, zRot) * baseRot;
        it.root.localScale = Vector3.Scale(baseScale, scale);
        if (it.group != null && it.group.sortingOrder != sortingOrder) it.group.sortingOrder = sortingOrder;
        LastSortingOrder = it.group != null ? it.group.sortingOrder : sortingOrder;
        it.age = 0f;
        it.stopped = false;
        it.tailHold = tailHold;
        it.tailMul = tailOn ? tailMul : 1f;
        last = it;
        it.root.gameObject.SetActive(true);
        foreach (var p in it.all) { p.Clear(false); p.Play(false); }
        active.Add(it);
        return it.root;
    }

    public void Tick(float dt, float timeScale, float maxTime)
    {
        float max = Mathf.Max(0.05f, maxTime);
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var it = active[i];
            if (it.root != null)
            {
                float tail = HuntFxAfterglow.ParticleSpeed(it.tailMul < 1f, it.age, it.tailHold, it.tailMul);
                for (int k = 0; k < it.all.Length; k++)
                {
                    var main = it.all[k].main;
                    float sp = it.baseSpeed[k] * timeScale * tail;
                    if (!Mathf.Approximately(main.simulationSpeed, sp)) main.simulationSpeed = sp;
                }
                it.age += dt * timeScale * tail;
                if (!it.stopped && it.age >= max)
                {
                    it.stopped = true;
                    foreach (var p in it.all) p.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }
                if (AnyAlive(it) && it.age < max + ForceReleaseDelay) continue;
            }
            active.RemoveAt(i);
            Release(it);
        }
    }

    public void Clear()
    {
        foreach (var it in active) Release(it);
        active.Clear();
    }

    public void Dispose()
    {
        Clear();
        while (free.Count > 0)
        {
            var it = free.Pop();
            if (it.root != null) Object.Destroy(it.root.gameObject);
        }
    }

    void Release(Item it)
    {
        if (it.root == null) return;
        for (int k = 0; k < it.all.Length; k++)
        {
            var p = it.all[k];
            if (p == null) continue;
            p.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = p.main;
            if (!Mathf.Approximately(main.simulationSpeed, it.baseSpeed[k])) main.simulationSpeed = it.baseSpeed[k];
        }
        it.tailMul = 1f;
        it.root.gameObject.SetActive(false);
        free.Push(it);
    }

    static bool AnyAlive(Item it)
    {
        foreach (var p in it.all) if (p != null && p.IsAlive(false)) return true;
        return false;
    }

    #region Test hooks

    public int LastSortingOrder { get; private set; }
    public float LastAge => last != null ? last.age : 0f;
    public float LastTailMul => last != null ? last.tailMul : 1f;
    public float LastSimSpeed => last != null && last.all.Length > 0 && last.all[0] != null ? last.all[0].main.simulationSpeed : 0f;
    public float LastBaseSpeed => last != null && last.baseSpeed.Length > 0 ? last.baseSpeed[0] : 0f;
    public bool LastActive => last != null && active.Contains(last);

    public int VisibleCount()
    {
        int n = 0;
        foreach (var it in active)
        {
            if (it.root == null || !it.root.gameObject.activeInHierarchy) continue;
            foreach (var p in it.all)
            {
                if (p == null || p.particleCount <= 0) continue;
                if (p.TryGetComponent(out ParticleSystemRenderer r) && r.enabled) { n++; break; }
            }
        }
        return n;
    }

    #endregion
}
