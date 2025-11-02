using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class Cell : MonoBehaviour, IPointerClickHandler
{
    private TextMeshPro textMeshPro;
    public int Row { get; private set; }
    public int Col { get; private set; }
    public TerrainType Terrain { get; set; }
    public Vector3 WorldPosition { get; private set; }
    public NetworkUnit OccupyingUnit { get; private set; }

    private SpriteRenderer spriteRenderer;
    private Color originalColor;

    public void Initialize(int row, int col, TerrainType terrain)
    {
        this.Row = row;
        this.Col = col;
        this.Terrain = terrain;
        this.WorldPosition = transform.position;

        // Get SpriteRenderer component
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
        }
        else
        {
            Debug.LogWarning("SpriteRenderer component not found in children.");
        }
        // for testing purposes and debugging
        //// Get TextMeshPro component that hold the coordinates of each cell
        //textMeshPro = GetComponentInChildren<TextMeshPro>();
        //if (textMeshPro != null)
        //{
        //    textMeshPro.text = $"{row},{col}";
        //}
        //else
        //{
        //    Debug.LogWarning("TextMeshPro component not found in children.");
        //}
    }

    public void SetOccupyingUnit(NetworkUnit unit)
    {
        OccupyingUnit = unit;
    }

    public bool IsOccupied()
    {
        return OccupyingUnit != null;
    }

    public void ClearOccupant()
    {
        OccupyingUnit = null;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (GridManager.Instance == null)
        {
            Debug.LogError("GridManager instance is null.");
            return;
        }

        // Deselect all cells and select the new one
        GridManager.Instance.DeselectAllCells();
        GridManager.Instance.SetSelectedCell(Row, Col);
        HighlightCell(true);
    }

    public void HighlightCell(bool isSelected)
    {
        if (spriteRenderer == null) return;

        spriteRenderer.color = isSelected ? Color.green : originalColor;
    }

    public void SetTileSprite(Sprite sprite)
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.sprite = sprite;
        }
        else
        {
            Debug.LogWarning("SpriteRenderer component not found when setting tile sprite.");
        }
    }

    public SpriteRenderer GetSpriteRenderer()
    {
        return spriteRenderer;
    }
}
