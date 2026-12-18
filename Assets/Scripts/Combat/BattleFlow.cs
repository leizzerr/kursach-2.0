using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using EvaVr.Player;
using EvaVr.Menu;
using EvaVr.Haptics;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EvaVr.Combat
{
    /// <summary>Scene-local battle lifecycle. Reloading the scene resets all combat state.</summary>
    public class BattleFlow : MonoBehaviour
    {
        internal const string MechanicsArena = "TestArenaMechanics";
        internal const string VisualArena = "TestArenaVisuals";
        private static bool HasUltimate(Scene scene) => scene.name == MechanicsArena || scene.name == VisualArena;
        internal static bool UsesArenaIntro(Scene scene) => scene.name == "TestArena" || HasUltimate(scene);

        public enum Phase { Ready, Fighting, Won, Lost, Reloading, Intro, Boarding, PreviewComplete }
        public static BattleFlow Instance { get; private set; }
        public static bool AllowsCombat => Instance == null ||
            (Instance.CurrentPhase == Phase.Fighting && Time.frameCount > Instance._startFrame);
        public Phase CurrentPhase { get; private set; } = Phase.Ready;
        internal static bool DeveloperToolsVisible => Instance != null && Instance._developerToolsVisible;
        private static bool _startAfterReload;
        private bool _developerToolsVisible;
        [SerializeField] private bool previewEntryOnly;
        private MechHealth _player;
        private AngelController _angel;
        private Rigidbody _body;
        private int _startFrame;
        private bool _skipIntroRequested;
        private string _error = "";
        private const float DefeatDuration = 2.45f;
        private float _defeatTime = float.PositiveInfinity;
        private MainMenu _defeatMenu;
        internal float DefeatAge => Time.unscaledTime - _defeatTime;
        private bool DefeatInProgress => CurrentPhase == Phase.Lost && DefeatAge < DefeatDuration;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            _startAfterReload = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallInitial() => Install();
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install();

        private static void Install()
        {
            if (Instance != null) return;
            var player = FindFirstObjectByType<MechHealth>();
            var angel = FindFirstObjectByType<AngelController>();
            if (player == null || angel == null) return;
            var scene = player.gameObject.scene;
            BattleFlow flow = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent(out flow)) break;
            }
            if (flow == null)
            {
                flow = new GameObject("BattleFlow").AddComponent<BattleFlow>();
                SceneManager.MoveGameObjectToScene(flow.gameObject, scene);
            }
            Instance = flow;
            flow._player = player;
            flow._angel = angel;
            flow._body = player.GetComponent<Rigidbody>();
            flow.gameObject.AddComponent<CombatAudio>();
            flow.gameObject.AddComponent<ArenaPresentation>();
            if (HasUltimate(scene))
                player.GetComponentInChildren<MechWeapon>()?.EnableUltimate();
            if (player.GetComponent<CockpitInterior>() == null)
                player.gameObject.AddComponent<CockpitInterior>();
            if (player.GetComponent<MechExterior>() == null)
                player.gameObject.AddComponent<MechExterior>();
            flow.ReleaseInput();
        }

        private void Update()
        {
            if (!(Application.isEditor || Debug.isDebugBuild) || !AllowsCombat || !Application.isFocused) return;
#if ENABLE_INPUT_SYSTEM
            bool toggle = Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool toggle = Input.GetKeyDown(KeyCode.F10);
#else
            const bool toggle = false;
#endif
            if (toggle) SetDeveloperToolsVisible(!_developerToolsVisible);
        }

        private void SetDeveloperToolsVisible(bool visible)
        {
            _developerToolsVisible = visible;
            if (!visible && _angel != null && _angel.DebugStopped) _angel.ToggleDebugStop();
        }

        private IEnumerator Start()
        {
            // The city, cockpit, and simulated hands are assembled in their own Start calls.
            yield return null;
            if (_startAfterReload)
            {
                _startAfterReload = false;
                BeginBattle();
                yield break;
            }

            var camera = _player.GetComponentInChildren<Camera>();
            var weapon = _player.GetComponentInChildren<MechWeapon>();
            var hands = _player.GetComponent<DesktopHandSimulator>();
            var right = weapon != null && weapon.transform.parent != null
                ? weapon.transform.parent.Find("Mech_RightArm_Visual") : null;
            var left = hands != null ? hands.LeftArmVisual : null;
            var spear = right != null ? right.Find("Spear_Visual") : null;
            if (_body == null || camera == null || left == null || spear == null || UnityEngine.XR.XRSettings.isDeviceActive)
            {
                if (previewEntryOnly) CurrentPhase = Phase.PreviewComplete;
                else BeginBattle();
                yield break;
            }
            if (!previewEntryOnly) CurrentPhase = Phase.Boarding;
            var presentation = GetComponent<ArenaPresentation>();
            System.Func<bool> skipRequested = () => _skipIntroRequested;
            yield return BoardingStudio.PlayInArena(_body, camera, right, left, spear,
                () => CurrentPhase = Phase.Intro, previewEntryOnly, skipRequested,
                UsesArenaIntro(gameObject.scene) ? () => AngelFeedingPreview.PlayInArena(presentation, camera, skipRequested) : null);
            if (previewEntryOnly) CurrentPhase = Phase.PreviewComplete;
            else BeginBattle();
        }

        private void BeginBattle()
        {
            CurrentPhase = Phase.Fighting;
            CombatAudio.Play(CombatAudio.Cue.Start);
            _startFrame = Time.frameCount; // Ignore attack input on the frame that starts combat.
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void LateUpdate()
        {
            bool wonInXr = CurrentPhase == Phase.Won && UnityEngine.XR.XRSettings.isDeviceActive;
            if (_defeatMenu == null && (wonInXr || (CurrentPhase == Phase.Lost && !DefeatInProgress)))
                _defeatMenu = MainMenu.ShowResult(transform, RestartBattle, ReturnToMainMenu, wonInXr);
            if (CurrentPhase != Phase.Fighting) return;
            if (_player.IsDead) Finish(Phase.Lost);
            else if (_angel.CurrentState == AngelController.State.Dead) Finish(Phase.Won);
        }

        private void Finish(Phase result)
        {
            CurrentPhase = result;
            if (result == Phase.Lost) _defeatTime = Time.unscaledTime;
            CombatAudio.Play(result == Phase.Won ? CombatAudio.Cue.Victory : CombatAudio.Cue.Defeat);
            _player.PlayHaptic(result == Phase.Won ? HapticEvents.Victory : HapticEvents.Defeat);
            ReleaseInput();
            Debug.Log($"[Battle] {(result == Phase.Won ? "Победа" : "Поражение")}");
        }

        private void ReleaseInput()
        {
            if (_player != null) _player.AtFieldActive = false;
            if (_body != null)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private bool RestartBattle() =>
            LoadResultScene(gameObject.scene.path, skipIntro: CurrentPhase == Phase.Won);

        private bool ReturnToMainMenu() =>
            LoadResultScene("Assets/Scenes/MainMenu.unity", skipIntro: false);

        private bool LoadResultScene(string path, bool skipIntro)
        {
            if (CurrentPhase == Phase.Reloading) return false;
            if (string.IsNullOrEmpty(path) || !Application.CanStreamedLevelBeLoaded(path))
            {
                _error = "Сцена недоступна. Проверь список сцен сборки.";
                return false;
            }

            Phase previous = CurrentPhase;
            CurrentPhase = Phase.Reloading;
            _startAfterReload = skipIntro;
            _error = "";
            ReleaseInput();
            try
            {
                if (SceneManager.LoadSceneAsync(path, LoadSceneMode.Single) == null)
                    throw new System.InvalidOperationException("Не удалось начать загрузку сцены.");
                return true;
            }
            catch (System.Exception exception)
            {
                _startAfterReload = false;
                CurrentPhase = previous;
                _error = "Не удалось загрузить сцену. Подробности в Console.";
                Debug.LogException(exception);
                return false;
            }
        }

        private bool CanSkipIntro => !previewEntryOnly && (CurrentPhase == Phase.Boarding || CurrentPhase == Phase.Intro);

        private void RequestIntroSkip()
        {
            if (CanSkipIntro) _skipIntroRequested = true;
        }

        private void OnGUI()
        {
            if (CanSkipIntro && !_skipIntroRequested)
            {
                GUI.depth = -100;
                float width = Mathf.Min(238f, Screen.width - 32f);
                if (GUI.Button(new Rect(Screen.width - width - 16f, 16f, width, 40f), "Пропустить вступление"))
                    RequestIntroSkip();
                return;
            }
            if (CurrentPhase != Phase.Won && CurrentPhase != Phase.Lost && CurrentPhase != Phase.Reloading)
                return;
            GUI.depth = -100;
            if (CurrentPhase == Phase.Lost)
            {
                if (DefeatInProgress) DrawDefeatTransition();
                return;
            }
            if (_defeatMenu != null) return;
            Color oldColor = GUI.color;
            Matrix4x4 oldMatrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 960f * scale) / 2f,
                (Screen.height - 540f * scale) / 2f), Quaternion.identity, Vector3.one * scale);
            GUI.color = new Color(0.02f, 0.03f, 0.06f, 0.96f);
            GUI.DrawTexture(new Rect(-960, -540, 2880, 1620), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var title = new GUIStyle(GUI.skin.label) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
            var text = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            var button = new GUIStyle(GUI.skin.button) { fontSize = 22 };
            bool won = CurrentPhase == Phase.Won;
            GUI.Label(new Rect(130, 100, 700, 65), won ? "ПОБЕДА" : "ЗАГРУЗКА…", title);
            if (won)
            {
                GUI.Label(new Rect(140, 180, 680, 80), "Ядро уничтожено. Ангел повержен.", text);
                if (GUI.Button(new Rect(330, 365, 300, 60), "Сыграть снова", button))
                    RestartBattle();
            }
            if (_error.Length > 0) GUI.Label(new Rect(80, 440, 800, 65), _error, text);
            GUI.color = oldColor;
            GUI.matrix = oldMatrix;
        }

        private void DrawDefeatTransition()
        {
            if (Event.current.type != EventType.Repaint) return;
            float age = DefeatAge;
            Color previous = GUI.color;
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.38f, 2.18f, age));
            GUI.color = new Color(.02f, .03f, .06f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            if (age >= .9f)
            {
                var message = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * .025f), 14, 30),
                    alignment = TextAnchor.MiddleCenter
                };
                GUI.color = new Color(1f, .78f, .50f, Mathf.InverseLerp(.9f, 1.25f, age));
                GUI.Label(new Rect(0f, Screen.height * .67f, Screen.width, 48f), "ПИТАНИЕ КАБИНЫ ПОТЕРЯНО", message);
            }
            GUI.color = previous;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            ReleaseInput();
        }
    }
}
