using EvaVr.Haptics;
using EvaVr.Combat;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EvaVr.Player
{
    [DefaultExecutionOrder(160)]
    [RequireComponent(typeof(MechWeapon))]
    internal sealed class SpearUltimate : MonoBehaviour
    {
        private const float ContactTime = 1.12f;
        private const float Duration = 1.94f;
        private const float Reach = 7.5f;
        private const float Damage = 90f;
        private static readonly int Tint = Shader.PropertyToID("_Color");
        private static readonly Color Energy = new Color(1f, .22f, .08f);

        private MechWeapon weapon;
        private MechHealth health;
        private Transform eye, rightPivot, rightParent, spear, leftArm;
        private Vector3 rightRest, leftRest, spearRest, leftPalm, leftForearmAxis;
        private Quaternion rightRotation, leftRotation, spearRotation;
        private bool leftWasVisible;
        private bool blueHour;
        private float elapsed;
        private Vector3 impact, launch;
        private Quaternion impactOrientation;
        private Transform effects;
        private SpearImpactAfterglow aftermath;
        private Material effectMaterial;
        private MaterialPropertyBlock tint;
        private LineRenderer[] chargeLines, rings, seams, shockwaves, shards, groundWaves;

        internal bool IsPlaying { get; private set; }

        private void Awake()
        {
            weapon = GetComponent<MechWeapon>();
            blueHour = gameObject.scene.name == BattleFlow.VisualArena;
            health = GetComponentInParent<MechHealth>();
            eye = health != null ? health.GetComponentInChildren<Camera>()?.transform : null;
            rightPivot = transform.parent;
        }

        private void LateUpdate()
        {
            if (!BattleFlow.AllowsCombat || XRSettings.isDeviceActive || health == null || health.IsDead || health.AtFieldActive)
            {
                Finish();
                return;
            }

            if (!IsPlaying)
            {
                if (Application.isFocused && Cursor.lockState == CursorLockMode.Locked && ActivationPressed())
                    TryActivate();
                return;
            }

            float previous = elapsed;
            elapsed = Mathf.Min(Duration, elapsed + Time.deltaTime);
            PoseArms();
            if (previous < .24f && elapsed >= .24f) CombatAudio.Play(CombatAudio.Cue.SpearCharge);
            if (previous < ContactTime && elapsed >= ContactTime)
                Strike();
            PoseEffects();
            if (elapsed >= Duration) Finish();
        }

        private static bool ActivationPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.R);
#else
            return false;
#endif
        }

        internal bool TryActivate()
        {
            if (weapon.IsSwinging || !BattleFlow.AllowsCombat || XRSettings.isDeviceActive
                || health == null || health.IsDead || health.AtFieldActive || eye == null || rightPivot == null)
                return false;

            spear = rightPivot.Find("Mech_RightArm_Visual/Spear_Visual");
            leftArm = health.GetComponent<DesktopHandSimulator>()?.LeftArmVisual;
            if (spear == null || leftArm == null) return false;
            if (effects == null && !CreateEffects()) return false;

            Vector3 forearm = leftArm.position;
            Vector3 palm = leftArm.position + leftArm.forward * .25f;
            foreach (var part in leftArm.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (part.name == "Palm") palm = part.bounds.center;
                else if (part.name == "Forearm_MainCarapace") forearm = part.bounds.center;
            }
            leftPalm = leftArm.InverseTransformPoint(palm);
            leftForearmAxis = Quaternion.Inverse(leftArm.rotation) * (palm - forearm).normalized;
            rightParent = rightPivot.parent;
            rightRest = rightPivot.localPosition;
            rightRotation = rightPivot.localRotation;
            leftRest = leftArm.localPosition;
            leftRotation = leftArm.localRotation;
            spearRest = rightPivot.InverseTransformPoint(spear.position);
            spearRotation = Quaternion.Inverse(rightPivot.rotation) * spear.rotation;
            leftWasVisible = leftArm.parent.gameObject.activeSelf;
            leftArm.parent.gameObject.SetActive(true);
            elapsed = 0f;
            IsPlaying = true;
            effects.gameObject.SetActive(true);
            CombatAudio.Play(CombatAudio.Cue.HatchLatch);
            PoseArms();
            return true;
        }

        private void PoseArms()
        {
            float gather = Ease(elapsed, 0f, .30f);
            float lift = Ease(elapsed, .06f, .29f) * (1f - Ease(elapsed, .32f, .61f));
            float windup = Ease(elapsed, .34f, .89f);
            float thrust = Ease(elapsed, .94f, ContactTime);
            float rebound = Ease(elapsed, ContactTime + .018f, 1.28f) * (1f - Ease(elapsed, 1.30f, 1.56f));
            float lower = Ease(elapsed, 1.29f, 1.59f);
            float recover = Ease(elapsed, 1.48f, Duration);

            rightPivot.SetLocalPositionAndRotation(rightRest, rightRotation);
            Vector3 home = spear.position;
            Quaternion homeRotation = spear.rotation;
            var guard = new Vector3(.49f, -.47f, 1.29f);
            var pulled = new Vector3(.66f, -.48f, .68f);
            var extended = new Vector3(.06f, -.33f, 2.69f);
            Vector3 pose = Vector3.Lerp(Vector3.Lerp(guard, pulled, windup), extended, thrust);
            pose += new Vector3(.23f, .47f, .23f) * lift;
            pose += new Vector3(.17f, .15f, -.49f) * rebound + new Vector3(.30f, -.31f, -.49f) * lower;

            float engage = gather * (1f - recover);
            Vector3 position = Vector3.Lerp(home, eye.TransformPoint(pose), engage);

            // Raise the shaft diagonally for the second grip, then align its Y axis to the thrust.
            Quaternion aim = eye.rotation * Quaternion.Euler(
                Mathf.Lerp(72f - 26f * lift - 25f * windup, 91f, thrust) - 17f * rebound - 10f * lower,
                Mathf.Lerp(-10f - 13f * windup + 10f * lift, 0f, thrust) + 13f * rebound,
                Mathf.Lerp(26f + 33f * lift - 28f * windup, 0f, thrust) - 16f * rebound);
            Quaternion desiredSpear = Quaternion.Slerp(homeRotation, aim, engage);
            rightPivot.rotation = desiredSpear * Quaternion.Inverse(spearRotation);
            rightPivot.position += position - rightPivot.TransformPoint(spearRest);

            leftArm.SetLocalPositionAndRotation(leftRest, leftRotation);
            Vector3 leftHome = leftWasVisible ? leftArm.position : eye.TransformPoint(new Vector3(-.95f, -1.45f, .78f));
            Vector3 support = spear.position + spear.up * (.67f + .07f * thrust) - eye.right * .13f;
            float supportGrip = Ease(elapsed, .14f, .47f) * (1f - Ease(elapsed, 1.32f, 1.79f));
            Quaternion supportRotation = rightPivot.rotation * Quaternion.Euler(0f, 0f, -26f);
            Vector3 shoulder = eye.TransformPoint(new Vector3(-1.10f, -.93f, .38f));
            supportRotation = Quaternion.FromToRotation(supportRotation * leftForearmAxis, support - shoulder) * supportRotation;
            leftArm.rotation = Quaternion.Slerp(leftArm.rotation, supportRotation, supportGrip);
            Vector3 palmOffset = leftArm.TransformPoint(leftPalm) - leftArm.position;
            leftArm.position = Vector3.Lerp(leftHome, support - palmOffset, supportGrip);
        }

        internal void StrikeFromXr(Vector3 origin, Vector3 direction)
        {
            ExecuteStrike(origin, direction, Quaternion.LookRotation(direction), origin + direction * 2.75f);
        }

        private void Strike() => ExecuteStrike(eye.position, eye.forward, eye.rotation,
            eye.TransformPoint(new Vector3(0f, -.15f, 2.75f)));

        private void ExecuteStrike(Vector3 origin, Vector3 direction, Quaternion orientation, Vector3 start)
        {
            impactOrientation = orientation;
            launch = start;
            CombatAudio.Play(CombatAudio.Cue.UltimateDischarge);
            health.PlayHaptic(HapticEvents.Ultimate);
            bool didHit = weapon.TrySpearStrike(origin, direction, Reach, .52f, Damage, out impact, strikeRecoil: false);
            if (!didHit)
            {
                // Keep the broken charge ring visible when the strike misses.
                impact = origin + direction * 4.1f;
                health.GetComponent<CockpitInterior>()?.ShowCombatMessage("ПРОРЫВ AT-ПОЛЯ · ПРОМАХ", 1.25f);
            }
            var city = FindFirstObjectByType<CityImpactReaction>();
            city?.ReactToUltimate(impact, eye != null ? eye.GetComponent<Camera>() : null);
            if (didHit && blueHour)
            {
                if (aftermath == null)
                {
                    var node = new GameObject("Послесвечение ульты") { layer = 2 };
                    node.transform.SetParent(health.transform, false);
                    aftermath = node.AddComponent<SpearImpactAfterglow>();
                }
                aftermath.Begin(impact, direction);
            }
            else city?.EmitUltimateGroundDust(launch);
            weapon.PlayRecoil(-3.3f, eventKey: null);
            health.GetComponent<MechWalkSway>()?.NotifySpearDischarge();
        }

        private bool CreateEffects()
        {
            var shader = Resources.Load<Shader>("Shaders/CockpitHologram");
            if (shader == null) return false;
            effectMaterial = new Material(shader) { name = "Энергия прорыва AT-поля" };
            tint = new MaterialPropertyBlock();
            effects = new GameObject("Прорыв AT-поля — эффекты").transform;
            effects.SetParent(transform, false);
            chargeLines = new LineRenderer[4];
            rings = new LineRenderer[3];
            seams = new LineRenderer[6];
            shockwaves = new LineRenderer[2];
            shards = new LineRenderer[18];
            groundWaves = new LineRenderer[2];
            for (int i = 0; i < groundWaves.Length; i++) groundWaves[i] = Line("Волна над асфальтом", 48, true);
            for (int i = 0; i < chargeLines.Length; i++) chargeLines[i] = Line("Импульс на древке", 9, false);
            for (int i = 0; i < rings.Length; i++) rings[i] = Line("Кольцо AT-поля", 6, true);
            for (int i = 0; i < seams.Length; i++) seams[i] = Line("Разлом AT-поля", 4, false);
            for (int i = 0; i < shockwaves.Length; i++) shockwaves[i] = Line("Ударная волна", 6, true);
            for (int i = 0; i < shards.Length; i++) shards[i] = Line("Осколок AT-поля", 3, true);
            return true;
        }

        private LineRenderer Line(string label, int vertices, bool closed)
        {
            var node = new GameObject(label) { layer = 2 };
            node.transform.SetParent(effects, false);
            var line = node.AddComponent<LineRenderer>();
            line.sharedMaterial = effectMaterial;
            line.useWorldSpace = true;
            line.loop = closed;
            line.positionCount = vertices;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        private void PoseEffects()
        {
            PoseShaft();
            PoseField();
            PoseBreak(elapsed - ContactTime);
        }

        private void PoseShaft()
        {
            float glow = Ease(elapsed, .24f, .56f) * (1f - Ease(elapsed, ContactTime, 1.29f));
            for (int i = 0; i < chargeLines.Length; i++)
            {
                var line = chargeLines[i];
                float travel = Ease(elapsed, .24f + .075f * i, .74f + .083f * i);
                line.enabled = glow > .01f && travel > 0f;
                if (!line.enabled) continue;
                float head = Mathf.Lerp(.22f, 1.96f, travel);
                for (int j = 0; j < line.positionCount; j++)
                {
                    float segment = j / (float)(line.positionCount - 1);
                    float angle = i * 1.57f + elapsed * 12f + segment * 3.9f;
                    float radius = .073f + .065f * Mathf.Sin(Mathf.PI * segment) + .034f * Mathf.Sin(j * 4.7f + i);
                    Vector3 radial = (spear.right * Mathf.Cos(angle) + spear.forward * Mathf.Sin(angle)) * radius;
                    float height = Mathf.Max(.08f, head - (.32f + travel * .42f) * (1f - segment));
                    line.SetPosition(j, spear.position + spear.up * height + radial);
                }
                Style(line, .017f + travel * .017f, glow * (.68f + .32f * travel), Energy);
            }
        }

        private void PoseField()
        {
            float open = Ease(elapsed, .69f, 1.02f);
            float collapse = Ease(elapsed, ContactTime - .016f, ContactTime + .08f);
            float opacity = open * (1f - collapse);
            float ringVisibility = blueHour ? .72f : 1f;
            Quaternion facing = eye.rotation;
            Vector3 center = eye.TransformPoint(new Vector3(0f, -.15f, 2.75f));
            for (int i = 0; i < rings.Length; i++)
            {
                var ring = rings[i];
                ring.enabled = opacity > .01f;
                if (!ring.enabled) continue;
                float radius = (.64f + .26f * i) * Mathf.Lerp(.62f, 1f, open) * (1f + .19f * collapse);
                float spin = (i % 2 == 0 ? 1f : -1f) * (.20f * (1f - open) + .06f * i);
                Hexagon(ring, center + eye.forward * (.08f * i), facing, radius, spin);
                Style(ring, .023f + .012f * i, opacity * ringVisibility * (1f - .135f * i), Energy);
            }

            float crack = Ease(elapsed, .97f, ContactTime) * (1f - Ease(elapsed, ContactTime + .02f, 1.21f));
            for (int i = 0; i < seams.Length; i++)
            {
                var seam = seams[i];
                seam.enabled = crack > .01f;
                if (!seam.enabled) continue;
                Vector3 radial = Radial(i * Mathf.PI / 3f);
                Vector3 tangent = new Vector3(-radial.y, radial.x, 0f);
                float reach = .93f * crack;
                seam.SetPosition(0, center + facing * (radial * .23f));
                seam.SetPosition(1, center + facing * (radial * (.23f + reach * .39f) + tangent * (.09f * crack)));
                seam.SetPosition(2, center + facing * (radial * (.23f + reach * .60f) - tangent * (.06f * crack)));
                seam.SetPosition(3, center + facing * (radial * (.23f + reach)));
                Style(seam, .027f + .019f * crack, crack, new Color(1f, .72f, .29f));
            }
        }

        private void PoseBreak(float age)
        {
            Vector3 ground = new Vector3(launch.x, .065f, launch.z);
            for (int i = 0; i < groundWaves.Length; i++)
            {
                var ring = groundWaves[i];
                float life = (age - .065f * i) / .59f;
                ring.enabled = life >= 0f && life < 1f;
                if (!ring.enabled) continue;
                float radius = Mathf.Lerp(.55f, 12.2f - i * 2.2f, 1f - (1f - life) * (1f - life));
                for (int j = 0; j < ring.positionCount; j++)
                {
                    float angle = j * 2f * Mathf.PI / ring.positionCount;
                    ring.SetPosition(j, ground + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
                }
                Style(ring, Mathf.Lerp(.23f, .07f, life), (1f - life) * (.83f - .24f * i), new Color(1f, .53f, .18f));
            }

            for (int i = 0; i < shockwaves.Length; i++)
            {
                var wave = shockwaves[i];
                float life = (age - .052f * i) / (.35f + .10f * i);
                wave.enabled = life >= 0f && life < 1f;
                if (!wave.enabled) continue;
                float advance = 1f - (1f - life) * (1f - life);
                Vector3 center = Vector3.Lerp(launch, impact, advance * (.85f + .15f * i));
                Hexagon(wave, center, impactOrientation, .29f + 1.66f * advance, i * .19f + .24f * life);
                Style(wave, Mathf.Lerp(.11f, .02f, life), (1f - life) * (.94f - .25f * i), new Color(1f, .51f, .16f));
            }

            for (int i = 0; i < shards.Length; i++)
            {
                var shard = shards[i];
                bool near = i < 6;
                float lifetime = near ? .36f : .61f + .05f * (i % 3);
                float life = Mathf.Clamp01(age / lifetime);
                shard.enabled = age >= 0f && life < 1f;
                if (!shard.enabled) continue;
                Vector3 radial = Radial(i * (2f * Mathf.PI / 12f));
                float speed = 1.8f + .24f * (i % 4);
                Vector3 drift = radial * ((near ? 1.02f : .21f) + speed * age)
                    + new Vector3(0f, -1.35f * age * age, -age * (.83f + .43f * (i % 3)));
                Vector3 center = (near ? launch : impact) + impactOrientation * drift;
                Quaternion tumble = impactOrientation * Quaternion.Euler(age * (190f + i * 4f), age * 340f, i * 39f + age * 240f);
                float size = Mathf.Lerp(.11f + .043f * (i % 4), .052f, life);
                shard.SetPosition(0, center + tumble * new Vector3(size, 0f, 0f));
                shard.SetPosition(1, center + tumble * new Vector3(-size, .69f * size, .26f * size));
                shard.SetPosition(2, center + tumble * new Vector3(-.28f * size, -.47f * size, -.30f * size));
                Style(shard, .041f * (1f - .62f * life), (1f - life) * (1f - life), Energy);
            }
        }

        private static void Hexagon(LineRenderer line, Vector3 center, Quaternion facing, float radius, float rotation)
        {
            for (int i = 0; i < 6; i++)
                line.SetPosition(i, center + facing * Radial(rotation + i * Mathf.PI / 3f) * radius);
        }

        private void Style(LineRenderer line, float width, float opacity, Color hue)
        {
            line.widthMultiplier = width;
            Color color = Color.Lerp(hue, new Color(1f, .88f, .68f), .29f * opacity);
            color.a = opacity;
            tint.SetColor(Tint, color);
            line.SetPropertyBlock(tint);
        }

        private static Vector3 Radial(float angle) => new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);

        private static float Ease(float value, float from, float to) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        private void Finish()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            if (rightPivot != null && rightPivot.parent == rightParent)
                rightPivot.SetLocalPositionAndRotation(rightRest, rightRotation);
            if (leftArm != null)
            {
                leftArm.SetLocalPositionAndRotation(leftRest, leftRotation);
                leftArm.parent.gameObject.SetActive(leftWasVisible && BattleFlow.AllowsCombat);
            }
            if (effects != null) effects.gameObject.SetActive(false);
        }

        private void OnGUI()
        {
            if (!BattleFlow.AllowsCombat || XRSettings.isDeviceActive) return;
            if (!IsPlaying && !BattleFlow.DeveloperToolsVisible) return;
            string status = IsPlaying ? "ПРОРЫВ AT-ПОЛЯ" : "R — Прорыв AT-поля";
            GUI.Box(new Rect(12f, 12f, 230f, 28f), status);
        }

        private void OnDisable() => Finish();

        private void OnDestroy()
        {
            if (effectMaterial != null) Destroy(effectMaterial);
        }
    }
}
