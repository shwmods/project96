using Project96.Track;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Project96.Vehicle
{
    /// <summary>
    /// Simple, self-contained 90s arcade car controller built on a single Rigidbody + BoxCollider.
    /// Reads keyboard (WASD / Arrow keys, Space to drift, R to reset) and gamepad input via
    /// Unity's Input System, adapts grip/drag to <see cref="TrackSurface"/>, and hugs banked turns.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class BasicArcadeCarController : MonoBehaviour
    {
        [Header("Track Integration")]
        [SerializeField] private OvalTrackSpline trackSpline;
        [SerializeField] private bool snapToStartGridOnStart = true;
        [SerializeField, Min(0)] private int startGridSlot = 0;

        [Header("Speed & Acceleration")]
        [SerializeField, Min(5f)] private float maxForwardSpeed = 110f;
        [SerializeField, Min(2f)] private float maxReverseSpeed = 24f;
        [SerializeField, Min(1f)] private float acceleration = 36f;
        [SerializeField, Min(1f)] private float brakeDeceleration = 65f;
        [SerializeField, Min(0f)] private float coastDeceleration = 10f;

        [Header("Steering & Grip")]
        [SerializeField, Min(10f)] private float steerSpeedDegrees = 120f;
        [SerializeField, Min(1f)] private float lateralGrip = 95f;
        [SerializeField, Min(1f)] private float driftLateralGrip = 26f;
        [SerializeField, Min(0.5f)] private float minSpeedForFullSteer = 12f;

        [Header("Ground & Banking Alignment")]
        [SerializeField, Min(0.2f)] private float groundCheckOriginHeight = 0.9f;
        [SerializeField, Min(0.5f)] private float groundCheckDistance = 2.2f;
        [SerializeField, Min(1f)] private float normalAlignSpeed = 10f;
        [SerializeField, Min(0f)] private float downforce = 24f;

        private Rigidbody rb;
        private BoxCollider boxCollider;
        private PhysicsMaterial frictionlessMaterial;
        private readonly RaycastHit[] rayHits = new RaycastHit[8];

        private float throttleInput;
        private float steerInput;
        private bool driftInput;
        private bool resetRequested;

        private bool isGrounded;
        private Vector3 groundNormal = Vector3.up;
        private TrackSurfaceType currentSurface = TrackSurfaceType.Asphalt;
        private float currentSurfaceGrip = 1f;
        private float currentSurfaceDrag = 0f;

        public float CurrentSpeedMetersPerSec { get; private set; }
        public float CurrentSpeedMph => Mathf.Abs(CurrentSpeedMetersPerSec) * 2.23694f;
        public float CurrentSpeedKph => Mathf.Abs(CurrentSpeedMetersPerSec) * 3.6f;
        public float ThrottleInput => throttleInput;
        public float SteerInput => steerInput;
        public bool IsDrifting => driftInput && isGrounded && Mathf.Abs(CurrentSpeedMetersPerSec) > 8f;
        public bool IsGrounded => isGrounded;
        public TrackSurfaceType CurrentSurface => currentSurface;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = 1200f;
            rb.useGravity = true;
            rb.isKinematic = false;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 3.0f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            // Remove PhysX collider friction so it never fights our arcade throttle/grip model
            boxCollider = GetComponent<BoxCollider>();
            frictionlessMaterial = new PhysicsMaterial("CarFrictionless")
            {
                dynamicFriction = 0.1f,
                staticFriction = 0.1f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            boxCollider.sharedMaterial = frictionlessMaterial;
        }

        private void OnDestroy()
        {
            if (frictionlessMaterial != null)
            {
                Destroy(frictionlessMaterial);
                frictionlessMaterial = null;
            }
        }

        private void Start()
        {
            if (trackSpline == null)
            {
                trackSpline = FindFirstObjectByType<OvalTrackSpline>();
            }

            if (snapToStartGridOnStart && trackSpline != null)
            {
                SnapToGridSlot(startGridSlot);
            }
        }

        private void Update()
        {
            ReadInput();

            if (resetRequested)
            {
                resetRequested = false;
                ResetToTrack();
            }
        }

        private void FixedUpdate()
        {
            UpdateGroundState();
            ApplyDrivingPhysics(Time.fixedDeltaTime);
        }

        public void SnapToGridSlot(int slotIndex)
        {
            if (trackSpline == null)
            {
                return;
            }

            Pose pose = trackSpline.GetStartGridPose(slotIndex, 0.25f);
            Teleport(pose.position, pose.rotation);
        }

        public void ResetToTrack()
        {
            if (trackSpline == null)
            {
                Teleport(transform.position + Vector3.up * 1.5f, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
                return;
            }

            TrackProjection proj = trackSpline.ProjectPoint(transform.position);
            Vector3 targetPos = proj.Sample.Position + proj.Sample.Up * 0.35f;
            Quaternion targetRot = Quaternion.LookRotation(proj.Sample.Forward, proj.Sample.Up);
            Teleport(targetPos, targetRot);
        }

        private void Teleport(Vector3 pos, Quaternion rot)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = pos;
            rb.rotation = rot;
            transform.SetPositionAndRotation(pos, rot);
        }

        private void ReadInput()
        {
            float throttle = 0f;
            float steer = 0f;
            bool drift = false;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
                drift |= kb.spaceKey.isPressed;

                if (kb.rKey.wasPressedThisFrame)
                {
                    resetRequested = true;
                }
            }

            Gamepad gp = Gamepad.current;
            if (gp != null)
            {
                if (Mathf.Abs(throttle) < 0.01f)
                {
                    float gpThrottle = gp.rightTrigger.ReadValue() - gp.leftTrigger.ReadValue();
                    if (Mathf.Abs(gpThrottle) > 0.15f) throttle = gpThrottle;
                }

                if (Mathf.Abs(steer) < 0.01f)
                {
                    float gpSteer = gp.leftStick.x.ReadValue();
                    if (Mathf.Abs(gpSteer) > 0.12f) steer = gpSteer;
                }

                drift |= gp.buttonSouth.isPressed;
                if (gp.selectButton.wasPressedThisFrame)
                {
                    resetRequested = true;
                }
            }

            throttleInput = Mathf.Clamp(throttle, -1f, 1f);

            // Smooth steering ramp so keyboard taps make fine adjustments instead of jerking into walls
            float targetSteer = Mathf.Clamp(steer, -1f, 1f);
            float rampRate = Mathf.Abs(targetSteer) > 0.01f ? 5.5f : 9.0f;
            steerInput = Mathf.MoveTowards(steerInput, targetSteer, rampRate * Time.deltaTime);

            driftInput = drift;
        }

        private void UpdateGroundState()
        {
            Vector3 origin = transform.position + transform.up * groundCheckOriginHeight;
            int hitCount = Physics.RaycastNonAlloc(
                origin,
                -transform.up,
                rayHits,
                groundCheckDistance,
                ~0,
                QueryTriggerInteraction.Ignore
            );

            bool foundGround = false;
            float bestDist = float.PositiveInfinity;
            RaycastHit bestHit = default;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = rayHits[i].collider;
                if (col == null || col.transform.root == transform.root)
                {
                    continue;
                }

                if (rayHits[i].distance < bestDist)
                {
                    bestDist = rayHits[i].distance;
                    bestHit = rayHits[i];
                    foundGround = true;
                }
            }

            isGrounded = foundGround;
            if (foundGround)
            {
                groundNormal = bestHit.normal;
                TrackSurface surface = bestHit.collider.GetComponent<TrackSurface>();
                if (surface != null)
                {
                    currentSurface = surface.SurfaceType;
                    currentSurfaceGrip = surface.GripMultiplier;
                    currentSurfaceDrag = surface.RollingDrag;
                }
                else
                {
                    currentSurface = TrackSurfaceType.Asphalt;
                    currentSurfaceGrip = 1f;
                    currentSurfaceDrag = 0f;
                }
            }
            else
            {
                groundNormal = Vector3.up;
                currentSurfaceGrip = 0.25f;
                currentSurfaceDrag = 0f;
            }
        }

        private void ApplyDrivingPhysics(float dt)
        {
            Vector3 vel = rb.linearVelocity;
            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;

            float forwardSpeed = Vector3.Dot(vel, fwd);
            float lateralSpeed = Vector3.Dot(vel, right);
            float verticalSpeed = Vector3.Dot(vel, up);

            CurrentSpeedMetersPerSec = forwardSpeed;

            if (isGrounded)
            {
                // 1. Steering yaw scaled smoothly by speed (full turning authority)
                float absSpeed = Mathf.Abs(forwardSpeed);
                if (absSpeed > 0.35f && Mathf.Abs(steerInput) > 0.01f)
                {
                    float speedFactor = Mathf.Clamp01(absSpeed / minSpeedForFullSteer);
                    float reverseSign = forwardSpeed >= -0.1f ? 1f : -1f;
                    float driftBonus = driftInput ? 1.18f : 1f;

                    float yawDelta = steerInput * steerSpeedDegrees * speedFactor * driftBonus * reverseSign * dt;
                    Quaternion yawRot = Quaternion.AngleAxis(yawDelta, groundNormal);
                    fwd = (yawRot * fwd).normalized;
                }

                // 2. Smoothly align ONLY the up-axis to the banked surface normal so yaw steering is never damped
                rb.angularVelocity = Vector3.zero;
                Vector3 smoothedUp = Vector3.Slerp(up, groundNormal, 1f - Mathf.Exp(-normalAlignSpeed * dt)).normalized;
                Vector3 projectedFwd = Vector3.ProjectOnPlane(fwd, smoothedUp);
                if (projectedFwd.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(projectedFwd.normalized, smoothedUp);
                    rb.MoveRotation(targetRot);
                    fwd = targetRot * Vector3.forward;
                    right = targetRot * Vector3.right;
                    up = targetRot * Vector3.up;
                }

                // 3. Forward acceleration, braking, reverse, and surface rolling resistance
                float surfaceSpeedCap = currentSurface == TrackSurfaceType.Grass
                    ? maxForwardSpeed * 0.58f
                    : maxForwardSpeed;

                if (throttleInput > 0.01f)
                {
                    if (forwardSpeed < 0f)
                    {
                        forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, brakeDeceleration * dt);
                    }
                    else
                    {
                        float accelCurve = Mathf.Lerp(1.15f, 0.45f, Mathf.Clamp01(forwardSpeed / surfaceSpeedCap));
                        forwardSpeed += throttleInput * acceleration * accelCurve * dt;
                    }
                }
                else if (throttleInput < -0.01f)
                {
                    if (forwardSpeed > 0.5f)
                    {
                        forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, brakeDeceleration * dt);
                    }
                    else
                    {
                        forwardSpeed += throttleInput * acceleration * 0.65f * dt;
                    }
                }
                else
                {
                    forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, coastDeceleration * dt);
                }

                // Off-track / kerb rolling drag
                if (currentSurfaceDrag > 0.01f)
                {
                    forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, currentSurfaceDrag * 12f * dt);
                }

                forwardSpeed = Mathf.Clamp(forwardSpeed, -maxReverseSpeed, surfaceSpeedCap);

                // 4. Arcade lateral tire grip (looser while drifting)
                float activeGrip = (driftInput ? driftLateralGrip : lateralGrip) * Mathf.Max(0.25f, currentSurfaceGrip);
                lateralSpeed = Mathf.MoveTowards(lateralSpeed, 0f, activeGrip * dt);

                // Keep vertical velocity gently settled without slamming the collider into the mesh
                verticalSpeed = Mathf.Min(verticalSpeed, 0f);

                if (Mathf.Abs(throttleInput) > 0.01f || Mathf.Abs(steerInput) > 0.01f)
                {
                    rb.WakeUp();
                }

                rb.linearVelocity = fwd * forwardSpeed + right * lateralSpeed + up * verticalSpeed;
                if (downforce > 0f && Mathf.Abs(forwardSpeed) > 1f)
                {
                    rb.AddForce(-groundNormal * downforce, ForceMode.Acceleration);
                }
            }
            else
            {
                // Mild air upright stabilization if the car catches air over a kerb
                Vector3 levelFwd = Vector3.ProjectOnPlane(fwd, Vector3.up);
                if (levelFwd.sqrMagnitude > 0.001f)
                {
                    Quaternion upright = Quaternion.LookRotation(levelFwd.normalized, Vector3.up);
                    rb.MoveRotation(Quaternion.Slerp(rb.rotation, upright, 2.5f * dt));
                }
            }
        }
    }
}
