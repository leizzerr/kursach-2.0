using System;
using EvaVr.Player;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EvaVr.Menu
{
    public sealed class MainMenu : MonoBehaviour
    {
        private const string BrightnessKey = "MainMenu.Brightness";
        private static readonly Color Ink = new Color(.99f, .94f, .88f);
        private static readonly Color Amber = new Color(.98f, .75f, .64f);
        private static readonly Color Panel = new Color(.15f, .09f, .13f);

        private RectTransform background;
        private RectTransform dialog;
        private RawImage landscape;
        private Button start;
        private Button back;
        private Button previous;
        private EventSystem events;
        private CanvasGroup buttons;
        private Text heading;
        private Text details;
        private Slider brightness;
        private Font font;
        private bool loading;
        private Func<bool> retry;
        private Func<bool> returnToMenu;
        private Text defeatStatus;
        private Image fade;
        private float revealStart;
        private bool IsResult => retry != null;
        private bool victory;
        private Canvas menuCanvas;
        private XrSeatedView xrPointerView;
        private RectTransform xrDot;
        private Button xrPointedButton;
        private Button[] xrButtons;
        private string xrDeviceReport;
        private bool xrMenu, xrNavigateHeld, xrConfirmHeld;

        internal static MainMenu ShowResult(Transform parent, Func<bool> restart, Func<bool> goBack, bool won)
        {
            var node = new GameObject("Меню поражения");
            node.SetActive(false);
            node.transform.SetParent(parent, false);
            var menu = node.AddComponent<MainMenu>();
            menu.retry = restart;
            menu.returnToMenu = goBack;
            menu.victory = won;
            node.SetActive(true);
            return menu;
        }

        private void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var root = Area(transform, "Холст меню", Vector2.zero, Vector2.one);
            var canvas = root.gameObject.AddComponent<Canvas>();
            menuCanvas = canvas;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            if (IsResult) canvas.sortingOrder = 100;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .45f;
            root.gameObject.AddComponent<GraphicRaycaster>();

            background = Area(root, "Подвижный задник", new Vector2(-.035f, -.035f), new Vector2(1.035f, 1.035f));
            landscape = Picture(background, "WinterCity", Vector2.zero, Vector2.one, AspectRatioFitter.AspectMode.EnvelopeParent);
            var snow = Area(background, "Рисованная метель", Vector2.zero, Vector2.one).gameObject.AddComponent<PaintedBlizzard>();
            snow.Initialize(Resources.Load<Texture2D>("MainMenu/PaintedGust"));
            Picture(root, "MenuShade", Vector2.zero, Vector2.one, AspectRatioFitter.AspectMode.None);
            string portrait = IsResult && !victory ? "DamagedMech" : "AngelPortrait";
            Vector2 portraitMin = IsResult ? new Vector2(.41f, -.04f) : new Vector2(.42f, -.07f);
            Vector2 portraitMax = IsResult ? new Vector2(.99f, .97f) : new Vector2(.965f, .985f);
            Picture(root, portrait, portraitMin, portraitMax, AspectRatioFitter.AspectMode.FitInParent);

            var column = Area(root, "Главные кнопки", new Vector2(.063f, .28f), new Vector2(.398f, .77f));
            buttons = column.gameObject.AddComponent<CanvasGroup>();
            var logo = Label(column, IsResult ? (victory ? "ПОБЕДА" : "ПОРАЖЕНИЕ") : "IRON\nSERAPH", IsResult ? 105 : 155,
                Ink, TextAnchor.LowerLeft, new Vector2(0, IsResult ? .56f : .48f), Vector2.one);
            logo.fontStyle = FontStyle.Bold;
            logo.lineSpacing = .86f;

            if (IsResult)
            {
                BuildDefeatButtons(column);
                ApplyBrightness(PlayerPrefs.GetFloat(BrightnessKey, .85f));
                fade = Fill(Area(root, "Проявление", Vector2.zero, Vector2.one), new Color(.02f, .03f, .06f));
                fade.raycastTarget = false;
                revealStart = Time.unscaledTime;
            }
            else
            {
                BuildMainButtons(column);
                BuildDialog(root);
            }

            ConnectInput();
        }

        private void BuildMainButtons(RectTransform column)
        {
            start = MakeButton(column, "Начать бой", true, new Vector2(0, .29f), new Vector2(.68f, .405f));
            var settings = MakeButton(column, "Настройки", false, new Vector2(0, .15f), new Vector2(.68f, .265f));
            var controls = MakeButton(column, "Управление", false, new Vector2(0, .01f), new Vector2(.68f, .125f));
            start.onClick.AddListener(StartArena);
            settings.onClick.AddListener(() => OpenDialog(settings, true));
            controls.onClick.AddListener(() => OpenDialog(controls, false));
            Navigate(start, null, settings);
            Navigate(settings, start, controls);
            Navigate(controls, settings, null);
        }

        private void BuildDefeatButtons(RectTransform column)
        {
            defeatStatus = Label(column, victory ? "Ангел повержен" : "Связь с мехом потеряна", 33, Ink, TextAnchor.MiddleLeft,
                new Vector2(0, .415f), new Vector2(1, .54f));
            start = MakeButton(column, "Начать заново", true, new Vector2(0, .25f), new Vector2(.68f, .365f));
            var home = MakeButton(column, "Главное меню", false, new Vector2(0, .11f), new Vector2(.68f, .225f));
            start.onClick.AddListener(() => ChooseDefeatAction(retry));
            home.onClick.AddListener(() => ChooseDefeatAction(returnToMenu));
            Navigate(start, null, home);
            Navigate(home, start, null);
        }

        private void ChooseDefeatAction(Func<bool> action)
        {
            if (loading) return;
            loading = action();
            buttons.interactable = !loading;
            defeatStatus.text = loading ? "Загрузка…" : "Не удалось загрузить сцену";
        }

        private void ConnectInput()
        {
            events = EventSystem.current;
            if (events == null)
            {
                var input = new GameObject("События интерфейса");
                input.transform.SetParent(transform, false);
                events = input.AddComponent<EventSystem>();
                events.firstSelectedGameObject = start.gameObject;
                var module = input.AddComponent<InputSystemUIInputModule>();
                if (module.actionsAsset == null) module.AssignDefaultActions();
            }
            events.SetSelectedGameObject(start.gameObject);
        }

        private void Update()
        {
            if (dialog != null && dialog.gameObject.activeSelf && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                CloseDialog();

            if (fade != null && fade.enabled)
            {
                float remaining = 1f - Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - revealStart) / .48f);
                fade.color = new Color(.02f, .03f, .06f, remaining);
                fade.enabled = remaining > 0f;
            }

            if (XRSettings.isDeviceActive)
            {
                UpdateXrMenu();
                return;
            }

            Vector2 target = Vector2.zero;
            if (Application.isFocused && Mouse.current != null)
            {
                Vector2 cursor = Mouse.current.position.ReadValue();
                if (cursor.x >= 0 && cursor.y >= 0 && cursor.x <= Screen.width && cursor.y <= Screen.height)
                {
                    Vector2 offset = new Vector2(cursor.x / Screen.width - .5f, cursor.y / Screen.height - .5f);
                    target = Vector2.Scale(offset, background.rect.size) * .046f;
                }
            }

            float blend = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
            background.anchoredPosition = Vector2.Lerp(background.anchoredPosition, target, blend);
        }

        private void UpdateXrMenu()
        {
            if (!xrMenu)
            {
                var pilot = Camera.main;
                if (pilot == null) pilot = FindAnyObjectByType<Camera>();
                if (pilot == null) return;
                if (!IsResult && pilot.GetComponent<XrSeatedView>() == null)
                    pilot.gameObject.AddComponent<XrSeatedView>();

                xrPointerView = pilot.GetComponent<XrSeatedView>();
                var surface = (RectTransform)menuCanvas.transform;
                surface.GetComponent<CanvasScaler>().enabled = false;
                menuCanvas.renderMode = RenderMode.WorldSpace;
                menuCanvas.worldCamera = pilot;
                surface.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1920f);
                surface.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 1080f);
                surface.localScale = Vector3.one * .00094f;
                Vector3 forward = Vector3.ProjectOnPlane(pilot.transform.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
                surface.SetPositionAndRotation(pilot.transform.position + forward * 1.65f,
                    Quaternion.LookRotation(forward));
                foreach (var item in surface.GetComponentsInChildren<Transform>(true))
                    item.gameObject.layer = 5;
                xrDot = Area(surface, "Указатель", Vector2.one * .5f, Vector2.one * .5f);
                xrDot.sizeDelta = new Vector2(17f, 17f);
                var pointer = Fill(xrDot, Amber);
                pointer.raycastTarget = false;
                xrDot.gameObject.SetActive(false);
                xrButtons = surface.GetComponentsInChildren<Button>(true);
                pilot.cullingMask |= 1 << 5;
                xrNavigateHeld = xrConfirmHeld = true;
                xrMenu = true;
            }

            var right = new QuestControllerInput(XRNode.RightHand);
            var left = new QuestControllerInput(XRNode.LeftHand);
            var devices = "Left=" + left.Name + "; Right=" + right.Name;
            if (devices != xrDeviceReport)
            {
                Debug.Log("[Iron Seraph XR] " + devices);
                xrDeviceReport = devices;
            }

            var direction = right.Stick;
            if (direction.sqrMagnitude < .1f) direction = left.Stick;
            UpdatePointer();
            var keyboard = Keyboard.current;
            if (keyboard?.upArrowKey.wasPressedThisFrame == true) { direction.y = 1f; xrNavigateHeld = false; }
            if (keyboard?.downArrowKey.wasPressedThisFrame == true) { direction.y = -1f; xrNavigateHeld = false; }

            if (Mathf.Abs(direction.y) < .3f) xrNavigateHeld = false;
            if (!xrNavigateHeld && Mathf.Abs(direction.y) > .65f)
            {
                xrNavigateHeld = true;
                var selected = events.currentSelectedGameObject?.GetComponent<Selectable>();
                var next = direction.y > 0f ? selected?.FindSelectableOnUp() : selected?.FindSelectableOnDown();
                if (next != null) events.SetSelectedGameObject(next.gameObject);
            }

            bool confirm = right.Trigger || left.Trigger
                || right.Pressed(CommonUsages.primaryButton, "primaryButton")
                || left.Pressed(CommonUsages.primaryButton, "primaryButton");
            if (confirm && !xrConfirmHeld)
            {
                if (xrPointedButton != null) events.SetSelectedGameObject(xrPointedButton.gameObject);
                if (events.currentSelectedGameObject == null)
                    events.SetSelectedGameObject((dialog != null && dialog.gameObject.activeSelf ? back : start).gameObject);
                ExecuteEvents.Execute(events.currentSelectedGameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
            }
            xrConfirmHeld = confirm;
            if (keyboard?.enterKey.wasPressedThisFrame == true && events.currentSelectedGameObject == null)
                events.SetSelectedGameObject((dialog != null && dialog.gameObject.activeSelf ? back : start).gameObject);
        }

        private void UpdatePointer()
        {
            xrPointedButton = null;
            var surface = (RectTransform)menuCanvas.transform;
            if (xrPointerView == null || !xrPointerView.TryGetHandPose(XRNode.RightHand, out var origin, out var rotation))
            {
                xrDot.gameObject.SetActive(false);
                return;
            }

            var ray = new Ray(origin, rotation * Vector3.forward);
            var plane = new Plane(surface.forward, surface.position);
            if (!plane.Raycast(ray, out float distance) || distance > 6f)
            {
                xrDot.gameObject.SetActive(false);
                return;
            }
            Vector3 point = ray.GetPoint(distance);
            Vector3 local = surface.InverseTransformPoint(point);
            xrDot.gameObject.SetActive(surface.rect.Contains((Vector2)local));
            xrDot.anchoredPosition = (Vector2)local - surface.rect.center;
            var root = dialog != null && dialog.gameObject.activeSelf ? dialog : surface;
            foreach (var button in xrButtons)
            {
                if (!button.isActiveAndEnabled || !button.IsInteractable() || !button.transform.IsChildOf(root)
                    || !(button.transform is RectTransform rect)) continue;
                if (!rect.rect.Contains((Vector2)rect.InverseTransformPoint(point))) continue;
                xrPointedButton = button;
                break;
            }
        }

        private void StartArena()
        {
            if (loading) return;
            loading = true;
            buttons.interactable = false;
            start.GetComponentInChildren<Text>().text = "Загрузка…";
            SceneManager.LoadSceneAsync("TestArenaVisuals", LoadSceneMode.Single);
        }

        private void BuildDialog(RectTransform root)
        {
            dialog = Area(root, "Диалог", Vector2.zero, Vector2.one);
            Fill(dialog, new Color(.04f, .025f, .04f, .8f));
            var box = Area(dialog, "Панель", new Vector2(.285f, .23f), new Vector2(.715f, .77f));
            Fill(box, Panel);
            heading = Label(box, "", 55, Ink, TextAnchor.MiddleLeft, new Vector2(.09f, .74f), new Vector2(.92f, .94f));
            heading.fontStyle = FontStyle.Bold;
            details = Label(box, "", 32, Ink, TextAnchor.UpperLeft, new Vector2(.09f, .26f), new Vector2(.92f, .72f));

            var track = Area(box, "Яркость фона", new Vector2(.09f, .44f), new Vector2(.91f, .51f));
            Fill(track, new Color(.32f, .24f, .30f));
            var handleArea = Area(track, "Ход ползунка", new Vector2(.025f, 0), new Vector2(.975f, 1));
            var handle = Area(handleArea, "Ручка", Vector2.zero, Vector2.up);
            handle.sizeDelta = new Vector2(22, 0);
            brightness = track.gameObject.AddComponent<Slider>();
            brightness.targetGraphic = Fill(handle, Amber);
            brightness.handleRect = handle;
            brightness.minValue = .45f;
            brightness.maxValue = 1;
            brightness.value = PlayerPrefs.GetFloat(BrightnessKey, .85f);
            ApplyBrightness(brightness.value);
            brightness.onValueChanged.AddListener(value =>
            {
                ApplyBrightness(value);
                PlayerPrefs.SetFloat(BrightnessKey, value);
            });

            back = MakeButton(box, "Назад", true, new Vector2(.09f, .08f), new Vector2(.43f, .21f));
            back.onClick.AddListener(CloseDialog);
            Navigate(brightness, null, back);
            dialog.gameObject.SetActive(false);
        }

        private void OpenDialog(Button source, bool settings)
        {
            previous = source;
            buttons.interactable = false;
            buttons.blocksRaycasts = false;
            heading.text = settings ? "Настройки" : "Управление";
            details.text = settings ? "Яркость фона" : XRSettings.isDeviceActive
                ? "Левый стик — движение\nПравый стик — поворот\nПравый курок — копьё\nЛевый курок — АТ-поле\nB — прорыв АТ-поля"
                : "WASD — движение\nЛКМ — удар копьём\nПКМ — АТ-поле\nR — прорыв АТ-поля";
            brightness.gameObject.SetActive(settings);
            Navigate(back, settings ? brightness : null, null);
            dialog.gameObject.SetActive(true);
            events.SetSelectedGameObject(back.gameObject);
        }

        private void CloseDialog()
        {
            dialog.gameObject.SetActive(false);
            buttons.interactable = true;
            buttons.blocksRaycasts = true;
            events.SetSelectedGameObject(previous.gameObject);
            PlayerPrefs.Save();
        }

        private void ApplyBrightness(float value)
        {
            landscape.color = new Color(value, value, value);
        }

        private static RectTransform Area(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RawImage Picture(RectTransform parent, string name, Vector2 min, Vector2 max,
            AspectRatioFitter.AspectMode mode)
        {
            var area = Area(parent, name, min, max);
            var rect = Area(area, "Иллюстрация", Vector2.zero, Vector2.one);
            var picture = rect.gameObject.AddComponent<RawImage>();
            picture.texture = Resources.Load<Texture2D>("MainMenu/" + name);
            picture.raycastTarget = false;
            if (picture.texture != null && mode != AspectRatioFitter.AspectMode.None)
            {
                var fit = rect.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectRatio = (float)picture.texture.width / picture.texture.height;
                fit.aspectMode = mode;
            }
            return picture;
        }

        private static Image Fill(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private Text Label(RectTransform parent, string content, int size, Color color, TextAnchor alignment,
            Vector2 min, Vector2 max)
        {
            var rect = Area(parent, "Текст", min, max);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Max(12, size / 3);
            text.resizeTextMaxSize = size;
            return text;
        }

        private Button MakeButton(RectTransform parent, string caption, bool primary, Vector2 min, Vector2 max)
        {
            var rect = Area(parent, caption, min, max);
            var graphic = Fill(rect, Color.white);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            Color neutral = primary ? Amber : Panel;
            button.colors = new ColorBlock
            {
                normalColor = neutral,
                highlightedColor = Color.Lerp(neutral, Ink, .26f),
                selectedColor = Color.Lerp(neutral, Ink, .17f),
                pressedColor = Color.Lerp(neutral, Amber, .31f) * .86f,
                disabledColor = new Color(.45f, .37f, .38f),
                colorMultiplier = 1,
                fadeDuration = .08f
            };
            graphic.canvasRenderer.SetColor(neutral);
            var label = Label(rect, caption, 33, primary ? Panel : Ink, TextAnchor.MiddleLeft,
                new Vector2(.065f, .1f), new Vector2(.955f, .9f));
            label.fontStyle = FontStyle.Bold;
            return button;
        }

        private static void Navigate(Selectable item, Selectable up, Selectable down)
        {
            item.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down };
        }
    }
}
