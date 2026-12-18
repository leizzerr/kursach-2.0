using EvaVr.Haptics;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR;

namespace EvaVr.Combat
{
    public class AngelController : MonoBehaviour, IDamageable
    {
        public enum State { Idle, Telegraph, Attack, Cooldown, Dead, Arming }
        [SerializeField] private float bodyHealth = 1350f;
        [SerializeField] private float telegraphDuration = 1.2f;
        [SerializeField] private float cooldownDuration = 2f;
        [SerializeField] private float attackRange = 3.8f;
        [SerializeField] private float attackRadius = 1.2f;
        [SerializeField] private float attackDamage = 58f;
        [SerializeField] private float poleDamage = 92f;
        [SerializeField, Range(.05f, .95f)] private float poleHealthThreshold = .65f;
        [SerializeField] private float walkSpeed = 1.5f;
        [SerializeField] private float turnSpeed = 100f;
        private const float PullDuration = 1.55f;
        internal const float PoleGripHeight = 3.1f;
        internal const float PoleReach = 3.1f;
        internal const float PullRelease = .46f;
        public float MaxHealth => bodyHealth;
        public float CurrentHealth { get; private set; }
        public bool HasPole { get; private set; }
        internal Transform SelectedPole { get; private set; }
        internal Vector3 PoleOrigin { get; private set; }
        internal Quaternion PoleRestRotation { get; private set; }
        internal float ArmingProgress { get; private set; }
        private Transform[] _poles;
        private float EffectiveRange => attackRange + (HasPole ? 2f : 0f);
        private float Windup => Mathf.Max(.2f, telegraphDuration) + (HasPole ? .24f : 0f);
        private float SwingDuration => HasPole ? .92f : .54f;
        private float ContactDelay => HasPole ? .42f : .23f;

        internal void RegisterPoles(Transform[] poles) => _poles = poles;

        public bool DebugStopped { get; private set; }
        public bool IsWalking { get; private set; }
        public float WalkDistance { get; private set; }
        public float LastImpactTime { get; private set; } = float.NegativeInfinity;
        public Vector3 LastImpactDirection { get; private set; }
        public bool LastImpactWasCore { get; private set; }

        public void ReportImpact(Vector3 point, Vector3 direction, bool coreHit)
        {
            LastImpactTime = Time.time;
            LastImpactDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
            LastImpactWasCore = coreHit;
            SpearHitEffect.Spawn(point, LastImpactDirection, coreHit);
        }
        public UnityEvent OnAttackTelegraphed;
        public UnityEvent OnAttackLaunched;
        public UnityEvent OnCoreExposed;
        public UnityEvent OnDeath;
        public State CurrentState { get; private set; } = State.Idle;
        public float TimeUntilAttack => CurrentState == State.Telegraph ? Mathf.Max(0f, _stateTimer) : 0f;
        public Vector3 AttackAimPoint => _aimPoint;
        public float AttackRadius => attackRadius + (HasPole ? .65f : 0f);
        public float TelegraphProgress => CurrentState == State.Telegraph
            ? 1f - Mathf.Clamp01(_stateTimer / Windup) : 0f;
        internal float ContactProgress => ContactDelay / SwingDuration;
        private const float GroundContactHold = .09f;
        private const float ClashHold = .17f;
        private float clashTime = float.NegativeInfinity;
        private float hullHoldUntil = float.NegativeInfinity;
        private bool parried;
        internal float ClashAge => Time.time - clashTime;
        internal bool Parried => parried;
        internal event System.Action<Vector3> PoleImpact;

        internal bool ContactResolved { get; private set; }
        internal Vector3 AttackContactPoint => ContactResolved ? _contactPoint : FindContact(CanHitTarget());
        private SnowStrikeBurst _snowStrike;
        public float AttackProgress => CurrentState == State.Attack ? 1f - Mathf.Clamp01(_stateTimer / SwingDuration) : 0f;
        public float RecoveryProgress => CurrentState == State.Cooldown
            ? 1f - Mathf.Clamp01(_stateTimer / Mathf.Max(.01f, cooldownDuration + (parried ? 1f : 0f))) : 0f;
        private float _stateTimer;
        private MechHealth _target;
        private Vector3 _aimPoint, _contactPoint;
        private Transform _targetEye;
        private CapsuleCollider _targetHull;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _tint;
        private string _lastResult = "";
        private float _resultUntil;

