using UnityEngine;

namespace Project96.Track
{
    /// <summary>
    /// Sample point along the oval track centerline, including banking orientation.
    /// </summary>
    public struct TrackSample
    {
        public float Distance;
        public float NormalizedT;
        public Vector3 Position;
        public Vector3 Forward;
        public Vector3 Up;
        public Vector3 Right;
        public float BankAngleDegrees;
        public float Curvature;
    }

    /// <summary>
    /// Result of projecting an arbitrary world-space position onto the oval centerline.
    /// </summary>
    public struct TrackProjection
    {
        public TrackSample Sample;
        public float LateralOffset;
        public float SignedDistanceFromEdge;
        public TrackSurfaceType EstimatedSurface;
    }

    /// <summary>
    /// Parametric closed-loop oval speedway geometry with smooth progressive turn banking.
    /// Provides fast world-space evaluation, closest-point projection, and starting grid poses
    /// for player vehicles, AI racers, cameras, and track generation.
    /// </summary>
    public sealed class OvalTrackSpline : MonoBehaviour
    {
        [Header("Oval Dimensions (Meters)")]
        [SerializeField, Min(20f)] private float straightLength = 150f;
        [SerializeField, Min(20f)] private float turnRadius = 70f;
        [SerializeField, Min(6f)] private float trackWidth = 18f;
        [SerializeField, Min(0.5f)] private float kerbWidth = 1.6f;

        [Header("Turn Banking")]
        [SerializeField, Range(0f, 30f)] private float maxBankAngle = 12f;
        [SerializeField, Min(1f)] private float bankTransitionLength = 24f;
        [SerializeField] private float baseElevation = 0.04f;

        [Header("Starting Grid")]
        [SerializeField, Range(2, 24)] private int gridSlotCount = 8;
        [SerializeField, Min(4f)] private float gridRowSpacing = 8f;
        [SerializeField, Min(2f)] private float gridStartOffsetBehindLine = 10f;

        [Header("Editor Gizmos")]
        [SerializeField] private bool showGizmos = true;
        [SerializeField] private bool showGridGizmos = true;

        public float StraightLength => straightLength;
        public float TurnRadius => turnRadius;
        public float TrackWidth => trackWidth;
        public float KerbWidth => kerbWidth;
        public float MaxBankAngle => maxBankAngle;
        public float BankTransitionLength => bankTransitionLength;
        public float BaseElevation => baseElevation;
        public int GridSlotCount => gridSlotCount;

        public float TurnArcLength => Mathf.PI * turnRadius;
        public float TotalLength => 2f * straightLength + 2f * TurnArcLength;

        /// <summary>
        /// Evaluates a point along the oval in normalized loop coordinates t in [0, 1).
        /// t = 0 is the Start/Finish line at the midpoint of the front straight, heading +Z.
        /// </summary>
        public TrackSample Evaluate(float normalizedT)
        {
            float wrappedT = Mathf.Repeat(normalizedT, 1f);
            return EvaluateDistance(wrappedT * TotalLength);
        }

