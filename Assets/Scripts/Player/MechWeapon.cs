using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine.XR;
using EvaVr.Combat;
using EvaVr.Haptics;
using EvaVr.Motion;

namespace EvaVr.Player
{
    /// <summary>Mouse-driven practice swing without a headset; controller-aimed strike in VR.</summary>
    [RequireComponent(typeof(Collider))]
    public class MechWeapon : MonoBehaviour
    {
        [SerializeField] private float damage = 40f;
        [SerializeField] private MonoBehaviour hapticFeedbackBehaviour;
        [SerializeField] private MechMotionController motionController;
        [SerializeField] private bool desktopMouseControl = true;
        [SerializeField] private float swingDuration = 0.45f;
        [SerializeField] private float desktopReach = 2.2f;

        private DesktopHandSimulator _hands;
        private Transform _pivot;
        private Camera _camera;
        private MechHealth _health;
        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private float _swingTime;
        private bool _swinging;
        private SpearUltimate _ultimate;
        public bool IsSwinging => _swinging || (_ultimate != null && _ultimate.IsPlaying);

        internal void EnableUltimate()
        {
            _ultimate = gameObject.AddComponent<SpearUltimate>();
        }
        private bool _strikeApplied;
        private float _lastVrHitTime = float.NegativeInfinity;
        private string _message = "";
        private float _messageUntil;
        private bool DesktopMode => desktopMouseControl && !XRSettings.isDeviceActive;

        private IHapticFeedback haptics;

        private void Awake()
        {
            haptics = BhapticsFeedback.Resolve(hapticFeedbackBehaviour, this);
            _health = GetComponentInParent<MechHealth>();
            _pivot = transform.parent;
            _camera = GetComponentInParent<Camera>();
            if (_pivot != null)
            {
                _restPosition = _pivot.localPosition;
                _restRotation = _pivot.localRotation;
            }
            if (_pivot != null)
                gameObject.AddComponent<MechArmVisual>().Initialize(_pivot, GetComponent<Renderer>());
        }

        private void Update()
        {
            if (_hands == null && _health != null) _hands = _health.GetComponent<DesktopHandSimulator>();
            if (!BattleFlow.AllowsCombat)
            {
                CancelSwing();
                return;
            }
            if (!DesktopMode || _pivot == null || _camera == null ||
                (_ultimate != null && _ultimate.IsPlaying)) return;
            bool pressed = false;
#if ENABLE_INPUT_SYSTEM
            pressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            pressed = Input.GetMouseButtonDown(0);
#endif
            if (AngelDebugControls.PointerOverButton) pressed = false;
            if (pressed && !_swinging && Cursor.lockState == CursorLockMode.Locked
                && Application.isFocused && (_health == null || (!_health.IsDead && !_health.AtFieldActive)))
            {
                _restPosition = _pivot.localPosition;
                _restRotation = _pivot.localRotation;
                _swingTime = 0f;
                _swinging = true;
                CombatAudio.Play(CombatAudio.Cue.Swing);
                _strikeApplied = false;
            }
            if (!_swinging) return;

            _swingTime += Time.deltaTime;
            float progress = Mathf.Clamp01(_swingTime / Mathf.Max(0.1f, swingDuration));
            Vector3 offset;
            Vector3 angles;
            if (progress < 0.25f)
            {
                float t = Mathf.SmoothStep(0f, 1f, progress / 0.25f);
                offset = Vector3.Lerp(Vector3.zero, new Vector3(0.04f, -0.03f, -0.25f), t);
                angles = Vector3.Lerp(Vector3.zero, new Vector3(-5f, 4f, 0f), t);
            }
            else if (progress < 0.55f)
            {
                float t = Mathf.SmoothStep(0f, 1f, (progress - 0.25f) / 0.30f);
                offset = Vector3.Lerp(new Vector3(0.04f, -0.03f, -0.25f), new Vector3(-0.10f, 0.02f, 0.9f), t);
                angles = Vector3.Lerp(new Vector3(-5f, 4f, 0f), new Vector3(5f, -8f, 0f), t);
            }
            else
            {
                float t = Mathf.SmoothStep(0f, 1f, (progress - 0.55f) / 0.45f);
                offset = Vector3.Lerp(new Vector3(-0.10f, 0.02f, 0.9f), Vector3.zero, t);
                angles = Vector3.Lerp(new Vector3(5f, -8f, 0f), Vector3.zero, t);
            }
            _pivot.localPosition = _restPosition + offset;
            _pivot.localRotation = _restRotation * Quaternion.Euler(angles);
            if (progress >= 0.5f && !_strikeApplied)
            {
                _strikeApplied = true;
                DesktopStrike();
            }
            if (progress >= 1f)
            {
                _swinging = false;
                _pivot.localPosition = _restPosition;
                _pivot.localRotation = _restRotation;
            }
        }

