using System.Collections.Generic;
using System.Text;
using UnityEngine;

public enum HuntMansionRoomType { None, Start, Normal, Elite, Shop, Storage, Boss, Well }

public enum HuntMansionDir { Up, Down, Left, Right }

public enum HuntMansionRouteShape
{
    Free,
    SplitMeet,
    ShareSplit,
    ShortcutOuter,
    Fallback,
}

public class HuntMansionMap
{
    const byte BitUp = 1, BitDown = 2, BitLeft = 4, BitRight = 8;

    public readonly int Size;
    readonly HuntMansionRoomType[] types;
    readonly byte[] doors;
    readonly int[] eliteVariants;

    public Vector2Int StartCell { get; private set; }
    public Vector2Int BossCell { get; private set; }
    public Vector2Int[] RouteA { get; internal set; }
    public Vector2Int[] RouteB { get; internal set; }
    public HuntMansionRouteShape Shape { get; internal set; }
    public int Attempts { get; internal set; }
    public int EliteRelax { get; internal set; }
    public bool IsFallback => Shape == HuntMansionRouteShape.Fallback;

    public HuntMansionMap(int size)
    {
        Size = Mathf.Max(2, size);
        types = new HuntMansionRoomType[Size * Size];
        doors = new byte[Size * Size];
        eliteVariants = new int[Size * Size];
        for (int i = 0; i < eliteVariants.Length; i++) eliteVariants[i] = -1;
        StartCell = new Vector2Int(0, 0);
        BossCell = new Vector2Int(Size - 1, Size - 1);
        RouteA = new Vector2Int[0];
        RouteB = new Vector2Int[0];
    }

    public static Vector2Int Offset(HuntMansionDir d)
    {
        switch (d)
        {
            case HuntMansionDir.Up: return new Vector2Int(0, 1);
            case HuntMansionDir.Down: return new Vector2Int(0, -1);
            case HuntMansionDir.Left: return new Vector2Int(-1, 0);
            default: return new Vector2Int(1, 0);
        }
    }

    public static HuntMansionDir Opposite(HuntMansionDir d)
    {
        switch (d)
        {
            case HuntMansionDir.Up: return HuntMansionDir.Down;
            case HuntMansionDir.Down: return HuntMansionDir.Up;
            case HuntMansionDir.Left: return HuntMansionDir.Right;
            default: return HuntMansionDir.Left;
        }
    }

    static byte Bit(HuntMansionDir d)
    {
        switch (d)
        {
            case HuntMansionDir.Up: return BitUp;
            case HuntMansionDir.Down: return BitDown;
            case HuntMansionDir.Left: return BitLeft;
            default: return BitRight;
        }
    }

    public static bool DirBetween(Vector2Int a, Vector2Int b, out HuntMansionDir d)
    {
        Vector2Int o = b - a;
        d = HuntMansionDir.Up;
        if (o.x == 0 && o.y == 1) { d = HuntMansionDir.Up; return true; }
        if (o.x == 0 && o.y == -1) { d = HuntMansionDir.Down; return true; }
        if (o.x == -1 && o.y == 0) { d = HuntMansionDir.Left; return true; }
        if (o.x == 1 && o.y == 0) { d = HuntMansionDir.Right; return true; }
        return false;
    }

    public static readonly HuntMansionDir[] AllDirs = { HuntMansionDir.Up, HuntMansionDir.Down, HuntMansionDir.Left, HuntMansionDir.Right };

    public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Size && c.y < Size;
    public int Index(Vector2Int c) => c.y * Size + c.x;
    public Vector2Int CellOf(int index) => new Vector2Int(index % Size, index / Size);

    public HuntMansionRoomType Room(Vector2Int c) => InBounds(c) ? types[Index(c)] : HuntMansionRoomType.None;
    public bool HasRoom(Vector2Int c) => Room(c) != HuntMansionRoomType.None;
    public bool HasDoor(Vector2Int c, HuntMansionDir d) => InBounds(c) && (doors[Index(c)] & Bit(d)) != 0;
    public int DoorCount(Vector2Int c)
    {
        if (!InBounds(c)) return 0;
        int m = doors[Index(c)], n = 0;
        while (m != 0) { n += m & 1; m >>= 1; }
        return n;
    }

    public bool Connected(Vector2Int a, Vector2Int b) => DirBetween(a, b, out var d) && HasDoor(a, d);

    public bool HasCombat(Vector2Int c) => IsCombatType(Room(c));

