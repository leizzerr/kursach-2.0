using System.IO;
using EvaVr.Combat;
using EvaVr.Core;
using EvaVr.Haptics;
using EvaVr.Motion;
using EvaVr.Player;
using EvaVr.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EvaVr.EditorTools
{
    /// <summary>
    /// Builds a minimal playable arena (mech + one Angel) purely from the gameplay scripts,
    /// so there is something to press Play on before hand-authoring real art/level content.
    /// </summary>
    public static class SceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/TestArena.unity";

        [MenuItem("EvaVR/Build Test Arena Scene")]
        public static void BuildTestScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLighting();
            BuildGround();
            var (mech, motionController, haptics, health) = BuildMech();
            var angelController = BuildAngel(health);
            BuildGameManager(angelController, health);
            BuildHud(health);

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            AssetDatabase.Refresh();
            Debug.Log($"Test arena built: {ScenePath}");
        }

        private static void BuildLighting()
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void BuildGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(4f, 1f, 4f); // 40x40 units
        }

        private static (GameObject mech, MechMotionController motion, BhapticsFeedback haptics, MechHealth health) BuildMech()
        {
            var mech = new GameObject("Mech");
            mech.transform.position = new Vector3(0f, 1f, -8f);

            var body = mech.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeRotation;

            var emulator = mech.AddComponent<EditorEmulatorMotionPlatform>();
            var motionController = mech.AddComponent<MechMotionController>();
            var haptics = mech.AddComponent<BhapticsFeedback>();
            var audioSource = mech.AddComponent<AudioSource>();
            var health = mech.AddComponent<MechHealth>();
            var locomotion = mech.AddComponent<MechLocomotion>();
            var atField = mech.AddComponent<AtFieldController>();

            SetPrivateField(motionController, "motionPlatformBehaviour", emulator);
            SetPrivateField(health, "hapticFeedbackBehaviour", haptics);
            SetPrivateField(health, "motionController", motionController);
            SetPrivateField(health, "audioSource", audioSource);
            SetPrivateField(locomotion, "hapticFeedbackBehaviour", haptics);
            SetPrivateField(locomotion, "motionController", motionController);
            SetPrivateField(atField, "mechHealth", health);

            var cam = BuildCockpitCamera(mech.transform);
            BuildWeapon(cam.transform, haptics, motionController, audioSource);

            return (mech, motionController, haptics, health);
        }

        private static Transform BuildCockpitCamera(Transform mechTransform)
        {
            var camGo = new GameObject("CockpitCamera");
            camGo.transform.SetParent(mechTransform);
            camGo.transform.localPosition = new Vector3(0f, 0.6f, 0.3f);
            camGo.transform.localRotation = Quaternion.identity;
            camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            camGo.tag = "MainCamera";
            return camGo.transform;
        }

        private static void BuildWeapon(Transform cameraTransform, BhapticsFeedback haptics, MechMotionController motionController, AudioSource audioSource)
        {
            var pivot = new GameObject("WeaponPivot");
            pivot.transform.SetParent(cameraTransform);
            pivot.transform.localPosition = new Vector3(0.4f, -0.3f, 0.6f);

            var knife = GameObject.CreatePrimitive(PrimitiveType.Cube);
            knife.name = "Knife";
            knife.transform.SetParent(pivot.transform);
            knife.transform.localPosition = Vector3.zero;
            knife.transform.localScale = new Vector3(0.05f, 0.05f, 0.4f);

            var collider = knife.GetComponent<BoxCollider>();
            collider.isTrigger = true;

            var weapon = knife.AddComponent<MechWeapon>();
            SetPrivateField(weapon, "hapticFeedbackBehaviour", haptics);
            SetPrivateField(weapon, "motionController", motionController);
            SetPrivateField(weapon, "audioSource", audioSource);
        }

        private static AngelController BuildAngel(MechHealth target)
        {
            var angelRoot = new GameObject("Angel_01");
            angelRoot.transform.position = new Vector3(0f, 1.5f, 5f);
            var angelController = angelRoot.AddComponent<AngelController>();
            var angelAudio = angelRoot.AddComponent<AudioSource>();
            SetPrivateField(angelController, "targetBehaviour", target);
            SetPrivateField(angelController, "audioSource", angelAudio);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(angelRoot.transform);
            body.transform.localPosition = Vector3.zero;
            body.transform.localScale = new Vector3(1.5f, 2f, 1.5f);

            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Core";
            core.transform.SetParent(angelRoot.transform);
            core.transform.localPosition = new Vector3(0f, 0.5f, -0.8f); // faces the Mech at z=-8
            core.transform.localScale = Vector3.one * 0.4f;
            core.GetComponent<SphereCollider>().isTrigger = true;

            var angelCore = core.AddComponent<AngelCore>();
            SetPrivateField(angelCore, "owner", angelController);

            return angelController;
        }

        private static void BuildGameManager(AngelController angel, MechHealth health)
        {
            var manager = new GameObject("GameManager").AddComponent<GameManager>();
            SetPrivateField(manager, "angel", angel);
            SetPrivateField(manager, "mechHealth", health);
        }

        private static void BuildHud(MechHealth health)
        {
            var canvasGo = new GameObject("HUD Canvas");
            canvasGo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>();

            BuildUiImage(canvasGo.transform, "HealthBarBackground",
                new Vector2(30f, -30f), new Vector2(300f, 30f), new Color(0f, 0f, 0f, 0.5f));

            var healthFill = BuildUiImage(canvasGo.transform, "HealthBarFill",
                new Vector2(30f, -30f), new Vector2(300f, 30f), new Color(0.8f, 0.15f, 0.15f));
            healthFill.type = Image.Type.Filled;
            healthFill.fillMethod = Image.FillMethod.Horizontal;
            healthFill.fillAmount = 1f;

            var atFieldIndicator = BuildUiImage(canvasGo.transform, "AtFieldIndicator",
                new Vector2(30f, -70f), new Vector2(30f, 30f), new Color(0.3f, 0.3f, 0.3f));

            var hud = canvasGo.AddComponent<HudController>();
            SetPrivateField(hud, "mechHealth", health);
            SetPrivateField(hud, "healthFill", healthFill);
            SetPrivateField(hud, "atFieldIndicator", atFieldIndicator);
        }

        private static Image BuildUiImage(Transform parent, string name, Vector2 anchoredPos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var image = go.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static void SetPrivateField(Object target, string fieldName, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogError($"SceneBuilder: field '{fieldName}' not found on {target.GetType().Name}");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedProperties();
        }
    }
}
