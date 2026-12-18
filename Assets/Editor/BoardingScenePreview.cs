using System;
using EvaVr.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EvaVr.EditorTools
{
    public sealed class BoardingScenePreview : EditorWindow
    {
        private const string StudioScenePath = "Assets/Scenes/BoardingStudio.unity";
        private BoardingStudio studio;
        private GameObject preview;
        private Transform PreviewRoot => studio != null ? studio.transform
            : preview != null ? preview.transform : null;
        private Action<float> pose;
        private Action disposeMaterials;
        private bool locksOnly = true;
        private float time;
        private float EndTime => studio != null
            ? (locksOnly ? BoardingStudio.UnlockEnd : BoardingStudio.Duration)
            : (locksOnly ? MechBoarding.UnlockPreviewEnd : MechBoarding.OpeningEnd);
        private double lastUpdate;
        private bool playing;

        [MenuItem("EvaVR/Boarding Scene Preview")]
        public static void Open()
        {
            var window = GetWindow<BoardingScenePreview>("Посадка в меха");
            window.Build();
        }

        private void OnEnable()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
            Clear();
        }

        private void OnSceneChanged(Scene before, Scene after) => Clear();
        private void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) Clear();
        }

        private void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Clear();
            studio = FindFirstObjectByType<BoardingStudio>();
            if (studio != null)
            {
                pose = studio.SetTime;
                ApplyPose();
                Frame();
                return;
            }
            var player = GameObject.Find("Mech");
            var camera = player != null ? player.GetComponentInChildren<Camera>() : null;
            if (camera == null) return;

            preview = new GameObject("Посадка в меха — предпросмотр")
            {
                hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            };
            preview.transform.SetPositionAndRotation(
                new Vector3(0f, player.transform.position.y, -37f), player.transform.rotation);
            var exterior = preview.AddComponent<MechExterior>();
            exterior.BuildScenePreview();
            float seatHeight = player.transform.InverseTransformPoint(camera.transform.position).y;
            pose = MechBoarding.BuildScenePreview(preview.transform, seatHeight, out disposeMaterials);
            pose(time);
            Frame();
        }

        [MenuItem("EvaVR/Open Boarding Studio")]
        public static void OpenStudio()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SceneManager.GetActiveScene().path != StudioScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(StudioScenePath);
            }
            Open();
        }

        private void Frame()
        {
            var view = SceneView.lastActiveSceneView ?? GetWindow<SceneView>();
            Transform root = PreviewRoot;
            if (root == null) return;
            var direction = root.TransformDirection(new Vector3(-.34f, -.12f, -1f));
            if (studio != null)
            {
                view.LookAt(root.TransformPoint(new Vector3(0f, 2.65f, .4f)),
                    Quaternion.LookRotation(direction), 5.5f, false, true);
                view.Focus();
                return;
            }
            var target = locksOnly ? new Vector3(0f, 4.8f, 1.40f) : new Vector3(0f, 3.1f, 1.40f);
            view.LookAt(root.TransformPoint(target),
                Quaternion.LookRotation(direction), locksOnly ? 2.2f : 5.3f, false, true);
            view.Focus();
        }

        private void Clear()
        {
            playing = false;
            pose = null;
            studio = null;
            if (preview != null)
            {
                preview.GetComponent<MechExterior>()?.DisposeScenePreview();
                DestroyImmediate(preview);
            }
            preview = null;
            disposeMaterials?.Invoke();
            disposeMaterials = null;
        }

        private void OnGUI()
        {
            if (PreviewRoot == null)
            {
                EditorGUILayout.HelpBox("Открой BoardingStudio или TestArena и включи предпросмотр в режиме редактирования.", MessageType.Info);
                if (GUILayout.Button("Показать в Scene")) Build();
                return;
            }

            EditorGUI.BeginChangeCheck();
            locksOnly = EditorGUILayout.Toggle(studio != null ? "До открытия створки" : "Только шаг 1 · замки", locksOnly);
            time = EditorGUILayout.Slider("Время, с", Mathf.Min(time, EndTime), 0f, EndTime);
            if (EditorGUI.EndChangeCheck())
            {
                playing = false;
                ApplyPose();
            }
            if (GUILayout.Button(playing ? "Пауза" : locksOnly ? "Проиграть шаг 1" : "Проиграть открытие"))
            {
                playing = !playing;
                if (playing && time >= EndTime) time = 0f;
                lastUpdate = EditorApplication.timeSinceStartup;
            }
            if (GUILayout.Button("Навести Scene на меха")) Frame();
            if (studio == null && GUILayout.Button("Скрыть предпросмотр")) Clear();
        }

        private void Tick()
        {
            if (!playing || PreviewRoot == null) return;
            double now = EditorApplication.timeSinceStartup;
            time = Mathf.Min(EndTime, time + (float)(now - lastUpdate));
            lastUpdate = now;
            ApplyPose();
            if (time >= EndTime) playing = false;
            Repaint();
        }

        private void ApplyPose()
        {
            pose?.Invoke(time);
            SceneView.RepaintAll();
        }
    }
}