        /// <summary>
        /// Evaluates a point along the oval at distance meters from the Start/Finish line.
        /// </summary>
        public TrackSample EvaluateDistance(float distanceMeters)
        {
            float total = TotalLength;
            float s = Mathf.Repeat(distanceMeters, total);
            float halfStraight = straightLength * 0.5f;
            float turnLen = TurnArcLength;

            float s1 = halfStraight;                 // End of front straight (second half) -> North Turn start
            float s2 = s1 + turnLen;                 // End of North Turn -> Back straight start
            float s3 = s2 + straightLength;          // End of Back straight -> South Turn start
            float s4 = s3 + turnLen;                 // End of South Turn -> Front straight (first half)

            Vector3 localPos;
            Vector3 localForward;
            float curvature;

            if (s < s1)
            {
                // Front straight: z from 0 -> +halfStraight
                localPos = new Vector3(turnRadius, 0f, s);
                localForward = Vector3.forward;
                curvature = 0f;
            }
            else if (s < s2)
            {
                // North Turn (Turns 1 & 2): CCW 180 deg centered at (0, 0, +halfStraight)
                float arcS = s - s1;
                float theta = arcS / turnRadius;
                localPos = new Vector3(
                    turnRadius * Mathf.Cos(theta),
                    0f,
                    halfStraight + turnRadius * Mathf.Sin(theta)
                );
                localForward = new Vector3(-Mathf.Sin(theta), 0f, Mathf.Cos(theta));
                curvature = 1f / turnRadius;
            }
            else if (s < s3)
            {
                // Back straight: z from +halfStraight -> -halfStraight
                float straightS = s - s2;
                localPos = new Vector3(-turnRadius, 0f, halfStraight - straightS);
                localForward = Vector3.back;
                curvature = 0f;
            }
            else if (s < s4)
            {
                // South Turn (Turns 3 & 4): CCW 180 deg centered at (0, 0, -halfStraight)
                float arcS = s - s3;
                float theta = Mathf.PI + arcS / turnRadius;
                localPos = new Vector3(
                    turnRadius * Mathf.Cos(theta),
                    0f,
                    -halfStraight + turnRadius * Mathf.Sin(theta)
                );
                localForward = new Vector3(-Mathf.Sin(theta), 0f, Mathf.Cos(theta));
                curvature = 1f / turnRadius;
            }
            else
            {
                // Front straight (first half): z from -halfStraight -> 0
                float straightS = s - s4;
                localPos = new Vector3(turnRadius, 0f, -halfStraight + straightS);
                localForward = Vector3.forward;
                curvature = 0f;
            }

            localForward.Normalize();
            Vector3 flatRight = Vector3.Cross(Vector3.up, localForward).normalized;

            float bankFactor = ComputeBankFactor(s, s1, s2, s3, s4, total);
            float bankDeg = maxBankAngle * bankFactor;
            float bankRad = bankDeg * Mathf.Deg2Rad;

            // Pivot banking about the inner kerb outer edge so inner edge stays flush with the infield ground.
            float pivotHalfWidth = trackWidth * 0.5f + kerbWidth;
            localPos.y = baseElevation + Mathf.Sin(bankRad) * pivotHalfWidth;

            Vector3 localRight = (flatRight * Mathf.Cos(bankRad) + Vector3.up * Mathf.Sin(bankRad)).normalized;
            Vector3 localUp = (Vector3.up * Mathf.Cos(bankRad) - flatRight * Mathf.Sin(bankRad)).normalized;

            return new TrackSample
            {
                Distance = s,
                NormalizedT = s / total,
                Position = transform.TransformPoint(localPos),
                Forward = transform.TransformDirection(localForward).normalized,
                Up = transform.TransformDirection(localUp).normalized,
                Right = transform.TransformDirection(localRight).normalized,
                BankAngleDegrees = bankDeg,
                Curvature = curvature
            };
        }

        /// <summary>
        /// Projects an arbitrary world-space position onto the oval centerline.
        /// Exact analytic projection in the XZ plane for O(1) runtime cost.
        /// </summary>
        public TrackProjection ProjectPoint(Vector3 worldPosition)
        {
            Vector3 local = transform.InverseTransformPoint(worldPosition);
            float halfStraight = straightLength * 0.5f;
            float turnLen = TurnArcLength;
            float s1 = halfStraight;
            float s2 = s1 + turnLen;
            float s3 = s2 + straightLength;
            float s4 = s3 + turnLen;

            float s;
            if (local.z >= halfStraight)
            {
                // North Turn region
                float theta = Mathf.Atan2(local.z - halfStraight, local.x);
                if (theta < 0f) theta = theta > -Mathf.PI * 0.5f ? 0f : Mathf.PI;
                s = s1 + theta * turnRadius;
            }
            else if (local.z <= -halfStraight)
            {
                // South Turn region
                float theta = Mathf.Atan2(local.z + halfStraight, local.x);
                if (theta < 0f) theta += 2f * Mathf.PI;
                theta = Mathf.Clamp(theta, Mathf.PI, 2f * Mathf.PI);
                s = s3 + (theta - Mathf.PI) * turnRadius;
            }
            else if (local.x >= 0f)
            {
                // Front straight
                s = local.z >= 0f ? local.z : s4 + (local.z + halfStraight);
            }
            else
            {
                // Back straight
                s = s2 + (halfStraight - local.z);
            }

            TrackSample sample = EvaluateDistance(s);
            Vector3 delta = worldPosition - sample.Position;
            float lateral = Vector3.Dot(delta, sample.Right);
            float absLat = Mathf.Abs(lateral);
            float halfRoad = trackWidth * 0.5f;

            TrackSurfaceType surface;
            if (absLat <= halfRoad)
            {
                surface = TrackSurfaceType.Asphalt;
            }
            else if (absLat <= halfRoad + kerbWidth)
            {
                surface = TrackSurfaceType.Kerb;
            }
            else
            {
                surface = TrackSurfaceType.Grass;
            }

            return new TrackProjection
            {
                Sample = sample,
                LateralOffset = lateral,
                SignedDistanceFromEdge = absLat - halfRoad,
                EstimatedSurface = surface
            };
        }

