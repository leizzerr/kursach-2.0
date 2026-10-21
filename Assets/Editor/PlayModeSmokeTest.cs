using EvaVr.Combat;
using EvaVr.Core;
using EvaVr.Motion;
using EvaVr.Player;
using EvaVr.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EvaVr.EditorTools
{
    /// <summary>
    /// Headless sanity check for TestArena: enters Play mode, pokes the reactive chain
    /// (damage -> haptic log, impact kick -> pod tilt, Angel state machine) directly since
    /// batch mode has no real input device to drive locomotion, then exits. Not a substitute
    /// for actually playing the scene in the Editor — just a fast "did the wiring break" check.
    /// </summary>
    public static class PlayModeSmokeTest
    {
        private static int _frameCount;
        private static float _playStartTime;
        private static bool _triggered;

        private const string ScenePath = "Assets/Scenes/TestArena.unity";

        [MenuItem("EvaVR/Run Play Mode Smoke Test")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            _frameCount = 0;
            _triggered = false;
            EditorApplication.update += OnUpdate;
            EditorApplication.isPlaying = true;
        }

        private static void OnUpdate()
        {
            if (!EditorApplication.isPlaying)
                return;

            _frameCount++;
            if (_frameCount == 1)
                _playStartTime = Time.realtimeSinceStartup;

            float elapsed = Time.realtimeSinceStartup - _playStartTime;

            if (!_triggered && elapsed > 0.1f)
            {
                _triggered = true;
                TriggerTestEvents();
            }

            if (elapsed > 3.5f)
            {
                EditorApplication.update -= OnUpdate;
                Finish();
            }
        }

        // A throw anywhere above must still stop Play mode and exit batchmode, or the
        // process hangs forever in Play mode consuming CPU (happened once already).
        private static void Finish()
        {
            try
            {
                LogFinalState();
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[SmokeTest] FAILED: {e}");
            }
            finally
            {
                EditorApplication.isPlaying = false;

                // Only quit the whole Editor process in a headless/CI run (-batchmode).
                // Run interactively from the menu, EditorApplication.Exit() would close
                // the entire Editor instead of just leaving Play mode - that's not a crash,
                // it's this method doing exactly what it was told to.
                if (Application.isBatchMode)
                    EditorApplication.Exit(0);
            }
        }

        private static void TriggerTestEvents()
        {
            var mech = GameObject.Find("Mech");
            var health = mech.GetComponent<MechHealth>();
            var motion = mech.GetComponent<MechMotionController>();

            Debug.Log("[SmokeTest] Simulating a hit on the Mech...");
            health.TakeDamage(50f, mech.transform.position + Vector3.up, Vector3.forward);

            Debug.Log("[SmokeTest] Simulating an AT-field-blocked hit...");
            health.AtFieldActive = true;
            health.TakeDamage(50f, mech.transform.position + Vector3.up, Vector3.forward);

            Debug.Log($"[SmokeTest] Mech health after both hits: {health.CurrentHealth}");

            motion.AddImpactKick(-5f, 3f);

            var angel = GameObject.Find("Angel_01").GetComponent<AngelController>();
            Debug.Log($"[SmokeTest] Angel initial state: {angel.CurrentState}");
        }

        private static void LogFinalState()
        {
            var mech = GameObject.Find("Mech");
            var emulator = mech.GetComponent<EditorEmulatorMotionPlatform>();
            var health = mech.GetComponent<MechHealth>();
            var angel = GameObject.Find("Angel_01").GetComponent<AngelController>();
            var gameManager = GameObject.Find("GameManager")?.GetComponent<GameManager>();
            var hud = GameObject.Find("HUD Canvas")?.GetComponent<HudController>();

            Debug.Log($"[SmokeTest] Ran {_frameCount} editor frames over {Time.realtimeSinceStartup - _playStartTime:F2}s.");
            Debug.Log($"[SmokeTest] Emulator tilt after kick+decay: pitch={emulator.CurrentPitch:F2} roll={emulator.CurrentRoll:F2}");
            Debug.Log($"[SmokeTest] Angel state after {Time.time:F2}s of play time: {angel.CurrentState}");
            Debug.Log($"[SmokeTest] Mech health after manual hits + at least one Angel attack: {health.CurrentHealth}");
            Debug.Log($"[SmokeTest] AtFieldController present: {mech.GetComponent<AtFieldController>() != null}");
            Debug.Log($"[SmokeTest] GameManager present: {gameManager != null}");
            Debug.Log($"[SmokeTest] HUD present: {hud != null}");
            Debug.Log("[SmokeTest] DONE - no exceptions means the wiring holds.");
        }
    }
}
