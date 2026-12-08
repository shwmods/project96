using System.Collections.Generic;
using UnityEngine;

namespace Project96.Track
{
    /// <summary>
    /// Procedurally constructs a 90s arcade oval speedway environment from the sibling
    /// <see cref="OvalTrackSpline"/> parameters, including banked asphalt, kerbs, aprons,
    /// retaining walls with colliders, start/finish gantry, grandstands, billboards,
    /// corner chevrons, infield landmarks, ground terrain, and lap checkpoints.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(OvalTrackSpline))]
    public sealed class OvalTrackGenerator : MonoBehaviour
    {
        private const string GeneratedRootName = "__GeneratedOvalTrack";

        [Header("Mesh Tessellation")]
        [SerializeField, Range(16, 128)] private int segmentsPerTurn = 48;
        [SerializeField, Range(4, 64)] private int segmentsPerStraight = 20;

        [Header("Track Cross-Section (Meters)")]
        [SerializeField, Min(0.02f)] private float kerbHeight = 0.08f;
        [SerializeField, Min(0.5f)] private float innerApronWidth = 3.5f;
        [SerializeField, Min(0.5f)] private float outerApronWidth = 4.5f;
        [SerializeField, Min(0.6f)] private float wallHeight = 1.85f;
        [SerializeField, Min(0.3f)] private float wallThickness = 0.85f;
        [SerializeField, Min(1f)] private float asphaltTileLength = 12f;
        [SerializeField, Min(0.5f)] private float kerbTileLength = 4f;
        [SerializeField, Min(2f)] private float wallTileLength = 10f;

        [Header("Environment & Props")]
        [SerializeField] private bool generateProps = true;
        [SerializeField] private bool generateCheckpoints = true;
        [SerializeField, Range(2, 8)] private int checkpointCount = 4;
        [SerializeField, Min(200f)] private float groundSize = 1400f;
        [SerializeField] private bool generateHorizonHills = true;

        [Header("Materials")]
        [SerializeField] private Material asphaltMaterial;
        [SerializeField] private Material kerbMaterial;
        [SerializeField] private Material startFinishMaterial;
        [SerializeField] private Material grassMaterial;
        [SerializeField] private Material barrierWallMaterial;
        [SerializeField] private Material apronMaterial;
        [SerializeField] private Material gantryStructureMaterial;
        [SerializeField] private Material gantryBannerMaterial;
        [SerializeField] private Material chevronSignMaterial;
        [SerializeField] private Material grandstandMaterial;
        [SerializeField] private Material grandstandRoofMaterial;
        [SerializeField] private Material billboardMaterialA;
        [SerializeField] private Material billboardMaterialB;
        [SerializeField] private Material infieldTowerMaterial;

        private OvalTrackSpline spline;
        private TrackCheckpointSystem checkpointSystem;
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<Material> fallbackMaterials = new List<Material>();
        private bool rebuildQueued;

        public OvalTrackSpline Spline
        {
            get
            {
                if (spline == null)
                {
                    spline = GetComponent<OvalTrackSpline>();
                }
                return spline;
            }
        }

        public Transform GeneratedRoot => transform.Find(GeneratedRootName);

        private void Awake()
        {
            spline = GetComponent<OvalTrackSpline>();
            checkpointSystem = GetComponent<TrackCheckpointSystem>();

            if (Application.isPlaying && NeedsRebuild())
            {
                RebuildTrack();
            }
        }

        private void OnEnable()
        {
            spline = GetComponent<OvalTrackSpline>();
            checkpointSystem = GetComponent<TrackCheckpointSystem>();

            if (Application.isPlaying)
            {
                if (NeedsRebuild())
                {
                    RebuildTrack();
                }
            }
            else
            {
                QueueEditorRebuild();
            }
        }

        private void OnValidate()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            if (Application.isPlaying)
            {
                return;
            }

            QueueEditorRebuild();
        }

        private void OnDestroy()
        {
            ReleaseOwnedResources();
        }

        private bool NeedsRebuild()
        {
            Transform root = GeneratedRoot;
            if (root == null)
            {
                return true;
            }

            Transform asphalt = root.Find("Track_Asphalt");
            if (asphalt == null)
            {
                return true;
            }

            MeshFilter mf = asphalt.GetComponent<MeshFilter>();
            return mf == null || mf.sharedMesh == null;
        }

        internal void QueueEditorRebuild()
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
                RebuildTrack();
            };
