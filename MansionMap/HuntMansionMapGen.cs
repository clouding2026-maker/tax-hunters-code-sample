using System;
using System.Collections.Generic;
using UnityEngine;

public class HuntMansionMapRules
{
    public int size = 6;
    public int routeLenMin = 9, routeLenMax = 12;
    public int routeDistinctMin = 3;
    public int routeMeetMax = 2;
    public int twigMin = 2, twigMax = 4;
    public float twigTwoChance = 0.2f;
    public int loopMax = 1;
    public float loopChance = 0.35f;
    public int roomsMin = 18, roomsMax = 26;
    public int eliteRouteMin = 2, eliteRouteMax = 2;
    public int shopMinStep = 0, eliteMinStep = 0;
    public int eliteFirstStep = 0;
    public int eliteGapRooms = 2;
    public float eliteTwigChance = 0f;
    public int shopPerRoute = 1;
    public float shopEarlyMin = 0.2f, shopEarlyMax = 0.5f, shopLateMin = 0.55f, shopLateMax = 0.85f;
    public int shopGapMin = 3;
    public bool shopAfterSpecial = false;
    public float storageTwoChance = 0.4f;
    public int eliteKinds = 4;
    public int maxAttempts = 200;
    public float walkBackWeight = 0.25f;
    public float shapeSplitMeetWeight = 0.3f, shapeShareSplitWeight = 0.3f, shapeShortcutOuterWeight = 0.25f, shapeFreeWeight = 0.15f;
    public float wellZeroWeight = 0.25f, wellOneWeight = 0.5f, wellTwoWeight = 0.25f;

    public int WellMax => wellTwoWeight > 0f ? 2 : wellOneWeight > 0f ? 1 : 0;

    public static HuntMansionMapRules FromConfig(HuntConfig c)
    {
        var r = new HuntMansionMapRules();
        if (c == null) return r;
        r.size = c.mansionSize;
        r.routeLenMin = c.mansionRouteLenMin; r.routeLenMax = c.mansionRouteLenMax;
        r.routeDistinctMin = c.mansionRouteDistinctMin;
        r.routeMeetMax = c.mansionRouteMeetMax;
        r.twigMin = c.mansionTwigMin; r.twigMax = c.mansionTwigMax;
        r.twigTwoChance = c.mansionTwigTwoChance;
        r.loopMax = c.mansionLoopMax; r.loopChance = c.mansionLoopChance;
        r.roomsMin = c.mansionRoomsMin; r.roomsMax = c.mansionRoomsMax;
        r.eliteRouteMin = c.mansionEliteRouteMin; r.eliteRouteMax = c.mansionEliteRouteMax;
        r.eliteTwigChance = c.mansionEliteTwigChance;
        r.shopMinStep = c.mansionShopMinStep; r.eliteMinStep = c.mansionEliteMinStep;
        r.eliteFirstStep = c.mansionEliteFirstStep; r.eliteGapRooms = c.mansionEliteGapRooms;
        r.shopPerRoute = c.mansionShopPerRoute;
        r.shopEarlyMin = c.mansionShopEarlyMin; r.shopEarlyMax = c.mansionShopEarlyMax;
        r.shopLateMin = c.mansionShopLateMin; r.shopLateMax = c.mansionShopLateMax;
        r.shopGapMin = c.mansionShopGapMin;
        r.shopAfterSpecial = c.mansionShopAfterSpecial;
        r.storageTwoChance = c.mansionStorageTwoChance;
        r.eliteKinds = c.mansionEliteKinds;
        r.maxAttempts = c.mansionMaxAttempts;
        r.walkBackWeight = c.mansionWalkBackWeight;
        r.shapeSplitMeetWeight = c.mansionShapeSplitMeetWeight;
        r.shapeShareSplitWeight = c.mansionShapeShareSplitWeight;
        r.shapeShortcutOuterWeight = c.mansionShapeShortcutOuterWeight;
        r.shapeFreeWeight = c.mansionShapeFreeWeight;
        r.wellZeroWeight = c.mansionWellZeroWeight;
        r.wellOneWeight = c.mansionWellOneWeight;
        r.wellTwoWeight = c.mansionWellTwoWeight;
        return r;
    }
}

public static class HuntMansionMapGen
{
    const int PathCap = 20000;
    const int WalkTryLimit = 40;
    const int ElitePlaceTryLimit = 12;
    const int ElitePickTryLimit = 16;
    const double ExtraDetourChance = 0.4;
    const int SplitMeetRouteMin = 8;
    const int MeetIndexMin = 3, MeetRoomsAfter = 5;
    const int SharedRoomsMin = 2, SharedRoomsMax = 4;
    const int RejoinOffsetKinds = 2;
    const int SplitLengthMin = 4;
    const float DiagonalBalanceWeight = 4f, DiagonalEvenWeight = 2f;
    const float StraightForwardWeight = 5f, StraightBackMultiplier = 3f;
    const float WalkBackWeightMin = 0.01f;
    const int EdgeKeyStride = 100000;

    public static HuntMansionMap Generate(System.Random rng, HuntMansionMapRules rules)
    {
        if (rules == null) rules = new HuntMansionMapRules();
        if (rng == null) rng = new System.Random(0);
        int attempts = Mathf.Max(1, rules.maxAttempts);
        int floor = PickMapDetourFloor(rng, rules, 2 * rules.size - 3);
        for (int a = 1; a <= attempts; a++)
        {
            var map = TryBuild(rng, rules, a <= attempts / 2 ? floor : 0);
            if (map != null && Validate(map, rules, out _))
            {
                map.Attempts = a;
                return map;
            }
        }
        var fb = BuildFallback(rules);
        fb.Attempts = attempts;
        Debug.LogWarning(Validate(fb, rules, out var fallbackWhy)
            ? "저택 맵 생성 " + attempts + "번 실패: 예비 맵 사용"
            : "저택 맵 생성 " + attempts + "번 실패: 예비 맵도 규칙에 어긋남 (" + fallbackWhy + ")");
        return fb;
    }

    static HuntMansionMap TryBuild(System.Random rng, HuntMansionMapRules r, int floor)
    {
        int s = r.size;
        if (s < 3) return null;
        var start = new Vector2Int(0, 0);
        var boss = new Vector2Int(s - 1, s - 1);
        var front = rng.NextDouble() < 0.5 ? new Vector2Int(s - 2, s - 1) : new Vector2Int(s - 1, s - 2);

        var shape = PickShape(rng, r);
        if (!BuildRoutes(rng, r, shape, floor, start, front, boss, out var routeA, out var routeB)) return null;
        if (!RoutesOk(r, routeA, routeB, out _)) return null;
        if (r.eliteFirstStep > 0 && (!EliteSlotsPossible(r, routeA, routeB, start, boss) || !EliteSlotsPossible(r, routeB, routeA, start, boss))) return null;
        if (rng.NextDouble() < 0.5) { var t = routeA; routeA = routeB; routeB = t; }

        var map = new HuntMansionMap(s);
        map.Shape = shape;
        map.RouteA = routeA.ToArray();
        map.RouteB = routeB.ToArray();
        var onRoute = new bool[s * s];
        AddRoute(map, routeA, onRoute);
        AddRoute(map, routeB, onRoute);
        map.SetRoom(start, HuntMansionRoomType.Start);
        map.SetRoom(boss, HuntMansionRoomType.Boss);
        map.SetDoor(front, boss);

        int routeRooms = 0;
        for (int i = 0; i < onRoute.Length; i++) if (onRoute[i]) routeRooms++;
        int baseRooms = routeRooms + 1;

        var twigShopA = new ShopTwig { idx = -1 };
        var twigShopB = new ShopTwig { idx = -1 };
        if (r.shopPerRoute >= 2)
        {
            if (!AddShopTwig(rng, r, map, routeA, routeB, out twigShopA) || !AddShopTwig(rng, r, map, routeB, routeA, out twigShopB)) return null;
            baseRooms += 2;
        }

        var twigEnds = new List<Vector2Int>();
        var twigFirst = new List<Vector2Int>();
        if (!AddTwigs(rng, r, map, onRoute, baseRooms, twigFirst, twigEnds)) return null;

        AddLoops(rng, r, map, onRoute, boss);
        if (floor > 0 && map.ShortestPath() < Manhattan(start, front) + 1 + 2 * floor) return null;

        if (!AssignTypes(rng, r, map, onRoute, routeA, routeB, twigEnds, twigShopA, twigShopB)) return null;

        if (ShopAfterSpecialOn(r) && !ApplyShopAfterSpecial(map)) return null;

        AddWells(rng, r, map, onRoute);
        return map;
    }

    static HuntMansionRouteShape PickShape(System.Random rng, HuntMansionMapRules r)
    {
        float a = Mathf.Max(0f, r.shapeSplitMeetWeight), b = Mathf.Max(0f, r.shapeShareSplitWeight);
        float c = Mathf.Max(0f, r.shapeShortcutOuterWeight), d = Mathf.Max(0f, r.shapeFreeWeight);
        float sum = a + b + c + d;
        if (sum <= 0f) return HuntMansionRouteShape.Free;
        double v = rng.NextDouble() * sum;
        if (v < a) return HuntMansionRouteShape.SplitMeet;
        if (v < a + b) return HuntMansionRouteShape.ShareSplit;
        if (v < a + b + c) return HuntMansionRouteShape.ShortcutOuter;
        return HuntMansionRouteShape.Free;
    }

