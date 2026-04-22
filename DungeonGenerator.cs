using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;



public class DungeonGenerator : MonoBehaviour
{
    [Header("Dungeon Size")]
    [SerializeField] private int dungeonWidth  = 80;
    [SerializeField] private int dungeonHeight = 60;

    [Header("BSP Settings")]
    [SerializeField] private int minLeafSize  = 10;
    [SerializeField] private int maxLeafSize  = 24;
    [SerializeField] private int minRoomSize  = 5;
    [SerializeField] private int roomPadding  = 1;

    [Header("Tilemaps")]
    [SerializeField] private Tilemap floorTilemap;
    [SerializeField] private Tilemap wallTilemap;
    [SerializeField] private TileBase floorTile;
    [SerializeField] private TileBase wallTile;

    [Header("Spawning")]
    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private GameObject exitPrefab;
    [SerializeField] private int enemiesPerRoom = 2;

    private List<BspLeaf>  leaves = new();
    private List<RectInt>  rooms  = new();
    private HashSet<Vector2Int> floorCells = new();

    public IReadOnlyList<RectInt> Rooms => rooms;



    private void Start() => Generate();

    public void Generate()
    {
        ClearAll();


        var root = new BspLeaf(new RectInt(0, 0, dungeonWidth, dungeonHeight));
        leaves.Add(root);
        SplitLeaf(root);

        CarveRooms(root);


        ConnectLeaves(root);


        PaintTiles();


        SpawnEntities();
    }



    private void SplitLeaf(BspLeaf leaf)
    {
        if (leaf.IsLeaf)
        {
            bool canSplitH = leaf.Rect.height >= minLeafSize * 2;
            bool canSplitV = leaf.Rect.width  >= minLeafSize * 2;

            if (!canSplitH && !canSplitV) return;

            bool splitHorizontal = canSplitH && (!canSplitV || Random.value > 0.5f);

            if (splitHorizontal)
            {
                int split = Random.Range(minLeafSize, leaf.Rect.height - minLeafSize);
                leaf.Left  = new BspLeaf(new RectInt(leaf.Rect.x, leaf.Rect.y, leaf.Rect.width, split));
                leaf.Right = new BspLeaf(new RectInt(leaf.Rect.x, leaf.Rect.y + split, leaf.Rect.width, leaf.Rect.height - split));
            }
            else
            {
                int split = Random.Range(minLeafSize, leaf.Rect.width - minLeafSize);
                leaf.Left  = new BspLeaf(new RectInt(leaf.Rect.x, leaf.Rect.y, split, leaf.Rect.height));
                leaf.Right = new BspLeaf(new RectInt(leaf.Rect.x + split, leaf.Rect.y, leaf.Rect.width - split, leaf.Rect.height));
            }

            leaves.Add(leaf.Left);
            leaves.Add(leaf.Right);

            SplitLeaf(leaf.Left);
            SplitLeaf(leaf.Right);
        }
    }

    private void CarveRooms(BspLeaf leaf)
    {
        if (leaf.IsLeaf)
        {
  
            int maxW = Mathf.Min(leaf.Rect.width  - roomPadding * 2, maxLeafSize);
            int maxH = Mathf.Min(leaf.Rect.height - roomPadding * 2, maxLeafSize);

            if (maxW < minRoomSize || maxH < minRoomSize) return;

            int rw = Random.Range(minRoomSize, maxW + 1);
            int rh = Random.Range(minRoomSize, maxH + 1);
            int rx = leaf.Rect.x + roomPadding + Random.Range(0, leaf.Rect.width  - roomPadding * 2 - rw  + 1);
            int ry = leaf.Rect.y + roomPadding + Random.Range(0, leaf.Rect.height - roomPadding * 2 - rh + 1);

            var room = new RectInt(rx, ry, rw, rh);
            leaf.Room = room;
            rooms.Add(room);

            for (int x = rx; x < rx + rw; x++)
                for (int y = ry; y < ry + rh; y++)
                    floorCells.Add(new Vector2Int(x, y));
        }
        else
        {
            if (leaf.Left  != null) CarveRooms(leaf.Left);
            if (leaf.Right != null) CarveRooms(leaf.Right);
        }
    }