        private void Awake()
        {
            CurrentHealth = MaxHealth;
            _target = FindFirstObjectByType<MechHealth>();
            if (_target != null)
            {
                _targetEye = _target.GetComponentInChildren<Camera>()?.transform;
                _targetHull = _target.GetComponent<CapsuleCollider>();
            }
            _renderers = GetComponentsInChildren<Renderer>();
            _tint = new MaterialPropertyBlock();
            gameObject.AddComponent<AngelAttackMarker>();
            if (Application.isEditor || Debug.isDebugBuild) gameObject.AddComponent<AngelDebugControls>();
        }

        public void ToggleDebugStop()
        {
            if (!(Application.isEditor || Debug.isDebugBuild) || CurrentState == State.Dead) return;
            DebugStopped = !DebugStopped;
            IsWalking = false;
            if (CurrentState == State.Arming) return;
            // Cancel a pending strike; resuming starts a fresh warning, never an instant hit.
            CurrentState = State.Idle;
            clashTime = float.NegativeInfinity;
            parried = false;
            _stateTimer = 0f;
            SetTint(Color.white);
        }

        private static float GroundDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal) =>
            ApplyDamage(amount, hitPoint, hitNormal, false);

        internal void TakeCoreDamage(float amount, float capacity, Vector3 hitPoint, Vector3 hitNormal) =>
            ApplyDamage(amount * (MaxHealth / Mathf.Max(1f, capacity)) *
                (parried && CurrentState == State.Cooldown ? 1.25f : 1f), hitPoint, hitNormal, true);

