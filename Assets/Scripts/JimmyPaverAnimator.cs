// JimmyPaverAnimator.cs
// Handles pick and place animations for pavers.
// Attach this to the Jimmy GameObject or a manager object in the scene.
using UnityEngine;

public class JimmyPaverAnimator : MonoBehaviour
{
    [Header("References")]
    public GameObject jimmyGameObject;  // The Jimmy rover GameObject
    public Transform paverHoldPoint;    // Where to position paver when picked up (child of Jimmy)

    [Header("Settings")]
    public float pickupProximityThreshold = 1.6f;  // Distance to trigger pickup
    public bool logActions = true;

    [Header("Paver Hold Offset (if no paverHoldPoint set)")]
    public Vector3 holdOffset = new Vector3(0, 0.2f, 0.3f);  // Offset from Jimmy center

    private PaverRoadManager _paverRoadManager;
    private string _previousState = "";
    private GameObject _currentHeldPaver = null;
    private int? _currentHeldPaverId = null;

    void Start()
    {
        // Find PaverRoadManager
        _paverRoadManager = FindObjectOfType<PaverRoadManager>();
        if (_paverRoadManager == null)
        {
            Debug.LogError("JimmyPaverAnimator: PaverRoadManager not found in scene!");
            enabled = false;
            return;
        }

        // Find Jimmy if not set
        if (jimmyGameObject == null)
        {
            jimmyGameObject = GameObject.Find("Jimmy");
            if (jimmyGameObject == null)
            {
                Debug.LogError("JimmyPaverAnimator: Jimmy GameObject not found! Please set it in inspector.");
                enabled = false;
                return;
            }
        }

        // Create paverHoldPoint if not set
        if (paverHoldPoint == null)
        {
            GameObject holdPointObj = new GameObject("PaverHoldPoint");
            holdPointObj.transform.SetParent(jimmyGameObject.transform);
            holdPointObj.transform.localPosition = holdOffset;
            holdPointObj.transform.localRotation = Quaternion.identity;
            paverHoldPoint = holdPointObj.transform;
            Log("Created PaverHoldPoint as child of Jimmy");
        }

        Log("JimmyPaverAnimator initialized");
    }

    void Update()
    {
        if (_paverRoadManager == null) return;

        string currentState = _paverRoadManager.GetCurrentState();

        // Detect state transitions
        if (currentState != _previousState)
        {
            OnStateChanged(_previousState, currentState);
            _previousState = currentState;
        }

        // Debug logging every 2 seconds
        if (logActions && Time.frameCount % 120 == 0)  // Assuming 60 FPS
        {
            int? pickedId = _paverRoadManager.GetCurrentPickedPaverId();
            Log($"Status: State={currentState}, HeldPaver={(_currentHeldPaver != null ? _currentHeldPaverId.ToString() : "none")}, PickedID={pickedId?.ToString() ?? "null"}");
        }

        // Handle pickup animation
        if (currentState == "PICKING_UP" && _currentHeldPaver == null)
        {
            TryPickupPaver();
        }

        // Handle place animation
        if (currentState == "PLACING" && _currentHeldPaver != null)
        {
            TryPlacePaver();
        }
    }

    private void OnStateChanged(string oldState, string newState)
    {
        Log($"State transition: {oldState} → {newState}");

        // Clear picked paver tracking when returning to wait state (after placement)
        if (newState == "WAITING_FOR_PAVER")
        {
            _paverRoadManager.ClearPickedPaver();
        }
    }

    private void TryPickupPaver()
    {
        Vector3 jimmyPos = jimmyGameObject.transform.position;

        // Get the paver that was removed from queue
        int? pickedPaverId = _paverRoadManager.GetCurrentPickedPaverId();
        
        GameObject paverObj = null;
        int finalPaverId = -1;
        
        if (pickedPaverId != null)
        {
            // We know which paver was picked
            paverObj = _paverRoadManager.GetSpawnedPaver(pickedPaverId.Value);
            if (paverObj != null)
            {
                finalPaverId = pickedPaverId.Value;
            }
        }
        
        // Fallback: If we don't know which paver, find closest available (red) paver within range
        if (paverObj == null)
        {
            Log("Paver ID unknown - searching for closest available paver in pickup range");
            paverObj = FindClosestAvailablePaver(jimmyPos, pickupProximityThreshold, out finalPaverId);
            
            if (paverObj == null)
            {
                // No paver in range yet, wait
                return;
            }
        }

        // Check proximity
        float distance = Vector3.Distance(jimmyPos, paverObj.transform.position);

        if (distance <= pickupProximityThreshold)
        {
            PickupPaver(paverObj, finalPaverId);
        }
        else
        {
            // Not close enough yet, wait
            Log($"Waiting for proximity: Jimmy at {jimmyPos}, paver at {paverObj.transform.position}, distance={distance:F3}m");
        }
    }

