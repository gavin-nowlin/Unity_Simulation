// PaverRoadManager.cs
// Main ROS subscriber hub for paver and road management.
// Spawns pavers, tracks road specification, monitors state changes.
// FIXED: Correct ROS→Unity coordinate transformations
using UnityEngine;
using System.Collections.Generic;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Std;
using RosMessageTypes.Nav;

public class PaverRoadManager : MonoBehaviour
{
    [Header("Grid Settings (must match ROS)")]
    public int gridWidth = 50;
    public int gridHeight = 50;
    public float cellSize = 0.2032f;  // 8 inches in meters
    public float gridOffset = 5.0f;   // must match GRID_OFFSET in grid_planner.py

    [Header("Paver Prefab")]
    public GameObject paverPrefab;
    public float paverSpawnHeight = 0.1f;  // Y position for spawned pavers

    [Header("ROS Topics")]
    public string paverLocationsTopic = "/jimmy/paver_locations";
    public string roadSpecTopic = "/jimmy/road_spec";
    public string currentStateTopic = "/jimmy/current_state";
    public string paverStatesTopic = "/jimmy/paver_states";
    public string targetCellTopic = "/jimmy/target_cell";
    public string odomTopic = "/odom";

    [Header("Debug")]
    public bool logMessages = true;

    // Internal tracking
    private ROSConnection _ros;
    private Dictionary<int, GameObject> _spawnedPavers = new Dictionary<int, GameObject>();
    private List<Vector2Int> _roadCells = new List<Vector2Int>();
    private HashSet<Vector2Int> _placedCells = new HashSet<Vector2Int>();
    private Vector2Int? _targetCell = null;
    private string _currentState = "WAITING_FOR_ROAD";
    private Vector3 _jimmyPosition = Vector3.zero;

    // Queue tracking for diff algorithm
    private Dictionary<int, PaverInfo> _previousQueue = new Dictionary<int, PaverInfo>();
    private int? _currentPickedPaverId = null;

    private struct PaverInfo
    {
        public float x;
        public float y;
        public int id;
    }

    void Start()
    {
        // Get ROS connection
        _ros = ROSConnection.GetOrCreateInstance();
        _ros.RegisterPublisher<StringMsg>(paverLocationsTopic);

        // Subscribe to topics
        _ros.Subscribe<StringMsg>(paverLocationsTopic, OnPaverLocations);
        _ros.Subscribe<StringMsg>(roadSpecTopic, OnRoadSpec);
        _ros.Subscribe<StringMsg>(currentStateTopic, OnCurrentState);
        _ros.Subscribe<StringMsg>(paverStatesTopic, OnPaverStates);
        _ros.Subscribe<StringMsg>(targetCellTopic, OnTargetCell);
        _ros.Subscribe<OdometryMsg>(odomTopic, OnOdom);

        Log("PaverRoadManager initialized and subscribed to ROS topics");
    }

    // ── ROS Callbacks ──────────────────────────────────────────────────────