        private void ApplyDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, bool core)
        {
            if (!BattleFlow.AllowsCombat || CurrentState == State.Dead || amount <= 0f) return;
            ReportImpact(hitPoint, hitNormal, core);
            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            if (CurrentHealth > 0f) return;
            CurrentState = State.Dead;
            SetTint(new Color(0.18f, 0.18f, 0.18f));
            OnDeath?.Invoke();
        }

        private void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude <= .01f) return;
            // Imported Angel faces local -Z.
            var facing = Quaternion.LookRotation(-direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * Time.deltaTime);
        }

        private void WalkToward(Vector3 direction, float stopAt, float speed)
        {
            Vector3 before = transform.position;
            Vector3 next = before + direction.normalized * Mathf.Min(speed * Time.deltaTime, direction.magnitude - stopAt);
            float limit = HasPole || CurrentState == State.Arming ? 30.3f : 18.3f;
            next.x = Mathf.Clamp(next.x, -limit, limit);
            next.z = Mathf.Clamp(next.z, -limit, limit);
            transform.position = next;
            float moved = GroundDistance(before, next);
            WalkDistance += moved;
            IsWalking = moved > .00001f;
        }

        private bool TryBeginArming()
        {
            if (SelectedPole != null || _poles == null || CurrentHealth > MaxHealth * poleHealthThreshold) return false;
            float best = float.PositiveInfinity;
            foreach (var pole in _poles)
            {
                float distance = GroundDistance(pole.position, transform.position);
                if (distance >= best) continue;
                best = distance;
                SelectedPole = pole;
            }
            if (SelectedPole == null) return false;
            PoleOrigin = SelectedPole.position;
            PoleRestRotation = SelectedPole.rotation;
            CurrentState = State.Arming;
            SetTint(Color.white);
            Debug.Log("[Angel] Ангел идёт к столбу");
            return true;
        }

        private void ArmWithPole()
        {
            Vector3 direction = Vector3.ProjectOnPlane(PoleOrigin - transform.position, Vector3.up);
            if (ArmingProgress == 0f)
            {
                Face(direction);
                if (direction.magnitude > 2.205f)
                {
                    WalkToward(direction, 2.2f, walkSpeed * 3f);
                    return;
                }
                if (direction.sqrMagnitude > .01f && Vector3.Angle(-transform.forward, direction) > 6f) return;
            }
            float before = ArmingProgress;
            ArmingProgress = Mathf.Clamp01(before + Time.deltaTime / PullDuration);
            if (before < PullRelease && ArmingProgress >= PullRelease)
            {
                if (SelectedPole.TryGetComponent<Collider>(out var plantedCollider))
                    plantedCollider.enabled = false;
                CombatAudio.Play(CombatAudio.Cue.SpearBreak);
                SpearHitEffect.Spawn(PoleOrigin + Vector3.up * .14f, Vector3.down, false);
            }
            if (ArmingProgress < 1f) return;
            HasPole = true;
            CurrentState = State.Idle;
            Debug.Log("[Angel] Ангел вырвал столб");
        }

        private void Update()
        {
            IsWalking = false;
            if (!BattleFlow.AllowsCombat)
            {
                if (BattleFlow.Instance?.CurrentPhase == BattleFlow.Phase.Lost && ContactResolved)
                    FinishLethalSwing(BattleFlow.Instance.DefeatAge);
                return;
            }
            if (CurrentState == State.Dead || DebugStopped) return;
            if (_target == null || _target.IsDead)
            {
                CurrentState = State.Idle;
                SetTint(Color.white);
                return;
            }
            if ((CurrentState == State.Idle || CurrentState == State.Cooldown) && TryBeginArming()) return;
            if (CurrentState == State.Arming)
            {
                ArmWithPole();
                return;
            }
            if (CurrentState == State.Idle)
            {
                Vector3 direction = _target.transform.position - transform.position;
                direction.y = 0f;
                Face(direction);
                if (direction.magnitude > EffectiveRange + .005f)
                {
                    WalkToward(direction, EffectiveRange, walkSpeed);
                    return;
                }
                if (direction.sqrMagnitude > 0.01f
                    && Vector3.Angle(-transform.forward, direction) > 12f) return;
                _aimPoint = _target.transform.position; // Attack aims at the warning position; stepping away dodges it.
                CurrentState = State.Telegraph;
                _stateTimer = Windup;
                SetTint(new Color(1f, 0.55f, 0.05f));
                CombatAudio.Play(CombatAudio.Cue.Warning);
                _target.PlayHaptic(HapticEvents.AttackWarning);
                OnAttackTelegraphed?.Invoke();
                return;
            }
            if (CurrentState == State.Attack && (ClashAge < ClashHold || Time.time < hullHoldUntil)) return;
            _stateTimer -= Time.deltaTime;
            if (CurrentState == State.Attack && !ContactResolved && _stateTimer <= SwingDuration - ContactDelay)
            {
                // Retain the contact pose for the frame that applies damage, even across a frame hitch.
                _stateTimer = SwingDuration - ContactDelay;
                ResolveContact();
                return;
            }
            if (_stateTimer > 0f) return;
            switch (CurrentState)
            {
                case State.Telegraph:
                    CurrentState = State.Attack;
                    _stateTimer = SwingDuration;
                    ContactResolved = false;
                    clashTime = hullHoldUntil = float.NegativeInfinity;
                    parried = false;
                    SetTint(Color.red);
                    CombatAudio.Play(CombatAudio.Cue.Attack);
                    OnAttackLaunched?.Invoke();
                    break;
                case State.Attack:
                    CurrentState = State.Cooldown;
                    _stateTimer = cooldownDuration + (parried ? 1f : 0f);
                    SetTint(new Color(0.4f, 0.8f, 1f));
                    OnCoreExposed?.Invoke();
                    break;
                case State.Cooldown:
                    CurrentState = State.Idle;
                    SetTint(Color.white);
                    break;
            }
        }

        private void FinishLethalSwing(float age)
        {
            if (age < .12f || (CurrentState != State.Attack && CurrentState != State.Cooldown)) return;
            _stateTimer -= Time.unscaledDeltaTime;
            if (_stateTimer > 0f) return;
            if (CurrentState == State.Attack)
            {
                CurrentState = State.Cooldown;
                _stateTimer = cooldownDuration;
            }
            else
            {
                CurrentState = State.Idle;
                SetTint(Color.white);
            }
        }

        private bool CanHitTarget() => _target != null && !_target.IsDead
            && GroundDistance(_target.transform.position, _aimPoint) <= AttackRadius
            && GroundDistance(transform.position, _target.transform.position) <= EffectiveRange + .5f;

        internal bool TryGetPendingBlockPoint(out Vector3 point)
        {
            bool pending = CurrentState == State.Telegraph || (CurrentState == State.Attack && !ContactResolved);
            if (pending && _target != null && _target.AtFieldActive && CanHitTarget())
            {
                point = FindContact(true);
                return true;
            }
            point = default;
            return false;
        }

        private Vector3 FindContact(bool hit)
        {
            if (!hit && gameObject.scene.name == BattleFlow.VisualArena)
            {
                Vector3 foot = transform.position;
                Vector3 direction = Vector3.ProjectOnPlane(_aimPoint - foot, Vector3.up);
                // The pole carries the swing farther than the palm can reach on a downstroke.
                Vector3 ground = foot + Vector3.ClampMagnitude(direction, HasPole ? 4.65f : 2.55f);
                ground.y = .10f;
                return ground;
            }
            Vector3 basePoint = hit ? _target.transform.position : _aimPoint;
            Vector3 towardAngel = Vector3.ProjectOnPlane(transform.position - basePoint, Vector3.up);
            float separation = towardAngel.magnitude;
            towardAngel = separation > .01f ? towardAngel / separation : transform.forward;
            float hullRadius = _targetHull != null
                ? _targetHull.radius * Mathf.Max(_targetHull.transform.lossyScale.x, _targetHull.transform.lossyScale.z)
                : .8f;
            bool blocked = hit && _target.AtFieldActive;
            float front = blocked ? Mathf.Min(AtFieldVisual.StandOff, separation * .57f) : hullRadius;
            float shoulderHeight = _targetEye != null && _target != null
                ? _targetEye.position.y - _target.transform.position.y - .75f : 4.25f;
            return basePoint + Vector3.up * shoulderHeight + towardAngel * front;
        }

        private void ResolveContact()
        {
            bool hit = CanHitTarget();
            _contactPoint = FindContact(hit);
            ContactResolved = true;
            if (hit)
            {
                bool blocked = _target.AtFieldActive;
                Vector3 direction = Vector3.ProjectOnPlane(_target.transform.position - transform.position, Vector3.up).normalized;
                if (blocked && HasPole)
                {
                    clashTime = Time.time;
                    parried = _target.CanParryPole;
                }
                _target.ReceiveHit(HasPole ? poleDamage : attackDamage, _contactPoint, direction, HasPole, parried);
                if (HasPole) PoleImpact?.Invoke(_contactPoint);
                if (!blocked)
                {
                    hullHoldUntil = Time.time + (HasPole ? .12f : .07f);
                    SpearHitEffect.SpawnHullHit(_contactPoint, direction, HasPole);
                }
                else if (HasPole) SpearHitEffect.Spawn(_contactPoint, direction, false);
                _lastResult = parried ? "Точный блок! Ядро открыто дольше"
                    : blocked ? "Блок! Контратакуй копьём" : "Ангел попал — блокируй или отходи";
            }
            else
            {
                if (gameObject.scene.name == BattleFlow.VisualArena)
                {
                    hullHoldUntil = Time.time + GroundContactHold;
                    if (_snowStrike == null) _snowStrike = gameObject.AddComponent<SnowStrikeBurst>();
                    _snowStrike.Emit(_contactPoint, _aimPoint - transform.position, HasPole);
                }
                _lastResult = "Уклонение! Контратакуй копьём";
            }
            _resultUntil = Time.time + 1.6f;
            Debug.Log($"[Angel] {_lastResult}");
        }

        private void SetTint(Color color)
        {
            if (_renderers == null) return;
            foreach (var renderer in _renderers)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(_tint);
                _tint.SetColor("_BaseColor", color);
                _tint.SetColor("_Color", color);
                renderer.SetPropertyBlock(_tint);
            }
        }

        private void OnGUI()
        {
            if (!BattleFlow.AllowsCombat || XRSettings.isDeviceActive) return;
            var cockpit = _target != null ? _target.GetComponent<EvaVr.Player.CockpitInterior>() : null;
            if (cockpit != null && cockpit.IsReady) return;
            string text = CurrentState == State.Dead ? "АНГЕЛ ПОВЕРЖЕН"
                : CurrentState == State.Arming ? "АНГЕЛ ТЯНЕТСЯ К СТОЛБУ"
                : CurrentState == State.Telegraph ? $"УДАР ЧЕРЕЗ {Mathf.Max(0f, _stateTimer):0.0} с — ПКМ или отойди в сторону"
                : Time.time < _resultUntil ? _lastResult
                : CurrentState == State.Cooldown ? "Окно для контратаки — ЛКМ" : "";
            if (text.Length == 0) return;
            Color old = GUI.color;
            float x = Mathf.Max(8f, (Screen.width - 520f) * 0.5f);
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.DrawTexture(new Rect(x, 112, 520, 40), Texture2D.whiteTexture);
            GUI.color = CurrentState == State.Telegraph ? new Color(1f, 0.7f, 0.2f) : Color.white;
            GUI.Label(new Rect(x + 12, 120, 500, 25), text);
            GUI.color = old;
        }
    }
}