    static void AddRoute(HuntMansionMap map, List<Vector2Int> route, bool[] onRoute)
    {
        for (int i = 0; i < route.Count; i++)
        {
            if (!map.HasRoom(route[i])) map.SetRoom(route[i], HuntMansionRoomType.Normal);
            onRoute[map.Index(route[i])] = true;
            if (i > 0) map.SetDoor(route[i - 1], route[i]);
        }
    }

    static int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

    static int PickDetours(System.Random rng, HuntMansionMapRules r, int manhattan, int floor)
    {
        int maxD = MaxDetours(r, manhattan);
        if (maxD <= 0) return 0;
        int minD = Mathf.Clamp(Mathf.Max(floor, MinDetours(r, manhattan)), 0, maxD);
        if (minD == 0) return rng.NextDouble() < ExtraDetourChance ? 1 : 0;
        return minD + rng.Next(maxD - minD + 1);
    }

    static int MaxDetours(HuntMansionMapRules r, int manhattan) => Mathf.Max(0, (r.routeLenMax - 1 - manhattan) / 2);

    static int MinDetours(HuntMansionMapRules r, int manhattan) => Mathf.Clamp((r.routeLenMin - manhattan) / 2, 0, MaxDetours(r, manhattan));

    static int PickMapDetourFloor(System.Random rng, HuntMansionMapRules r, int manhattan)
    {
        int lo = MinDetours(r, manhattan), hi = MaxDetours(r, manhattan);
        return hi <= lo ? lo : lo + rng.Next(hi - lo + 1);
    }

    static bool BuildRoutes(System.Random rng, HuntMansionMapRules r, HuntMansionRouteShape shape, int floor,
        Vector2Int start, Vector2Int front, Vector2Int boss, out List<Vector2Int> a, out List<Vector2Int> b)
    {
        a = null; b = null;
        int s = r.size;
        int man = Manhattan(start, front);
        switch (shape)
        {
            case HuntMansionRouteShape.SplitMeet:
            {
                a = Walk(rng, r, start, front, PickDetours(rng, r, man, floor), null, boss, 0);
                if (a == null || a.Count < SplitMeetRouteMin) return false;
                int k = MeetIndexMin + rng.Next(Mathf.Max(1, a.Count - MeetRoomsAfter - MeetIndexMin + 1));
                var meet = a[k];
                int dB = PickDetours(rng, r, man, floor);
                int d1 = dB > 0 && rng.NextDouble() < 0.5 ? 1 : 0, d2 = dB - d1;
                var blocked = new bool[s * s];
                Mark(blocked, s, a);
                blocked[meet.y * s + meet.x] = false;
                var b1 = Walk(rng, r, start, meet, d1, blocked, boss, 0);
                if (b1 == null) return false;
                Mark(blocked, s, b1);
                blocked[front.y * s + front.x] = false;
                var b2 = Walk(rng, r, meet, front, d2, blocked, boss, 0);
                if (b2 == null) return false;
                b = new List<Vector2Int>(b1);
                for (int i = 1; i < b2.Count; i++) b.Add(b2[i]);
                return true;
            }
            case HuntMansionRouteShape.ShareSplit:
            {
                a = Walk(rng, r, start, front, PickDetours(rng, r, man, floor), null, boss, 0);
                if (a == null) return false;
                int shared = SharedRoomsMin + rng.Next(SharedRoomsMax - SharedRoomsMin + 1);
                int j = rng.Next(RejoinOffsetKinds);
                int rejoin = a.Count - 1 - j;
                if (rejoin - (shared - 1) < SplitLengthMin) return false;
                var split = a[shared - 1];
                var meet = a[rejoin];
                var blocked = new bool[s * s];
                Mark(blocked, s, a);
                blocked[meet.y * s + meet.x] = false;
                int extra = a.Count - 1 + 2 * PickDetours(rng, r, man, floor) - ((shared - 1) + Manhattan(split, meet) + j);
                if (extra < 0 || extra % 2 != 0) extra = 0;
                var mid = Walk(rng, r, split, meet, extra / 2, blocked, boss, 0);
                if (mid == null) return false;
                b = new List<Vector2Int>();
                for (int i = 0; i < shared; i++) b.Add(a[i]);
                for (int i = 1; i < mid.Count; i++) b.Add(mid[i]);
                for (int i = rejoin + 1; i < a.Count; i++) b.Add(a[i]);
                return true;
            }
            case HuntMansionRouteShape.ShortcutOuter:
            {
                a = Walk(rng, r, start, front, MinDetours(r, man), null, boss, 1);
                if (a == null) return false;
                var blocked = new bool[s * s];
                Mark(blocked, s, a);
                blocked[front.y * s + front.x] = false;
                int d = Mathf.Max(1, MaxDetours(r, man));
                b = Walk(rng, r, start, front, d, blocked, boss, -1);
                return b != null;
            }
            default:
            {
                a = Walk(rng, r, start, front, PickDetours(rng, r, man, floor), null, boss, 0);
                b = Walk(rng, r, start, front, PickDetours(rng, r, man, floor), null, boss, 0);
                return a != null && b != null;
            }
        }
    }

    static void Mark(bool[] blocked, int s, List<Vector2Int> cells)
    {
        for (int i = 0; i < cells.Count; i++) blocked[cells[i].y * s + cells[i].x] = true;
    }

    static List<Vector2Int> Walk(System.Random rng, HuntMansionMapRules r, Vector2Int from, Vector2Int to, int detours,
        bool[] blocked, Vector2Int boss, int diagBias)
    {
        int s = r.size;
        int total = Manhattan(from, to) + 2 * Mathf.Max(0, detours);
        var visited = new bool[s * s];
        var path = new List<Vector2Int>(total + 1);
        var cand = new Vector2Int[4];
        var w = new float[4];
        for (int tries = 0; tries < WalkTryLimit; tries++)
        {
            Array.Clear(visited, 0, visited.Length);
            path.Clear();
            path.Add(from);
            visited[from.y * s + from.x] = true;
            var cur = from;
            int rem = total;
            Vector2Int lastStep = Vector2Int.zero;
            bool ok = true;
            while (rem > 0)
            {
                int dc = Manhattan(cur, to);
                int slack = rem - dc;
                int n = 0; float sum = 0f;
                for (int k = 0; k < 4; k++)
                {
                    var off = HuntMansionMap.Offset(HuntMansionMap.AllDirs[k]);
                    var nx = cur + off;
                    if (nx.x < 0 || nx.y < 0 || nx.x >= s || nx.y >= s) continue;
                    int ni = nx.y * s + nx.x;
                    if (visited[ni]) continue;
                    if (nx == to) { if (rem != 1) continue; }
                    else
                    {
                        if (nx == boss) continue;
                        if (blocked != null && blocked[ni]) continue;
                    }
                    int dn = Manhattan(nx, to);
                    if (dn > rem - 1) continue;
                    bool forward = dn < dc;
                    float wt;
                    if (forward)
                    {
                        wt = 1f;
                        if (diagBias > 0)
                        {
                            int rx = Mathf.Abs(to.x - cur.x), ry = Mathf.Abs(to.y - cur.y);
                            bool balances = (off.x != 0 && rx > ry) || (off.y != 0 && ry > rx);
                            wt = balances ? DiagonalBalanceWeight : (rx == ry ? DiagonalEvenWeight : 1f);
                        }
                        else if (diagBias < 0 && off == lastStep) wt = StraightForwardWeight;
                    }
                    else
                    {
                        if (slack <= 0) continue;
                        wt = Mathf.Max(WalkBackWeightMin, r.walkBackWeight);
                        if (diagBias < 0 && off == lastStep) wt *= StraightBackMultiplier;
                    }
                    cand[n] = nx; w[n] = wt; sum += wt; n++;
                }
                if (n == 0) { ok = false; break; }
                double v = rng.NextDouble() * sum;
                int pick = n - 1;
                for (int k = 0; k < n; k++) { v -= w[k]; if (v < 0) { pick = k; break; } }
                lastStep = cand[pick] - cur;
                cur = cand[pick];
                visited[cur.y * s + cur.x] = true;
                path.Add(cur);
                rem--;
            }
            if (ok && cur == to) return new List<Vector2Int>(path);
        }
        return null;
    }

    static bool RoutesOk(HuntMansionMapRules r, IList<Vector2Int> a, IList<Vector2Int> b, out string why)
    {
        why = null;
        if (!RouteOk(r, a, out why)) { why = "길 A: " + why; return false; }
        if (!RouteOk(r, b, out why)) { why = "길 B: " + why; return false; }
        if (a[0] != b[0] || a[a.Count - 1] != b[b.Count - 1]) { why = "두 길의 시작·끝이 다름"; return false; }
        int onlyA = 0, onlyB = 0;
        for (int i = 0; i < a.Count; i++) if (!b.Contains(a[i])) onlyA++;
        for (int i = 0; i < b.Count; i++) if (!a.Contains(b[i])) onlyB++;
        if (onlyA < r.routeDistinctMin || onlyB < r.routeDistinctMin) { why = "두 길의 서로 다른 방 " + onlyA + "/" + onlyB + " < " + r.routeDistinctMin; return false; }
        int meets = MeetCount(a, b);
        if (meets > r.routeMeetMax) { why = "중간에 만나는 횟수 " + meets + " > " + r.routeMeetMax; return false; }
        return true;
    }

