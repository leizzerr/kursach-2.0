using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace EvaVr.Combat
{
    /// <summary>Temporary editor/development-build control for combat testing.</summary>
    public sealed class AngelDebugControls : MonoBehaviour
    {
        private AngelController angel;
        private static Rect ButtonRect => new Rect(Mathf.Max(12, Screen.width - 272), 12, 260, 38);
        public static bool PointerOverButton
        {
            get
            {
                if (!BattleFlow.DeveloperToolsVisible || !BattleFlow.AllowsCombat
                    || Cursor.lockState == CursorLockMode.Locked) return false;
                Vector2 point;
#if ENABLE_INPUT_SYSTEM
                if (Mouse.current == null) return false;
                point = Mouse.current.position.ReadValue();
#elif ENABLE_LEGACY_INPUT_MANAGER
                point = Input.mousePosition;
#else
                return false;
#endif
#if ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
                point.y = Screen.height - point.y;
                return ButtonRect.Contains(point);
#endif
            }
        }
        private void Awake() => angel = GetComponent<AngelController>();
        private void Update()
        {
            if (!BattleFlow.DeveloperToolsVisible || !Application.isFocused
                || !BattleFlow.AllowsCombat || angel.CurrentState == AngelController.State.Dead) return;
            bool pressed = false;
#if ENABLE_INPUT_SYSTEM
            pressed = Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            pressed = Input.GetKeyDown(KeyCode.P);
#endif
            if (pressed) angel.ToggleDebugStop();
        }
        private void OnGUI()
        {
            if (!BattleFlow.DeveloperToolsVisible || !BattleFlow.AllowsCombat
                || angel == null || angel.CurrentState == AngelController.State.Dead) return;
            if (GUI.Button(ButtonRect, angel.DebugStopped ? "P — Возобновить Ангела" : "P — Остановить Ангела"))
                angel.ToggleDebugStop();
        }
    }
}
