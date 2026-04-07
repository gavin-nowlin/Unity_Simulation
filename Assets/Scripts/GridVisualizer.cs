// GridVisualizer.cs
// Attach to any GameObject in the scene.
// Draws the 8in x 8in grid as yellow lines in the Scene view,
// and optionally shows cell centers as small spheres.
using UnityEngine;
using System.Collections.Generic;

public class GridVisualizer : MonoBehaviour
{
    [Header("Grid Settings")]
    public int   gridWidth  = 50;         // must match GRID_W in jimmy_state_machine
    public int   gridHeight = 50;         // must match GRID_H
    public float cellSize   = 0.2032f;    // 8 inches in meters
    public float gridOffset = 5.0f;       // must match GRID_OFFSET in grid_planner.py

    [Header("Display")]
    public bool  showGrid        = true;
    public bool  showCellCenters = false;
    public Color gridColor       = new Color(1f, 1f, 0f, 0.4f);  // transparent yellow
    public Color centerColor     = Color.cyan;
    public float gridY           = 0.01f;  // height above ground to avoid z-fighting

    [Header("Road Visualization")]
    public bool showRoadCells = true;
    public Color roadCellColor = new Color(0f, 0f, 1f, 0.3f);  // transparent blue
    public Color targetCellColor = new Color(0f, 1f, 1f, 0.6f);  // cyan
    
    // Reference to PaverRoadManager (set in inspector or find at runtime)
    private PaverRoadManager paverRoadManager;

    void Start()
    {
        // Find PaverRoadManager in scene
        paverRoadManager = FindObjectOfType<PaverRoadManager>();
        if (paverRoadManager == null)
        {
            Debug.LogWarning("GridVisualizer: PaverRoadManager not found in scene. Road visualization will not work.");
        }
    }

    void OnDrawGizmos()
    {
        if (!showGrid) return;

        Gizmos.color = gridColor;

        float totalW = gridWidth  * cellSize;
        float totalH = gridHeight * cellSize;

        // World coordinate of grid (0,0) corner
        float originX = -gridOffset;
        float originZ = -gridOffset;   // Unity Z = ROS Y

        // Draw vertical lines (along Z axis)
        for (int i = 0; i <= gridWidth; i++)
        {
            float x = originX + i * cellSize;
            Vector3 start = new Vector3(x,          gridY, originZ);
            Vector3 end   = new Vector3(x,          gridY, originZ + totalH);
            Gizmos.DrawLine(start, end);
        }

        // Draw horizontal lines (along X axis)
        for (int j = 0; j <= gridHeight; j++)
        {
            float z = originZ + j * cellSize;
            Vector3 start = new Vector3(originX,          gridY, z);
            Vector3 end   = new Vector3(originX + totalW, gridY, z);
            Gizmos.DrawLine(start, end);
        }

        // Optional: draw cell centers
        if (showCellCenters)
        {
            Gizmos.color = centerColor;
            for (int i = 0; i < gridWidth; i++)
            for (int j = 0; j < gridHeight; j++)
            {
                float cx = originX + (i + 0.5f) * cellSize;
                float cz = originZ + (j + 0.5f) * cellSize;
                Gizmos.DrawSphere(new Vector3(cx, gridY, cz), 0.02f);
            }
        }

        // Draw road cells if PaverRoadManager is available
        if (showRoadCells && paverRoadManager != null && Application.isPlaying)
        {
            var roadCells = paverRoadManager.GetRoadCells();
            var placedCells = paverRoadManager.GetPlacedCells();
            var targetCell = paverRoadManager.GetTargetCell();

            // Draw unplaced road cells
            Gizmos.color = roadCellColor;
            foreach (var cell in roadCells)
            {
                if (!placedCells.Contains(cell))
                {
                    // Use PaverRoadManager's GridToWorld for proper ROS→Unity conversion
                    Vector3 worldPos = paverRoadManager.GridToWorld(cell.x, cell.y);
                    DrawCellOutline(worldPos.x, worldPos.z, cellSize);
                }
            }

            // Draw target cell (highlight)
            if (targetCell.HasValue)
            {
                Gizmos.color = targetCellColor;
                // Use PaverRoadManager's GridToWorld for proper ROS→Unity conversion
                Vector3 worldPos = paverRoadManager.GridToWorld(targetCell.Value.x, targetCell.Value.y);
                DrawCellFilled(worldPos.x, worldPos.z, cellSize);
            }
        }
    }

    private void DrawCellOutline(float centerX, float centerZ, float size)
    {
        float half = size * 0.5f;
        Vector3 p1 = new Vector3(centerX - half, gridY, centerZ - half);
        Vector3 p2 = new Vector3(centerX + half, gridY, centerZ - half);
        Vector3 p3 = new Vector3(centerX + half, gridY, centerZ + half);
        Vector3 p4 = new Vector3(centerX - half, gridY, centerZ + half);
        
        Gizmos.DrawLine(p1, p2);
        Gizmos.DrawLine(p2, p3);
        Gizmos.DrawLine(p3, p4);
        Gizmos.DrawLine(p4, p1);
    }

    private void DrawCellFilled(float centerX, float centerZ, float size)
    {
        float half = size * 0.5f;
        Vector3 center = new Vector3(centerX, gridY, centerZ);
        // Draw a filled quad by drawing multiple lines (Gizmos doesn't have DrawQuad)
        // Draw as cube with very small height
        Gizmos.DrawCube(center, new Vector3(size, 0.002f, size));
    }
}