#endif
        }

        /// <summary>
        /// Clears and regenerates the entire oval track, colliders, checkpoints, and 90s speedway props.
        /// </summary>
        [ContextMenu("Rebuild Oval Track")]
        public void RebuildTrack()
        {
            spline = GetComponent<OvalTrackSpline>();
            checkpointSystem = GetComponent<TrackCheckpointSystem>();
            if (spline == null)
            {
                return;
            }

            ClearExistingTrack();

            GameObject rootObj = new GameObject(GeneratedRootName);
            rootObj.transform.SetParent(transform, false);
            Transform root = rootObj.transform;

            // Sample ring points around the closed oval
            List<TrackSample> ring = SampleClosedOval();

            // 1. Driving surfaces & retaining walls
            BuildAsphaltMesh(root, ring);
            BuildStartFinishStrip(root);
            BuildStartGridMarkings(root);
            BuildKerbMesh(root, ring, isOuter: false);
            BuildKerbMesh(root, ring, isOuter: true);
            BuildApronMesh(root, ring, isOuter: false);
            BuildApronMesh(root, ring, isOuter: true);
            BuildBarrierWallMesh(root, ring, isOuter: false);
            BuildBarrierWallMesh(root, ring, isOuter: true);

            // 2. Ground turf & distant 90s horizon hills
            BuildGroundPlane(root);
            if (generateHorizonHills)
            {
                BuildHorizonHills(root);
            }

            // 3. 90s Speedway Props & Landmarks
            if (generateProps)
            {
                GameObject propsRoot = new GameObject("EnvironmentProps");
                propsRoot.transform.SetParent(root, false);

                BuildStartFinishGantry(propsRoot.transform);
                BuildGrandstands(propsRoot.transform);
                BuildInfieldStructures(propsRoot.transform);
                BuildCornerChevrons(propsRoot.transform);
                BuildTracksideBillboards(propsRoot.transform);
            }

            // 4. Checkpoints & Pole Spawn Point
            if (generateCheckpoints)
            {
                BuildCheckpoints(root);
            }
            BuildSpawnMarker(root);
        }

        private void ClearExistingTrack()
        {
            Transform existing = transform.Find(GeneratedRootName);
            if (existing != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(existing.gameObject);
                }
                else
                {
                    DestroyImmediate(existing.gameObject);
                }
            }

            ReleaseOwnedResources();
        }

        private void ReleaseOwnedResources()
        {
            for (int i = 0; i < ownedMeshes.Count; i++)
            {
                if (ownedMeshes[i] != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(ownedMeshes[i]);
                    }
                    else
                    {
                        DestroyImmediate(ownedMeshes[i]);
                    }
                }
            }
            ownedMeshes.Clear();

            for (int i = 0; i < fallbackMaterials.Count; i++)
            {
                if (fallbackMaterials[i] != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(fallbackMaterials[i]);
                    }
                    else
                    {
                        DestroyImmediate(fallbackMaterials[i]);
                    }
                }
            }
            fallbackMaterials.Clear();
        }

        private List<TrackSample> SampleClosedOval()
        {
            int totalSegments = 2 * segmentsPerStraight + 2 * segmentsPerTurn;
            float totalLength = spline.TotalLength;
            var samples = new List<TrackSample>(totalSegments + 1);

            for (int i = 0; i <= totalSegments; i++)
            {
                float dist = (i == totalSegments) ? totalLength : (totalLength * i / totalSegments);
                TrackSample sample = spline.EvaluateDistance(dist);
                sample.Distance = dist;
                samples.Add(sample);
            }

            return samples;
        }

        private void BuildAsphaltMesh(Transform parent, List<TrackSample> ring)
        {
            float halfW = spline.TrackWidth * 0.5f;
            int count = ring.Count;
            var verts = new Vector3[count * 2];
            var norms = new Vector3[count * 2];
            var uvs = new Vector2[count * 2];
            var tris = new int[(count - 1) * 6];

            for (int i = 0; i < count; i++)
            {
                TrackSample s = ring[i];
                Vector3 localPos = transform.InverseTransformPoint(s.Position);
                Vector3 localRight = transform.InverseTransformDirection(s.Right).normalized;
                Vector3 localUp = transform.InverseTransformDirection(s.Up).normalized;

                float vCoord = s.Distance / asphaltTileLength;
                verts[i * 2] = localPos - localRight * halfW;
                verts[i * 2 + 1] = localPos + localRight * halfW;
                norms[i * 2] = localUp;
                norms[i * 2 + 1] = localUp;
                uvs[i * 2] = new Vector2(0f, vCoord);
                uvs[i * 2 + 1] = new Vector2(1f, vCoord);
            }

            for (int i = 0; i < count - 1; i++)
            {
                int v00 = i * 2;
                int v01 = v00 + 1;
                int v10 = (i + 1) * 2;
                int v11 = v10 + 1;

                int t = i * 6;
                tris[t] = v00;
                tris[t + 1] = v10;
                tris[t + 2] = v11;
                tris[t + 3] = v00;
                tris[t + 4] = v11;
                tris[t + 5] = v01;
            }

            Mesh mesh = CreateMesh("OvalTrack_Asphalt", verts, norms, uvs, tris);
            GameObject go = CreateMeshObject(
                parent,
                "Track_Asphalt",
                mesh,
                GetOrCreateFallbackMaterial(asphaltMaterial, new Color(0.24f, 0.24f, 0.26f)),
                addCollider: true
            );

            TrackSurface surface = go.AddComponent<TrackSurface>();
            surface.Configure(TrackSurfaceType.Asphalt, grip: 1.0f, drag: 0.0f);
        }

        private void BuildStartFinishStrip(Transform parent)
        {
            const float stripLength = 3.2f;
            float halfW = spline.TrackWidth * 0.5f - 0.15f;
            TrackSample center = spline.EvaluateDistance(0f);

            Vector3 localPos = transform.InverseTransformPoint(center.Position);
            Vector3 localFwd = transform.InverseTransformDirection(center.Forward).normalized;
            Vector3 localRight = transform.InverseTransformDirection(center.Right).normalized;
            Vector3 localUp = transform.InverseTransformDirection(center.Up).normalized;
            Vector3 lift = localUp * 0.025f;

            var verts = new[]
            {
                localPos - localFwd * (stripLength * 0.5f) - localRight * halfW + lift,
                localPos - localFwd * (stripLength * 0.5f) + localRight * halfW + lift,
                localPos + localFwd * (stripLength * 0.5f) - localRight * halfW + lift,
                localPos + localFwd * (stripLength * 0.5f) + localRight * halfW + lift,
            };
            var norms = new[] { localUp, localUp, localUp, localUp };
            var uvs = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
            };
            var tris = new[] { 0, 2, 3, 0, 3, 1 };

            Mesh mesh = CreateMesh("OvalTrack_StartFinish", verts, norms, uvs, tris);
            CreateMeshObject(
                parent,
                "Track_StartFinishLine",
                mesh,
                GetOrCreateFallbackMaterial(startFinishMaterial, Color.white),
                addCollider: false
            );
        }

        private void BuildStartGridMarkings(Transform parent)
        {
            int slots = spline.GridSlotCount;
            if (slots <= 0)
            {
                return;
            }

            var verts = new List<Vector3>(slots * 12);
            var norms = new List<Vector3>(slots * 12);
            var uvs = new List<Vector2>(slots * 12);
            var tris = new List<int>(slots * 18);

            const float boxW = 2.4f;
            const float barThickness = 0.22f;
            const float sideLength = 1.6f;

            for (int i = 0; i < slots; i++)
            {
                Pose pose = spline.GetStartGridPose(i, 0.025f);
                Vector3 localPos = transform.InverseTransformPoint(pose.position);
                Vector3 fwd = transform.InverseTransformDirection(pose.rotation * Vector3.forward).normalized;
                Vector3 right = transform.InverseTransformDirection(pose.rotation * Vector3.right).normalized;
                Vector3 up = transform.InverseTransformDirection(pose.rotation * Vector3.up).normalized;

                // Front horizontal stop bar
                Vector3 frontCenter = localPos + fwd * 2.2f;
                AppendFlatQuad(verts, norms, uvs, tris, frontCenter, fwd, right, up, boxW, barThickness);

                // Left & right side bracket arms
                Vector3 sideCenterOffset = fwd * (2.2f - sideLength * 0.5f);
                AppendFlatQuad(verts, norms, uvs, tris, localPos + sideCenterOffset - right * (boxW * 0.5f - barThickness * 0.5f), fwd, right, up, barThickness, sideLength);
                AppendFlatQuad(verts, norms, uvs, tris, localPos + sideCenterOffset + right * (boxW * 0.5f - barThickness * 0.5f), fwd, right, up, barThickness, sideLength);
            }

            Mesh mesh = CreateMesh("OvalTrack_StartGridPaint", verts.ToArray(), norms.ToArray(), uvs.ToArray(), tris.ToArray());
            CreateMeshObject(
                parent,
                "Track_StartGridMarkings",
                mesh,
                GetOrCreateFallbackMaterial(gantryStructureMaterial, Color.white),
                addCollider: false
            );
        }

        private void BuildKerbMesh(Transform parent, List<TrackSample> ring, bool isOuter)
        {
            float halfW = spline.TrackWidth * 0.5f;
            float kw = spline.KerbWidth;
            float kh = kerbHeight;

            // Profile in (lateralOffset, heightOffset), ordered left-to-right (+Right) so normals face +Up / beveled outward
            Vector2[] profile;
            if (isOuter)
            {
                profile = new[]
                {
                    new Vector2(halfW, 0f),
                    new Vector2(halfW + kw * 0.18f, kh),
                    new Vector2(halfW + kw * 0.85f, kh),
                    new Vector2(halfW + kw, 0f)
                };
            }
            else
            {
                profile = new[]
                {
                    new Vector2(-(halfW + kw), 0f),
                    new Vector2(-(halfW + kw * 0.85f), kh),
                    new Vector2(-(halfW + kw * 0.18f), kh),
                    new Vector2(-halfW, 0f)
                };
            }

            Mesh mesh = BuildExtrudedProfileMesh(
                isOuter ? "OvalTrack_OuterKerb" : "OvalTrack_InnerKerb",
                ring,
                profile,
                kerbTileLength,
                uAlongProfile: true,
                dropOuterToGround: false
            );

            GameObject go = CreateMeshObject(
                parent,
                isOuter ? "Track_OuterKerb" : "Track_InnerKerb",
                mesh,
                GetOrCreateFallbackMaterial(kerbMaterial, new Color(0.85f, 0.15f, 0.15f)),
                addCollider: true
            );

            TrackSurface surface = go.AddComponent<TrackSurface>();
            surface.Configure(TrackSurfaceType.Kerb, grip: 0.82f, drag: 0.15f);
        }

        private void BuildApronMesh(Transform parent, List<TrackSample> ring, bool isOuter)
        {
            float edge = spline.TrackWidth * 0.5f + spline.KerbWidth;
            float apronW = isOuter ? outerApronWidth : innerApronWidth;

            Vector2[] profile = isOuter
                ? new[]
                {
                    new Vector2(edge, 0f),
                    new Vector2(edge + apronW, 0f)
                }
                : new[]
                {
                    new Vector2(-(edge + apronW), 0f),
                    new Vector2(-edge, 0f)
                };

            Mesh mesh = BuildExtrudedProfileMesh(
                isOuter ? "OvalTrack_OuterApron" : "OvalTrack_InnerApron",
                ring,
                profile,
                asphaltTileLength,
                uAlongProfile: true,
                dropOuterToGround: false
            );

            GameObject go = CreateMeshObject(
                parent,
                isOuter ? "Track_OuterApron" : "Track_InnerApron",
                mesh,
                GetOrCreateFallbackMaterial(apronMaterial, new Color(0.55f, 0.56f, 0.58f)),
                addCollider: true
            );

            TrackSurface surface = go.AddComponent<TrackSurface>();
            surface.Configure(TrackSurfaceType.Apron, grip: 0.88f, drag: 0.1f);
        }

        private void BuildBarrierWallMesh(Transform parent, List<TrackSample> ring, bool isOuter)
        {
            float edge = spline.TrackWidth * 0.5f + spline.KerbWidth;
            float rInner;
            float rOuter;

            if (isOuter)
            {
                rInner = edge + outerApronWidth;
                rOuter = rInner + wallThickness;
            }
            else
            {
                rOuter = -(edge + innerApronWidth);
                rInner = rOuter - wallThickness;
            }

            // Cross-section points ordered clockwise looking along +Forward:
            // inner face (rInner: 0 -> h), top cap (rInner -> rOuter at h), outer face (rOuter: h -> 0/ground)
            var profile = new[]
            {
                new Vector2(rInner, -0.15f),
                new Vector2(rInner, wallHeight),
                new Vector2(rOuter, wallHeight),
                new Vector2(rOuter, -0.15f)
            };

            Mesh mesh = BuildExtrudedProfileMesh(
                isOuter ? "OvalTrack_OuterWall" : "OvalTrack_InnerWall",
                ring,
                profile,
                wallTileLength,
                uAlongProfile: false,
                dropOuterToGround: isOuter
            );

            GameObject go = CreateMeshObject(
                parent,
                isOuter ? "Track_OuterWall" : "Track_InnerWall",
                mesh,
                GetOrCreateFallbackMaterial(barrierWallMaterial, new Color(0.82f, 0.82f, 0.84f)),
                addCollider: true
            );

            TrackSurface surface = go.AddComponent<TrackSurface>();
            surface.Configure(TrackSurfaceType.Wall, grip: 0.25f, drag: 1.5f);
        }

        private Mesh BuildExtrudedProfileMesh(
            string meshName,
            List<TrackSample> ring,
            Vector2[] profile,
            float tileLength,
            bool uAlongProfile,
            bool dropOuterToGround)
        {
            int ringCount = ring.Count;
            int faceCount = profile.Length - 1;

            // Duplicate vertices per profile segment so corners remain crisp & flat-shaded cleanly
            int vertsPerRing = faceCount * 2;
            var verts = new Vector3[ringCount * vertsPerRing];
            var uvs = new Vector2[ringCount * vertsPerRing];
            var tris = new int[(ringCount - 1) * faceCount * 6];

            for (int i = 0; i < ringCount; i++)
            {
                TrackSample s = ring[i];
                Vector3 localPos = transform.InverseTransformPoint(s.Position);
                Vector3 localRight = transform.InverseTransformDirection(s.Right).normalized;
                Vector3 localUp = transform.InverseTransformDirection(s.Up).normalized;
                float alongCoord = s.Distance / tileLength;

                for (int f = 0; f < faceCount; f++)
                {
                    Vector2 pA = profile[f];
                    Vector2 pB = profile[f + 1];

                    Vector3 posA = localPos + localRight * pA.x + localUp * pA.y;
                    Vector3 posB = localPos + localRight * pB.x + localUp * pB.y;

                    // Skirt the outer embankment of the outer wall down below ground so banked turns look solid
                    if (dropOuterToGround && f == faceCount - 1)
                    {
                        posB.y = Mathf.Min(posB.y, -1.0f);
                    }

                    int idx = i * vertsPerRing + f * 2;
                    verts[idx] = posA;
                    verts[idx + 1] = posB;

                    if (uAlongProfile)
                    {
                        float uA = (float)f / faceCount;
                        float uB = (float)(f + 1) / faceCount;
                        uvs[idx] = new Vector2(uA, alongCoord);
                        uvs[idx + 1] = new Vector2(uB, alongCoord);
                    }
                    else
                    {
                        // Wall textures: U runs along track, V runs vertically (0 = bottom, 1 = top)
                        float vA = (f == 0) ? 0f : (f == 1 ? 1f : 1f);
                        float vB = (f == 0) ? 1f : (f == 1 ? 1f : 0f);
                        uvs[idx] = new Vector2(alongCoord, vA);
                        uvs[idx + 1] = new Vector2(alongCoord, vB);
                    }
                }
            }

            int t = 0;
            for (int i = 0; i < ringCount - 1; i++)
            {
                for (int f = 0; f < faceCount; f++)
                {
                    int v00 = i * vertsPerRing + f * 2;
                    int v01 = v00 + 1;
                    int v10 = (i + 1) * vertsPerRing + f * 2;
                    int v11 = v10 + 1;

                    tris[t++] = v00;
                    tris[t++] = v10;
                    tris[t++] = v11;
                    tris[t++] = v00;
                    tris[t++] = v11;
                    tris[t++] = v01;
                }
            }

            Mesh mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private void BuildGroundPlane(Transform parent)
        {
            float half = groundSize * 0.5f;
            float uvTile = groundSize / 28f;

            var verts = new[]
            {
                new Vector3(-half, 0f, -half),
                new Vector3(half, 0f, -half),
                new Vector3(-half, 0f, half),
                new Vector3(half, 0f, half)
            };
            var norms = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            var uvs = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(uvTile, 0f),
                new Vector2(0f, uvTile),
                new Vector2(uvTile, uvTile)
            };
            var tris = new[] { 0, 2, 3, 0, 3, 1 };

            Mesh mesh = CreateMesh("OvalTrack_GrassGround", verts, norms, uvs, tris);
            GameObject go = CreateMeshObject(
                parent,
                "Environment_GrassGround",
                mesh,
                GetOrCreateFallbackMaterial(grassMaterial, new Color(0.22f, 0.55f, 0.18f)),
                addCollider: true
            );

            TrackSurface surface = go.AddComponent<TrackSurface>();
            surface.Configure(TrackSurfaceType.Grass, grip: 0.45f, drag: 1.2f);
        }

        private void BuildHorizonHills(Transform parent)
        {
            const int radialSegs = 64;
            float baseRadius = Mathf.Max(spline.TurnRadius + spline.StraightLength * 0.5f + 160f, 340f);
            float ridgeRadius = baseRadius + 110f;
            float outerRadius = baseRadius + 240f;

            var verts = new Vector3[(radialSegs + 1) * 3];
            var uvs = new Vector2[(radialSegs + 1) * 3];
            var tris = new int[radialSegs * 12];

            for (int i = 0; i <= radialSegs; i++)
            {
                float angle = (float)i / radialSegs * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                float hillHeight = 18f
                    + Mathf.Sin(angle * 3f + 0.5f) * 9f
                    + Mathf.Cos(angle * 7f - 1.2f) * 5.5f
                    + Mathf.Sin(angle * 11f) * 3f;
                hillHeight = Mathf.Max(8f, hillHeight);

                int idx = i * 3;
                verts[idx] = new Vector3(cos * baseRadius, -0.5f, sin * baseRadius);
                verts[idx + 1] = new Vector3(cos * ridgeRadius, hillHeight, sin * ridgeRadius);
                verts[idx + 2] = new Vector3(cos * outerRadius, -2f, sin * outerRadius);

                float u = (float)i / radialSegs * 18f;
                uvs[idx] = new Vector2(u, 0f);
                uvs[idx + 1] = new Vector2(u, 2f);
                uvs[idx + 2] = new Vector2(u, 4f);
            }

            int t = 0;
            for (int i = 0; i < radialSegs; i++)
            {
                for (int r = 0; r < 2; r++)
                {
                    int v00 = i * 3 + r;
                    int v01 = v00 + 1;
                    int v10 = (i + 1) * 3 + r;
                    int v11 = v10 + 1;

                    // Angle increases counter-clockwise in XZ (+X -> +Z), so (v00, v10, v11) faces +Y / inward
                    tris[t++] = v00;
                    tris[t++] = v10;
                    tris[t++] = v11;
                    tris[t++] = v00;
                    tris[t++] = v11;
                    tris[t++] = v01;
                }
            }

            Mesh mesh = new Mesh { name = "OvalTrack_HorizonHills" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);

            CreateMeshObject(
                parent,
                "Environment_HorizonHills",
                mesh,
                GetOrCreateFallbackMaterial(grassMaterial, new Color(0.18f, 0.48f, 0.16f)),
                addCollider: false
            );
        }

        private void BuildStartFinishGantry(Transform parent)
        {
            TrackSample sf = spline.EvaluateDistance(0f);
            GameObject gantry = new GameObject("StartFinishGantry");
            gantry.transform.SetParent(parent, false);
            gantry.transform.SetPositionAndRotation(sf.Position, Quaternion.LookRotation(sf.Forward, Vector3.up));

            float spanHalf = spline.TrackWidth * 0.5f + spline.KerbWidth + 2.2f;
            float gantryHeight = 8.4f;
            Material structMat = GetOrCreateFallbackMaterial(gantryStructureMaterial, Color.white);
            Material bannerMat = GetOrCreateFallbackMaterial(gantryBannerMaterial, new Color(0.1f, 0.25f, 0.7f));

            // Left & right support towers
            CreatePrimitiveBox(gantry.transform, "Pillar_Inner", new Vector3(-spanHalf, gantryHeight * 0.5f, 0f), new Vector3(1.1f, gantryHeight, 1.4f), structMat, addCollider: true);
            CreatePrimitiveBox(gantry.transform, "Pillar_Outer", new Vector3(spanHalf, gantryHeight * 0.5f, 0f), new Vector3(1.1f, gantryHeight, 1.4f), structMat, addCollider: true);

            // Overhead bridge truss
            float beamWidth = spanHalf * 2f + 1.2f;
            CreatePrimitiveBox(gantry.transform, "Bridge_Beam", new Vector3(0f, gantryHeight, 0f), new Vector3(beamWidth, 2.2f, 1.5f), structMat, addCollider: false);

            // Front & back "PROJECT 96" banner faces
            CreateBannerQuad(gantry.transform, "Banner_Front", new Vector3(0f, gantryHeight, -0.78f), Quaternion.identity, beamWidth - 1.2f, 2.1f, bannerMat);
            CreateBannerQuad(gantry.transform, "Banner_Back", new Vector3(0f, gantryHeight, 0.78f), Quaternion.Euler(0f, 180f, 0f), beamWidth - 1.2f, 2.1f, bannerMat);

            // Classic 5-pod starting lights suspended under the gantry
            Material housingMat = GetOrCreateFallbackMaterial(asphaltMaterial, new Color(0.12f, 0.12f, 0.14f));
            for (int i = -2; i <= 2; i++)
            {
                CreatePrimitiveBox(gantry.transform, $"StartLightPod_{i + 3}", new Vector3(i * 2.4f, gantryHeight - 1.65f, -0.45f), new Vector3(0.75f, 1.0f, 0.5f), housingMat, addCollider: false);
            }
        }

        private void BuildGrandstands(Transform parent)
        {
            float halfStraight = spline.StraightLength * 0.5f;
            float outerOffset = spline.TrackWidth * 0.5f + spline.KerbWidth + outerApronWidth + wallThickness + 10.5f;

            Material standMat = GetOrCreateFallbackMaterial(grandstandMaterial, new Color(0.65f, 0.66f, 0.68f));
            Material roofMat = GetOrCreateFallbackMaterial(grandstandRoofMaterial, new Color(0.14f, 0.32f, 0.78f));
            Material structMat = GetOrCreateFallbackMaterial(gantryStructureMaterial, Color.white);

            // Two main front-straight grandstands facing inward (-X)
            float standLen = Mathf.Clamp(spline.StraightLength * 0.36f, 28f, 62f);
            float zSpacing = standLen * 0.56f + 4f;

            CreateGrandstandBlock(parent, "Grandstand_FrontSouth", new Vector3(spline.TurnRadius + outerOffset, 0f, -zSpacing), Quaternion.Euler(0f, -90f, 0f), standLen, 14f, 11f, standMat, roofMat, structMat);
            CreateGrandstandBlock(parent, "Grandstand_FrontNorth", new Vector3(spline.TurnRadius + outerOffset, 0f, zSpacing), Quaternion.Euler(0f, -90f, 0f), standLen, 14f, 11f, standMat, roofMat, structMat);

            // Backstretch grandstand facing inward (+X)
            CreateGrandstandBlock(parent, "Grandstand_Backstretch", new Vector3(-(spline.TurnRadius + outerOffset), 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Mathf.Min(halfStraight * 1.1f, 70f), 12f, 9.5f, standMat, roofMat, structMat);
        }

        private void CreateGrandstandBlock(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion localRot,
            float length,
            float depth,
            float height,
            Material bleacherMat,
            Material roofMat,
            Material structMat)
        {
            GameObject stand = new GameObject(name);
            stand.transform.SetParent(parent, false);
            stand.transform.localPosition = localPos;
            stand.transform.localRotation = localRot;

            // Concrete base wall + angled seating ramp built as a clean wedge mesh
            float halfL = length * 0.5f;
            float halfD = depth * 0.5f;

            // Sloped bleacher face facing +Z (toward track)
            var verts = new[]
            {
                // Front sloped crowd face (facing +Z, +Y)
                new Vector3(-halfL, 1.4f, halfD),
                new Vector3(halfL, 1.4f, halfD),
                new Vector3(-halfL, height, -halfD),
                new Vector3(halfL, height, -halfD),

                // Front low lip
                new Vector3(-halfL, 0f, halfD),
                new Vector3(halfL, 0f, halfD),
                new Vector3(-halfL, 1.4f, halfD),
                new Vector3(halfL, 1.4f, halfD),

                // Back wall
                new Vector3(halfL, 0f, -halfD),
                new Vector3(-halfL, 0f, -halfD),
                new Vector3(halfL, height, -halfD),
                new Vector3(-halfL, height, -halfD),
            };

            float tileX = Mathf.Max(2f, length / 12f);
            var uvs = new[]
            {
                new Vector2(0f, 0f), new Vector2(tileX, 0f), new Vector2(0f, 2f), new Vector2(tileX, 2f),
                new Vector2(0f, 0f), new Vector2(tileX, 0f), new Vector2(0f, 0.25f), new Vector2(tileX, 0.25f),
                new Vector2(0f, 0f), new Vector2(tileX, 0f), new Vector2(0f, 1f), new Vector2(tileX, 1f),
            };

            var tris = new[]
            {
                0, 1, 3, 0, 3, 2,
                4, 5, 7, 4, 7, 6,
                8, 9, 11, 8, 11, 10
            };

            Mesh bleacherMesh = new Mesh { name = name + "_Bleachers" };
            bleacherMesh.vertices = verts;
            bleacherMesh.uv = uvs;
            bleacherMesh.triangles = tris;
            bleacherMesh.RecalculateNormals();
            bleacherMesh.RecalculateBounds();
            ownedMeshes.Add(bleacherMesh);

            CreateMeshObject(stand.transform, "Bleachers", bleacherMesh, bleacherMat, addCollider: false);

            // Side concrete end caps
            CreatePrimitiveBox(stand.transform, "SideCap_Left", new Vector3(-halfL, height * 0.5f, 0f), new Vector3(0.8f, height, depth), structMat, addCollider: false);
            CreatePrimitiveBox(stand.transform, "SideCap_Right", new Vector3(halfL, height * 0.5f, 0f), new Vector3(0.8f, height, depth), structMat, addCollider: false);

            // Retro awning roof canopy
            CreatePrimitiveBox(stand.transform, "CanopyRoof", new Vector3(0f, height + 3.2f, -0.5f), new Vector3(length + 1.6f, 0.65f, depth + 2.5f), roofMat, addCollider: false);

            // Roof support columns along the back
            int pillars = Mathf.Max(3, Mathf.RoundToInt(length / 14f));
            for (int i = 0; i < pillars; i++)
            {
                float px = Mathf.Lerp(-halfL + 1f, halfL - 1f, (float)i / (pillars - 1));
                CreatePrimitiveBox(stand.transform, $"RoofPillar_{i}", new Vector3(px, height + 1.5f, -halfD + 0.5f), new Vector3(0.55f, 3.3f, 0.55f), structMat, addCollider: false);
            }
        }

        private void BuildInfieldStructures(Transform parent)
        {
            Material towerMat = GetOrCreateFallbackMaterial(infieldTowerMaterial, new Color(0.88f, 0.89f, 0.92f));
            Material roofMat = GetOrCreateFallbackMaterial(grandstandRoofMaterial, new Color(0.14f, 0.32f, 0.78f));
            Material accentMat = GetOrCreateFallbackMaterial(kerbMaterial, new Color(0.82f, 0.16f, 0.16f));

            // Tall 90s Speedway Scoring Pylon / Control Tower at infield center-right
            float innerClearance = spline.TurnRadius - spline.TrackWidth * 0.5f - spline.KerbWidth - innerApronWidth - wallThickness;
            if (innerClearance > 18f)
            {
                GameObject tower = new GameObject("Infield_ScoringTower");
                tower.transform.SetParent(parent, false);
                tower.transform.localPosition = new Vector3(innerClearance * 0.22f, 0f, 12f);

                CreatePrimitiveBox(tower.transform, "Tower_Core", new Vector3(0f, 14f, 0f), new Vector3(6.5f, 28f, 6.5f), towerMat, addCollider: false);
                CreatePrimitiveBox(tower.transform, "Tower_Stripe", new Vector3(0f, 21f, 0f), new Vector3(6.8f, 2.0f, 6.8f), roofMat, addCollider: false);
                CreatePrimitiveBox(tower.transform, "Tower_Deck", new Vector3(0f, 26.5f, 0f), new Vector3(9.5f, 3.2f, 9.5f), towerMat, addCollider: false);
                CreatePrimitiveBox(tower.transform, "Tower_Roof", new Vector3(0f, 28.6f, 0f), new Vector3(10.2f, 0.9f, 10.2f), roofMat, addCollider: false);
                CreatePrimitiveBox(tower.transform, "Tower_Spire", new Vector3(0f, 32.5f, 0f), new Vector3(0.45f, 7.5f, 0.45f), accentMat, addCollider: false);

                // Simple row of Pit Garages inside the front straight
                float pitX = Mathf.Min(innerClearance - 14f, innerClearance * 0.65f);
                if (pitX > 8f)
                {
                    GameObject garages = new GameObject("Infield_PitGarages");
                    garages.transform.SetParent(parent, false);
                    garages.transform.localPosition = new Vector3(pitX, 0f, -18f);

                    float garageLen = Mathf.Clamp(spline.StraightLength * 0.42f, 30f, 64f);
                    CreatePrimitiveBox(garages.transform, "Garage_Main", new Vector3(0f, 2.8f, 0f), new Vector3(11f, 5.6f, garageLen), towerMat, addCollider: false);
                    CreatePrimitiveBox(garages.transform, "Garage_RoofTrim", new Vector3(0f, 5.85f, 0f), new Vector3(11.8f, 0.7f, garageLen + 0.8f), roofMat, addCollider: false);
                }
            }
        }

        private void BuildCornerChevrons(Transform parent)
        {
            Material signMat = GetOrCreateFallbackMaterial(chevronSignMaterial, Color.yellow);
            Material postMat = GetOrCreateFallbackMaterial(gantryStructureMaterial, Color.gray);

            float halfStraight = spline.StraightLength * 0.5f;
            float turnLen = spline.TurnArcLength;
            float[] turnStarts = { halfStraight, halfStraight + turnLen + spline.StraightLength };
            float outerOffset = spline.TrackWidth * 0.5f + spline.KerbWidth + outerApronWidth + wallThickness + 1.4f;

            GameObject chevronGroup = new GameObject("CornerChevrons");
            chevronGroup.transform.SetParent(parent, false);

            for (int t = 0; t < turnStarts.Length; t++)
            {
                const int signsPerTurn = 7;
                for (int i = 0; i < signsPerTurn; i++)
                {
                    float frac = Mathf.Lerp(0.08f, 0.92f, (float)i / (signsPerTurn - 1));
                    float dist = turnStarts[t] + frac * turnLen;
                    TrackSample s = spline.EvaluateDistance(dist);

                    Vector3 worldPos = s.Position + s.Right * outerOffset + Vector3.up * (wallHeight + 1.35f);
                    // Face slightly toward oncoming traffic (opposite of Forward, angled inward)
                    Vector3 faceDir = (-s.Right * 0.85f - s.Forward * 0.52f).normalized;
                    Quaternion worldRot = Quaternion.LookRotation(faceDir, Vector3.up);

                    GameObject sign = new GameObject($"Chevron_T{t + 1}_{i + 1}");
                    sign.transform.SetParent(chevronGroup.transform, false);
                    sign.transform.SetPositionAndRotation(worldPos, worldRot);

                    // Quad faces -Z by default in our helper, so flip 180 deg around Y to face +Z (faceDir)
                    CreateBannerQuad(sign.transform, "SignFace", Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 4.2f, 1.9f, signMat);
                    CreatePrimitiveBox(sign.transform, "Post_L", new Vector3(-1.4f, -1.6f, -0.12f), new Vector3(0.22f, 2.6f, 0.22f), postMat, addCollider: false);
                    CreatePrimitiveBox(sign.transform, "Post_R", new Vector3(1.4f, -1.6f, -0.12f), new Vector3(0.22f, 2.6f, 0.22f), postMat, addCollider: false);
                }
            }
        }

        private void BuildTracksideBillboards(Transform parent)
        {
            Material matA = GetOrCreateFallbackMaterial(billboardMaterialA, new Color(0.85f, 0.15f, 0.15f));
            Material matB = GetOrCreateFallbackMaterial(billboardMaterialB, new Color(0.12f, 0.35f, 0.85f));
            Material postMat = GetOrCreateFallbackMaterial(gantryStructureMaterial, Color.gray);

            GameObject boardGroup = new GameObject("SponsorBillboards");
            boardGroup.transform.SetParent(parent, false);

            float total = spline.TotalLength;
            float outerOffset = spline.TrackWidth * 0.5f + spline.KerbWidth + outerApronWidth + wallThickness + 6.5f;

            // Place 10 classic billboards evenly in turn exits/entries & along backstretch
            float[] normalizedPositions = { 0.10f, 0.22f, 0.34f, 0.44f, 0.56f, 0.64f, 0.76f, 0.88f };
            for (int i = 0; i < normalizedPositions.Length; i++)
            {
                TrackSample s = spline.EvaluateDistance(normalizedPositions[i] * total);
                Vector3 worldPos = s.Position + s.Right * outerOffset;
                worldPos.y = Mathf.Max(worldPos.y, 0f) + 4.4f;

                Vector3 faceDir = (-s.Right * 0.9f - s.Forward * 0.35f).normalized;
                Quaternion worldRot = Quaternion.LookRotation(faceDir, Vector3.up);

                GameObject board = new GameObject($"Billboard_{i + 1}");
                board.transform.SetParent(boardGroup.transform, false);
                board.transform.SetPositionAndRotation(worldPos, worldRot);

                Material chosen = (i % 2 == 0) ? matA : matB;
                CreatePrimitiveBox(board.transform, "Backing", new Vector3(0f, 0f, -0.22f), new Vector3(11.4f, 5.2f, 0.35f), postMat, addCollider: false);
                CreateBannerQuad(board.transform, "AdFace", new Vector3(0f, 0f, 0.02f), Quaternion.Euler(0f, 180f, 0f), 11.0f, 4.9f, chosen);
                CreatePrimitiveBox(board.transform, "Leg_L", new Vector3(-4.0f, -3.6f, -0.22f), new Vector3(0.45f, 4.4f, 0.45f), postMat, addCollider: false);
                CreatePrimitiveBox(board.transform, "Leg_R", new Vector3(4.0f, -3.6f, -0.22f), new Vector3(0.45f, 4.4f, 0.45f), postMat, addCollider: false);
            }
        }

        private void BuildCheckpoints(Transform parent)
        {
            GameObject cpGroup = new GameObject("Checkpoints");
            cpGroup.transform.SetParent(parent, false);

            var list = new List<TrackCheckpoint>(checkpointCount);
            float total = spline.TotalLength;
            float gateWidth = spline.TrackWidth + spline.KerbWidth * 2f + outerApronWidth + innerApronWidth;

            for (int i = 0; i < checkpointCount; i++)
            {
                float dist = total * i / checkpointCount;
                TrackSample s = spline.EvaluateDistance(dist);

                GameObject cpObj = new GameObject(i == 0 ? "Checkpoint_00_StartFinish" : $"Checkpoint_{i:00}");
                cpObj.transform.SetParent(cpGroup.transform, false);
                cpObj.transform.SetPositionAndRotation(
                    s.Position + s.Up * 3.5f,
                    Quaternion.LookRotation(s.Forward, s.Up)
                );

                BoxCollider box = cpObj.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(gateWidth, 7.5f, 2.5f);

                TrackCheckpoint cp = cpObj.AddComponent<TrackCheckpoint>();
                cp.Configure(checkpointSystem, i, startFinish: i == 0);
                list.Add(cp);
            }

            if (checkpointSystem != null)
            {
                checkpointSystem.RegisterCheckpoints(list);
            }
        }

        private void BuildSpawnMarker(Transform parent)
        {
            Pose polePose = spline.GetStartGridPose(0, 0.5f);
            GameObject spawn = new GameObject("PlayerSpawnPoint_Pole");
            spawn.transform.SetParent(parent, false);
            spawn.transform.SetPositionAndRotation(polePose.position, polePose.rotation);
        }

        private Mesh CreateMesh(string name, Vector3[] verts, Vector3[] norms, Vector2[] uvs, int[] tris)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private GameObject CreateMeshObject(Transform parent, string name, Mesh mesh, Material mat, bool addCollider)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            if (addCollider)
            {
                MeshCollider mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }

            return go;
        }

        private void CreatePrimitiveBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool addCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
            }

            if (!addCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(col);
                    }
                    else
                    {
                        DestroyImmediate(col);
                    }
                }
            }
        }

        private void CreateBannerQuad(Transform parent, string name, Vector3 localPos, Quaternion localRot, float width, float height, Material mat)
        {
            float hw = width * 0.5f;
            float hh = height * 0.5f;

            // Faces -Z in local space
            var verts = new[]
            {
                new Vector3(-hw, -hh, 0f),
                new Vector3(hw, -hh, 0f),
                new Vector3(-hw, hh, 0f),
                new Vector3(hw, hh, 0f)
            };
            var norms = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            var uvs = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            var tris = new[] { 0, 2, 3, 0, 3, 1 };

            Mesh mesh = CreateMesh(name + "_Quad", verts, norms, uvs, tris);
            GameObject go = CreateMeshObject(parent, name, mesh, mat, addCollider: false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
        }

        private static void AppendFlatQuad(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 center,
            Vector3 fwd,
            Vector3 right,
            Vector3 up,
            float width,
            float length)
        {
            int start = verts.Count;
            float hw = width * 0.5f;
            float hl = length * 0.5f;

            verts.Add(center - fwd * hl - right * hw);
            verts.Add(center - fwd * hl + right * hw);
            verts.Add(center + fwd * hl - right * hw);
            verts.Add(center + fwd * hl + right * hw);

            norms.Add(up);
            norms.Add(up);
            norms.Add(up);
            norms.Add(up);

            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(0f, 1f));
            uvs.Add(new Vector2(1f, 1f));

            tris.Add(start + 0);
            tris.Add(start + 2);
            tris.Add(start + 3);
            tris.Add(start + 0);
            tris.Add(start + 3);
            tris.Add(start + 1);
        }

        private Material GetOrCreateFallbackMaterial(Material assigned, Color fallbackColor)
        {
            if (assigned != null)
            {
                return assigned;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            Material mat = new Material(shader) { color = fallbackColor };
            mat.SetColor("_BaseColor", fallbackColor);
            fallbackMaterials.Add(mat);
            return mat;
        }
    }
}
