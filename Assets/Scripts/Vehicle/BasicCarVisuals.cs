using UnityEngine;

namespace Project96.Vehicle
{
    /// <summary>
    /// Generates an extremely basic low-poly 90s stock/arcade racer visual under the car
    /// (chassis, stripe, cabin, rear wing, and 4 animated wheels). Easy to remove and swap
    /// with your own 3D vehicle model later.
    /// </summary>
    [ExecuteAlways]
    public sealed class BasicCarVisuals : MonoBehaviour
    {
        private const string VisualRootName = "__CarVisuals";

        [Header("Materials")]
        [SerializeField] private Material bodyMaterial;
        [SerializeField] private Material accentMaterial;
        [SerializeField] private Material glassMaterial;
        [SerializeField] private Material tireMaterial;

        [Header("Wheel & Body Animation")]
        [SerializeField] private float maxFrontSteerAngle = 28f;
        [SerializeField] private float wheelRadius = 0.38f;
        [SerializeField] private float maxBodyRollDegrees = 4.5f;

        private BasicArcadeCarController controller;
        private Transform bodyPivot;
        private Transform frontLeftSteer;
        private Transform frontRightSteer;
        private readonly Transform[] wheelMeshes = new Transform[4];
        private float wheelSpinAngle;
        private bool rebuildQueued;

        private void Awake()
        {
            controller = GetComponent<BasicArcadeCarController>();
            if (Application.isPlaying)
            {
                EnsureVisuals();
            }
        }

        private void OnEnable()
        {
            controller = GetComponent<BasicArcadeCarController>();
            if (Application.isPlaying)
            {
                EnsureVisuals();
            }
            else
            {
                QueueEditorRebuild();
            }
        }

        private void OnValidate()
        {
            if (!isActiveAndEnabled || Application.isPlaying)
            {
                return;
            }
            QueueEditorRebuild();
        }

        private void Update()
        {
            if (!Application.isPlaying || controller == null)
            {
                return;
            }

            if (bodyPivot == null)
            {
                CacheVisualReferences();
                if (bodyPivot == null)
                {
                    return;
                }
            }

            // Front wheel steering
            float steerAngle = controller.SteerInput * maxFrontSteerAngle;
            Quaternion steerRot = Quaternion.Euler(0f, steerAngle, 0f);
            if (frontLeftSteer != null) frontLeftSteer.localRotation = steerRot;
            if (frontRightSteer != null) frontRightSteer.localRotation = steerRot;

            // Wheel rolling spin
            float distMoved = controller.CurrentSpeedMetersPerSec * Time.deltaTime;
            float deltaDeg = (distMoved / Mathf.Max(0.1f, wheelRadius)) * Mathf.Rad2Deg;
            wheelSpinAngle = Mathf.Repeat(wheelSpinAngle + deltaDeg, 360f);
            Quaternion spinRot = Quaternion.Euler(wheelSpinAngle, 0f, 90f);

            for (int i = 0; i < wheelMeshes.Length; i++)
            {
                if (wheelMeshes[i] != null)
                {
                    wheelMeshes[i].localRotation = spinRot;
                }
            }

            // Subtle 90s arcade body roll into turns
            float speedFactor = Mathf.Clamp01(Mathf.Abs(controller.CurrentSpeedMetersPerSec) / 25f);
            float targetRoll = controller.SteerInput * maxBodyRollDegrees * speedFactor;
            Quaternion targetBodyRot = Quaternion.Euler(0f, 0f, targetRoll);
            bodyPivot.localRotation = Quaternion.Slerp(bodyPivot.localRotation, targetBodyRot, 1f - Mathf.Exp(-10f * Time.deltaTime));
        }

        private void QueueEditorRebuild()
        {
#if UNITY_EDITOR
            if (rebuildQueued)
            {
                return;
            }
            rebuildQueued = true;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                rebuildQueued = false;
                if (this == null || !isActiveAndEnabled || Application.isPlaying)
                {
                    return;
                }
                RebuildVisuals();
            };
#endif
        }

        private void EnsureVisuals()
        {
            if (transform.Find(VisualRootName) == null)
            {
                RebuildVisuals();
            }
            else
            {
                CacheVisualReferences();
            }
        }