    static bool RouteOk(HuntMansionMapRules r, IList<Vector2Int> p, out string why)
    {
        why = null;
        if (p == null || p.Count == 0) { why = "비어 있음"; return false; }
        if (p.Count < r.routeLenMin || p.Count > r.routeLenMax) { why = "방 수 " + p.Count + " (허용 " + r.routeLenMin + "~" + r.routeLenMax + ")"; return false; }
        for (int i = 0; i < p.Count; i++)
        {
            for (int j = i + 1; j < p.Count; j++) if (p[i] == p[j]) { why = "같은 방 두 번 " + p[i]; return false; }
            if (i > 0 && Manhattan(p[i - 1], p[i]) != 1) { why = "붙어 있지 않은 걸음 " + p[i - 1] + "→" + p[i]; return false; }
        }
        return true;
    }

    public static int MeetCount(IList<Vector2Int> a, IList<Vector2Int> b)
    {
        int runs = 0;
        bool prev = false;
        for (int i = 0; i < b.Count; i++)
        {
            bool shared = a.Contains(b[i]);
            if (shared && !prev) runs++;
            prev = shared;
        }
        return Mathf.Max(0, runs - 2);
    }

    struct ShopTwig { public int idx; public bool late; }

    static float ShopT(IList<Vector2Int> route, IList<Vector2Int> other, int i)
    {
        if (i < 0 || i >= route.Count || other.Contains(route[i])) return -1f;
        int first = -1, last = -1;
        for (int k = 0; k < route.Count; k++) if (!other.Contains(route[k])) { if (first < 0) first = k; last = k; }
        if (last <= first) return -1f;
        return (i - first) / (float)(last - first);
    }

    static bool InShopWindow(HuntMansionMapRules r, IList<Vector2Int> route, IList<Vector2Int> other, int i, bool late)
    {
        float t = ShopT(route, other, i);
        if (t < 0f) return false;
        float lo = late ? r.shopLateMin : r.shopEarlyMin, hi = late ? r.shopLateMax : r.shopEarlyMax;
        return t >= lo - 1e-4f && t <= hi + 1e-4f;
    }

    static void ShopWindow(HuntMansionMapRules r, IList<Vector2Int> route, IList<Vector2Int> other, bool late, List<int> idx)
    {
        idx.Clear();
        for (int i = 0; i < route.Count; i++) if (InShopWindow(r, route, other, i, late)) idx.Add(i);
    }

    static bool AddShopTwig(System.Random rng, HuntMansionMapRules r, HuntMansionMap map, List<Vector2Int> route, List<Vector2Int> other, out ShopTwig twig)
    {
        twig = new ShopTwig { idx = -1 };
        var win = new List<int>();
        var opp = new List<int>();
        var pairs = new List<KeyValuePair<int, Vector2Int>>();
        bool late = rng.NextDouble() < 0.5;
        for (int k = 0; k < 2; k++, late = !late)
        {
            ShopWindow(r, route, other, late, win);
            ShopWindow(r, route, other, !late, opp);
            pairs.Clear();
            foreach (int i in win)
            {
                bool gapOk = false;
                foreach (int j in opp) if (Mathf.Abs(i - j) >= r.shopGapMin) { gapOk = true; break; }
                if (!gapOk) continue;
                var p = route[i];
                foreach (var d in HuntMansionMap.AllDirs)
                {
                    var c = p + HuntMansionMap.Offset(d);
                    if (map.InBounds(c) && !map.HasRoom(c)) pairs.Add(new KeyValuePair<int, Vector2Int>(i, c));
                }
            }
            if (pairs.Count == 0) continue;
            var pick = pairs[rng.Next(pairs.Count)];
            map.SetRoom(pick.Value, HuntMansionRoomType.Shop);
            map.SetDoor(route[pick.Key], pick.Value);
            twig = new ShopTwig { idx = pick.Key, late = late };
            return true;
        }
        return false;
    }

    static void PathShopCands(HuntMansionMapRules r, HuntMansionMap map, List<Vector2Int> route, List<Vector2Int> other, ShopTwig twig,
        Vector2Int start, Vector2Int boss, List<Vector2Int> only)
    {
        only.Clear();
        for (int i = 0; i < route.Count; i++)
        {
            if (!InShopWindow(r, route, other, i, !twig.late) || Mathf.Abs(i - twig.idx) < r.shopGapMin) continue;
            if (ShopAllowed(map, route[i], start, boss)) only.Add(route[i]);
        }
    }

    static bool ShopTwoOk(HuntMansionMap map, HuntMansionMapRules r, out string why)
    {
        why = null;
        var routes = new[] { map.RouteA, map.RouteB };
        var nb = new List<Vector2Int>();
        for (int k = 0; k < 2; k++)
        {
            var route = routes[k];
            var other = routes[1 - k];
            string name = k == 0 ? "A" : "B";
            int path = 0, twig = 0, ip = -1, it = -1;
            for (int i = 0; i < route.Length; i++)
            {
                var c = route[i];
                if (Array.IndexOf(other, c) >= 0) continue;
                if (map.Room(c) == HuntMansionRoomType.Shop) { path++; ip = i; }
                map.Neighbors(c, nb);
                foreach (var q in nb)
                {
                    if (map.Room(q) != HuntMansionRoomType.Shop || Array.IndexOf(route, q) >= 0 || Array.IndexOf(other, q) >= 0) continue;
                    twig++; it = i;
                }
            }
            if (path != 1 || twig != 1) { why = "갈래 " + name + " 상점: 길 위 " + path + "개·가지 " + twig + "개 (각 1개여야 함)"; return false; }
            bool ok = (InShopWindow(r, route, other, ip, false) && InShopWindow(r, route, other, it, true))
                   || (InShopWindow(r, route, other, ip, true) && InShopWindow(r, route, other, it, false));
            if (!ok) { why = "갈래 " + name + " 상점 번호 길 위 " + ip + "·가지 " + it + "이 앞/뒤 구간에 하나씩이 아님"; return false; }
            if (Mathf.Abs(ip - it) < r.shopGapMin) { why = "갈래 " + name + " 상점 번호 차이 " + Mathf.Abs(ip - it) + " (최소 " + r.shopGapMin + ")"; return false; }
        }
        return true;
    }

    public static bool ShopAfterSpecialOn(HuntMansionMapRules r) => r != null && r.shopAfterSpecial && r.shopPerRoute >= 2 && r.eliteRouteMin >= 3;

    public static List<int> RouteEliteSteps(HuntMansionMap map, Vector2Int[] route, Vector2Int[] other)
    {
        var list = new List<int>();
        if (map == null || route == null) return list;
        for (int i = 0; i < route.Length; i++)
            if (map.Room(route[i]) == HuntMansionRoomType.Elite && (other == null || Array.IndexOf(other, route[i]) < 0)) list.Add(i);
        return list;
    }

    static int ShopSideWindow(List<int> el, int i)
    {
        for (int j = 0; j < 2; j++) if (i >= el[j] && i < el[j + 1]) return j;
        return -1;
    }

    static bool ShopSideAttach(HuntMansionMap map, Vector2Int c, out int k, out int i)
    {
        k = -1; i = -1;
        if (map.DoorCount(c) != 1) return false;
        Vector2Int at = c;
        foreach (var d in HuntMansionMap.AllDirs) if (map.HasDoor(c, d)) at = c + HuntMansionMap.Offset(d);
        int ia = Array.IndexOf(map.RouteA, at), ib = Array.IndexOf(map.RouteB, at);
        if (ia >= 0 && ib < 0) { k = 0; i = ia; return true; }
        if (ib >= 0 && ia < 0) { k = 1; i = ib; return true; }
        return false;
    }

    public const int ShopSideExtraRooms = 2;

    public static int RoomsMax(HuntMansionMapRules r) => r == null ? 0 : r.roomsMax + (ShopAfterSpecialOn(r) ? ShopSideExtraRooms : 0);

    public static bool ApplyShopAfterSpecial(HuntMansionMap map)
    {
        if (map == null || map.RouteA == null || map.RouteB == null) return false;
        var routes = new[] { map.RouteA, map.RouteB };
        var el = new List<int>[2];
        for (int k = 0; k < 2; k++)
        {
            el[k] = RouteEliteSteps(map, routes[k], routes[1 - k]);
            if (el[k].Count < 3) return false;
        }
        var has = new bool[2, 2];
        var spare = new List<Vector2Int>();
        for (int n = 0; n < map.Size * map.Size; n++)
        {
            var c = map.CellOf(n);
            if (map.Room(c) != HuntMansionRoomType.Shop) continue;
            if (Array.IndexOf(map.RouteA, c) >= 0 || Array.IndexOf(map.RouteB, c) >= 0) { map.SetRoom(c, HuntMansionRoomType.Normal); continue; }
            int j = -1;
            bool attached = ShopSideAttach(map, c, out int k, out int i);
            if (attached) j = ShopSideWindow(el[k], i);
            if (j >= 0 && !has[k, j]) has[k, j] = true;
            else if (attached) spare.Add(c);
            else map.ClearRoom(c);
        }
        for (int k = 0; k < 2; k++)
            for (int j = 0; j < 2; j++)
            {
                if (has[k, j]) continue;
                var route = routes[k];
                var other = routes[1 - k];
                for (int i = el[k][j]; i < el[k][j + 1] && !has[k, j]; i++)
                {
                    var p = route[i];
                    if (Array.IndexOf(other, p) >= 0 || p == map.StartCell || p == map.BossCell) continue;
                    for (int pass = 0; pass < 2 && !has[k, j]; pass++)
                    foreach (var d in HuntMansionMap.AllDirs)
                    {
                        var c = p + HuntMansionMap.Offset(d);
                        if (!map.InBounds(c)) continue;
                        if (pass == 0)
                        {
                            if (map.HasRoom(c)) continue;
                            map.SetRoom(c, HuntMansionRoomType.Shop);
                            map.SetDoor(p, c);
                            has[k, j] = true;
                            break;
                        }
                        if (map.DoorCount(c) != 1 || Array.IndexOf(map.RouteA, c) >= 0 || Array.IndexOf(map.RouteB, c) >= 0) continue;
                        var t = map.Room(c);
                        bool reuse = t == HuntMansionRoomType.Shop && spare.Remove(c);
                        if (!reuse)
                        {
                            if (t != HuntMansionRoomType.Normal && t != HuntMansionRoomType.Storage) continue;
                            if (!TakeSpare(map, spare, out var sp)) continue;
                            map.SetRoom(sp, t);
                        }
                        if (!map.HasDoor(p, d)) { map.ClearRoom(c); map.SetDoor(p, c); }
                        map.SetRoom(c, HuntMansionRoomType.Shop);
                        has[k, j] = true;
                        break;
                    }
                }
                if (!has[k, j]) return false;
            }
        foreach (var c in spare) map.ClearRoom(c);
        return true;
    }