    private GameObject FindClosestAvailablePaver(Vector3 position, float maxDistance, out int paverId)
    {
        GameObject closest = null;
        float closestDist = maxDistance;
        paverId = -1;

        // Search all spawned pavers
        var allPavers = _paverRoadManager.GetAllSpawnedPavers();
        foreach (var kvp in allPavers)
        {
            int id = kvp.Key;
            GameObject paver = kvp.Value;
            
            if (paver == null) continue;
            
            // Only consider available (red) pavers
            var stateController = paver.GetComponent<PaverStateController>();
            if (stateController == null || stateController.CurrentState != PaverState.Available)
                continue;
            
            float dist = Vector3.Distance(position, paver.transform.position);
            if (dist < closestDist)
            {
                closestDist = dist;
                closest = paver;
                paverId = id;
            }
        }

        return closest;
    }

    private void PickupPaver(GameObject paverObj, int paverId)
    {
        Log($"Picking up paver {paverId}");

        // Parent paver to Jimmy (or to hold point)
        paverObj.transform.SetParent(paverHoldPoint);
        paverObj.transform.localPosition = Vector3.zero;
        paverObj.transform.localRotation = Quaternion.identity;

        // Update paver state
        var stateController = paverObj.GetComponent<PaverStateController>();
        if (stateController != null)
        {
            stateController.SetPickedUp();
        }

        _currentHeldPaver = paverObj;
        _currentHeldPaverId = paverId;

        Log($"Paver {paverId} picked up and parented to Jimmy");
    }

    private void TryPlacePaver()
    {
        Vector2Int? targetCell = _paverRoadManager.GetTargetCell();
        if (targetCell == null)
        {
            // No target cell set yet, wait
            return;
        }

        PlacePaver(targetCell.Value);
    }

    private void PlacePaver(Vector2Int targetCell)
    {
        if (_currentHeldPaver == null)
        {
            Debug.LogWarning("TryPlacePaver called but no paver is held");
            return;
        }

        Log($"Placing paver {_currentHeldPaverId} at cell ({targetCell.x}, {targetCell.y})");

        // Unparent paver
        _currentHeldPaver.transform.SetParent(null);

        // Move to target cell world position
        Vector3 targetWorldPos = _paverRoadManager.GridToWorld(targetCell.x, targetCell.y);
        targetWorldPos.y = 0;  // Place on ground
        _currentHeldPaver.transform.position = targetWorldPos;
        _currentHeldPaver.transform.rotation = Quaternion.identity;

        // Update paver state
        var stateController = _currentHeldPaver.GetComponent<PaverStateController>();
        if (stateController != null)
        {
            stateController.SetPlaced();
        }

        // Mark cell as placed in manager
        _paverRoadManager.MarkCellPlaced(targetCell.x, targetCell.y);

        Log($"Paver {_currentHeldPaverId} placed at world position {targetWorldPos}");

        // Clear held paver
        _currentHeldPaver = null;
        _currentHeldPaverId = null;
    }

    private void Log(string message)
    {
        if (logActions)
        {
            Debug.Log($"[JimmyPaverAnimator] {message}");
        }
    }

    // ── Gizmos for debugging ────────────────────────────────────────────────

    void OnDrawGizmos()
    {
        if (jimmyGameObject == null || _paverRoadManager == null) return;

        // Draw pickup proximity sphere
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.3f);  // Transparent orange
        Gizmos.DrawWireSphere(jimmyGameObject.transform.position, pickupProximityThreshold);

        // Draw line to held paver
        if (_currentHeldPaver != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(jimmyGameObject.transform.position, _currentHeldPaver.transform.position);
        }

        // Draw line to target cell
        Vector2Int? targetCell = _paverRoadManager.GetTargetCell();
        if (targetCell != null)
        {
            Vector3 targetWorldPos = _paverRoadManager.GridToWorld(targetCell.Value.x, targetCell.Value.y);
            targetWorldPos.y = 0.5f;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(jimmyGameObject.transform.position, targetWorldPos);
            Gizmos.DrawWireSphere(targetWorldPos, 0.1f);
        }
    }
}