        /// <summary>
        /// Returns a staggered 2-wide starting grid world pose behind the Start/Finish line.
        /// Slot 0 is Pole Position (front-left / inside), Slot 1 is front-right, etc.
        /// </summary>
        public Pose GetStartGridPose(int slotIndex, float heightOffset = 0.05f)
        {
            int clampedIndex = Mathf.Max(0, slotIndex);
            int row = clampedIndex / 2;
            int col = clampedIndex % 2;

            float stagger = col == 1 ? gridRowSpacing * 0.4f : 0f;
            float distBehind = gridStartOffsetBehindLine + row * gridRowSpacing + stagger;
            TrackSample sample = EvaluateDistance(TotalLength - distBehind);

            float laneOffset = trackWidth * 0.22f * (col == 0 ? -1f : 1f);
            Vector3 pos = sample.Position + sample.Right * laneOffset + sample.Up * heightOffset;
            Quaternion rot = Quaternion.LookRotation(sample.Forward, sample.Up);
            return new Pose(pos, rot);
        }

        private float ComputeBankFactor(float s, float s1, float s2, float s3, float s4, float total)
        {
            if (maxBankAngle <= 0.01f)
            {
                return 0f;
            }

            float halfTransition = Mathf.Min(bankTransitionLength * 0.5f, straightLength * 0.45f, TurnArcLength * 0.45f);
            if (halfTransition <= 0.01f)
            {
                return (s >= s1 && s <= s2) || (s >= s3 && s <= s4) ? 1f : 0f;
            }

            // Smooth ramp into and out of North Turn [s1, s2] and South Turn [s3, s4]
            float northBank = SmoothPulse(s, s1, s2, halfTransition, total);
            float southBank = SmoothPulse(s, s3, s4, halfTransition, total);
            return Mathf.Clamp01(Mathf.Max(northBank, southBank));
        }

        private static float SmoothPulse(float s, float start, float end, float halfTransition, float total)
        {
            float dStart = SignedWrappedDelta(s, start, total);
            float dEnd = SignedWrappedDelta(s, end, total);

            float enter = Mathf.SmoothStep(0f, 1f, (dStart + halfTransition) / (2f * halfTransition));
            float exit = 1f - Mathf.SmoothStep(0f, 1f, (dEnd + halfTransition) / (2f * halfTransition));
            return enter * exit;
        }

        private static float SignedWrappedDelta(float a, float b, float period)
        {
            float d = Mathf.Repeat(a - b + period * 0.5f, period) - period * 0.5f;
            return d;
        }

        private void OnValidate()
        {
            if (Application.isPlaying)
            {
                return;
            }

            OvalTrackGenerator generator = GetComponent<OvalTrackGenerator>();
            if (generator != null && generator.isActiveAndEnabled)
            {
                generator.QueueEditorRebuild();
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!showGizmos)
            {
                return;
            }

            const int samples = 120;
            float halfW = trackWidth * 0.5f;

            TrackSample prev = Evaluate(0f);
            for (int i = 1; i <= samples; i++)
            {
                TrackSample curr = Evaluate((float)i / samples);

                Gizmos.color = new Color(0.2f, 0.95f, 1f, 0.95f);
                Gizmos.DrawLine(prev.Position + prev.Up * 0.2f, curr.Position + curr.Up * 0.2f);

                Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.6f);
                Gizmos.DrawLine(
                    prev.Position - prev.Right * halfW + prev.Up * 0.15f,
                    curr.Position - curr.Right * halfW + curr.Up * 0.15f
                );
                Gizmos.DrawLine(
                    prev.Position + prev.Right * halfW + prev.Up * 0.15f,
                    curr.Position + curr.Right * halfW + curr.Up * 0.15f
                );

                if (i % 10 == 0)
                {
                    Gizmos.color = Color.green;
                    Gizmos.DrawRay(curr.Position, curr.Up * 3f);
                }

                prev = curr;
            }

            if (showGridGizmos)
            {
                Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.9f);
                for (int slot = 0; slot < gridSlotCount; slot++)
                {
                    Pose p = GetStartGridPose(slot, 0.4f);
                    Matrix4x4 prevMatrix = Gizmos.matrix;
                    Gizmos.matrix = Matrix4x4.TRS(p.position, p.rotation, new Vector3(2.1f, 0.8f, 4.4f));
                    Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
                    Gizmos.matrix = prevMatrix;
                }
            }
        }
    }
}