    static bool TakeSpare(HuntMansionMap map, List<Vector2Int> spare, out Vector2Int s)
    {
        if (spare.Count > 0)
        {
            s = spare[spare.Count - 1];
            spare.RemoveAt(spare.Count - 1);
            return true;
        }
        foreach (var route in new[] { map.RouteA, map.RouteB })
            foreach (var p in route)
            {
                if (p == map.BossCell) continue;
                foreach (var d in HuntMansionMap.AllDirs)
                {
                    var c = p + HuntMansionMap.Offset(d);
                    if (!map.InBounds(c) || map.HasRoom(c)) continue;
                    map.SetRoom(c, HuntMansionRoomType.Normal);
                    map.SetDoor(p, c);
                    s = c;
                    return true;
                }
            }
        s = default;
        return false;
    }

    static bool ShopAfterSpecialOk(HuntMansionMap map, out string why)
    {
        why = null;
        if (map.CountOf(HuntMansionRoomType.Shop) != 4) { why = "상점 " + map.CountOf(HuntMansionRoomType.Shop) + "개 (4개여야 함)"; return false; }
        var routes = new[] { map.RouteA, map.RouteB };
        var el = new List<int>[2];
        for (int k = 0; k < 2; k++)
        {
            el[k] = RouteEliteSteps(map, routes[k], routes[1 - k]);
            if (el[k].Count < 3) { why = "갈래 " + (k == 0 ? "A" : "B") + " 특수요괴 " + el[k].Count + "개 (곁가지 상점은 3개 이상 필요)"; return false; }
        }
        var cnt = new int[2, 2];
        for (int n = 0; n < map.Size * map.Size; n++)
        {
            var c = map.CellOf(n);
            if (map.Room(c) != HuntMansionRoomType.Shop) continue;
            if (Array.IndexOf(map.RouteA, c) >= 0 || Array.IndexOf(map.RouteB, c) >= 0) { why = "길 위 상점 " + c + " (곁가지여야 함)"; return false; }
            if (!ShopSideAttach(map, c, out int k, out int i)) { why = "상점 " + c + "이 한 갈래 전용 길 방에 붙은 1칸 막다른 방이 아님"; return false; }
            int j = ShopSideWindow(el[k], i);
            if (j < 0) { why = "갈래 " + (k == 0 ? "A" : "B") + " 상점 " + c + "이 붙은 " + i + "번 방이 특수요괴 구간 밖 (특수요괴 " + el[k][0] + "·" + el[k][1] + "·" + el[k][2] + ")"; return false; }
            cnt[k, j]++;
        }
        for (int k = 0; k < 2; k++)
            for (int j = 0; j < 2; j++)
                if (cnt[k, j] != 1) { why = "갈래 " + (k == 0 ? "A" : "B") + " " + (j + 1) + "번째 특수요괴 뒤 상점 " + cnt[k, j] + "개 (1개여야 함)"; return false; }
        return true;
    }

    static bool AddTwigs(System.Random rng, HuntMansionMapRules r, HuntMansionMap map, bool[] onRoute, int baseRooms,
        List<Vector2Int> twigFirst, List<Vector2Int> twigEnds)
    {
        int roomsCap = r.roomsMax - r.WellMax;
        int lo = Mathf.Max(r.twigMin, (r.roomsMin - baseRooms + 1) / 2);
        int hi = Mathf.Min(r.twigMax, roomsCap - baseRooms);
        if (hi < lo) return false;
        int want = lo + rng.Next(hi - lo + 1);
        int rooms = baseRooms;
        var pairs = new List<KeyValuePair<Vector2Int, Vector2Int>>();
        for (int t = 0; t < want; t++)
        {
            pairs.Clear();
            for (int i = 0; i < onRoute.Length; i++)
            {
                if (!onRoute[i]) continue;
                var p = map.CellOf(i);
                foreach (var d in HuntMansionMap.AllDirs)
                {
                    var c = p + HuntMansionMap.Offset(d);
                    if (map.InBounds(c) && !map.HasRoom(c)) pairs.Add(new KeyValuePair<Vector2Int, Vector2Int>(p, c));
                }
            }
            if (pairs.Count == 0) break;
            var pick = pairs[rng.Next(pairs.Count)];
            map.SetRoom(pick.Value, HuntMansionRoomType.Normal);
            map.SetDoor(pick.Key, pick.Value);
            rooms++;
            twigFirst.Add(pick.Value);
            var end = pick.Value;
            if (rooms < roomsCap && rng.NextDouble() < r.twigTwoChance && TryExtend(rng, map, pick.Value, out var second))
            {
                end = second;
                rooms++;
            }
            twigEnds.Add(end);
        }
        if (twigEnds.Count < r.twigMin) return false;
        for (int i = 0; i < twigEnds.Count && rooms < r.roomsMin; i++)
        {
            if (twigEnds[i] != twigFirst[i]) continue;
            if (TryExtend(rng, map, twigFirst[i], out var second)) { twigEnds[i] = second; rooms++; }
        }
        return rooms >= r.roomsMin && rooms <= roomsCap;
    }

    static bool TryExtend(System.Random rng, HuntMansionMap map, Vector2Int from, out Vector2Int second)
    {
        second = from;
        int n = 0;
        var opts = new Vector2Int[4];
        foreach (var d in HuntMansionMap.AllDirs)
        {
            var c = from + HuntMansionMap.Offset(d);
            if (map.InBounds(c) && !map.HasRoom(c)) opts[n++] = c;
        }
        if (n == 0) return false;
        second = opts[rng.Next(n)];
        map.SetRoom(second, HuntMansionRoomType.Normal);
        map.SetDoor(from, second);
        return true;
    }

    public static int PickWellCount(System.Random rng, HuntMansionMapRules r)
    {
        float z = Mathf.Max(0f, r.wellZeroWeight), o = Mathf.Max(0f, r.wellOneWeight), t = Mathf.Max(0f, r.wellTwoWeight);
        float sum = z + o + t;
        if (sum <= 0f) return 0;
        double v = rng.NextDouble() * sum;
        if (v < z) return 0;
        if (v < z + o) return 1;
        return 2;
    }

    static void AddWells(System.Random rng, HuntMansionMapRules r, HuntMansionMap map, bool[] onRoute)
    {
        int want = PickWellCount(rng, r);
        if (want <= 0) return;
        var pairs = new List<KeyValuePair<Vector2Int, Vector2Int>>();
        int rooms = map.RoomCount;
        int roomsMax = RoomsMax(r);
        for (int w = 0; w < want && rooms < roomsMax; w++)
        {
            pairs.Clear();
            for (int i = 0; i < onRoute.Length; i++)
            {
                if (!onRoute[i]) continue;
                var p = map.CellOf(i);
                if (p == map.BossCell) continue;
                foreach (var d in HuntMansionMap.AllDirs)
                {
                    var c = p + HuntMansionMap.Offset(d);
                    if (map.InBounds(c) && !map.HasRoom(c)) pairs.Add(new KeyValuePair<Vector2Int, Vector2Int>(p, c));
                }
            }
            if (pairs.Count == 0) break;
            var pick = pairs[rng.Next(pairs.Count)];
            map.SetRoom(pick.Value, HuntMansionRoomType.Well);
            map.SetDoor(pick.Key, pick.Value);
            rooms++;
        }
    }

    static void AddLoops(System.Random rng, HuntMansionMapRules r, HuntMansionMap map, bool[] onRoute, Vector2Int boss)
    {
        var pairs = new List<KeyValuePair<Vector2Int, Vector2Int>>();
        for (int l = 0; l < r.loopMax; l++)
        {
            if (rng.NextDouble() >= r.loopChance) continue;
            pairs.Clear();
            for (int i = 0; i < onRoute.Length; i++)
            {
                if (!onRoute[i]) continue;
                var p = map.CellOf(i);
                var right = p + new Vector2Int(1, 0);
                var up = p + new Vector2Int(0, 1);
                if (map.InBounds(right) && onRoute[map.Index(right)] && !map.Connected(p, right)) pairs.Add(new KeyValuePair<Vector2Int, Vector2Int>(p, right));
                if (map.InBounds(up) && onRoute[map.Index(up)] && !map.Connected(p, up)) pairs.Add(new KeyValuePair<Vector2Int, Vector2Int>(p, up));
            }
            if (pairs.Count == 0) return;
            var pick = pairs[rng.Next(pairs.Count)];
            if (pick.Key == boss || pick.Value == boss) continue;
            map.SetDoor(pick.Key, pick.Value);
        }
    }