        private void DesktopStrike()
        {
            if (_health != null && (_health.IsDead || _health.AtFieldActive)) return;
            Vector3 origin = _camera.transform.position;
            Vector3 direction = _camera.transform.forward;
            float reach = desktopReach;
            if (_hands != null && _hands.Active)
            {
                Transform spear = null;
                foreach (var child in _pivot.GetComponentsInChildren<Transform>())
                    if (child.name == "Spear_Visual") { spear = child; break; }
                if (spear == null) return;
                origin = spear.position;
                direction = spear.up;
                reach = 2.4f * spear.lossyScale.y;
            }
            bool hit = TrySpearStrike(origin, direction, reach, .18f, damage, out _);
            if (!hit) ShowMessage("Промах — подойди ближе к Ангелу");
        }

        internal bool TrySpearStrike(Vector3 origin, Vector3 direction, float reach,
            float radius, float amount, out Vector3 point, bool strikeRecoil = true)
        {
            point = origin + direction * reach;
            if (!BattleFlow.AllowsCombat || (_health != null && (_health.IsDead || _health.AtFieldActive)))
                return false;
            var hits = Physics.SphereCastAll(origin, radius, direction, reach, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            AngelController closestAngel = null;
            IDamageable target = null;
            foreach (var hit in hits)
            {
                var angel = hit.collider.GetComponentInParent<AngelController>();
                if (angel == null || angel.CurrentState == AngelController.State.Dead) continue;
                if (closestAngel != null && angel != closestAngel) continue;
                var candidate = hit.collider.GetComponentInParent<IDamageable>();
                if (candidate == null) continue;
                if (closestAngel == null || candidate is AngelCore)
                {
                    closestAngel = angel;
                    target = candidate;
                    point = hit.point;
                }
                if (candidate is AngelCore) break;
            }
            if (target == null) return false;
            ApplyHit(target, point, direction, amount, strikeRecoil);
            ShowMessage(closestAngel.CurrentState == AngelController.State.Dead
                ? "Ангел повержен" : target is AngelCore ? $"Попадание в ядро: {amount:0}" : $"Попадание в корпус: {amount:0}");
            return true;
        }

        internal void SetXrAim(Quaternion rotation)
        {
            if (_pivot != null) _pivot.rotation = rotation * _restRotation;
        }

        internal void StrikeFromXr(Vector3 origin, Vector3 direction, bool ultimate)
        {
            if (!XRSettings.isDeviceActive || !BattleFlow.AllowsCombat || _health == null ||
                _health.IsDead || _health.AtFieldActive || Time.time - _lastVrHitTime < .35f) return;
            if (ultimate && _ultimate == null) return;
            _lastVrHitTime = Time.time;
            if (ultimate)
            {
                _ultimate.StrikeFromXr(origin, direction);
                return;
            }
            CombatAudio.Play(CombatAudio.Cue.Swing);
            TrySpearStrike(origin, direction, desktopReach, .18f, damage, out _);
        }

        private void ApplyHit(IDamageable target, Vector3 point, Vector3 direction, float amount, bool strikeRecoil = true)
        {
            if (!BattleFlow.AllowsCombat) return;
            CombatAudio.Play(target is AngelCore ? CombatAudio.Cue.CoreHit : CombatAudio.Cue.KnifeHit);
            target.TakeDamage(amount, point, direction);
            if (strikeRecoil)
                PlayRecoil(-1.5f, target is AngelCore ? HapticEvents.CoreHit : HapticEvents.WeaponRecoilHands);
        }

        internal void PlayRecoil(float pitch, string eventKey)
        {
            if (eventKey != null) haptics?.Play(eventKey);
            motionController?.AddImpactKick(pitch, 0f);
        }

        private void ShowMessage(string message)
        {
            _message = message;
            _messageUntil = Time.time + 1.5f;
            if (_health != null)
                _health.GetComponent<CockpitInterior>()?.ShowCombatMessage(message, 1.5f);
            Debug.Log($"[Knife] {message}");
        }

        private void OnGUI()
        {
            if (!BattleFlow.AllowsCombat || !DesktopMode) return;
            var cockpit = _health != null ? _health.GetComponent<CockpitInterior>() : null;
            if (cockpit != null && cockpit.IsReady) return;
            Color previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.DrawTexture(new Rect(8, Screen.height - 95, 470, 75), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(16, Screen.height - 55, 450, 25), $"ЛКМ — удар копьём (дистанция до {desktopReach:0.0} м)");
            if (Time.time < _messageUntil)
                GUI.Label(new Rect(16, Screen.height - 85, 450, 25), _message);
            GUI.color = previousColor;
        }

        private void OnDisable() => CancelSwing();

        private void CancelSwing()
        {
            if (_pivot != null && _swinging)
            {
                _pivot.localPosition = _restPosition;
                _pivot.localRotation = _restRotation;
            }
            _swinging = false;
        }
    }
}
