// Validates the level generator for many seeds and prints one map per zone.
//   tools\gencheck.ps1            -> 300 seeds + ASCII of seed 1337
//   tools\gencheck.ps1 -Seeds 50  -> fewer seeds
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CatacombsDescent.Generation;
using UnityEngine;

int seeds = args.Length > 0 && int.TryParse(args[0], out var s) ? s : 300;
var zones = (ZoneKind[])Enum.GetValues(typeof(ZoneKind));
int failures = 0;

foreach (var zone in zones)
{
    var stats = new List<string>();
    int bad = 0;
    double pathSum = 0, gateSum = 0, nicheSum = 0, deadSum = 0;
    for (int seed = 1; seed <= seeds; seed++)
    {
        var r = LevelGenerator.Generate(zone, (int)zone, 48, 48, seed == 1 ? 1337 : seed);
        string err = Validate(r);
        if (err != null) { bad++; if (bad <= 3) Console.WriteLine($"  FAIL {zone} seed {seed}: {err}"); }
        pathSum += r.MainPath.Count; gateSum += r.Gates.Count; nicheSum += r.Niches.Count; deadSum += r.DeadEnds.Count;
    }
    failures += bad;
    Console.WriteLine($"{zone,-15} ok {seeds - bad}/{seeds}  path~{pathSum / seeds:F0} cells  gates~{gateSum / seeds:F1}  niches~{nicheSum / seeds:F1}  deadEnds~{deadSum / seeds:F0}");
}

Console.WriteLine();
foreach (var zone in zones) Console.WriteLine($"=== {zone} (seed 1337)\n{Ascii(LevelGenerator.Generate(zone, (int)zone, 48, 48, 1337))}");
Console.WriteLine(failures == 0 ? "OK" : $"FALLO: {failures}");
return failures == 0 ? 0 : 1;

static string Validate(LevelResult r)
{
    var map = r.Map;
    if (!map.IsWalkable(r.Entrance.x, r.Entrance.y) || !map.IsWalkable(r.Exit.x, r.Exit.y)) return "entrance/exit not walkable";
    var all = Reach(map, r.Entrance, new HashSet<Vector2Int>());
    if (!all.Contains(r.Exit)) return "exit unreachable";
    for (int y = 0; y < map.Height; y++) for (int x = 0; x < map.Width; x++)
        if (map.IsWalkable(x, y) && !all.Contains(new Vector2Int(x, y))) return $"orphan cell {x},{y}";
    if (r.Zone == ZoneKind.TheBottom) return null;

    // With all gates closed, the player stays in zone 0 and cannot reach the exit;
    // opening gates one by one unlocks exactly one more zone each time.
    var closed = new HashSet<Vector2Int>(r.Gates);
    for (int g = 0; g <= r.Gates.Count; g++)
    {
        var reach = Reach(map, r.Entrance, closed);
        int maxZone = reach.Max(c => MazeCarver.ZoneAt(r, c));
        if (maxZone != g) return $"with {g} gates open, reached zone {maxZone}";
        if ((g < r.Gates.Count) == reach.Contains(r.Exit)) return $"exit reachable={reach.Contains(r.Exit)} with {g} gates open";
        if (g < r.Gates.Count) closed.Remove(r.Gates[g]);
    }
    if (r.ZoneCount != r.Gates.Count + 1) return "zone count mismatch";
    return null;
}

static HashSet<Vector2Int> Reach(GridMap map, Vector2Int from, HashSet<Vector2Int> blocked)
{
    var seen = new HashSet<Vector2Int> { from };
    var q = new Queue<Vector2Int>();
    q.Enqueue(from);
    while (q.Count > 0)
    {
        var p = q.Dequeue();
        foreach (var n in new[] { new Vector2Int(p.x + 1, p.y), new Vector2Int(p.x - 1, p.y), new Vector2Int(p.x, p.y + 1), new Vector2Int(p.x, p.y - 1) })
            if (map.IsWalkable(n.x, n.y) && !blocked.Contains(n) && seen.Add(n)) q.Enqueue(n);
    }
    return seen;
}

static string Ascii(LevelResult r)
{
    var sb = new StringBuilder();
    var gates = new HashSet<Vector2Int>(r.Gates);
    var niches = new HashSet<Vector2Int>(r.Niches);
    for (int y = r.Map.Height - 1; y >= 0; y--)
    {
        for (int x = 0; x < r.Map.Width; x++)
        {
            var c = new Vector2Int(x, y);
            char ch = r.Map[x, y] switch
            {
                Cell.Rock => '#', Cell.Water => '~', Cell.Crawl => 'c', Cell.Chamber => 'o',
                Cell.Entrance => 'E', Cell.Exit => 'X', _ => (char)('0' + MazeCarver.ZoneAt(r, c))
            };
            if (gates.Contains(c)) ch = 'G';
            else if (niches.Contains(c)) ch = 'n';
            sb.Append(ch);
        }
        sb.Append('\n');
    }
    return sb.ToString();
}