    private void OnPaverLocations(StringMsg msg)
    {
        // Parse JSON: {"pavers": [{"x": float, "y": float, "id": int}, ...]}
        try
        {
            var data = JsonUtility.FromJson<PaverLocationsData>("{\"pavers\":" + msg.data + "}");
            
            var wrapper = JsonUtility.FromJson<PaverLocationsWrapper>(msg.data);
            
            foreach (var paver in wrapper.pavers)
            {
                SpawnPaver(paver.x, paver.y, paver.id);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Failed to parse paver locations: {e.Message}");
        }
    }

    private void OnRoadSpec(StringMsg msg)
    {
        // Parse JSON: {"start_i": int, "start_j": int, "width": int, "length": int, "direction": "NORTH"|"SOUTH"|"EAST"|"WEST"}
        try
        {
            var spec = JsonUtility.FromJson<RoadSpecData>(msg.data);
            CalculateRoadCells(spec);
            Log($"Road spec received: {spec.width}x{spec.length} at ({spec.start_i}, {spec.start_j}) facing {spec.direction}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Failed to parse road spec: {e.Message}");
        }
    }

    private void OnCurrentState(StringMsg msg)
    {
        _currentState = msg.data;
        Log($"State changed: {_currentState}");
    }

    private void OnPaverStates(StringMsg msg)
    {
        // Parse JSON: {"queue_size": int, "pavers": [{"x": float, "y": float, "id": int}, ...]}
        try
        {
            var data = JsonUtility.FromJson<PaverStatesData>(msg.data);
            
            // Build current queue
            Dictionary<int, PaverInfo> currentQueue = new Dictionary<int, PaverInfo>();
            foreach (var paver in data.pavers)
            {
                currentQueue[paver.id] = new PaverInfo { x = paver.x, y = paver.y, id = paver.id };
            }

            // Detect removed paver (diff algorithm)
            foreach (var kvp in _previousQueue)
            {
                if (!currentQueue.ContainsKey(kvp.Key))
                {
                    // This paver was removed from queue
                    _currentPickedPaverId = kvp.Key;
                    Log($"Paver {kvp.Key} removed from queue (picked up)");
                    break;
                }
            }

            _previousQueue = currentQueue;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Failed to parse paver states: {e.Message}");
        }
    }

    private void OnTargetCell(StringMsg msg)
    {
        // Parse JSON: {"i": int, "j": int}
        try
        {
            var data = JsonUtility.FromJson<TargetCellData>(msg.data);
            _targetCell = new Vector2Int(data.i, data.j);
            Log($"Target cell: ({data.i}, {data.j})");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Failed to parse target cell: {e.Message}");
        }
    }

    private void OnOdom(OdometryMsg msg)
    {
        // Track Jimmy's position
        // FIXED: Correct ROS→Unity coordinate transformation
        // ROS (X forward, Y left, Z up) → Unity (X right, Y up, Z forward)
        // ROS X → Unity Z, ROS Y → Unity -X, ROS Z → Unity Y
        float rosX = (float)msg.pose.pose.position.x;
        float rosY = (float)msg.pose.pose.position.y;
        float rosZ = (float)msg.pose.pose.position.z;
        
        _jimmyPosition = new Vector3(-rosY, rosZ, rosX);
    }

    // ── Paver Management ───────────────────────────────────────────────────

    private void SpawnPaver(float rosX, float rosY, int id)
    {
        if (_spawnedPavers.ContainsKey(id))
        {
            Log($"Paver {id} already spawned, skipping");
            return;
        }

        if (paverPrefab == null)
        {
            Debug.LogError("PaverRoadManager: paverPrefab is not set!");
            return;
        }

        // FIXED: Correct ROS→Unity coordinate transformation
        // ROS (X forward, Y left) → Unity (X right, Z forward)
        // ROS X → Unity Z, ROS Y → Unity -X
        Vector3 spawnPos = new Vector3(-rosY, paverSpawnHeight, rosX);
        GameObject paverObj = Instantiate(paverPrefab, spawnPos, Quaternion.identity);
        paverObj.name = $"Paver_{id}";

        // Add PaverStateController if not already present
        var stateController = paverObj.GetComponent<PaverStateController>();
        if (stateController == null)
        {
            stateController = paverObj.AddComponent<PaverStateController>();
        }
        stateController.PaverId = id;
        stateController.SetAvailable();

        _spawnedPavers[id] = paverObj;
        Log($"Spawned paver {id} at ROS({rosX:F3}, {rosY:F3}) → Unity({spawnPos.x:F3}, {spawnPos.y:F3}, {spawnPos.z:F3})");
    }

    public GameObject GetSpawnedPaver(int id)
    {
        return _spawnedPavers.ContainsKey(id) ? _spawnedPavers[id] : null;
    }

    public int? GetCurrentPickedPaverId()
    {
        return _currentPickedPaverId;
    }

    public void ClearPickedPaver()
    {
        _currentPickedPaverId = null;
    }

    public Dictionary<int, GameObject> GetAllSpawnedPavers()
    {
        return new Dictionary<int, GameObject>(_spawnedPavers);
    }

    // ── Road Management ────────────────────────────────────────────────────

    private void CalculateRoadCells(RoadSpecData spec)
    {
        _roadCells.Clear();
        _placedCells.Clear();

        int startI = spec.start_i;
        int startJ = spec.start_j;
        int width = spec.width;
        int length = spec.length;
        string direction = spec.direction.ToUpper();

        // Calculate all cells based on direction
        // This matches the logic in RoadManager.py
        for (int row = 0; row < length; row++)
        {
            for (int col = 0; col < width; col++)
            {
                int i, j;

                switch (direction)
                {
                    case "NORTH":
                        i = startI + col;
                        j = startJ + row;
                        break;
                    case "SOUTH":
                        i = startI + col;
                        j = startJ - row;
                        break;
                    case "EAST":
                        i = startI + row;
                        j = startJ - col;
                        break;
                    case "WEST":
                        i = startI - row;
                        j = startJ - col;
                        break;
                    default:
                        Debug.LogError($"Unknown direction: {direction}");
                        continue;
                }

                _roadCells.Add(new Vector2Int(i, j));
            }
        }

        Log($"Calculated {_roadCells.Count} road cells");
    }

    public void MarkCellPlaced(int i, int j)
    {
        _placedCells.Add(new Vector2Int(i, j));
        Log($"Cell ({i}, {j}) marked as placed");
    }

    public List<Vector2Int> GetRoadCells()
    {
        return new List<Vector2Int>(_roadCells);
    }

    public HashSet<Vector2Int> GetPlacedCells()
    {
        return new HashSet<Vector2Int>(_placedCells);
    }

    public Vector2Int? GetTargetCell()
    {
        return _targetCell;
    }

    public string GetCurrentState()
    {
        return _currentState;
    }

    public Vector3 GetJimmyPosition()
    {
        return _jimmyPosition;
    }

    // ── Coordinate Conversion ──────────────────────────────────────────────

    public Vector3 GridToWorld(int i, int j)
    {
        // Convert grid cell to ROS world coordinates first
        float rosX = (i + 0.5f) * cellSize - gridOffset;
        float rosY = (j + 0.5f) * cellSize - gridOffset;
        
        // FIXED: Then convert ROS→Unity
        // ROS X → Unity Z, ROS Y → Unity -X
        return new Vector3(-rosY, 0, rosX);
    }

    public Vector2Int WorldToGrid(float unityX, float unityZ)
    {
        // FIXED: Convert Unity→ROS first
        // Unity X → ROS -Y, Unity Z → ROS X
        float rosX = unityZ;
        float rosY = -unityX;
        
        // Then convert ROS world to grid
        int i = Mathf.FloorToInt((rosX + gridOffset) / cellSize);
        int j = Mathf.FloorToInt((rosY + gridOffset) / cellSize);
        return new Vector2Int(i, j);
    }

    // ── Utilities ──────────────────────────────────────────────────────────

    private void Log(string message)
    {
        if (logMessages)
        {
            Debug.Log($"[PaverRoadManager] {message}");
        }
    }

    // ── JSON Data Classes ──────────────────────────────────────────────────

    [System.Serializable]
    private class PaverData
    {
        public float x;
        public float y;
        public int id;
    }

    [System.Serializable]
    private class PaverLocationsData
    {
        public PaverData[] pavers;
    }

    [System.Serializable]
    private class PaverLocationsWrapper
    {
        public PaverData[] pavers;
    }

    [System.Serializable]
    private class PaverStatesData
    {
        public int queue_size;
        public PaverData[] pavers;
    }

    [System.Serializable]
    private class RoadSpecData
    {
        public int start_i;
        public int start_j;
        public int width;
        public int length;
        public string direction;
    }

    [System.Serializable]
    private class TargetCellData
    {
        public int i;
        public int j;
    }
}
