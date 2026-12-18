using UnityEngine;
using UnityEngine.XR;
using EvaVr.Combat;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace EvaVr.Player
{
    // Desktop controller pose simulation; headset tracking is handled separately.
    [DefaultExecutionOrder(-50)]
    public sealed class DesktopHandSimulator : MonoBehaviour
    {
        public bool Active { get; private set; }
        internal Transform LeftArmVisual => left != null ? left.Find("Mech_RightArm_Visual") : null;
        public bool Editing { get; private set; }
        private Transform right, left, originalParent, anchor;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        private int selected = 1;
        private MechHealth health;
        private MechWeapon weapon;
        private void Start()
        {
            health = GetComponent<MechHealth>();
            weapon = GetComponentInChildren<MechWeapon>();
            var camera = GetComponentInChildren<Camera>();
            if (weapon == null || camera == null) { enabled = false; return; }
            right = weapon.transform.parent;
            originalParent = right.parent;
            originalPosition = right.localPosition;
            originalRotation = right.localRotation;
            anchor = new GameObject("Desktop_Hands_Anchor").transform;
            anchor.SetParent(transform, false);
            anchor.position = camera.transform.position;
            left = new GameObject("Simulated_LeftHand").transform;
            left.SetParent(anchor, false);
            left.gameObject.AddComponent<MechArmVisual>().Initialize(left, null);
            var model = left.Find("Mech_RightArm_Visual");
            if (model != null)
            {
                model.localPosition = new Vector3(-0.35f, 0.12f, 1.15f);
                model.localScale = new Vector3(-1f, 1f, 1f);
                foreach (var child in model.GetComponentsInChildren<Transform>())
                    if (child.name.StartsWith("Spear_") || child.name.StartsWith("Knife_") || child.name.StartsWith("Grip_")
                        || child.name.StartsWith("Blade_") || child.name.StartsWith("Progressive_"))
                        child.gameObject.SetActive(false);
            }
            left.gameObject.SetActive(false);
        }
        private void Update()
        {
            if (right == null) return;
            Editing = false;
            if (!BattleFlow.DeveloperToolsVisible || XRSettings.isDeviceActive || !BattleFlow.AllowsCombat || (health != null && health.IsDead))
            { SetActive(false); return; }
            bool toggle = false, reset = false, move = false, rotate = false;
            Vector2 delta = Vector2.zero; float wheel = 0;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var m = Mouse.current;
            if (k != null)
            {
                toggle = k.vKey.wasPressedThisFrame; reset = k.backspaceKey.wasPressedThisFrame;
                if (k.digit1Key.wasPressedThisFrame) selected = 0;
                if (k.digit2Key.wasPressedThisFrame) selected = 1;
                move = k.qKey.isPressed; rotate = k.eKey.isPressed;
            }
            if (m != null) { delta = m.delta.ReadValue(); wheel = m.scroll.ReadValue().y; }
#elif ENABLE_LEGACY_INPUT_MANAGER
            toggle = Input.GetKeyDown(KeyCode.V); reset = Input.GetKeyDown(KeyCode.Backspace);
            if (Input.GetKeyDown(KeyCode.Alpha1)) selected = 0;
            if (Input.GetKeyDown(KeyCode.Alpha2)) selected = 1;
            move = Input.GetKey(KeyCode.Q); rotate = Input.GetKey(KeyCode.E);
            delta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
            wheel = Input.mouseScrollDelta.y;
#endif
            if (!Application.isFocused) return;
            if (weapon != null && weapon.IsSwinging) return;
            if (toggle) SetActive(!Active);
            if (!Active || Cursor.lockState != CursorLockMode.Locked) return;
            if (reset) ResetPoses();
            Editing = move || rotate;
            var hand = selected == 0 ? left : right;
            if (move)
            {
                Vector3 p = hand.localPosition + new Vector3(delta.x, delta.y, 0) * 0.003f;
                p.z += Mathf.Clamp(wheel, -1f, 1f) * 0.10f;
                p.x = Mathf.Clamp(p.x, -1.2f, 1.2f); p.y = Mathf.Clamp(p.y, -0.85f, 0.8f);
                p.z = Mathf.Clamp(p.z, 0f, 1.5f); hand.localPosition = p;
            }
            if (rotate) hand.localRotation *= Quaternion.Euler(-delta.y * 0.2f, delta.x * 0.2f, 0);
        }
        private void SetActive(bool value)
        {
            if (value == Active || right == null) return;
            Active = value;
            right.SetParent(value ? anchor : originalParent, false);
            if (value) ResetPoses();
            else { right.localPosition = originalPosition; right.localRotation = originalRotation; }
            left.gameObject.SetActive(value);
        }
        private void ResetPoses()
        {
            right.localPosition = originalPosition; right.localRotation = originalRotation;
            left.localPosition = new Vector3(-originalPosition.x, originalPosition.y, originalPosition.z);
            left.localRotation = Quaternion.identity;
        }
        private void OnDisable() { SetActive(false); Editing = false; }
        private void OnGUI()
        {
            if (!BattleFlow.DeveloperToolsVisible || !BattleFlow.AllowsCombat || XRSettings.isDeviceActive) return;
            string text = Active
                ? "МАКЕТ VR-РУК • " + (selected == 0 ? "ЛЕВАЯ" : "ПРАВАЯ") + "\n1 / 2 — рука · Q + мышь — двигать · Q + колесо — глубина\nE + мышь — вращать · Backspace — сброс · V — выход\nЛКМ — выпад и урон · ПКМ — AT-поле."
                : "V — включить макет VR-рук";
            GUI.Box(new Rect(12, Screen.height - (Active ? 104 : 35), Mathf.Min(650, Screen.width - 24), Active ? 92 : 25), text);
        }
    }
}
