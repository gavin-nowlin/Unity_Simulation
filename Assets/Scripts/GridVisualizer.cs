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

    [Header("Pavers")]
    public GameObject paver;
    public List<Vector2> paverPositions = new List<Vector2>();

    void Start()
    {
        // Placing all the pavers
        foreach (Vector2 position in paverPositions)
        {
            Instantiate(paver, new Vector3(position.x * cellSize, 0, position.y * cellSize), Quaternion.identity);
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
    }
}
