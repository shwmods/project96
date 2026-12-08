using Project96.Track;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Project96.Vehicle
{
    /// <summary>
    /// Simple 90s arcade chase/hood camera for <see cref="BasicArcadeCarController"/>,
    /// paired with a minimal Play-Mode speed & lap HUD.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CarFollowCamera : MonoBehaviour
    {
        public enum CameraView
        {
            Chase = 0,
            Hood = 1
        }

        [Header("Target References")]
        [SerializeField] private BasicArcadeCarController targetCar;
        [SerializeField] private TrackCheckpointSystem checkpointSystem;

        [Header("Chase Camera")]
        [SerializeField] private CameraView activeView = CameraView.Chase;
        [SerializeField] private Vector3 chaseOffset = new Vector3(0f, 3.1f, -8.2f);
        [SerializeField] private Vector3 lookAheadOffset = new Vector3(0f, 1.35f, 6.0f);
        [SerializeField] private Vector3 hoodOffset = new Vector3(0f, 1.35f, 0.55f);
        [SerializeField, Min(1f)] private float positionFollowSpeed = 12f;
        [SerializeField, Min(1f)] private float rotationFollowSpeed = 12f;

        [Header("Speed FOV")]
        [SerializeField] private float baseFov = 60f;
        [SerializeField] private float maxSpeedFov = 75f;
        [SerializeField] private float fovMaxSpeedMps = 110f;

        [Header("HUD")]
        [SerializeField] private bool showHud = true;

        private Camera cam;

        private void Awake()
        {
            cam = GetComponent<Camera>();
        }

        private void Start()
        {
            if (targetCar == null)
            {
                targetCar = FindFirstObjectByType<BasicArcadeCarController>();
            }
            if (checkpointSystem == null)
            {
                checkpointSystem = FindFirstObjectByType<TrackCheckpointSystem>();
            }

            SnapToTarget();
        }

        private void Update()
        {
            bool togglePressed = false;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.cKey.wasPressedThisFrame)
            {
                togglePressed = true;
            }

            Gamepad gp = Gamepad.current;
            if (gp != null && gp.buttonNorth.wasPressedThisFrame)
            {
                togglePressed = true;
            }

            if (togglePressed)
            {
                activeView = activeView == CameraView.Chase ? CameraView.Hood : CameraView.Chase;
                SnapToTarget();
            }
        }

        private void LateUpdate()
        {
            if (targetCar == null)
            {
                return;
            }

            Transform t = targetCar.transform;
            float dt = Time.deltaTime;

            if (activeView == CameraView.Hood)
            {
                Vector3 desiredPos = t.TransformPoint(hoodOffset);
                Vector3 lookTarget = t.TransformPoint(new Vector3(0f, 1.25f, 30f));
                Vector3 upDir = Vector3.Slerp(Vector3.up, t.up, 0.65f);
                transform.SetPositionAndRotation(desiredPos, Quaternion.LookRotation(lookTarget - desiredPos, upDir));
            }
            else
            {
                Vector3 desiredPos = t.TransformPoint(chaseOffset);
                Vector3 lookTarget = t.TransformPoint(lookAheadOffset);
                Vector3 upDir = Vector3.Slerp(Vector3.up, t.up, 0.35f);
                Quaternion desiredRot = Quaternion.LookRotation(lookTarget - desiredPos, upDir);

                transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-positionFollowSpeed * dt));
                transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, 1f - Mathf.Exp(-rotationFollowSpeed * dt));
            }

            if (cam != null)
            {
                float speedFrac = Mathf.Clamp01(Mathf.Abs(targetCar.CurrentSpeedMetersPerSec) / Mathf.Max(1f, fovMaxSpeedMps));
                float desiredFov = Mathf.Lerp(baseFov, maxSpeedFov, speedFrac);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, desiredFov, 1f - Mathf.Exp(-6f * dt));
            }
        }

        private void SnapToTarget()
        {
            if (targetCar == null)
            {
                return;
            }

            Transform t = targetCar.transform;
            if (activeView == CameraView.Hood)
            {
                Vector3 desiredPos = t.TransformPoint(hoodOffset);
                Vector3 lookTarget = t.TransformPoint(new Vector3(0f, 1.25f, 30f));
                transform.SetPositionAndRotation(desiredPos, Quaternion.LookRotation(lookTarget - desiredPos, t.up));
            }
            else
            {
                Vector3 desiredPos = t.TransformPoint(chaseOffset);
                Vector3 lookTarget = t.TransformPoint(lookAheadOffset);
                transform.SetPositionAndRotation(desiredPos, Quaternion.LookRotation(lookTarget - desiredPos, Vector3.up));
            }
        }

        private void OnGUI()
        {
            if (!showHud || targetCar == null)
            {
                return;
            }

            string lapText = "LAP: --";
            string timeText = "TIME: 00:00.00";
            string bestText = "BEST: --:--.--";

            if (checkpointSystem != null && checkpointSystem.TryGetProgress(targetCar.gameObject, out TrackCheckpointSystem.RacerProgress prog))
            {
                lapText = $"LAP: {prog.CurrentLap}";
                if (prog.CurrentLap > 0)
                {
                    timeText = $"TIME: {FormatTime(Time.time - prog.LapStartTime)}";
                }
                if (!float.IsPositiveInfinity(prog.BestLapTime))
                {
                    bestText = $"BEST: {FormatTime(prog.BestLapTime)}";
                }
            }

            string driftTag = targetCar.IsDrifting ? "  [DRIFT]" : "";
            string surfaceLabel = targetCar.IsGrounded ? targetCar.CurrentSurface.ToString() : "Air";
            GUI.Box(
                new Rect(14f, 14f, 355f, 84f),
                $"PROJECT 96  |  {targetCar.CurrentSpeedMph:000} MPH ({targetCar.CurrentSpeedKph:000} KPH){driftTag}\n" +
                $"{lapText}   |   {timeText}   |   {bestText}\n" +
                $"Surface: {surfaceLabel}   |   Cam: {activeView}\n" +
                "WASD / Arrows: Drive   Space: Drift   R: Reset   C: Cam"
            );
        }

        private static string FormatTime(float seconds)
        {
            if (seconds < 0f) seconds = 0f;
            int mins = Mathf.FloorToInt(seconds / 60f);
            float secs = seconds - mins * 60f;
            return $"{mins:00}:{secs:00.00}";
        }
    }
}
