using UnityEngine;
using UnityEngine.InputSystem;

namespace Project96.Track
{
    /// <summary>
    /// Lightweight Play-Mode camera preview for inspecting the oval track environment.
    /// Uses Unity's Input System (keys 1-5 to switch angles). Disable or remove once
    /// your player vehicle camera is attached.
    /// </summary>
    public sealed class TrackCameraPreview : MonoBehaviour
    {
        public enum PreviewMode
        {
            BroadcastOverview = 0,
            StartGrid = 1,
            Turn1Banking = 2,
            TrackFlyAround = 3,
            AerialOrbit = 4
        }

        [SerializeField] private OvalTrackSpline trackSpline;
        [SerializeField] private PreviewMode activeMode = PreviewMode.BroadcastOverview;
        [SerializeField, Min(1f)] private float flySpeedMetersPerSec = 55f;
        [SerializeField, Min(1f)] private float orbitDegreesPerSec = 8f;
        [SerializeField] private bool showControlsHint = true;

        private float flyDistance;
        private float orbitAngle;

        private void Start()
        {
            if (trackSpline == null)
            {
                trackSpline = FindFirstObjectByType<OvalTrackSpline>();
            }
            ApplyCameraPose(snap: true);
        }

        private void Update()
        {
            if (trackSpline == null)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) SetMode(PreviewMode.BroadcastOverview);
                else if (kb.digit2Key.wasPressedThisFrame) SetMode(PreviewMode.StartGrid);
                else if (kb.digit3Key.wasPressedThisFrame) SetMode(PreviewMode.Turn1Banking);
                else if (kb.digit4Key.wasPressedThisFrame) SetMode(PreviewMode.TrackFlyAround);
                else if (kb.digit5Key.wasPressedThisFrame) SetMode(PreviewMode.AerialOrbit);
            }

            ApplyCameraPose(snap: false);
        }

        public void SetMode(PreviewMode mode)
        {
            activeMode = mode;
            if (mode == PreviewMode.TrackFlyAround)
            {
                flyDistance = trackSpline != null ? trackSpline.TotalLength - 24f : 0f;
            }
            ApplyCameraPose(snap: true);
        }

        private void ApplyCameraPose(bool snap)
        {
            if (trackSpline == null)
            {
                return;
            }

            Vector3 targetPos;
            Quaternion targetRot;

            switch (activeMode)
            {
                case PreviewMode.StartGrid:
                {
                    Pose pole = trackSpline.GetStartGridPose(0, 2.2f);
                    TrackSample lookSample = trackSpline.EvaluateDistance(20f);
                    targetPos = pole.position - (pole.rotation * Vector3.forward) * 14f + Vector3.up * 2.2f;
                    targetRot = Quaternion.LookRotation((lookSample.Position + Vector3.up * 2.5f) - targetPos, Vector3.up);
                    break;
                }
                case PreviewMode.Turn1Banking:
                {
                    float apexDist = trackSpline.StraightLength * 0.5f + trackSpline.TurnArcLength * 0.35f;
                    TrackSample apex = trackSpline.EvaluateDistance(apexDist);
                    TrackSample ahead = trackSpline.EvaluateDistance(apexDist + 35f);
                    targetPos = apex.Position - apex.Right * (trackSpline.TrackWidth * 0.65f) + Vector3.up * 6.5f;
                    targetRot = Quaternion.LookRotation((ahead.Position + Vector3.up * 1.5f) - targetPos, Vector3.up);
                    break;
                }
                case PreviewMode.TrackFlyAround:
                {
                    flyDistance = Mathf.Repeat(flyDistance + flySpeedMetersPerSec * Time.deltaTime, trackSpline.TotalLength);
                    TrackSample curr = trackSpline.EvaluateDistance(flyDistance);
                    TrackSample look = trackSpline.EvaluateDistance(flyDistance + 24f);
                    targetPos = curr.Position + curr.Up * 3.2f;
                    Vector3 upBlend = Vector3.Slerp(Vector3.up, curr.Up, 0.55f);
                    targetRot = Quaternion.LookRotation((look.Position + look.Up * 1.4f) - targetPos, upBlend);
                    break;
                }
                case PreviewMode.AerialOrbit:
                {
                    orbitAngle = Mathf.Repeat(orbitAngle + orbitDegreesPerSec * Time.deltaTime, 360f);
                    float rad = orbitAngle * Mathf.Deg2Rad;
                    float radius = trackSpline.TurnRadius + trackSpline.StraightLength * 0.65f;
                    targetPos = trackSpline.transform.position + new Vector3(Mathf.Cos(rad) * radius, 85f, Mathf.Sin(rad) * radius);
                    targetRot = Quaternion.LookRotation(trackSpline.transform.position - targetPos, Vector3.up);
                    break;
                }
                default: // BroadcastOverview
                {
                    float x = trackSpline.TurnRadius + trackSpline.TrackWidth + 28f;
                    targetPos = trackSpline.transform.position + new Vector3(x, 34f, -68f);
                    Vector3 focus = trackSpline.transform.position + new Vector3(trackSpline.TurnRadius * 0.35f, 2f, 22f);
                    targetRot = Quaternion.LookRotation(focus - targetPos, Vector3.up);
                    break;
                }
            }

            if (snap || activeMode == PreviewMode.TrackFlyAround || activeMode == PreviewMode.AerialOrbit)
            {
                transform.SetPositionAndRotation(targetPos, targetRot);
            }
            else
            {
                float t = 1f - Mathf.Exp(-6f * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, targetPos, t);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, t);
            }
        }

        private void OnGUI()
        {
            if (!showControlsHint)
            {
                return;
            }

            GUI.Box(new Rect(14f, 14f, 340f, 52f),
                $"PROJECT 96 OVAL TRACK  |  Cam: {activeMode}\n" +
                "[1] Overview  [2] Grid  [3] Turn 1  [4] Fly Lap  [5] Orbit");
        }
    }
}
