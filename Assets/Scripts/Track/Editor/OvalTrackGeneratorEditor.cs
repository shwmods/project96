using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Project96.Track.Editor
{
    [CustomEditor(typeof(OvalTrackGenerator))]
    public sealed class OvalTrackGeneratorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            OvalTrackGenerator generator = (OvalTrackGenerator)target;
            OvalTrackSpline spline = generator.Spline;

            EditorGUILayout.Space(8f);
            if (spline != null)
            {
                float meters = spline.TotalLength;
                float miles = meters / 1609.344f;
                EditorGUILayout.HelpBox(
                    $"Oval Lap Length: {meters:F1} m ({miles:F2} mi)\n" +
                    $"Width: {spline.TrackWidth:F1} m  |  Turn Radius: {spline.TurnRadius:F1} m  |  Max Bank: {spline.MaxBankAngle:F1} deg\n" +
                    $"Start Grid Slots: {spline.GridSlotCount}",
                    MessageType.Info
                );
            }

            if (GUILayout.Button("Rebuild Oval Track", GUILayout.Height(30f)))
            {
                generator.RebuildTrack();
                SceneView.RepaintAll();
            }
        }

        [MenuItem("Project96/Oval Track/Rebuild Active Oval Track")]
        private static void RebuildActiveTrackMenu()
        {
            OvalTrackGenerator generator = Object.FindFirstObjectByType<OvalTrackGenerator>();
            if (generator == null)
            {
                Debug.LogWarning("No OvalTrackGenerator found in the currently open scene.");
                return;
            }

            generator.RebuildTrack();
            SceneView.RepaintAll();
        }

        [MenuItem("Project96/Oval Track/Open OvalTrack Scene")]
        private static void OpenOvalTrackSceneMenu()
        {
            const string scenePath = "Assets/Scenes/OvalTrack.unity";
            if (!System.IO.File.Exists(scenePath))
            {
                Debug.LogWarning($"Scene not found at {scenePath}.");
                return;
            }

            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(scenePath);
            }
        }

        [MenuItem("Project96/Oval Track/Select Pole Position Spawn")]
        private static void SelectPoleSpawnMenu()
        {
            OvalTrackGenerator generator = Object.FindFirstObjectByType<OvalTrackGenerator>();
            if (generator == null || generator.GeneratedRoot == null)
            {
                Debug.LogWarning("No generated oval track found in the currently open scene.");
                return;
            }

            Transform spawn = generator.GeneratedRoot.Find("PlayerSpawnPoint_Pole");
            if (spawn != null)
            {
                Selection.activeTransform = spawn;
                SceneView.lastActiveSceneView?.FrameSelected();
            }
        }
    }
}
