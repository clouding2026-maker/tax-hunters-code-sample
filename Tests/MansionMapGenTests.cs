using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class MansionMapGenTests
{
    static HuntMansionMapRules Rules() => HuntMansionMapRules.FromConfig(new HuntConfig());
    static HuntMansionMapRules OldEliteRules()
    {
        var r = Rules();
        r.eliteRouteMin = 2; r.eliteRouteMax = 2; r.eliteFirstStep = 0;
        return r;
    }
    static HuntMansionMap Gen(int seed, HuntMansionMapRules r) => HuntMansionMapGen.Generate(new System.Random(seed), r);

    static void SimplePaths(HuntMansionMap m, Vector2Int c, bool[] vis, int elites, List<int> perPath, bool[] onPath, List<int> stack)
    {
        int i = m.Index(c);
        vis[i] = true; stack.Add(i);
        if (m.Room(c) == HuntMansionRoomType.Elite) elites++;
        if (c == m.BossCell)
        {
            perPath.Add(elites);
            foreach (var k in stack) onPath[k] = true;
        }
        else
        {
            foreach (var d in HuntMansionMap.AllDirs)
            {
                if (!m.HasDoor(c, d)) continue;
                var n = c + HuntMansionMap.Offset(d);
                if (!vis[m.Index(n)]) SimplePaths(m, n, vis, elites, perPath, onPath, stack);
            }
        }
        stack.RemoveAt(stack.Count - 1);
        vis[i] = false;
    }

    [Test]
    public void Seeds0To499_AllValidate_FallbackUnder5Percent()
    {
        var r = Rules();
        int fallback = 0;
        for (int seed = 0; seed < 500; seed++)
        {
            var m = Gen(seed, r);
            Assert.IsTrue(HuntMansionMapGen.Validate(m, r, out var why), "seed " + seed + ": " + why + "\n" + m.ToAscii());
            if (m.IsFallback) fallback++;
        }
        Assert.Less(fallback, 25, "예비 맵으로 떨어진 시드 " + fallback + "/500");
    }

    [Test]
    public void StartBoss_BossOneDoor_DoorsSymmetric_AllReachable_ShortestInRange()
    {
        var r = Rules();
        for (int seed = 0; seed < 200; seed++)
        {
            var m = Gen(seed, r);
            int s = m.Size;
            string pic = "seed " + seed + "\n" + m.ToAscii();
            Assert.AreEqual(r.size, s);
            Assert.AreEqual(new Vector2Int(0, 0), m.StartCell, pic);
            Assert.AreEqual(new Vector2Int(s - 1, s - 1), m.BossCell, pic);
            Assert.AreEqual(HuntMansionRoomType.Start, m.Room(m.StartCell), pic);
            Assert.AreEqual(HuntMansionRoomType.Boss, m.Room(m.BossCell), pic);
            Assert.AreEqual(1, m.DoorCount(m.BossCell), "보스방 문 1개 " + pic);

            var seen = new bool[s * s];
            var q = new Queue<Vector2Int>();
            q.Enqueue(m.StartCell); seen[m.Index(m.StartCell)] = true;
            int reach = 0;
            while (q.Count > 0)
            {
                var c = q.Dequeue(); reach++;
                foreach (var d in HuntMansionMap.AllDirs)
                {
                    if (!m.HasDoor(c, d)) continue;
                    var n = c + HuntMansionMap.Offset(d);
                    Assert.IsTrue(m.HasRoom(n), "문 너머에 방이 있어야 함 " + c + " " + d + " " + pic);
                    Assert.IsTrue(m.HasDoor(n, HuntMansionMap.Opposite(d)), "문 대칭 " + c + " " + d + " " + pic);
                    if (seen[m.Index(n)]) continue;
                    seen[m.Index(n)] = true; q.Enqueue(n);
                }
            }
            Assert.AreEqual(m.RoomCount, reach, "모든 방 도달 가능 " + pic);
            Assert.That(m.RoomCount, Is.InRange(r.roomsMin, HuntMansionMapGen.RoomsMax(r)), pic);
            Assert.That(m.ShortestPath(), Is.InRange(r.routeLenMin, r.routeLenMax), "최단 경로 보스 전 방 수 " + pic);
        }
    }

    [Test]
    public void ShopPerBranch_StorageOnTwigEnds()
    {
        var r = Rules();
        r.shopPerRoute = 1;
        for (int seed = 0; seed < 200; seed++)
        {
            var m = Gen(seed, r);
            string pic = "seed " + seed + "\n" + m.ToAscii();
            var perPath = new List<int>();
            var onPath = new bool[m.Size * m.Size];
            SimplePaths(m, m.StartCell, new bool[m.Size * m.Size], 0, perPath, onPath, new List<int>());
            Assert.Greater(perPath.Count, 0, pic);

            Assert.AreEqual(2, m.CountOf(HuntMansionRoomType.Shop), "상점 2개 " + pic);
            int shopA = 0, shopB = 0;
            var routeA = new List<Vector2Int>(m.RouteA);
            var routeB = new List<Vector2Int>(m.RouteB);
            for (int i = 0; i < m.Size * m.Size; i++)
            {
                var c = m.CellOf(i);
                var t = m.Room(c);
                if (t == HuntMansionRoomType.Shop)
                {
                    if (routeA.Contains(c) && !routeB.Contains(c)) shopA++;
                    if (routeB.Contains(c) && !routeA.Contains(c)) shopB++;
                    Assert.IsFalse(m.HasCombat(c), "상점은 전투 없음");
                }
                if (t == HuntMansionRoomType.Storage)
                {
                    Assert.IsFalse(onPath[i], "압류 창고는 경로 밖 (가지) " + c + " " + pic);
                    Assert.AreEqual(1, m.DoorCount(c), "압류 창고는 가지 끝 " + c + " " + pic);
                    Assert.IsFalse(m.HasCombat(c), "압류 창고는 전투 없음");
                }
                if (t == HuntMansionRoomType.Elite)
                    Assert.That(m.EliteVariant(c), Is.InRange(0, r.eliteKinds - 1));
            }
            Assert.AreEqual(1, shopA, "A 전용 구간 상점 1개 " + pic);
            Assert.AreEqual(1, shopB, "B 전용 구간 상점 1개 " + pic);
            Assert.That(m.CountOf(HuntMansionRoomType.Storage), Is.InRange(1, 2), "압류 창고 1~2개 " + pic);
            Assert.IsTrue(m.HasCombat(m.StartCell), "시작방도 전투 있음");
            Assert.IsTrue(m.HasCombat(m.BossCell));
        }
    }

    [Test]
    public void SameSeed_SameMap()
    {
        var r = Rules();
        for (int seed = 0; seed < 30; seed++)
            Assert.AreEqual(Gen(seed, r).ToAscii(), Gen(seed, r).ToAscii(), "seed " + seed);
    }

    [Test]
    public void Variety_ManyShapes_ShortcutMaps_AllThreeRouteTypes()
    {
        var r = Rules();
        var shapes = new HashSet<string>();
        int shortcut = 0, splitMeet = 0, shareSplit = 0, outer = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            var m = Gen(seed, r);
            var chars = m.ToAscii().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (chars[i] != ' ' && chars[i] != '\n' && chars[i] != '-' && chars[i] != '|') chars[i] = 'o';
            shapes.Add(new string(chars));

            int la = m.RouteA.Length, lb = m.RouteB.Length;
            if (Mathf.Abs(la - lb) >= 2) shortcut++;
            int meets = HuntMansionMapGen.MeetCount(m.RouteA, m.RouteB);
            bool splitAtStart = m.RouteA[1] != m.RouteB[1];
            if (m.Shape == HuntMansionRouteShape.SplitMeet && splitAtStart && meets >= 1) splitMeet++;
            if (m.Shape == HuntMansionRouteShape.ShareSplit && !splitAtStart) shareSplit++;
            if (m.Shape == HuntMansionRouteShape.ShortcutOuter && Mathf.Abs(la - lb) >= 2 && meets == 0) outer++;
        }
        Assert.GreaterOrEqual(shapes.Count, 120, "서로 다른 맵 모양 수");
        Assert.GreaterOrEqual(shortcut, 10, "지름길/돌아가는 길 (길이 차 ≥ 2) 맵 수");
        Assert.Greater(splitMeet, 0, "(가) 바로 갈라져 중간에 만남");
        Assert.Greater(shareSplit, 0, "(나) 같이 가다 갈라짐");
        Assert.Greater(outer, 0, "(다) 지름길 + 바깥 긴 길");
    }

    [Test]
    public void Explore_NextRoomBranchesHinted_NotBeyond()
    {
        var r = Rules();
        var dirs = HuntMansionMap.AllDirs;
        for (int seed = 0; seed < 60; seed++)
        {
            var m = Gen(seed, r);
            var ex = new HuntMansionExplore(m);
            for (int y = 0; y < m.Size; y++)
                for (int x = 0; x < m.Size; x++)
                {
                    var c = new Vector2Int(x, y);
                    foreach (var d in dirs)
                    {
                        if (!m.HasDoor(c, d)) { Assert.IsFalse(ex.IsDoorHinted(c, d)); continue; }
                        var o = c + HuntMansionMap.Offset(d);
                        bool seenNext = m.Connected(m.StartCell, c) && c != m.StartCell || m.Connected(m.StartCell, o) && o != m.StartCell;
                        bool known = c == m.StartCell || o == m.StartCell;
                        Assert.AreEqual(!known && seenNext, ex.IsDoorHinted(c, d), "seed " + seed + " " + c + " " + d + "\n" + m.ToAscii());
                    }
                }
        }
    }

    [Test]
    public void Explore_StartShowsStartDoorNeighborsAndBoss_NotWalledNeighbors()
    {
        var r = Rules();
        int walledSeen = 0;
        for (int seed = 0; seed < 100; seed++)
        {
            var m = Gen(seed, r);
            var ex = new HuntMansionExplore(m);
            string pic = "seed " + seed + "\n" + m.ToAscii();
            Assert.IsTrue(ex.IsVisited(m.StartCell));
            for (int y = 0; y < m.Size; y++)
                for (int x = 0; x < m.Size; x++)
                {
                    var c = new Vector2Int(x, y);
                    bool expect = m.HasRoom(c) && (c == m.StartCell || c == m.BossCell || m.Connected(m.StartCell, c));
                    Assert.AreEqual(expect, ex.IsKnown(c), "시작 직후 보임 " + c + " " + pic);
                }

            var nb = new List<Vector2Int>();
            m.Neighbors(m.StartCell, nb);
            var first = nb[0];
            ex.Enter(first);
            ex.MarkCleared(first);
            Assert.IsTrue(ex.IsCleared(first));
            foreach (var d in HuntMansionMap.AllDirs)
            {
                var n = first + HuntMansionMap.Offset(d);
                if (!m.HasRoom(n)) continue;
                Assert.AreEqual(m.HasDoor(first, d), ex.IsDoorKnown(first, d));
                if (m.HasDoor(first, d)) Assert.IsTrue(ex.IsKnown(n), pic);
                else if (n != m.BossCell && !m.Connected(m.StartCell, n) && !ex.IsVisited(n))
                {
                    bool viaOther = false;
                    foreach (var d2 in HuntMansionMap.AllDirs)
                        if (m.HasDoor(n, d2) && ex.IsVisited(n + HuntMansionMap.Offset(d2))) viaOther = true;
                    if (!viaOther)
                    {
                        Assert.IsFalse(ex.IsKnown(n), "문 없이 붙은 방은 안 보임 " + n + " " + pic);
                        walledSeen++;
                    }
                }
            }
        }
        Assert.Greater(walledSeen, 0, "문 없이 붙은 방 사례가 한 번은 있어야 함");
    }

    [Test]
    public void Seeds0To499_Elites_TwoPerRoute_FourTotal_UniqueKinds_NotOnTwigOrShared()
    {
        var r = OldEliteRules();
        Assert.AreEqual(2, r.eliteRouteMin);
        Assert.AreEqual(2, r.eliteRouteMax);
        Assert.AreEqual(0f, r.eliteTwigChance);
        int fallback = 0, roomSum = 0, allPathBelow2 = 0;
        var relax = new int[HuntMansionMapGen.EliteRelaxMax + 1];
        var spCombat = new SortedDictionary<int, int>();
        var routeNormal = new SortedDictionary<int, int>();
        for (int seed = 0; seed < 500; seed++)
        {
            var m = Gen(seed, r);
            string pic = "seed " + seed + "\n" + m.ToAscii();
            Assert.IsTrue(HuntMansionMapGen.Validate(m, r, out var why), why + "\n" + pic);
            if (m.IsFallback) fallback++;
            roomSum += m.RoomCount;
            relax[m.EliteRelax]++;
            int s = m.Size;
            var onPath = new bool[s * s];
            var perPath = new List<int>();
            SimplePaths(m, m.StartCell, new bool[s * s], 0, perPath, onPath, new List<int>());
            int minPath = int.MaxValue;
            foreach (int e in perPath) minPath = Mathf.Min(minPath, e);
            if (minPath < 2) allPathBelow2++;

            var routeA = new List<Vector2Int>(m.RouteA);
            var routeB = new List<Vector2Int>(m.RouteB);
            int total = 0, inA = 0, inB = 0;
            var kinds = new HashSet<int>();
            for (int i = 0; i < s * s; i++)
            {
                var c = m.CellOf(i);
                if (m.Room(c) != HuntMansionRoomType.Elite) continue;
                total++;
                Assert.IsTrue(onPath[i], "가지 칸에 특수요괴 없음 " + c + " " + pic);
                bool a = routeA.Contains(c), b = routeB.Contains(c);
                Assert.IsFalse(a && b, "두 길이 겹치는 칸에 특수요괴 없음 " + c + " " + pic);
                if (a) inA++;
                if (b) inB++;
                Assert.IsTrue(kinds.Add(m.EliteVariant(c)), "특수요괴 종류 겹침 " + c + " " + pic);
            }
            Assert.AreEqual(4, total, "맵 전체 특수요괴방 4 " + pic);
            Assert.AreEqual(2, inA, "갈래 A 특수요괴방 2 " + pic);
            Assert.AreEqual(2, inB, "갈래 B 특수요괴방 2 " + pic);
            for (int k = 0; k < 4; k++) Assert.IsTrue(kinds.Contains(k), "종류 " + k + " 한 번 " + pic);

            int sc = ShortestPathCombat(m);
            spCombat[sc] = spCombat.TryGetValue(sc, out var x) ? x + 1 : 1;
            foreach (var route in new[] { m.RouteA, m.RouteB })
            {
                int n = 0;
                foreach (var c in route) if (m.Room(c) == HuntMansionRoomType.Normal) n++;
                routeNormal[n] = routeNormal.TryGetValue(n, out var y) ? y + 1 : 1;
            }
        }
        Debug.Log("[MANSION-STATS] 예비 맵 " + fallback + "/500 · 방 수 평균 " + (roomSum / 500f).ToString("0.00")
            + " · 완화 단계(0 엄격/1 보스 옆/2 인접) " + relax[0] + "/" + relax[1] + "/" + relax[2]
            + " · 특수요괴 2개 미만 지나는 경로가 있는 맵 " + allPathBelow2
            + "\n최단 길 전투방 수(시작·보스 제외): " + Dist(spCombat)
            + "\n한 갈래 일반 전투방 수(시작 제외, 1000갈래): " + Dist(routeNormal));
        Assert.Less(fallback, 25, "예비 맵 " + fallback + "/500");
    }

    [Test]
    public void EliteKinds_ShuffledPerSeed_RouteAGetsDifferentPairs()
    {
        var r = Rules();
        var pairs = new HashSet<string>();
        for (int seed = 0; seed < 100; seed++)
        {
            var m = Gen(seed, r);
            var a = new List<int>();
            foreach (var c in m.RouteA) if (m.Room(c) == HuntMansionRoomType.Elite) a.Add(m.EliteVariant(c));
            pairs.Add(string.Join(",", a));
        }
        Assert.GreaterOrEqual(pairs.Count, 8, "갈래 A의 특수요괴 종류·순서 조합 수 (12가지 중)");
    }

    [Test]
    public void Fallback_TwoElitesPerRoute_UniqueKinds()
    {
        var r = OldEliteRules();
        Assert.IsTrue(HuntMansionMapGen.Validate(HuntMansionMapGen.BuildFallback(r), r, out var why), why);
        var fb = HuntMansionMapGen.BuildFallback(r);
        int a = 0, b = 0;
        var kinds = new HashSet<int>();
        for (int i = 0; i < fb.Size * fb.Size; i++)
        {
            var c = fb.CellOf(i);
            if (fb.Room(c) != HuntMansionRoomType.Elite) continue;
            if (System.Array.IndexOf(fb.RouteA, c) >= 0) a++;
            if (System.Array.IndexOf(fb.RouteB, c) >= 0) b++;
            kinds.Add(fb.EliteVariant(c));
        }
        Assert.AreEqual(2, a, fb.ToAscii());
        Assert.AreEqual(2, b, fb.ToAscii());
        Assert.AreEqual(4, kinds.Count, fb.ToAscii());
    }

    static string Dist(SortedDictionary<int, int> d)
    {
        var parts = new List<string>();
        foreach (var kv in d) parts.Add(kv.Key + ":" + kv.Value);
        return string.Join(" ", parts);
    }

    static int ShortestPathCombat(HuntMansionMap m)
    {
        int n = m.Size * m.Size;
        var prev = new int[n];
        for (int i = 0; i < n; i++) prev[i] = -2;
        var q = new Queue<int>();
        int si = m.Index(m.StartCell), bi = m.Index(m.BossCell);
        prev[si] = -1; q.Enqueue(si);
        while (q.Count > 0)
        {
            int i = q.Dequeue();
            if (i == bi) break;
            var c = m.CellOf(i);
            foreach (var d in HuntMansionMap.AllDirs)
            {
                if (!m.HasDoor(c, d)) continue;
                int j = m.Index(c + HuntMansionMap.Offset(d));
                if (prev[j] != -2) continue;
                prev[j] = i; q.Enqueue(j);
            }
        }
        int count = 0;
        for (int i = prev[bi]; i >= 0 && i != si; i = prev[i]) if (m.HasCombat(m.CellOf(i))) count++;
        return count;
    }

    [Test]
    public void Wells_0To2_DeadEndOnPathRoom_NotOnTwig_StartBossKept_RoomsUpToMax()
    {
        var r = Rules();
        Assert.AreEqual(32, r.roomsMax, "방 수 상한 32 (상점 가지 2칸 포함)");
        Assert.AreEqual(2, r.WellMax);
        int withWell = 0;
        var nb = new List<Vector2Int>();
        for (int seed = 0; seed < 200; seed++)
        {
            var m = Gen(seed, r);
            string pic = "seed " + seed + "\n" + m.ToAscii();
            Assert.IsTrue(HuntMansionMapGen.Validate(m, r, out var why), why + "\n" + pic);
            int s = m.Size;
            Assert.AreEqual(HuntMansionRoomType.Start, m.Room(new Vector2Int(0, 0)), pic);
            Assert.AreEqual(HuntMansionRoomType.Boss, m.Room(new Vector2Int(s - 1, s - 1)), pic);
            Assert.AreEqual(1, m.DoorCount(m.BossCell), "보스 문 1개 " + pic);
            Assert.LessOrEqual(m.RoomCount, HuntMansionMapGen.RoomsMax(r), pic);
            int wells = m.CountOf(HuntMansionRoomType.Well);
            Assert.That(wells, Is.InRange(0, 2), pic);
            Assert.LessOrEqual(m.RoomCount - wells, HuntMansionMapGen.RoomsMax(r) - r.WellMax, "우물 뺀 방 수는 예전 상한 안 (곁가지 상점 +2칸 포함) " + pic);
            if (wells > 0) withWell++;
            var vis = new bool[s * s]; var onPath = new bool[s * s];
            SimplePaths(m, m.StartCell, vis, 0, new List<int>(), onPath, new List<int>());
            for (int i = 0; i < s * s; i++)
            {
                var c = m.CellOf(i);
                if (m.Room(c) != HuntMansionRoomType.Well) continue;
                Assert.IsFalse(onPath[i], "우물은 경로 밖 " + c + " " + pic);
                Assert.AreEqual(1, m.DoorCount(c), "우물 = 막다른 끝 (이웃 1개) " + c + " " + pic);
                m.Neighbors(c, nb);
                Assert.IsTrue(onPath[m.Index(nb[0])], "우물 가지는 길 위 방에서 새로 친다 (기존 가지 방에 안 붙음) " + c + " " + pic);
                Assert.AreNotEqual(m.BossCell, nb[0], pic);
            }
        }
        Assert.Greater(withWell, 100, "우물 있는 맵이 대부분");
    }

    [Test]
    public void Wells_CountDistribution_About25_50_25()
    {
        var r = Rules();
        var n = new int[3];
        const int total = 400;
        for (int seed = 1000; seed < 1000 + total; seed++) n[Gen(seed, r).CountOf(HuntMansionRoomType.Well)]++;
        string msg = "0개 " + n[0] + " · 1개 " + n[1] + " · 2개 " + n[2] + " / " + total;
        Assert.That(n[0] / (float)total, Is.InRange(0.17f, 0.33f), msg);
        Assert.That(n[1] / (float)total, Is.InRange(0.40f, 0.60f), msg);
        Assert.That(n[2] / (float)total, Is.InRange(0.15f, 0.33f), msg);
    }

    [Test]
    public void Wells_DoNotChangeOtherRooms()
    {
        var r = Rules();
        var rNo = Rules();
        rNo.wellZeroWeight = 1f; rNo.wellOneWeight = 0f; rNo.wellTwoWeight = 1e-7f;
        int compared = 0;
        for (int seed = 0; seed < 150; seed++)
        {
            var a = Gen(seed, r);
            var b = Gen(seed, rNo);
            if (a.Attempts != b.Attempts || a.IsFallback || b.IsFallback) continue;
            compared++;
            for (int i = 0; i < a.Size * a.Size; i++)
            {
                var c = a.CellOf(i);
                if (a.Room(c) == HuntMansionRoomType.Well) { Assert.AreEqual(HuntMansionRoomType.None, b.Room(c), "seed " + seed); continue; }
                Assert.AreEqual(b.Room(c), a.Room(c), "seed " + seed + " " + c + "\n" + a.ToAscii() + "\n" + b.ToAscii());
                Assert.AreEqual(b.EliteVariant(c), a.EliteVariant(c), "seed " + seed + " " + c);
                foreach (var d in HuntMansionMap.AllDirs)
                {
                    if (a.Room(c + HuntMansionMap.Offset(d)) == HuntMansionRoomType.Well) continue;
                    Assert.AreEqual(b.HasDoor(c, d), a.HasDoor(c, d), "seed " + seed + " 문 " + c + " " + d);
                }
            }
        }
        Assert.Greater(compared, 50, "비교한 시드 수");
    }

    [Test]
    public void Fallback_Validates()
    {
        var r = Rules();
        var fb = HuntMansionMapGen.BuildFallback(r);
        Assert.IsTrue(HuntMansionMapGen.Validate(fb, r, out var why), why + "\n" + fb.ToAscii());
        Assert.IsTrue(fb.IsFallback);
        Assert.That(fb.ShortestPath(), Is.InRange(12, 14), "예비 맵도 최단 이동 12~14 " + fb.ToAscii());
    }

    [Test]
    public void Seeds0To299_ShortestMove12To14_Mixed_FallbackRare_BranchRoomsAtLeast5()
    {
        var r = Rules();
        Assert.AreEqual(12, r.routeLenMin);
        Assert.AreEqual(14, r.routeLenMax);
        const int total = 300;
        int fallback = 0, inRange = 0, n12 = 0, n14 = 0, branchSum = 0;
        for (int seed = 0; seed < total; seed++)
        {
            var m = Gen(seed, r);
            Assert.IsTrue(HuntMansionMapGen.Validate(m, r, out var why), "seed " + seed + ": " + why + "\n" + m.ToAscii());
            if (m.IsFallback) fallback++;
            int sp = m.ShortestPath();
            if (sp >= 12 && sp <= 14) inRange++;
            if (sp == 12) n12++;
            if (sp == 14) n14++;
            for (int i = 0; i < m.Size * m.Size; i++)
            {
                var c = m.CellOf(i);
                if (m.HasRoom(c) && m.DoorCount(c) >= 3) branchSum++;
            }
        }
        string msg = "예비 맵 " + fallback + " · 12~14 " + inRange + " (12: " + n12 + ", 14: " + n14 + ") · 갈림 방 평균 " + (branchSum / (float)total).ToString("0.00") + " / " + total;
        Debug.Log("[MANSION-LONG] " + msg);
        Assert.LessOrEqual(fallback, total * 2 / 100, "예비 맵 2% 이하 " + msg);
        Assert.GreaterOrEqual(inRange, total * 98 / 100, "최단 이동 12~14가 98% 이상 " + msg);
        Assert.GreaterOrEqual(n12, total / 5, "12와 14가 섞임 " + msg);
        Assert.GreaterOrEqual(n14, total / 5, "12와 14가 섞임 " + msg);
        Assert.GreaterOrEqual(branchSum / (float)total, 5f, "갈림 방(문 3개 이상) 평균 5 이상 — 선택지 유지 " + msg);
    }
}
