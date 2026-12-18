using UnityEngine;
using UnityEngine.XR;
using EvaVr.Haptics;
using EvaVr.Motion;

namespace EvaVr.Combat
{
    public class MechHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] private float maxHealth = 300f;
        [SerializeField] private MonoBehaviour hapticFeedbackBehaviour;
        [SerializeField] private MechMotionController motionController;
        private bool _atFieldActive;
        private float _fieldRaisedAt = float.NegativeInfinity;
        public bool AtFieldActive
        {
            get => _atFieldActive;
            set
            {
                if (value && !_atFieldActive) _fieldRaisedAt = Time.time;
                _atFieldActive = value;
            }
        }
        internal bool CanParryPole => AtFieldActive && Time.time - _fieldRaisedAt <= .18f;
        internal bool LastBlockWasHeavy { get; private set; }
        internal bool LastBlockWasParry { get; private set; }
        public float CurrentHealth { get; private set; }
        public float MaxHealth => maxHealth;
        public bool IsDead => CurrentHealth <= 0f;
        internal Vector3 FatalHitDirection { get; private set; }
        public float LastBlockTime { get; private set; } = float.NegativeInfinity;
        public Vector3 LastBlockDirection { get; private set; }
        internal Vector3 LastBlockPoint { get; private set; }
        private IHapticFeedback _haptics;
        private float _flashUntil;
        private bool _lastHitBlocked;
        private void Awake()
        {
            CurrentHealth = maxHealth;
            AtFieldActive = false;
            _haptics = BhapticsFeedback.Resolve(hapticFeedbackBehaviour, this);
            if (GetComponent<AtFieldVisual>() == null) gameObject.AddComponent<AtFieldVisual>();
        }

        internal void PlayHaptic(string eventKey) => _haptics?.Play(eventKey);

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal) =>
            ReceiveHit(amount, hitPoint, hitNormal, false, false);

        internal void ReceiveHit(float amount, Vector3 hitPoint, Vector3 hitNormal, bool heavy, bool parry)
        {
            if (!BattleFlow.AllowsCombat || IsDead || amount <= 0f) return;
            bool blocked = AtFieldActive;
            if (blocked)
            {
                LastBlockTime = Time.time;
                LastBlockWasHeavy = heavy;
                LastBlockWasParry = parry;
                LastBlockDirection = hitNormal;
                LastBlockPoint = hitPoint;
            }
            var cockpit = GetComponent<EvaVr.Player.CockpitInterior>();
            if (!blocked)
            {
                GetComponent<EvaVr.Player.MechWalkSway>()?.NotifyHullHit(hitNormal, heavy);
                cockpit?.FlashHullImpact(hitNormal, heavy);
            }
            CombatAudio.Play(blocked ? (heavy ? CombatAudio.Cue.PoleClash : CombatAudio.Cue.Block) : CombatAudio.Cue.Damage);
            float applied = parry ? 0f : blocked ? amount * 0.15f : amount;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - applied);
            _lastHitBlocked = blocked;
            _flashUntil = Time.time + 0.6f;
            cockpit?.ShowCombatMessage(
                parry ? "ТОЧНЫЙ БЛОК · ЯДРО ОТКРЫТО" : blocked ? $"БЛОК · УРОН {applied:0.0}" : $"ПОПАДАНИЕ · УРОН {applied:0.0}", 1.5f);
            _haptics?.Play(parry ? HapticEvents.Parry : blocked ? HapticEvents.AtFieldBlock
                : hitPoint.y > transform.position.y ? HapticEvents.HitHead : HapticEvents.HitChest);
            float kick = blocked ? (heavy ? (parry ? 13f : 23f) : applied * .3f) : applied;
            motionController?.AddImpactKick(-kick * 0.05f, Random.Range(-1f, 1f) * kick * 0.05f);
            if (IsDead)
            {
                FatalHitDirection = hitNormal;
                AtFieldActive = false;
            }
            Debug.Log($"[Combat] {(blocked ? "Блок" : "Попадание")}: урон {applied:0.0}, здоровье {CurrentHealth:0.0}/{maxHealth:0}");
        }

        private void OnGUI()
        {
            if (!BattleFlow.AllowsCombat || XRSettings.isDeviceActive) return;
            Color old = GUI.color;
            var cockpit = GetComponent<EvaVr.Player.CockpitInterior>();
            if (cockpit != null && cockpit.IsReady)
            {
                GUI.color = old;
                return;
            }
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.DrawTexture(new Rect(8, 8, 420, 95), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(18, 14, 400, 25), $"Здоровье: {CurrentHealth:0.0} / {maxHealth:0}");
            GUI.Label(new Rect(18, 40, 400, 25), AtFieldActive ? "AT-поле активно — блокирует 85% урона" : "Удерживай ПКМ — AT-поле");
            GUI.Label(new Rect(18, 66, 400, 25), IsDead ? "Мех уничтожен."
                : Time.time < _flashUntil ? (_lastHitBlocked ? "Удар заблокирован" : "Получен урон!")
                : "Мышь — обзор · Esc — освободить курсор");
            GUI.color = old;
        }

    }
}