    private void ConnectLeaves(BspLeaf leaf)
    {
        if (leaf.IsLeaf) return;

        ConnectLeaves(leaf.Left);
        ConnectLeaves(leaf.Right);


        RectInt? roomA = leaf.Left?.GetRoom();
        RectInt? roomB = leaf.Right?.GetRoom();

        if (roomA == null || roomB == null) return;

        Vector2Int a = RoomCenter(roomA.Value);
        Vector2Int b = RoomCenter(roomB.Value);
        CarveCorridor(a, b);
    }

    private void CarveCorridor(Vector2Int a, Vector2Int b)
    {

        int x = a.x;
        while (x != b.x)
        {
            floorCells.Add(new Vector2Int(x, a.y));
            x += (b.x > x) ? 1 : -1;
        }
        int y = a.y;
        while (y != b.y)
        {
            floorCells.Add(new Vector2Int(x, y));
            y += (b.y > y) ? 1 : -1;
        }
        floorCells.Add(new Vector2Int(x, y));
    }



    private void PaintTiles()
    {
        floorTilemap.ClearAllTiles();
        wallTilemap.ClearAllTiles();

        foreach (var cell in floorCells)
            floorTilemap.SetTile(new Vector3Int(cell.x, cell.y, 0), floorTile);


        foreach (var cell in floorCells)
        {
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                var n = new Vector2Int(cell.x + dx, cell.y + dy);
                if (!floorCells.Contains(n))
                    wallTilemap.SetTile(new Vector3Int(n.x, n.y, 0), wallTile);
            }
        }
    }



    private void SpawnEntities()
    {
        if (rooms.Count == 0) return;


        if (playerPrefab != null)
        {
            Vector3 playerPos = CellToWorld(RoomCenter(rooms[0]));
            Instantiate(playerPrefab, playerPos, Quaternion.identity);
        }


        if (exitPrefab != null && rooms.Count > 1)
        {
            Vector3 exitPos = CellToWorld(RoomCenter(rooms[rooms.Count - 1]));
            Instantiate(exitPrefab, exitPos, Quaternion.identity);
        }


        for (int i = 1; i < rooms.Count - 1; i++)
        {
            if (enemyPrefab == null) break;
            for (int e = 0; e < enemiesPerRoom; e++)
            {
                Vector2Int randCell = RandomCellInRoom(rooms[i]);
                Instantiate(enemyPrefab, CellToWorld(randCell), Quaternion.identity);
            }
        }
    }



    private Vector2Int RoomCenter(RectInt r) =>
        new Vector2Int(r.x + r.width / 2, r.y + r.height / 2);

    private Vector2Int RandomCellInRoom(RectInt r) =>
        new Vector2Int(
            Random.Range(r.x + 1, r.x + r.width  - 1),
            Random.Range(r.y + 1, r.y + r.height - 1));

    private Vector3 CellToWorld(Vector2Int cell) =>
        floorTilemap.CellToWorld(new Vector3Int(cell.x, cell.y, 0)) + new Vector3(0.5f, 0.5f, 0);

    private void ClearAll()
    {
        leaves.Clear();
        rooms.Clear();
        floorCells.Clear();
        floorTilemap?.ClearAllTiles();
        wallTilemap?.ClearAllTiles();
    }



    private class BspLeaf
    {
        public RectInt  Rect;
        public BspLeaf  Left, Right;
        public RectInt? Room;

        public bool IsLeaf => Left == null && Right == null;

        public BspLeaf(RectInt rect) { Rect = rect; }

        public RectInt? GetRoom()
        {
            if (Room.HasValue) return Room;
            RectInt? l = Left?.GetRoom();
            RectInt? r = Right?.GetRoom();
            if (l == null) return r;
            if (r == null) return l;
            return Random.value > 0.5f ? l : r;
        }
    }
}
