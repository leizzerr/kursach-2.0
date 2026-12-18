using UnityEngine;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using EvaVr.Combat;
using EvaVr.Haptics;
using EvaVr.Motion;

namespace EvaVr.Player
{
    [RequireComponent(typeof(Rigidbody))]
    public class MechLocomotion : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 3f;
        [SerializeField] private float strideLength = 2.4f;
        [SerializeField] private MonoBehaviour hapticFeedbackBehaviour;
        [SerializeField] private MechMotionController motionController;
        [SerializeField] private float mouseSensitivity = 0.09f;
        [SerializeField] private float acceleration = 4.5f;
        [SerializeField] private float braking = 7f;
        [SerializeField] private float sprintMultiplier = 2f;
        [SerializeField] private float sprintStrideLength = 3f;
        internal event System.Action<Vector3, Vector3, float> Footstep;
        public float GaitDistance { get; private set; }
        public float GaitPhase { get; private set; }
        public float SprintBlend { get; private set; }
        private bool sprintHeld;
        private float stepProgress;
        private float footSide = -1f;
        private MechWalkSway _suspension;
        private Vector3 _previousStepPosition;
        private DesktopHandSimulator _hands;
        private Rigidbody _body;
        private MechHealth _health;
        private Transform _camera;
        private float _pitch;
        private float _yaw;
        private Vector2 _movement;
        private XrSeatedView xrView;
        private MechWeapon weapon;
        private bool xrTurnLatched, xrStrikeLatched, xrUltimateLatched;

        private IHapticFeedback haptics;

        private void Awake()
        {
            haptics = BhapticsFeedback.Resolve(hapticFeedbackBehaviour, this);
            _hands = GetComponent<DesktopHandSimulator>();
            if (_hands == null) _hands = gameObject.AddComponent<DesktopHandSimulator>();
            if (GetComponent<MechWalkSway>() == null) gameObject.AddComponent<MechWalkSway>();
            _suspension = GetComponent<MechWalkSway>();
            _body = GetComponent<Rigidbody>();
            _previousStepPosition = transform.position;
            _health = GetComponent<MechHealth>();
            var camera = GetComponentInChildren<Camera>();
            _camera = camera != null ? camera.transform : null;
            _yaw = transform.eulerAngles.y;
            weapon = GetComponentInChildren<MechWeapon>();
            if (camera != null) xrView = camera.gameObject.AddComponent<XrSeatedView>();
        }