    static bool AssignTypes(System.Random rng, HuntMansionMapRules r, HuntMansionMap map, bool[] onRoute,
        List<Vector2Int> routeA, List<Vector2Int> routeB, List<Vector2Int> twigEnds, ShopTwig twigShopA, ShopTwig twigShopB)
    {
        var start = map.StartCell;
        var boss = map.BossCell;
        var elites = new List<Vector2Int>();
        var nb = new List<Vector2Int>();
        var cand = new List<Vector2Int>();
        var onlyA = new List<Vector2Int>();
        var onlyB = new List<Vector2Int>();
        var exclA = new List<Vector2Int>();
        var exclB = new List<Vector2Int>();
        for (int i = 0; i < routeA.Count; i++) { var c = routeA[i]; if (!routeB.Contains(c)) { exclA.Add(c); if (i >= r.shopMinStep && Manhattan(c, start) >= r.shopMinStep - 1 && ShopAllowed(map, c, start, boss)) onlyA.Add(c); } }
        for (int i = 0; i < routeB.Count; i++) { var c = routeB[i]; if (!routeA.Contains(c)) { exclB.Add(c); if (i >= r.shopMinStep && Manhattan(c, start) >= r.shopMinStep - 1 && ShopAllowed(map, c, start, boss)) onlyB.Add(c); } }
        if (r.shopPerRoute >= 2)
        {
            PathShopCands(r, map, routeA, routeB, twigShopA, start, boss, onlyA);
            PathShopCands(r, map, routeB, routeA, twigShopB, start, boss, onlyB);
        }
        if (onlyA.Count == 0 || onlyB.Count == 0) return false;

        if (r.eliteFirstStep > 0)
        {
            if (!PlaceElitesFixed(rng, r, map, routeA, routeB, exclA, exclB, onlyA, onlyB, start, boss, nb, elites)) return false;
        }
        else
        {
        var chosenA = new List<int>();
        var chosenB = new List<int>();
        var idxA = new List<int>();
        var idxB = new List<int>();
        Vector2Int bestShopA = default, bestShopB = default;
        var bestElites = new List<Vector2Int>();
        int bestMin = -1, bestLevel = -1;
        for (int level = 0; level <= EliteRelaxMax && bestMin < 0; level++)
        {
            for (int tryN = 0; tryN < ElitePlaceTryLimit; tryN++)
            {
                foreach (var c in exclA) map.SetRoom(c, HuntMansionRoomType.Normal);
                foreach (var c in exclB) map.SetRoom(c, HuntMansionRoomType.Normal);
                var shopA = onlyA[rng.Next(onlyA.Count)];
                var shopB = onlyB[rng.Next(onlyB.Count)];
                map.SetRoom(shopA, HuntMansionRoomType.Shop);
                map.SetRoom(shopB, HuntMansionRoomType.Shop);
                int nA = PickEliteCount(rng, r), nB = PickEliteCount(rng, r);
                if (!PickRouteElites(rng, map, routeA, routeB, nA, level, start, boss, idxA, chosenA, nb, r.eliteMinStep)) continue;
                foreach (int i in chosenA) map.SetRoom(routeA[i], HuntMansionRoomType.Elite);
                if (!PickRouteElites(rng, map, routeB, routeA, nB, level, start, boss, idxB, chosenB, nb, r.eliteMinStep)) continue;
                foreach (int i in chosenB) map.SetRoom(routeB[i], HuntMansionRoomType.Elite);
                if (!PathStats(map, null, out _, out int minAll, out _, null)) continue;
                if (minAll > bestMin)
                {
                    bestMin = minAll; bestLevel = level;
                    bestShopA = shopA; bestShopB = shopB;
                    bestElites.Clear();
                    foreach (int i in chosenA) bestElites.Add(routeA[i]);
                    foreach (int i in chosenB) bestElites.Add(routeB[i]);
                }
                if (minAll >= r.eliteRouteMin) break;
            }
        }
        if (bestMin < 0) return false;
        foreach (var c in exclA) map.SetRoom(c, HuntMansionRoomType.Normal);
        foreach (var c in exclB) map.SetRoom(c, HuntMansionRoomType.Normal);
        map.SetRoom(bestShopA, HuntMansionRoomType.Shop);
        map.SetRoom(bestShopB, HuntMansionRoomType.Shop);
        foreach (var e in bestElites) { map.SetRoom(e, HuntMansionRoomType.Elite); elites.Add(e); }
        map.EliteRelax = bestLevel;
        }

        int storages = rng.NextDouble() < r.storageTwoChance ? 2 : 1;
        cand.Clear();
        foreach (var t in twigEnds) if (map.Room(t) == HuntMansionRoomType.Normal) cand.Add(t);
        if (cand.Count < storages) return false;
        Shuffle(rng, cand);
        for (int i = 0; i < storages; i++) map.SetRoom(cand[i], HuntMansionRoomType.Storage);

        if (r.eliteTwigChance > 0f && rng.NextDouble() < r.eliteTwigChance)
        {
            cand.Clear();
            foreach (var t in twigEnds)
                if (EliteAllowed(map, t, start, boss, nb)) cand.Add(t);
            if (cand.Count > 0)
            {
                var t = cand[rng.Next(cand.Count)];
                map.SetRoom(t, HuntMansionRoomType.Elite);
                elites.Add(t);
            }
        }

        int kinds = Mathf.Max(1, r.eliteKinds);
        var bag = new List<int>();
        foreach (var e in elites)
        {
            if (bag.Count == 0)
            {
                for (int k = 0; k < kinds; k++) bag.Add(k);
                Shuffle(rng, bag);
            }
            map.SetEliteVariant(e, bag[bag.Count - 1]);
            bag.RemoveAt(bag.Count - 1);
        }
        return true;
    }

