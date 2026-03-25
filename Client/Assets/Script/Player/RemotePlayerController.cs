using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Remote player controller
/// Renders remote players using Dota2 Source Engine-style snapshot interpolation (Entity Interpolation).
///
/// How it works (based on Valve developer documentation):
///   1. Server sends full unit state snapshots at 20Hz (50ms)
///   2. Client renders at a point delayed by 2 ticks (100ms) with cl_interp_ratio=2
///   3. Render time = current time - BUFFER_DELAY (100ms), linearly interpolate between the two surrounding snapshots
///   4. This allows interpolation to continue even if 1 packet is lost, preventing stutter
///   5. Perceived response time = BUFFER_DELAY/2 (~50ms) + ping (ms)
///
/// Reference: Dota2 developer networking documentation, Valve Source Engine Entity Interpolation
/// </summary>
public class RemotePlayerController : MonoBehaviour
{
    /// <summary>Single position snapshot — stores receive time (seconds) and position</summary>
    private readonly struct Snapshot
    {
        public readonly float Time;
        public readonly Vector3 Position;

        public Snapshot(float time, Vector3 position)
        {
            Time = time;
            Position = position;
        }
    }

    /// <summary>
    /// Snapshot buffer — index 0 is the oldest snapshot.
    /// Stores up to 32 entries = ~1.6 seconds at 50ms broadcast interval.
    /// </summary>
    private readonly List<Snapshot> _snapshots = new(32);

    private const int MAX_SNAPSHOTS = 32;

    /// <summary>Whether the first snapshot has been received — for initial position snap</summary>
    private bool _initialized;

    /// <summary>
    /// Adds a new position snapshot from the server to the buffer.
    /// Called from NetworkManager -> GameManager -> here.
    /// </summary>
    public void AddSnapshot(float x, float y)
    {
        var snapshot = new Snapshot(Time.realtimeSinceStartup, new Vector3(x, y, 0f));
        _snapshots.Add(snapshot);

        if (_snapshots.Count > MAX_SNAPSHOTS)
            _snapshots.RemoveAt(0);

        // On first snapshot, snap to position immediately to prevent warping
        if (!_initialized)
        {
            transform.position = snapshot.Position;
            _initialized = true;
        }
    }

    private void Update()
    {
        // Cannot interpolate with fewer than 2 snapshots
        if (_snapshots.Count < 2)
            return;

        float renderTime = Time.realtimeSinceStartup - GameConstants.BUFFER_DELAY;

        Snapshot latest = _snapshots[^1];

        // ── Extrapolation ───────────────────────────────────────────────
        // When renderTime is after the latest snapshot:
        //   Due to Task.Delay jitter, server packets may arrive at 55~70ms intervals,
        //   causing the 100ms buffer to occasionally empty (renderTime > latest.Time).
        //   Freezing the position would cause a "stutter" effect, so we predict
        //   movement (extrapolate) using the velocity vector from the last two snapshots.
        // ──────────────────────────────────────────────────────────────────────
        if (renderTime >= latest.Time)
        {
            Snapshot prev = _snapshots[^2];
            float duration = latest.Time - prev.Time;

            if (duration > 0f)
            {
                Vector3 velocity = (latest.Position - prev.Position) / duration;

                // Extrapolate up to 200ms max — limit to prevent excessive error on direction changes
                float extrapolateTime = Mathf.Min(renderTime - latest.Time, 0.2f);
                transform.position = latest.Position + velocity * extrapolateTime;
            }
            else
            {
                transform.position = latest.Position;
            }
            return;
        }

        // ── Interpolation ───────────────────────────────────────────────
        // Search from newest to oldest for the two snapshots (from, to) surrounding renderTime
        // ──────────────────────────────────────────────────────────────────────
        for (int i = _snapshots.Count - 2; i >= 0; i--)
        {
            Snapshot from = _snapshots[i];
            Snapshot to = _snapshots[i + 1];

            if (from.Time <= renderTime)
            {
                // Calculate relative ratio t within from.Time ~ to.Time segment, then linearly interpolate
                float segmentDuration = to.Time - from.Time;
                float t = segmentDuration > 0f
                    ? (renderTime - from.Time) / segmentDuration
                    : 1f;

                transform.position = Vector3.Lerp(from.Position, to.Position, t);
                return;
            }
        }

        // When renderTime is before the oldest snapshot (insufficient buffer at game start)
        transform.position = _snapshots[0].Position;
    }
}