    public static bool IsCombatType(HuntMansionRoomType t) =>
        t == HuntMansionRoomType.Start || t == HuntMansionRoomType.Normal || t == HuntMansionRoomType.Elite || t == HuntMansionRoomType.Boss;

    public int EliteVariant(Vector2Int c) => InBounds(c) ? eliteVariants[Index(c)] : -1;

    public void Neighbors(Vector2Int c, List<Vector2Int> into)
    {
        into.Clear();
        for (int i = 0; i < AllDirs.Length; i++)
            if (HasDoor(c, AllDirs[i])) into.Add(c + Offset(AllDirs[i]));
    }

    public int RoomCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < types.Length; i++) if (types[i] != HuntMansionRoomType.None) n++;
            return n;
        }
    }

    public int CountOf(HuntMansionRoomType t)
    {
        int n = 0;
        for (int i = 0; i < types.Length; i++) if (types[i] == t) n++;
        return n;
    }

    public int ShortestPath() => ShortestPath(StartCell, BossCell);

    public int ShortestPath(Vector2Int from, Vector2Int to)
    {
        if (!HasRoom(from) || !HasRoom(to)) return -1;
        var dist = new int[types.Length];
        for (int i = 0; i < dist.Length; i++) dist[i] = -1;
        var q = new Queue<int>();
        dist[Index(from)] = 0;
        q.Enqueue(Index(from));
        while (q.Count > 0)
        {
            int i = q.Dequeue();
            Vector2Int c = CellOf(i);
            if (c == to) return dist[i];
            for (int k = 0; k < AllDirs.Length; k++)
            {
                if (!HasDoor(c, AllDirs[k])) continue;
                int j = Index(c + Offset(AllDirs[k]));
                if (dist[j] >= 0) continue;
                dist[j] = dist[i] + 1;
                q.Enqueue(j);
            }
        }
        return -1;
    }

    public string ToAscii()
    {
        var sb = new StringBuilder();
        for (int y = Size - 1; y >= 0; y--)
        {
            for (int x = 0; x < Size; x++)
            {
                var c = new Vector2Int(x, y);
                sb.Append(Symbol(Room(c)));
                if (x < Size - 1) sb.Append(HasDoor(c, HuntMansionDir.Right) ? '-' : ' ');
            }
            sb.Append('\n');
            if (y > 0)
            {
                for (int x = 0; x < Size; x++)
                {
                    sb.Append(HasDoor(new Vector2Int(x, y), HuntMansionDir.Down) ? '|' : ' ');
                    if (x < Size - 1) sb.Append(' ');
                }
                sb.Append('\n');
            }
        }
        return sb.ToString();
    }

    public static char Symbol(HuntMansionRoomType t)
    {
        switch (t)
        {
            case HuntMansionRoomType.Start: return 'S';
            case HuntMansionRoomType.Boss: return 'B';
            case HuntMansionRoomType.Elite: return 'E';
            case HuntMansionRoomType.Shop: return '$';
            case HuntMansionRoomType.Storage: return 'T';
            case HuntMansionRoomType.Well: return 'W';
            case HuntMansionRoomType.Normal: return 'o';
            default: return ' ';
        }
    }

    internal void SetRoom(Vector2Int c, HuntMansionRoomType t)
    {
        types[Index(c)] = t;
        if (t != HuntMansionRoomType.Elite) eliteVariants[Index(c)] = -1;
        if (t == HuntMansionRoomType.Start) StartCell = c;
        if (t == HuntMansionRoomType.Boss) BossCell = c;
    }

    internal void SetEliteVariant(Vector2Int c, int v) => eliteVariants[Index(c)] = v;

    internal void SetDoor(Vector2Int a, Vector2Int b)
    {
        if (!InBounds(a) || !InBounds(b) || !DirBetween(a, b, out var d)) return;
        doors[Index(a)] |= Bit(d);
        doors[Index(b)] |= Bit(Opposite(d));
    }

    internal void ClearRoom(Vector2Int c)
    {
        if (!InBounds(c)) return;
        foreach (var d in AllDirs)
        {
            if (!HasDoor(c, d)) continue;
            var n = c + Offset(d);
            if (InBounds(n)) doors[Index(n)] &= (byte)~Bit(Opposite(d));
        }
        doors[Index(c)] = 0;
        types[Index(c)] = HuntMansionRoomType.None;
        eliteVariants[Index(c)] = -1;
    }
}