    static void Shuffle<T>(System.Random rng, List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            T t = list[i]; list[i] = list[j]; list[j] = t;
        }
    }

    public const int EliteRelaxMax = 2;

    static int PickEliteCount(System.Random rng, HuntMansionMapRules r)
    {
        int lo = Mathf.Max(0, r.eliteRouteMin), hi = Mathf.Max(lo, r.eliteRouteMax);
        return lo + rng.Next(hi - lo + 1);
    }

    static bool PickRouteElites(System.Random rng, HuntMansionMap map, List<Vector2Int> route, List<Vector2Int> other, int n, int level,
        Vector2Int start, Vector2Int boss, List<int> idx, List<int> chosen, List<Vector2Int> nb, int minStep = 0)
    {
        chosen.Clear();
        if (n <= 0) return true;
        idx.Clear();
        for (int i = Mathf.Max(1, minStep); i < route.Count; i++)
        {
            var c = route[i];
            if (other.Contains(c) || map.Room(c) != HuntMansionRoomType.Normal) continue;
            if (Manhattan(c, start) <= 1 || Manhattan(c, start) < minStep) continue;
            if (level < 1 && Manhattan(c, boss) <= 1) continue;
            idx.Add(i);
        }
        if (idx.Count < n) return false;
        for (int t = 0; t < ElitePickTryLimit; t++)
        {
            Shuffle(rng, idx);
            chosen.Clear();
            foreach (int i in idx)
            {
                if (chosen.Count >= n) break;
                if (level < 2)
                {
                    bool bad = false;
                    foreach (int j in chosen) if (Mathf.Abs(i - j) < 2) bad = true;
                    map.Neighbors(route[i], nb);
                    foreach (var q in nb)
                    {
                        if (map.Room(q) == HuntMansionRoomType.Elite) bad = true;
                        foreach (int j in chosen) if (route[j] == q) bad = true;
                    }
                    if (bad) continue;
                }
                chosen.Add(i);
            }
            if (chosen.Count == n) { chosen.Sort(); return true; }
        }
        chosen.Clear();
        return false;
    }

    static int EliteStep(HuntMansionMapRules r) => Mathf.Max(1, r.eliteGapRooms + 1);

    static bool FixedSlotOk(IList<Vector2Int> route, IList<Vector2Int> other, int i, Vector2Int start, Vector2Int boss)
    {
        var c = route[i];
        return !other.Contains(c) && Manhattan(c, start) > 1 && Manhattan(c, boss) > 1;
    }

    static bool EliteSlotsPossible(HuntMansionMapRules r, IList<Vector2Int> route, IList<Vector2Int> other, Vector2Int start, Vector2Int boss)
    {
        int f = r.eliteFirstStep, step = EliteStep(r), n = Mathf.Max(1, r.eliteRouteMin);
        if (f >= route.Count || !FixedSlotOk(route, other, f, start, boss)) return false;
        int placed = 1, last = f;
        for (int i = f + step; i < route.Count && placed < n; i++)
            if (i - last >= step && FixedSlotOk(route, other, i, start, boss)) { placed++; last = i; }
        return placed >= n;
    }

    static bool DoorTouchesElite(HuntMansionMap map, Vector2Int c, List<Vector2Int> nb)
    {
        map.Neighbors(c, nb);
        foreach (var q in nb) if (map.Room(q) == HuntMansionRoomType.Elite) return true;
        return false;
    }

    static bool PickRouteElitesFixed(System.Random rng, HuntMansionMapRules r, HuntMansionMap map, List<Vector2Int> route, List<Vector2Int> other, int n,
        Vector2Int start, Vector2Int boss, List<Vector2Int> nb, List<int> chosen)
    {
        chosen.Clear();
        if (n <= 0) return true;
        int f = r.eliteFirstStep, step = EliteStep(r);
        if (f >= route.Count) return false;
        if (!FixedSlotOk(route, other, f, start, boss) || map.Room(route[f]) != HuntMansionRoomType.Normal || DoorTouchesElite(map, route[f], nb)) return false;
        var cand = new List<int>();
        for (int i = f + step; i < route.Count; i++)
            if (FixedSlotOk(route, other, i, start, boss) && map.Room(route[i]) == HuntMansionRoomType.Normal && !DoorTouchesElite(map, route[i], nb)) cand.Add(i);
        var combos = new List<int[]>();
        var cur = new int[n];
        cur[0] = f;
        void Enum(int depth, int from)
        {
            if (depth == n) { combos.Add((int[])cur.Clone()); return; }
            for (int k = from; k < cand.Count; k++)
            {
                int i = cand[k];
                if (i - cur[depth - 1] < step) continue;
                bool bad = false;
                for (int d = 0; d < depth && !bad; d++) if (map.Connected(route[i], route[cur[d]])) bad = true;
                if (bad) continue;
                cur[depth] = i;
                Enum(depth + 1, k + 1);
            }
        }
        Enum(1, 0);
        if (combos.Count == 0) return false;
        chosen.AddRange(combos[rng.Next(combos.Count)]);
        return true;
    }

    static bool PickShop(System.Random rng, HuntMansionMap map, List<Vector2Int> only, List<Vector2Int> buf, out Vector2Int shop)
    {
        buf.Clear();
        foreach (var c in only) if (map.Room(c) == HuntMansionRoomType.Normal) buf.Add(c);
        shop = default;
        if (buf.Count == 0) return false;
        shop = buf[rng.Next(buf.Count)];
        return true;
    }

    static bool PlaceElitesFixed(System.Random rng, HuntMansionMapRules r, HuntMansionMap map, List<Vector2Int> routeA, List<Vector2Int> routeB,
        List<Vector2Int> exclA, List<Vector2Int> exclB, List<Vector2Int> onlyA, List<Vector2Int> onlyB, Vector2Int start, Vector2Int boss,
        List<Vector2Int> nb, List<Vector2Int> elites)
    {
        var chosenA = new List<int>();
        var chosenB = new List<int>();
        var buf = new List<Vector2Int>();
        var bestElites = new List<Vector2Int>();
        Vector2Int bestShopA = default, bestShopB = default;
        int bestMin = -1;
        for (int tryN = 0; tryN < ElitePlaceTryLimit; tryN++)
        {
            foreach (var c in exclA) map.SetRoom(c, HuntMansionRoomType.Normal);
            foreach (var c in exclB) map.SetRoom(c, HuntMansionRoomType.Normal);
            int nA = PickEliteCount(rng, r), nB = PickEliteCount(rng, r);
            if (!PickRouteElitesFixed(rng, r, map, routeA, routeB, nA, start, boss, nb, chosenA)) continue;
            foreach (int i in chosenA) map.SetRoom(routeA[i], HuntMansionRoomType.Elite);
            if (!PickRouteElitesFixed(rng, r, map, routeB, routeA, nB, start, boss, nb, chosenB)) continue;
            foreach (int i in chosenB) map.SetRoom(routeB[i], HuntMansionRoomType.Elite);
            if (!PickShop(rng, map, onlyA, buf, out var shopA) || !PickShop(rng, map, onlyB, buf, out var shopB)) continue;
            map.SetRoom(shopA, HuntMansionRoomType.Shop);
            map.SetRoom(shopB, HuntMansionRoomType.Shop);
            if (!PathStats(map, null, out _, out int minAll, out _, null)) continue;
            if (minAll > bestMin)
            {
                bestMin = minAll;
                bestShopA = shopA; bestShopB = shopB;
                bestElites.Clear();
                foreach (int i in chosenA) bestElites.Add(routeA[i]);
                foreach (int i in chosenB) bestElites.Add(routeB[i]);
            }
            if (minAll >= r.eliteRouteMin) break;
        }
        foreach (var c in exclA) map.SetRoom(c, HuntMansionRoomType.Normal);
        foreach (var c in exclB) map.SetRoom(c, HuntMansionRoomType.Normal);
        if (bestMin < 0) return false;
        map.SetRoom(bestShopA, HuntMansionRoomType.Shop);
        map.SetRoom(bestShopB, HuntMansionRoomType.Shop);
        foreach (var e in bestElites) { map.SetRoom(e, HuntMansionRoomType.Elite); elites.Add(e); }
        map.EliteRelax = 0;
        return true;
    }

    static bool FixedElitesOk(HuntMansionMap map, HuntMansionMapRules r, out string why)
    {
        why = null;
        int f = r.eliteFirstStep, step = EliteStep(r);
        var routes = new[] { map.RouteA, map.RouteB };
        for (int k = 0; k < 2; k++)
        {
            var route = routes[k];
            string name = k == 0 ? "A" : "B";
            if (f >= route.Length || map.Room(route[f]) != HuntMansionRoomType.Elite) { why = "갈래 " + name + "의 " + f + "번 방이 특수요괴방이 아님"; return false; }
            int last = -1;
            for (int i = 0; i < route.Length; i++)
            {
                if (map.Room(route[i]) != HuntMansionRoomType.Elite) continue;
                if (last >= 0 && i - last < step) { why = "갈래 " + name + " 특수요괴방 " + last + "번·" + i + "번 사이 방이 " + (i - last - 1) + "개 (최소 " + (step - 1) + ")"; return false; }
                last = i;
            }
        }
        var nb = new List<Vector2Int>();
        for (int i = 0; i < map.Size * map.Size; i++)
        {
            var c = map.CellOf(i);
            if (map.Room(c) != HuntMansionRoomType.Elite) continue;
            if (DoorTouchesElite(map, c, nb)) { why = "문으로 이어진 특수요괴방 " + c; return false; }
        }
        return true;
    }

    static bool EliteAllowed(HuntMansionMap map, Vector2Int c, Vector2Int start, Vector2Int boss, List<Vector2Int> nb)
    {
        if (c == start || c == boss) return false;
        if (map.Room(c) != HuntMansionRoomType.Normal) return false;
        map.Neighbors(c, nb);
        foreach (var n in nb)
        {
            if (n == start) return false;
            if (map.Room(n) == HuntMansionRoomType.Elite) return false;
        }
        return true;
    }

    static bool ShopAllowed(HuntMansionMap map, Vector2Int c, Vector2Int start, Vector2Int boss)
    {
        if (c == start || c == boss) return false;
        foreach (var d in HuntMansionMap.AllDirs)
        {
            if (!map.HasDoor(c, d)) continue;
            var n = c + HuntMansionMap.Offset(d);
            if (n == start || n == boss) return false;
        }
        return true;
    }

    public static bool PathStats(HuntMansionMap map, bool[] onPath, out int pathCount, out int minE, out int maxE, List<int> perPath)
    {
        int n = map.Size * map.Size;
        var visited = new bool[n];
        var stack = new List<int>();
        int count = 0, mn = int.MaxValue, mx = int.MinValue;
        bool overflow = false;
        int bi = map.Index(map.BossCell);
        void Dfs(int i, int elites)
        {
            if (overflow) return;
            var c = map.CellOf(i);
            if (map.Room(c) == HuntMansionRoomType.Elite) elites++;
            visited[i] = true;
            stack.Add(i);
            if (i == bi)
            {
                count++;
                if (count > PathCap) overflow = true;
                if (elites < mn) mn = elites;
                if (elites > mx) mx = elites;
                perPath?.Add(elites);
                if (onPath != null) foreach (var k in stack) onPath[k] = true;
            }
            else
            {
                foreach (var d in HuntMansionMap.AllDirs)
                {
                    if (!map.HasDoor(c, d)) continue;
                    int j = map.Index(c + HuntMansionMap.Offset(d));
                    if (!visited[j]) Dfs(j, elites);
                }
            }
            stack.RemoveAt(stack.Count - 1);
            visited[i] = false;
        }
        if (map.HasRoom(map.StartCell)) Dfs(map.Index(map.StartCell), 0);
        pathCount = count;
        minE = count > 0 ? mn : 0;
        maxE = count > 0 ? mx : 0;
        return !overflow;
    }

    public static bool Validate(HuntMansionMap map, HuntMansionMapRules rules, out string why)
    {
        why = null;
        if (map == null) { why = "맵 없음"; return false; }
        if (rules == null) rules = new HuntMansionMapRules();
        var onPath = new bool[map.Size * map.Size];
        var use = new RoomTypeUse { variantUse = new int[Mathf.Max(1, rules.eliteKinds)] };
        return EndpointsOk(map, rules, out why)
            && DoorsOk(map, out why)
            && RoomCountOk(map, rules, out why)
            && AllRoomsReachable(map, out why)
            && MainRoutesOk(map, rules, out why)
            && PathsOk(map, onPath, out why)
            && LoopsOk(map, rules, onPath, out why)
            && TwigsOk(map, rules, onPath, out why)
            && RoomTypesOk(map, rules, onPath, ref use, out why)
            && EliteUseOk(map, rules, use, out why)
            && ShopUseOk(map, rules, use, out why)
            && StorageCountOk(map, out why);
    }

    struct RoomTypeUse
    {
        public int eliteCount, eliteOffPath, eliteA, eliteB, shopA, shopB;
        public int[] variantUse;
    }

    static bool EndpointsOk(HuntMansionMap map, HuntMansionMapRules rules, out string why)
    {
        why = null;
        int s = map.Size;
        if (s != rules.size) { why = "격자 크기 " + s + " != " + rules.size; return false; }
        var start = new Vector2Int(0, 0);
        var boss = new Vector2Int(s - 1, s - 1);
        if (map.StartCell != start || map.Room(start) != HuntMansionRoomType.Start) { why = "시작방이 (0,0)이 아님"; return false; }
        if (map.BossCell != boss || map.Room(boss) != HuntMansionRoomType.Boss) { why = "보스방이 우상단이 아님"; return false; }
        if (map.CountOf(HuntMansionRoomType.Start) != 1 || map.CountOf(HuntMansionRoomType.Boss) != 1) { why = "시작·보스방 수가 1이 아님"; return false; }
        return true;
    }

    static bool DoorsOk(HuntMansionMap map, out string why)
    {
        why = null;
        int s = map.Size;
        var boss = map.BossCell;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                var c = new Vector2Int(x, y);
                foreach (var d in HuntMansionMap.AllDirs)
                {
                    if (!map.HasDoor(c, d)) continue;
                    var nc = c + HuntMansionMap.Offset(d);
                    if (!map.HasRoom(c) || !map.InBounds(nc) || !map.HasRoom(nc)) { why = "방 없는 곳으로 난 문 " + c + " " + d; return false; }
                    if (!map.HasDoor(nc, HuntMansionMap.Opposite(d))) { why = "문 비대칭 " + c + " " + d; return false; }
                }
            }
        if (map.DoorCount(boss) != 1) { why = "보스방 문 " + map.DoorCount(boss) + "개 (1개여야 함)"; return false; }
        return true;
    }

    static bool RoomCountOk(HuntMansionMap map, HuntMansionMapRules rules, out string why)
    {
        why = null;
        int rooms = map.RoomCount;
        int roomsMax = RoomsMax(rules);
        if (rooms < rules.roomsMin || rooms > roomsMax) { why = "방 수 " + rooms + " (허용 " + rules.roomsMin + "~" + roomsMax + ")"; return false; }
        return true;
    }

    static bool AllRoomsReachable(HuntMansionMap map, out string why)
    {
        why = null;
        int s = map.Size;
        var start = map.StartCell;
        int reach = 0;
        var seen = new bool[s * s];
        var q = new Queue<Vector2Int>();
        q.Enqueue(start); seen[map.Index(start)] = true;
        while (q.Count > 0)
        {
            var c = q.Dequeue(); reach++;
            foreach (var d in HuntMansionMap.AllDirs)
            {
                if (!map.HasDoor(c, d)) continue;
                var nc = c + HuntMansionMap.Offset(d);
                if (seen[map.Index(nc)]) continue;
                seen[map.Index(nc)] = true; q.Enqueue(nc);
            }
        }
        if (reach != map.RoomCount) { why = "시작에서 닿지 않는 방 " + (map.RoomCount - reach) + "개"; return false; }
        return true;
    }

    static bool MainRoutesOk(HuntMansionMap map, HuntMansionMapRules rules, out string why)
    {
        why = null;
        var start = map.StartCell;
        var boss = map.BossCell;
        int sp = map.ShortestPath();
        if (sp < rules.routeLenMin || sp > rules.routeLenMax) { why = "최단 경로 방 수 " + sp + " (허용 " + rules.routeLenMin + "~" + rules.routeLenMax + ")"; return false; }

        if (map.RouteA == null || map.RouteB == null) { why = "두 갈래 길 정보 없음"; return false; }
        if (!RoutesOk(rules, map.RouteA, map.RouteB, out var rw)) { why = rw; return false; }
        if (map.RouteA[0] != start) { why = "길이 시작방에서 시작하지 않음"; return false; }
        var front = map.RouteA[map.RouteA.Length - 1];
        if (!map.Connected(front, boss)) { why = "길 끝이 보스 앞 방이 아님"; return false; }
        if (!RouteDoorsOk(map, map.RouteA) || !RouteDoorsOk(map, map.RouteB)) { why = "길 위 두 방 사이에 문이 없음"; return false; }
        return true;
    }

    static bool PathsOk(HuntMansionMap map, bool[] onPath, out string why)
    {
        why = null;
        if (!PathStats(map, onPath, out int pathCount, out _, out _, null)) { why = "단순 경로가 너무 많음 (>" + PathCap + ")"; return false; }
        if (pathCount == 0) { why = "보스까지 가는 길 없음"; return false; }
        return true;
    }

    static bool LoopsOk(HuntMansionMap map, HuntMansionMapRules rules, bool[] onPath, out string why)
    {
        why = null;
        int s = map.Size;
        var boss = map.BossCell;
        var routeEdges = new HashSet<long>();
        AddEdges(map, map.RouteA, routeEdges);
        AddEdges(map, map.RouteB, routeEdges);
        int loops = 0;
        for (int i = 0; i < s * s; i++)
        {
            if (!onPath[i]) continue;
            var c = map.CellOf(i);
            var right = c + new Vector2Int(1, 0);
            var up = c + new Vector2Int(0, 1);
            if (map.Connected(c, right) && onPath[map.Index(right)] && !routeEdges.Contains(EdgeKey(map, c, right)) && right != boss && c != boss) loops++;
            if (map.Connected(c, up) && onPath[map.Index(up)] && !routeEdges.Contains(EdgeKey(map, c, up)) && up != boss && c != boss) loops++;
        }
        if (loops > rules.loopMax) { why = "고리 " + loops + "개 (최대 " + rules.loopMax + ")"; return false; }
        return true;
    }

    static bool TwigsOk(HuntMansionMap map, HuntMansionMapRules rules, bool[] onPath, out string why)
    {
        why = null;
        int s = map.Size;
        int twigs = 0, wells = 0;
        var nb = new List<Vector2Int>();
        var twigSeen = new bool[s * s];
        for (int i = 0; i < s * s; i++)
        {
            var c = map.CellOf(i);
            if (!map.HasRoom(c) || onPath[i] || twigSeen[i]) continue;
            map.Neighbors(c, nb);
            bool attached = false;
            foreach (var n in nb) if (onPath[map.Index(n)]) attached = true;
            if (!attached) continue;
            if (map.Room(c) == HuntMansionRoomType.Well)
            {
                twigSeen[i] = true;
                wells++;
                if (map.DoorCount(c) != 1) { why = "우물방이 길 위 방에 붙은 막다른 끝이 아님 " + c; return false; }
                continue;
            }
            if (rules.shopPerRoute >= 2 && map.Room(c) == HuntMansionRoomType.Shop)
            {
                twigSeen[i] = true;
                if (map.DoorCount(c) != 1) { why = "상점 가지가 길 위 방에 붙은 1칸 막다른 끝이 아님 " + c; return false; }
                continue;
            }
            twigs++;
            twigSeen[i] = true;
            int pathDoors = 0;
            Vector2Int next = c; int nextCount = 0;
            foreach (var n in nb)
            {
                if (onPath[map.Index(n)]) pathDoors++;
                else { next = n; nextCount++; }
            }
            if (pathDoors != 1) { why = "가지 " + c + "가 경로 방과 문 " + pathDoors + "개로 이어짐"; return false; }
            if (nextCount > 1) { why = "가지 " + c + "가 갈라짐"; return false; }
            if (nextCount == 1)
            {
                twigSeen[map.Index(next)] = true;
                if (map.Room(next) == HuntMansionRoomType.Well) { why = "우물방이 기존 가지에 붙음 " + next; return false; }
                if (map.Room(next) == HuntMansionRoomType.Shop) { why = "상점이 기존 가지에 붙음 " + next; return false; }
                if (map.DoorCount(next) != 1) { why = "가지가 2칸보다 길거나 막다른 길이 아님 " + next; return false; }
            }
        }
        int offPath = 0;
        for (int i = 0; i < s * s; i++) if (map.HasRoom(map.CellOf(i)) && !onPath[i]) offPath++;
        int seenCount = 0;
        for (int i = 0; i < s * s; i++) if (twigSeen[i]) seenCount++;
        if (seenCount != offPath) { why = "가지가 아닌 경로 밖 방이 있음"; return false; }
        if (twigs < rules.twigMin || twigs > rules.twigMax) { why = "가지 " + twigs + "개 (허용 " + rules.twigMin + "~" + rules.twigMax + ")"; return false; }
        if (wells > rules.WellMax || map.CountOf(HuntMansionRoomType.Well) != wells) { why = "우물방 " + map.CountOf(HuntMansionRoomType.Well) + "개 (길 위 방에 붙은 것 " + wells + ", 최대 " + rules.WellMax + ")"; return false; }
        return true;
    }

    static bool RoomTypesOk(HuntMansionMap map, HuntMansionMapRules rules, bool[] onPath, ref RoomTypeUse use, out string why)
    {
        why = null;
        int s = map.Size;
        var start = map.StartCell;
        var boss = map.BossCell;
        var nb = new List<Vector2Int>();
        for (int i = 0; i < s * s; i++)
        {
            var c = map.CellOf(i);
            var t = map.Room(c);
            if (t == HuntMansionRoomType.Elite)
            {
                use.eliteCount++;
                map.Neighbors(c, nb);
                foreach (var n in nb)
                    if (n == start) { why = "시작방 바로 옆 특수요괴방 " + c; return false; }
                int v = map.EliteVariant(c);
                if (v < 0 || v >= rules.eliteKinds) { why = "특수요괴 종류 번호 범위 밖 " + v; return false; }
                use.variantUse[v]++;
                if (!onPath[i])
                {
                    use.eliteOffPath++;
                    if (map.DoorCount(c) != 1) { why = "가지 특수요괴방이 가지 끝이 아님 " + c; return false; }
                }
                else
                {
                    bool inA = Array.IndexOf(map.RouteA, c) >= 0, inB = Array.IndexOf(map.RouteB, c) >= 0;
                    if (inA && !inB) use.eliteA++;
                    else if (inB && !inA) use.eliteB++;
                    else { why = "특수요괴방이 한 갈래 전용 구간 위가 아님 (겹치는 칸 등) " + c; return false; }
                }
            }
            else if (map.EliteVariant(c) != -1) { why = "특수요괴방이 아닌데 종류 번호가 있음 " + c; return false; }
            if (t == HuntMansionRoomType.Shop)
            {
                if (!ShopAllowed(map, c, start, boss)) { why = "상점이 시작방 바로 옆이나 보스 바로 앞 " + c; return false; }
                if (rules.shopPerRoute >= 2 && !onPath[i]) continue;
                bool inA = Array.IndexOf(map.RouteA, c) >= 0, inB = Array.IndexOf(map.RouteB, c) >= 0;
                if (inA && !inB) use.shopA++;
                else if (inB && !inA) use.shopB++;
                else { why = "상점이 한 갈래 전용 구간 위가 아님 " + c; return false; }
            }
            if (t == HuntMansionRoomType.Storage && (onPath[i] || map.DoorCount(c) != 1)) { why = "압류 창고가 가지 끝이 아님 " + c; return false; }
        }
        return true;
    }

    static bool EliteUseOk(HuntMansionMap map, HuntMansionMapRules rules, RoomTypeUse use, out string why)
    {
        why = null;
        int twigEliteMax = rules.eliteTwigChance > 0f ? 1 : 0;
        if (use.eliteOffPath > twigEliteMax) { why = "가지 특수요괴방 " + use.eliteOffPath + "개 (최대 " + twigEliteMax + ")"; return false; }
        if (use.eliteA < rules.eliteRouteMin || use.eliteA > rules.eliteRouteMax || use.eliteB < rules.eliteRouteMin || use.eliteB > rules.eliteRouteMax)
        { why = "갈래별 특수요괴방 A " + use.eliteA + "·B " + use.eliteB + " (각 " + rules.eliteRouteMin + "~" + rules.eliteRouteMax + "개여야 함)"; return false; }
        if (rules.eliteFirstStep > 0 && !FixedElitesOk(map, rules, out why)) return false;
        int vMin = int.MaxValue, vMax = 0;
        foreach (var u in use.variantUse) { vMin = Mathf.Min(vMin, u); vMax = Mathf.Max(vMax, u); }
        if (use.eliteCount <= use.variantUse.Length) { if (vMax > 1) { why = "특수요괴 종류가 겹침 (종류가 남는데)"; return false; } }
        else if (vMax - vMin > 1) { why = "특수요괴 종류가 고르게 겹치지 않음"; return false; }
        return true;
    }

    static bool ShopUseOk(HuntMansionMap map, HuntMansionMapRules rules, RoomTypeUse use, out string why)
    {
        why = null;
        if (ShopAfterSpecialOn(rules))
        {
            if (!ShopAfterSpecialOk(map, out why)) return false;
        }
        else if (rules.shopPerRoute >= 2)
        {
            if (map.CountOf(HuntMansionRoomType.Shop) != 4) { why = "상점 " + map.CountOf(HuntMansionRoomType.Shop) + "개 (4개여야 함)"; return false; }
            if (!ShopTwoOk(map, rules, out why)) return false;
        }
        else if (map.CountOf(HuntMansionRoomType.Shop) != 2 || use.shopA != 1 || use.shopB != 1) { why = "상점 " + map.CountOf(HuntMansionRoomType.Shop) + "개 (A 전용 " + use.shopA + "·B 전용 " + use.shopB + ", 각 1개여야 함)"; return false; }
        return true;
    }

    static bool StorageCountOk(HuntMansionMap map, out string why)
    {
        why = null;
        int storageCount = map.CountOf(HuntMansionRoomType.Storage);
        if (storageCount < 1 || storageCount > 2) { why = "압류 창고 " + storageCount + "개 (1~2개여야 함)"; return false; }
        return true;
    }

    static bool RouteDoorsOk(HuntMansionMap map, Vector2Int[] route)
    {
        for (int i = 1; i < route.Length; i++) if (!map.Connected(route[i - 1], route[i])) return false;
        return true;
    }

    static long EdgeKey(HuntMansionMap map, Vector2Int a, Vector2Int b)
    {
        int i = map.Index(a), j = map.Index(b);
        if (i > j) { int t = i; i = j; j = t; }
        return (long)i * EdgeKeyStride + j;
    }

    static void AddEdges(HuntMansionMap map, Vector2Int[] route, HashSet<long> set)
    {
        for (int i = 1; i < route.Length; i++) set.Add(EdgeKey(map, route[i - 1], route[i]));
    }

    public static HuntMansionMap BuildFallback(HuntMansionMapRules rules)
    {
        int s = Mathf.Max(5, rules != null ? rules.size : 6);
        int kinds = Mathf.Max(1, rules != null ? rules.eliteKinds : 4);
        var map = new HuntMansionMap(s);
        map.Shape = HuntMansionRouteShape.Fallback;
        var front = new Vector2Int(s - 1, s - 2);
        var a = new List<Vector2Int>();
        for (int x = 0; x < s; x++) a.Add(new Vector2Int(x, 0));
        a.Add(new Vector2Int(s - 1, 1));
        for (int y = 1; y <= s - 3; y++) a.Add(new Vector2Int(s - 2, y));
        a.Add(new Vector2Int(s - 1, s - 3));
        a.Add(front);
        var b = new List<Vector2Int>();
        for (int y = 0; y < s; y++) b.Add(new Vector2Int(0, y));
        for (int x = 1; x <= s - 2; x++) b.Add(new Vector2Int(x, s - 1));
        b.Add(new Vector2Int(s - 2, s - 2));
        b.Add(front);
        map.RouteA = a.ToArray();
        map.RouteB = b.ToArray();
        var onRoute = new bool[s * s];
        AddRoute(map, a, onRoute);
        AddRoute(map, b, onRoute);
        map.SetRoom(new Vector2Int(0, 0), HuntMansionRoomType.Start);
        var boss = new Vector2Int(s - 1, s - 1);
        map.SetRoom(boss, HuntMansionRoomType.Boss);
        map.SetDoor(front, boss);

        bool fixedMode = rules != null && rules.eliteFirstStep > 0;
        bool shopTwo = rules != null && rules.shopPerRoute >= 2;
        map.SetRoom(a[s - 1], HuntMansionRoomType.Shop);
        if (shopTwo)
        {
            map.SetRoom(b[s], HuntMansionRoomType.Shop);
            var shopTwigA = a[s + 2] + new Vector2Int(-1, 0);
            map.SetRoom(shopTwigA, HuntMansionRoomType.Shop);
            map.SetDoor(a[s + 2], shopTwigA);
            var shopTwigB = b[3] + new Vector2Int(1, 0);
            map.SetRoom(shopTwigB, HuntMansionRoomType.Shop);
            map.SetDoor(b[3], shopTwigB);
        }
        else map.SetRoom(fixedMode ? b[s - 1] : b[s + 1], HuntMansionRoomType.Shop);
        var twig = new Vector2Int(2, 1);
        map.SetRoom(twig, HuntMansionRoomType.Normal);
        map.SetDoor(a[2], twig);
        var storage = new Vector2Int(1, 2);
        map.SetRoom(storage, HuntMansionRoomType.Storage);
        map.SetDoor(new Vector2Int(0, 2), storage);

        int[] ia = { 3, s + 2 };
        int[] ib = { 3, s + 2 };
        if (fixedMode)
        {
            int step = EliteStep(rules), n = Mathf.Max(1, rules.eliteRouteMin);
            var list = new List<int>();
            for (int k = 0, i = rules.eliteFirstStep; k < n && i < a.Count - 1 && i < b.Count - 1; k++, i += step) list.Add(i);
            ia = list.ToArray();
            ib = list.ToArray();
        }
        int v = 0;
        foreach (int i in ia) { map.SetRoom(a[i], HuntMansionRoomType.Elite); map.SetEliteVariant(a[i], v++ % kinds); }
        foreach (int i in ib) { map.SetRoom(b[i], HuntMansionRoomType.Elite); map.SetEliteVariant(b[i], v++ % kinds); }
        if (ShopAfterSpecialOn(rules)) ApplyShopAfterSpecial(map);
        return map;
    }
}