        private void Update()
        {
            // Desktop controls must not override headset tracking or future VR input.
            if (!BattleFlow.AllowsCombat)
            {
                ReleaseControls();
                return;
            }
            if (XRSettings.isDeviceActive)
            {
                ReadXrControls();
                return;
            }
            _movement = Vector2.zero;
            sprintHeld = false;
            bool capture = false, escape = false, block = false;
            Vector2 look = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null)
            {
                escape = keyboard.escapeKey.wasPressedThisFrame;
                sprintHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                _movement.x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                            - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
                _movement.y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                            - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
            }
            if (mouse != null)
            {
                capture = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;
                block = mouse.rightButton.isPressed;
                look = mouse.delta.ReadValue() * mouseSensitivity;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            escape = Input.GetKeyDown(KeyCode.Escape);
            sprintHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            capture = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1);
            block = Input.GetMouseButton(1);
            look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * mouseSensitivity * 10f;
            _movement = new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
#endif
            if (AngelDebugControls.PointerOverButton) { capture = false; block = false; look = Vector2.zero; }
            if (escape || (_health != null && _health.IsDead)) ReleaseControls();
            else if (capture && Application.isFocused)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (Cursor.lockState != CursorLockMode.Locked || !Application.isFocused)
            {
                _movement = Vector2.zero;
                if (_health != null) _health.AtFieldActive = false;
                return;
            }
            if (_hands != null && _hands.Editing) look = Vector2.zero;
            _yaw += look.x;
            _pitch = Mathf.Clamp(_pitch - look.y, -75f, 75f);
            if (_camera != null) _camera.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            if (_health != null) _health.AtFieldActive = block && !_health.IsDead;
            _movement = Vector2.ClampMagnitude(_movement, 1f);
        }

        private void FixedUpdate()
        {
            Vector3 travelled = _body.position - _previousStepPosition;
            _previousStepPosition = _body.position;
            travelled.y = 0f;

            if (!BattleFlow.AllowsCombat)
            {
                _movement = Vector2.zero;
                _body.linearVelocity = Vector3.zero;
                return;
            }
            _body.MoveRotation(Quaternion.Euler(0f, _yaw, 0f));
            float targetSpeed = moveSpeed * (sprintHeld ? sprintMultiplier : 1f);
            Vector3 move = (_health != null && _health.IsDead) ? Vector3.zero
                : Quaternion.Euler(0f, _yaw, 0f) * new Vector3(_movement.x, 0f, _movement.y) * targetSpeed;
            bool canMove = Application.isFocused
                && (XRSettings.isDeviceActive || Cursor.lockState == CursorLockMode.Locked)
                && (_health == null || !_health.IsDead);
            _body.linearVelocity = canMove
                ? Vector3.MoveTowards(_body.linearVelocity, move,
                    (move.sqrMagnitude > 0.01f ? acceleration * (sprintHeld ? 1.4f : 1f) : braking) * Time.fixedDeltaTime)
                : Vector3.zero;
            float actualDistance = canMove && travelled.magnitude < 0.5f ? travelled.magnitude : 0f;
            GaitDistance += actualDistance;
            float actualSpeed = actualDistance / Time.fixedDeltaTime;
            SprintBlend = canMove ? Mathf.InverseLerp(moveSpeed, moveSpeed * sprintMultiplier, actualSpeed) : 0f;
            float stepLength = Mathf.Max(0.1f, Mathf.Lerp(strideLength, sprintStrideLength, SprintBlend));
            float progress = actualDistance / stepLength;
            stepProgress += progress;
            GaitPhase += progress * Mathf.PI;
            if (stepProgress >= 1f)
            {
                stepProgress %= 1f;
                Vector3 direction = travelled.normalized;
                Vector3 lateral = Vector3.Cross(Vector3.up, direction);
                Vector3 contact = _body.position + direction * .68f + lateral * (.53f * footSide);
                footSide = -footSide;
                Footstep?.Invoke(contact, direction, SprintBlend);
                _suspension?.NotifyFootstep(Mathf.Clamp01(actualSpeed / Mathf.Max(0.1f, moveSpeed)), SprintBlend);
                CombatAudio.PlayFootstep(SprintBlend);
                haptics?.Play(SprintBlend > .35f ? HapticEvents.SprintStep : HapticEvents.Footstep);
                motionController?.AddImpactKick(Mathf.Lerp(1f, 1.5f, SprintBlend), 0f);
            }
        }

        private void ReadXrControls()
        {
            var left = new QuestControllerInput(XRNode.LeftHand);
            var right = new QuestControllerInput(XRNode.RightHand);
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!Application.isFocused || _health == null || _health.IsDead ||
                !head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || !tracked)
            {
                ReleaseControls();
                xrTurnLatched = xrStrikeLatched = xrUltimateLatched = true;
                return;
            }

            Vector2 move = left.Stick;
            _movement = move.sqrMagnitude < .04f ? Vector2.zero : Vector2.ClampMagnitude(move, 1f);
            sprintHeld = left.Pressed(CommonUsages.primary2DAxisClick, "thumbstickClicked");
            _health.AtFieldActive = left.Trigger;

            Vector2 turn = right.Stick;
            if (Mathf.Abs(turn.x) < .3f) xrTurnLatched = false;
            if (!xrTurnLatched && Mathf.Abs(turn.x) > .7f)
            {
                xrTurnLatched = true;
                _yaw += 30f * Mathf.Sign(turn.x);
            }

            bool attack = right.Trigger;
            bool ultimate = right.Pressed(CommonUsages.secondaryButton, "secondaryButton");
            if (xrView != null && xrView.TryGetHandPose(XRNode.RightHand, out var origin, out var rotation))
            {
                weapon?.SetXrAim(rotation);
                Vector3 aim = rotation * Vector3.forward;
                if (attack && !xrStrikeLatched) weapon?.StrikeFromXr(origin, aim, false);
                if (ultimate && !xrUltimateLatched) weapon?.StrikeFromXr(origin, aim, true);
            }
            xrStrikeLatched = attack;
            xrUltimateLatched = ultimate;
        }

        private void ReleaseControls()
        {
            sprintHeld = false;
            SprintBlend = 0f;
            _movement = Vector2.zero;
            if (_health != null) _health.AtFieldActive = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseControls();
        }

        private void OnDisable()
        {
            ReleaseControls();
        }
    }
}
