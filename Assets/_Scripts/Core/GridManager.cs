using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class GridManager : NetworkBehaviour
{
    private NetworkList<int> syncedGrid;
    private NetworkVariable<Vector3> networkOrigin = new NetworkVariable<Vector3>(Vector3.zero); // Synced origin

    private Vector2Int selectedCell = new Vector2Int(-1, -1); // Default: No cell selected
    public GameObject cellPrefab;
    public GameObject CellsDirectory;
    public Sprite[] normalTiles;  // Assign tiles_0 to tiles_9
    public Sprite attackTile;
    public Sprite defenseTile;
    public Sprite healingTile;
    public Sprite resourceTile;
    public static GridManager Instance { get; private set; }

    public int rows = 5;
    public int columns = 8;
    public float cellSize = 1f;

    // Use networkOrigin instead of a public Vector3 origin
    private Vector3 origin;  // Local reference, updated from networkOrigin

    private Cell[,] grid;

    private int specialTileCount = 0; // Counter for special tiles
    private const int maxSpecialTiles = 8;
    private const int minSpecialTiles = 4;

    [SerializeField] private GameObject rowLabelPrefab;
    [SerializeField] private GameObject columnLabelPrefab;
    [SerializeField] private Transform rowLabelsParent;
    [SerializeField] private Transform columnLabelsParent;

    private void Start()
    {
        CreateEdgeMarkings();
    }

    private void Awake()
    {
        syncedGrid = new NetworkList<int>();

        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void CreateEdgeMarkings() // New! Swapped version
    {
        float verticalOffset = cellSize * 0.5f;
        float horizontalOffset = cellSize * 0.5f;

        // LETTERS (A–I) on the LEFT side — vertical
        for (int i = 0; i < rows; i++)
        {
            GameObject colLabel = Instantiate(columnLabelPrefab, columnLabelsParent); // Reuse column prefab for letters
            TextMeshPro text = colLabel.GetComponent<TextMeshPro>();
            text.text = ((char)('A' + i)).ToString(); // Letters
            text.fontSize = 2f;
            colLabel.transform.localScale = Vector3.one * 0.1f;

            float y = i * cellSize - (rows * cellSize / 2f) + verticalOffset;
            float x = -cellSize * columns / 2f - 0.5f; // Left of grid
            colLabel.transform.localPosition = new Vector3(x, y, 0);
        }

        // NUMBERS (1–9) on the BOTTOM — horizontal
        for (int j = 0; j < columns; j++)
        {
            GameObject rowLabel = Instantiate(rowLabelPrefab, rowLabelsParent); // Reuse row prefab for numbers
            TextMeshPro text = rowLabel.GetComponent<TextMeshPro>();
            text.text = (j + 1).ToString(); // Numbers
            text.fontSize = 2f;
            rowLabel.transform.localScale = Vector3.one * 0.1f;

            float x = j * cellSize - (columns * cellSize / 2f) + horizontalOffset;
            float y = -cellSize * rows / 2f - 0.5f; // Below grid
            rowLabel.transform.localPosition = new Vector3(x, y, 0);
        }
    }



    public static string ConvertToChessNotation(Vector2Int position)
    {
        char column = (char)('A' + position.y);
        int row = position.x + 1;
        return $"{row},{column}";
    }

    [ServerRpc(RequireOwnership = false)]
    public void SyncGridWithClientsServerRpc()
    {
        syncedGrid.Clear();
        for (int x = 0; x < columns; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                syncedGrid.Add((int)grid[x, y].Terrain); // Convert enum to int
            }
        }
    }

    public void InitializeGrid()
    {
        grid = new Cell[columns, rows];

        float gridWidth = columns * cellSize;
        float gridHeight = rows * cellSize;
        Vector3 startPosition = new Vector3(
     -gridWidth / 2 + cellSize / 2,
     -gridHeight / 2 + cellSize / 2 - 0.5f, // New! Moved down
     0
 );

        // Set the network origin on the server
        networkOrigin.Value = startPosition;
        origin = networkOrigin.Value;  // Update local origin

        for (int x = 0; x < columns; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                Vector3 position = origin + new Vector3(x * cellSize, y * cellSize, 0);
                GameObject cellObj = Instantiate(cellPrefab, position, Quaternion.identity, CellsDirectory.transform);
                cellObj.transform.position = position;  // Ensure exact positioning
                Cell cellComponent = cellObj.GetComponent<Cell>();
                TerrainType terrain = TerrainType.Normal;
                cellComponent.Initialize(x, y, terrain);
                cellComponent.SetTileSprite(GetTileSpriteFromTerrain(terrain));
                grid[x, y] = cellComponent;
            }
        }

        // Ensure balanced distribution of special tiles
        int quadrantCount = 4;
        int tilesPerQuadrant = maxSpecialTiles / quadrantCount;
        for (int q = 0; q < quadrantCount; q++)
        {
            int startX = (q % 2) * (columns / 2);
            int startY = (q / 2) * (rows / 2);
            int endX = startX + (columns / 2);
            int endY = startY + (rows / 2);

            int specialTilesPlaced = 0;
            while (specialTilesPlaced < tilesPerQuadrant)
            {
                int x = UnityEngine.Random.Range(startX, endX);
                int y = UnityEngine.Random.Range(startY, endY);
                if (grid[x, y].Terrain == TerrainType.Normal)
                {
                    TerrainType terrain = GenerateRandomSpecialTerrain();
                    grid[x, y].Terrain = terrain;
                    grid[x, y].SetTileSprite(GetTileSpriteFromTerrain(terrain));
                    specialTilesPlaced++;
                }
            }
        }
    }

    private TerrainType GenerateRandomTerrain()
    {
        if (specialTileCount >= maxSpecialTiles)
        {
            return TerrainType.Normal;
        }

        float random = UnityEngine.Random.value;
        if (random < 0.05f) { specialTileCount++; return TerrainType.DefenseBonus; }
        if (random < 0.10f) { specialTileCount++; return TerrainType.AttackBonus; }
        if (random < 0.15f) { specialTileCount++; return TerrainType.ResourceGen; }
        if (random < 0.20f) { specialTileCount++; return TerrainType.Healing; }
        return TerrainType.Normal;
    }

    private TerrainType GenerateRandomSpecialTerrain()
    {
        float random = UnityEngine.Random.value;
        if (random < 0.25f) return TerrainType.DefenseBonus;
        if (random < 0.50f) return TerrainType.AttackBonus;
        if (random < 0.75f) return TerrainType.ResourceGen;
        return TerrainType.Healing;
    }

    public Vector3 GetWorldPosition(int x, int y)
    {
        return origin + new Vector3(x * cellSize, y * cellSize, 0);
    }

    public bool IsValidPosition(int x, int y)
    {
        return x >= 0 && x < columns && y >= 0 && y < rows;
    }

    public Cell GetCell(int col, int row)
    {
        if (!IsValidPosition(col, row)) return null;
        return grid[col, row];
    }

    public void SetSelectedCell(int row, int col)
    {
        selectedCell = new Vector2Int(row, col);
        // NEW: notify tutorial
        TutorialEvents.RaiseCellSelected(selectedCell); // NEW
    }

    public Vector2Int GetSelectedCell()
    {
        return selectedCell;
    }

    public Vector2Int GetGridPositionFromWorld(Vector3 worldPosition)
    {
        int col = Mathf.RoundToInt((worldPosition.x - origin.x) / cellSize);
        int row = Mathf.RoundToInt((worldPosition.y - origin.y) / cellSize);

        return IsValidPosition(col, row) ? new Vector2Int(col, row) : new Vector2Int(-1, -1);
    }

    public void DeselectAllCells()
    {
        for (int x = 0; x < columns; x++)
            for (int y = 0; y < rows; y++)
                if (grid[x, y] != null) grid[x, y].HighlightCell(false);
    }

    public void ResetBoard()
    {
        for (int x = 0; x < columns; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                if (grid[x, y] != null)
                {
                    // Clear occupant from cell
                    NetworkUnit unit = grid[x, y].OccupyingUnit;
                    grid[x, y].ClearOccupant();

                    // Fully remove unit if it exists
                    if (unit != null)
                    {
                        NetworkObject netObj = unit.GetComponent<NetworkObject>();
                        if (netObj != null && netObj.IsSpawned)
                        {
                            netObj.Despawn();
                        }

                        Destroy(unit.gameObject); // Ensure local cleanup
                    }
                }
            }
        }
    }

    Sprite GetRandomTile()
    {
        int randomIndex = UnityEngine.Random.Range(0, normalTiles.Length);
        return normalTiles[randomIndex];
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            InitializeGrid();
            SyncGridWithClientsServerRpc();
        }
        else
        {
            origin = networkOrigin.Value;  // Sync origin from server on client
            ApplySyncedGrid();
        }
    }

    private void ApplySyncedGrid()
    {
        grid = new Cell[columns, rows];
        int index = 0;
        for (int x = 0; x < columns; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                TerrainType terrain = (TerrainType)syncedGrid[index++];
                Vector3 position = origin + new Vector3(x * cellSize, y * cellSize, 0);
                if (grid[x, y] == null)
                {
                    GameObject cellObj = Instantiate(cellPrefab, position, Quaternion.identity, CellsDirectory.transform);
                    cellObj.transform.position = position;  // Ensure exact positioning
                    Cell cellComponent = cellObj.GetComponent<Cell>();
                    cellComponent.Initialize(x, y, terrain);
                    grid[x, y] = cellComponent;
                }
                grid[x, y].SetTileSprite(GetTileSpriteFromTerrain(terrain));
            }
        }
    }

    public Sprite GetTileSpriteFromTerrain(TerrainType terrain)
    {
        switch (terrain)
        {
            case TerrainType.AttackBonus: return attackTile;
            case TerrainType.DefenseBonus: return defenseTile;
            case TerrainType.Healing: return healingTile;
            case TerrainType.ResourceGen: return resourceTile;
            default: return normalTiles[UnityEngine.Random.Range(0, normalTiles.Length)];
        }
    }
  
    [ClientRpc]
    public void RefreshGridClientRpc()
    {
        StartCoroutine(DelayedApplySyncedGrid()); // ✅ Allow time for syncedGrid to arrive
    }

    private IEnumerator DelayedApplySyncedGrid()
    {
        yield return new WaitForSeconds(0.1f); // ⏳ small delay
        ApplySyncedGrid();
    }

}
