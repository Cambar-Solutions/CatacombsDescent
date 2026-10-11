using System.Collections.Generic;

namespace CatacombsDescent.Generation
{
    /// <summary>
    /// Binary Space Partitioning dungeon generator.
    /// Recursively splits the map into sub-regions, carves one room per leaf,
    /// then connects sibling rooms with L-shaped corridors while unwinding the
    /// recursion. Classic roguelike room-and-corridor layout — used here for the
    /// structured chambers (Flamel chamber, ritual room) as opposed to the
    /// organic Drunkard's Walk tunnels.
    /// </summary>
    public static class BspDungeon
    {
        class Node
        {
            public RectInt2 Region;
            public Node A, B;
            public RectInt2 Room;
            public bool HasRoom;
        }

        public static List<RectInt2> Generate(
            GridMap map, RngXorShift rng,
            int minLeaf = 10, int maxLeaf = 20,
            int minRoom = 5, int roomPadding = 1,
            Cell roomCell = Cell.Chamber, Cell corridorCell = Cell.Floor)
        {
            var root = new Node { Region = new RectInt2(1, 1, map.Width - 2, map.Height - 2) };
            Split(root, rng, minLeaf, maxLeaf);

            var rooms = new List<RectInt2>();
            CarveRooms(root, map, rng, minRoom, roomPadding, roomCell, rooms);
            ConnectRooms(root, map, rng, corridorCell);
            return rooms;
        }

        static void Split(Node node, RngXorShift rng, int minLeaf, int maxLeaf)
        {
            if (node.A != null || node.B != null) return;

            var r = node.Region;
            bool canSplitH = r.H >= minLeaf * 2;
            bool canSplitV = r.W >= minLeaf * 2;
            if (!canSplitH && !canSplitV) return;
            // Stop splitting once regions are small enough (leaf), with some randomness.
            if (r.W <= maxLeaf && r.H <= maxLeaf && rng.Chance(0.5f)) return;

            bool splitH;
            if (canSplitH && canSplitV) splitH = (float)r.W / r.H < 1.25f && (float)r.H / r.W >= 1.25f ? true : rng.Chance(0.5f);
            else splitH = canSplitH;

            if (splitH)
            {
                int cut = rng.Range(minLeaf, r.H - minLeaf + 1);
                node.A = new Node { Region = new RectInt2(r.X, r.Y, r.W, cut) };
                node.B = new Node { Region = new RectInt2(r.X, r.Y + cut, r.W, r.H - cut) };
            }
            else
            {
                int cut = rng.Range(minLeaf, r.W - minLeaf + 1);
                node.A = new Node { Region = new RectInt2(r.X, r.Y, cut, r.H) };
                node.B = new Node { Region = new RectInt2(r.X + cut, r.Y, r.W - cut, r.H) };
            }

            Split(node.A, rng, minLeaf, maxLeaf);
            Split(node.B, rng, minLeaf, maxLeaf);
        }

        static void CarveRooms(Node node, GridMap map, RngXorShift rng, int minRoom, int pad,
            Cell roomCell, List<RectInt2> rooms)
        {
            if (node.A != null || node.B != null)
            {
                if (node.A != null) CarveRooms(node.A, map, rng, minRoom, pad, roomCell, rooms);
                if (node.B != null) CarveRooms(node.B, map, rng, minRoom, pad, roomCell, rooms);
                return;
            }

            var r = node.Region;
            int maxW = r.W - pad * 2;
            int maxH = r.H - pad * 2;
            if (maxW < minRoom || maxH < minRoom) return;

            int w = rng.Range(minRoom, maxW + 1);
            int h = rng.Range(minRoom, maxH + 1);
            int x = r.X + pad + rng.Range(0, maxW - w + 1);
            int y = r.Y + pad + rng.Range(0, maxH - h + 1);

            var room = new RectInt2(x, y, w, h);
            node.Room = room;
            node.HasRoom = true;
            rooms.Add(room);

            for (int yy = y; yy < y + h; yy++)
            for (int xx = x; xx < x + w; xx++)
                if (map.InBounds(xx, yy)) map[xx, yy] = roomCell;
        }

        static bool ConnectRooms(Node node, GridMap map, RngXorShift rng, Cell corridor)
        {
            if (node.A == null && node.B == null) return node.HasRoom;

            bool aHas = node.A != null && ConnectRooms(node.A, map, rng, corridor);
            bool bHas = node.B != null && ConnectRooms(node.B, map, rng, corridor);

            if (aHas && bHas)
            {
                var ca = RoomCenter(node.A);
                var cb = RoomCenter(node.B);
                CarveCorridor(map, ca.x, ca.y, cb.x, cb.y, rng, corridor);
            }

            node.HasRoom = aHas || bHas;
            if (node.HasRoom && !node.Room.Equals(default(RectInt2)))
            {
                // propagate a representative room up the tree
            }
            return node.HasRoom;
        }

        static (int x, int y) RoomCenter(Node node)
        {
            if (node.HasRoom) return (node.Room.CenterX, node.Room.CenterY);
            var found = FindAnyRoom(node);
            return found;
        }

        static (int x, int y) FindAnyRoom(Node node)
        {
            if (node == null) return (0, 0);
            if (node.HasRoom) return (node.Room.CenterX, node.Room.CenterY);
            var a = FindAnyRoom(node.A);
            if (a.x != 0 || a.y != 0) return a;
            return FindAnyRoom(node.B);
        }

        static void CarveCorridor(GridMap map, int x1, int y1, int x2, int y2,
            RngXorShift rng, Cell corridor)
        {
            // L-shaped corridor: random elbow order for variety.
            if (rng.Chance(0.5f))
            {
                CarveH(map, x1, x2, y1, corridor);
                CarveV(map, y1, y2, x2, corridor);
            }
            else
            {
                CarveV(map, y1, y2, x1, corridor);
                CarveH(map, x1, x2, y2, corridor);
            }
        }

        static void CarveH(GridMap map, int x1, int x2, int y, Cell c)
        {
            int from = System.Math.Min(x1, x2), to = System.Math.Max(x1, x2);
            for (int x = from; x <= to; x++)
                if (map.InBounds(x, y) && map[x, y] == Cell.Rock) map[x, y] = c;
        }

        static void CarveV(GridMap map, int y1, int y2, int x, Cell c)
        {
            int from = System.Math.Min(y1, y2), to = System.Math.Max(y1, y2);
            for (int y = from; y <= to; y++)
                if (map.InBounds(x, y) && map[x, y] == Cell.Rock) map[x, y] = c;
        }
    }
}
