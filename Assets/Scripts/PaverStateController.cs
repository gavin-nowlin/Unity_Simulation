// PaverStateController.cs
// Manages the visual state of a single paver GameObject.
// Attach this to each spawned paver prefab.
using UnityEngine;

public enum PaverState
{
    Available,   // Red - paver is available for pickup
    PickedUp,    // Yellow - paver has been picked up by Jimmy
    Placed       // Green - paver has been placed in the road
}

public class PaverStateController : MonoBehaviour
{
    [Header("Materials/Colors")]
    public Material availableMaterial;
    public Material pickedUpMaterial;
    public Material placedMaterial;

    [Header("Color Fallback (if no materials set)")]
    public Color availableColor = Color.red;
    public Color pickedUpColor = Color.yellow;
    public Color placedColor = Color.green;

    private PaverState _currentState = PaverState.Available;
    private Renderer _renderer;
    private Material _instanceMaterial;  // Instance to avoid affecting other objects

    public int PaverId { get; set; }  // Set by PaverRoadManager when spawning
    public PaverState CurrentState => _currentState;

    void Awake()
    {
        _renderer = GetComponent<Renderer>();
        if (_renderer == null)
        {
            Debug.LogError($"PaverStateController on {gameObject.name}: No Renderer component found!");
            return;
        }

        // Create instance material to avoid modifying shared material
        _instanceMaterial = new Material(_renderer.material);
        _renderer.material = _instanceMaterial;

        // Set initial state
        SetAvailable();
    }

    public void SetAvailable()
    {
        _currentState = PaverState.Available;
        UpdateVisual();
    }

    public void SetPickedUp()
    {
        _currentState = PaverState.PickedUp;
        UpdateVisual();
    }

    public void SetPlaced()
    {
        _currentState = PaverState.Placed;
        UpdateVisual();
    }

    private void UpdateVisual()
    {
        if (_renderer == null) return;

        switch (_currentState)
        {
            case PaverState.Available:
                if (availableMaterial != null)
                    _renderer.material = availableMaterial;
                else
                    _instanceMaterial.color = availableColor;
                break;

            case PaverState.PickedUp:
                if (pickedUpMaterial != null)
                    _renderer.material = pickedUpMaterial;
                else
                    _instanceMaterial.color = pickedUpColor;
                break;

            case PaverState.Placed:
                if (placedMaterial != null)
                    _renderer.material = placedMaterial;
                else
                    _instanceMaterial.color = placedColor;
                break;
        }
    }

    void OnDestroy()
    {
        // Clean up instance material
        if (_instanceMaterial != null)
        {
            Destroy(_instanceMaterial);
        }
    }
}
