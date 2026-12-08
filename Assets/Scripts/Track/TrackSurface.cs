using UnityEngine;

namespace Project96.Track
{
    /// <summary>
    /// Identifies the physical driving surface of a track collider so vehicle
    /// controllers can adjust grip, rolling resistance, audio, and particle effects.
    /// </summary>
    public enum TrackSurfaceType
    {
        Asphalt = 0,
        Kerb = 1,
        Apron = 2,
        Grass = 3,
        Wall = 4
    }

    /// <summary>
    /// Attached to generated track colliders to provide surface metadata for vehicle physics.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrackSurface : MonoBehaviour
    {
        [SerializeField] private TrackSurfaceType surfaceType = TrackSurfaceType.Asphalt;
        [SerializeField, Range(0.1f, 2f)] private float gripMultiplier = 1f;
        [SerializeField, Range(0f, 5f)] private float rollingDrag = 0f;

        public TrackSurfaceType SurfaceType => surfaceType;
        public float GripMultiplier => gripMultiplier;
        public float RollingDrag => rollingDrag;

        public void Configure(TrackSurfaceType type, float grip, float drag)
        {
            surfaceType = type;
            gripMultiplier = grip;
            rollingDrag = drag;
        }
    }
}