        [ContextMenu("Rebuild Car Visuals")]
        public void RebuildVisuals()
        {
            Transform existing = transform.Find(VisualRootName);
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            GameObject root = new GameObject(VisualRootName);
            root.transform.SetParent(transform, false);

            GameObject bodyObj = new GameObject("BodyPivot");
            bodyObj.transform.SetParent(root.transform, false);
            bodyPivot = bodyObj.transform;

            Material bodyMat = GetMaterial(bodyMaterial, new Color(0.88f, 0.12f, 0.14f));
            Material accentMat = GetMaterial(accentMaterial, new Color(0.98f, 0.82f, 0.12f));
            Material glassMat = GetMaterial(glassMaterial, new Color(0.10f, 0.16f, 0.28f));
            Material tireMat = GetMaterial(tireMaterial, new Color(0.12f, 0.12f, 0.13f));

            // Lower chassis body
            CreateBox(bodyPivot, "Chassis", new Vector3(0f, 0.56f, 0f), new Vector3(1.94f, 0.54f, 4.35f), bodyMat);
            // Sloped front nose
            CreateBox(bodyPivot, "FrontSplitter", new Vector3(0f, 0.34f, 2.08f), new Vector3(1.98f, 0.16f, 0.36f), accentMat);
            // Center racing stripe
            CreateBox(bodyPivot, "RacingStripe", new Vector3(0f, 0.84f, 0.25f), new Vector3(0.46f, 0.03f, 3.8f), accentMat);
            // Cabin & windshield block
            CreateBox(bodyPivot, "CabinGlass", new Vector3(0f, 1.04f, -0.22f), new Vector3(1.48f, 0.46f, 1.85f), glassMat);
            CreateBox(bodyPivot, "CabinRoof", new Vector3(0f, 1.28f, -0.28f), new Vector3(1.40f, 0.08f, 1.45f), bodyMat);
            // 90s Rear Wing / Spoiler
            CreateBox(bodyPivot, "Wing_Blade", new Vector3(0f, 1.20f, -1.96f), new Vector3(1.92f, 0.09f, 0.42f), accentMat);
            CreateBox(bodyPivot, "Wing_StrutL", new Vector3(-0.68f, 0.98f, -1.94f), new Vector3(0.10f, 0.38f, 0.28f), bodyMat);
            CreateBox(bodyPivot, "Wing_StrutR", new Vector3(0.68f, 0.98f, -1.94f), new Vector3(0.10f, 0.38f, 0.28f), bodyMat);
            // Headlights & taillights
            CreateBox(bodyPivot, "Headlight_L", new Vector3(-0.66f, 0.58f, 2.18f), new Vector3(0.36f, 0.16f, 0.05f), accentMat);
            CreateBox(bodyPivot, "Headlight_R", new Vector3(0.66f, 0.58f, 2.18f), new Vector3(0.36f, 0.16f, 0.05f), accentMat);

            // 4 Wheels (front pair has steering pivots)
            frontLeftSteer = CreateWheel(root.transform, "Wheel_FL", new Vector3(-0.98f, wheelRadius, 1.38f), tireMat, out wheelMeshes[0]);
            frontRightSteer = CreateWheel(root.transform, "Wheel_FR", new Vector3(0.98f, wheelRadius, 1.38f), tireMat, out wheelMeshes[1]);
            CreateWheel(root.transform, "Wheel_RL", new Vector3(-0.98f, wheelRadius, -1.36f), tireMat, out wheelMeshes[2]);
            CreateWheel(root.transform, "Wheel_RR", new Vector3(0.98f, wheelRadius, -1.36f), tireMat, out wheelMeshes[3]);
        }

        private void CacheVisualReferences()
        {
            Transform root = transform.Find(VisualRootName);
            if (root == null)
            {
                return;
            }

            bodyPivot = root.Find("BodyPivot");
            frontLeftSteer = root.Find("Wheel_FL");
            frontRightSteer = root.Find("Wheel_FR");
            Transform rl = root.Find("Wheel_RL");
            Transform rr = root.Find("Wheel_RR");

            wheelMeshes[0] = frontLeftSteer != null ? frontLeftSteer.Find("Tire") : null;
            wheelMeshes[1] = frontRightSteer != null ? frontRightSteer.Find("Tire") : null;
            wheelMeshes[2] = rl != null ? rl.Find("Tire") : null;
            wheelMeshes[3] = rr != null ? rr.Find("Tire") : null;
        }

        private Transform CreateWheel(Transform parent, string name, Vector3 localPos, Material tireMat, out Transform tireMeshTransform)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = localPos;

            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = "Tire";
            cyl.transform.SetParent(pivot.transform, false);
            cyl.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            cyl.transform.localScale = new Vector3(wheelRadius * 2f, 0.18f, wheelRadius * 2f);

            RemoveCollider(cyl);
            MeshRenderer mr = cyl.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = tireMat;

            tireMeshTransform = cyl.transform;
            return pivot.transform;
        }

        private void CreateBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;

            RemoveCollider(go);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
        }

        private static void RemoveCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
        }

        private static Material GetMaterial(Material assigned, Color fallbackColor)
        {
            if (assigned != null)
            {
                return assigned;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material m = new Material(shader) { color = fallbackColor };
            m.SetColor("_BaseColor", fallbackColor);
            return m;
        }
    }
}
