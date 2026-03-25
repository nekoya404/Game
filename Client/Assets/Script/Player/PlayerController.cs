using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Local player controller (mouse click movement + server-authoritative movement model)
///
/// How it works:
///   1. On left mouse click, calculate world coordinates and send target position to server
///   2. Apply the same movement prediction locally (immediate input response)
///   3. When the server-authoritative position arrives, smoothly correct (Reconciliation)
///   4. If correction distance exceeds SNAP_THRESHOLD, teleport immediately
///   5. Automatically stop when the target is reached
/// </summary>
public class PlayerController : MonoBehaviour
{
    /// <summary>Local prediction move target position</summary>
    private Vector3 _moveTarget;

    /// <summary>Whether a move target has been set</summary>
    private bool _hasTarget;

    /// <summary>Server-authoritative position</summary>
    private Vector3 _serverPosition;
    private bool _hasServerState;

    /// <summary>Arrival detection threshold</summary>
    private const float ARRIVE_THRESHOLD = 0.05f;

    private void Start()
    {
        // Initial target = current position (stationary)
        _moveTarget = transform.position;
    }

    private void Update()
    {
        HandleMouseInput();
        PredictMovement();
        ReconcileWithServer();
    }

    /// <summary>
    /// Detect left mouse click -> convert to world coordinates -> send target to server
    /// (Uses New Input System API)
    /// </summary>
    private void HandleMouseInput()
    {
        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;

        // Screen coordinates -> world coordinates (z=0 plane for 2D game)
        Vector3 worldPos = Camera.main.ScreenToWorldPoint(
            new Vector3(mouse.position.ReadValue().x, mouse.position.ReadValue().y, 0f));
        worldPos.z = 0f;

        _moveTarget = worldPos;
        _hasTarget = true;

        // Send target coordinates to server
        NetworkManager.Instance?.SendMoveTarget(worldPos.x, worldPos.y);
    }

    /// <summary>
    /// Client-side Prediction
    /// Moves locally without waiting for server response to ensure responsiveness
    /// </summary>
    private void PredictMovement()
    {
        if (!_hasTarget) return;

        Vector3 diff = _moveTarget - transform.position;
        float distance = diff.magnitude;

        // Stop if the target is reached
        if (distance <= ARRIVE_THRESHOLD)
        {
            transform.position = _moveTarget;
            _hasTarget = false;
            return;
        }

        // Move toward the target at the same speed as the server
        Vector3 direction = diff / distance;
        float moveAmount = GameConstants.MOVE_SPEED * Time.deltaTime;

        // Prevent overshoot: arrive exactly at the target if move amount exceeds remaining distance
        if (moveAmount >= distance)
        {
            transform.position = _moveTarget;
            _hasTarget = false;
        }
        else
        {
            transform.position += direction * moveAmount;
        }
    }

    /// <summary>
    /// Server Reconciliation
    /// Smoothly corrects the difference between server-authoritative and local positions
    /// </summary>
    private void ReconcileWithServer()
    {
        if (!_hasServerState) return;

        float distance = Vector3.Distance(transform.position, _serverPosition);

        if (distance > GameConstants.SNAP_THRESHOLD)
        {
            // Prediction deviated significantly — teleport immediately
            transform.position = _serverPosition;
        }
        else if (distance > 0.01f)
        {
            // Smoothly correct small errors each frame
            transform.position = Vector3.Lerp(
                transform.position,
                _serverPosition,
                GameConstants.RECONCILIATION_SPEED * Time.deltaTime
            );
        }
    }

    /// <summary>
    /// Corrects position to the server-authoritative state.
    /// Called every snapshot from GameManager.HandleGameState().
    /// </summary>
    public void ApplyServerState(float x, float y)
    {
        _serverPosition = new Vector3(x, y, 0f);
        _hasServerState = true;
    }
}
