using PuzzleGame.Core.Services;
using PuzzleGame.UI.Core;
using PuzzleGame.UI.Screens;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PuzzleGame.Editor.Setup
{
    /// <summary>
    /// Builds the persistent UI root prefab: the canvas, the event system, the loading overlay and one
    /// panel per <see cref="ScreenId"/>, with the navigation buttons wired to the screen methods.
    /// <para>
    /// <c>UIInstaller</c> refuses to install without this prefab, so until it exists the game boots into a
    /// registered but empty UI service and nothing is visible. Generating it here rather than asking for
    /// it to be authored by hand keeps the one structural requirement — every screen carries a
    /// <see cref="UIScreen"/> with a unique <see cref="ScreenId"/> and a CanvasGroup — enforced by code
    /// instead of by a README.
    /// </para>
    /// <para>
    /// <b>This is scaffolding, not visual design.</b> Flat colour panels and system-font labels, built so
    /// the flow can be played and verified. Replacing it with authored art means replacing the prefab, not
    /// changing any code.
    /// </para>
    /// </summary>
    public static class UIRootBuilder
    {
        private const string PrefabFolder = "Assets/Prefabs/UI";
        private const string UIRootPrefabPath = PrefabFolder + "/UIRoot.prefab";

        /// <summary>Portrait design resolution the canvas scales against.</summary>
        private static readonly Vector2 ReferenceResolution = new(1080f, 1920f);

        private static readonly Color PanelColor = new(0.06f, 0.07f, 0.10f, 1f);
        private static readonly Color ModalColor = new(0.06f, 0.07f, 0.10f, 0.85f);
        private static readonly Color ButtonColor = new(0.25f, 0.55f, 0.95f, 1f);
        private static readonly Color OverlayColor = new(0.03f, 0.04f, 0.06f, 1f);

        /// <summary>
        /// Deletes and regenerates the UI root prefab.
        /// <para>
        /// Needed after importing the TextMeshPro essentials: labels created before the default font
        /// existed have a null font reference baked into the prefab, and importing the font later does
        /// not retroactively fix them.
        /// </para>
        /// </summary>
        [MenuItem("Tools/PuzzleGame/Rebuild UI Root Prefab", priority = 26)]
        public static void RebuildUIRootPrefab()
        {
            AssetDatabase.DeleteAsset(UIRootPrefabPath);
            CreateUIRootPrefab();

            Debug.Log("[Setup] UI root prefab rebuilt. Re-run Wire Composition Root so the UIInstaller " +
                      "points at the new asset.");
        }

        /// <summary>Creates the UI root prefab if it does not already exist.</summary>
        [MenuItem("Tools/PuzzleGame/Create UI Root Prefab", priority = 24)]
        public static GameObject CreateUIRootPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(UIRootPrefabPath);
            if (existing != null)
            {
                return existing;
            }

            EnsureTextMeshProResources();
            SetupFolders.EnsureFolder(PrefabFolder);

            GameObject root = BuildHierarchy();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, UIRootPrefabPath);
            Object.DestroyImmediate(root);

            Debug.Log($"[Setup] Created {UIRootPrefabPath}");
            return prefab;
        }

        private static GameObject BuildHierarchy()
        {
            var root = new GameObject("UIRoot", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;

            // Match on height: the design is portrait, and matching width instead would shrink everything
            // on a tall phone rather than letting the layout run to the edges.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            var uiManager = root.AddComponent<UIManager>();

            // The event system lives on the UI root so it survives scene loads with it. A second one in a
            // loaded scene would log "multiple EventSystems" and silently drop input.
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            eventSystem.transform.SetParent(root.transform, false);

            var screenRoot = CreatePanel(root.transform, "Screens", Color.clear, raycastTarget: false);
            LoadingOverlay overlay = CreateLoadingOverlay(root.transform);

            CreateScreens(screenRoot.transform);

            // Serialized fields are private by design; the setup writes them the same way the Inspector
            // would rather than widening their access.
            var serialized = new SerializedObject(uiManager);
            serialized.FindProperty("screenRoot").objectReferenceValue = screenRoot.transform;
            serialized.FindProperty("loadingOverlay").objectReferenceValue = overlay;
            serialized.FindProperty("initialScreen").enumValueIndex = (int)ScreenId.None;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return root;
        }

        private static void CreateScreens(Transform parent)
        {
            // Every action is passed as a method group, never a lambda. A persistent listener is stored as
            // (target object, method name) and a lambda's target is a compiler-generated closure class,
            // which cannot be serialized — the wiring would silently vanish from the saved prefab.
            var mainMenu = CreateScreen<MainMenuScreen>(parent, ScreenId.MainMenu, "PUZZLE", fullScreen: true);
            AddButton(mainMenu, "PLAY", 0, mainMenu.OnPlayPressed);
            AddButton(mainMenu, "SETTINGS", 1, mainMenu.OnSettingsPressed);

            var levelSelect = CreateScreen<LevelSelectionScreen>(parent, ScreenId.LevelSelection, "LEVELS", true);
            AddLevelButton(levelSelect, 0);
            AddLevelButton(levelSelect, 1);
            AddButton(levelSelect, "BACK", 2, levelSelect.OnBackPressed);

            // The HUD is not full screen: it sits over the board rather than replacing it, so the UI
            // manager must leave what is underneath visible.
            var hud = CreateScreen<GameplayHudScreen>(parent, ScreenId.GameplayHud, string.Empty, fullScreen: false);
            BuildHud(hud);

            var pause = CreateScreen<PauseScreen>(parent, ScreenId.Pause, "PAUSED", fullScreen: false);
            AddButton(pause, "RESUME", 0, pause.OnResumePressed);
            AddButton(pause, "RESTART", 1, pause.OnRestartPressed);
            AddButton(pause, "SETTINGS", 2, pause.OnSettingsPressed);
            AddButton(pause, "QUIT", 3, pause.OnQuitToMenuPressed);

            var settings = CreateScreen<SettingsScreen>(parent, ScreenId.Settings, "SETTINGS", true);
            AddButton(settings, "BACK", 0, settings.OnBackPressed);

            var complete = CreateScreen<LevelCompleteScreen>(parent, ScreenId.LevelComplete, "LEVEL COMPLETE", false);
            AddButton(complete, "NEXT", 0, complete.OnNextPressed);
            AddButton(complete, "REPLAY", 1, complete.OnReplayPressed);
            AddButton(complete, "LEVELS", 2, complete.OnLevelSelectPressed);

            var failed = CreateScreen<LevelFailedScreen>(parent, ScreenId.LevelFailed, "OUT OF MOVES", false);
            AddButton(failed, "RETRY", 0, failed.OnRetryPressed);
            AddButton(failed, "LEVELS", 1, failed.OnLevelSelectPressed);
        }

        /// <summary>Fills in the HUD's serialized label references so the score display works on first run.</summary>
        private static void BuildHud(GameplayHudScreen hud)
        {
            Transform parent = hud.transform;

            TMP_Text score = CreateLabel(parent, "ScoreLabel", "0", 72, new Vector2(0f, -120f), TextAlignmentOptions.Center);
            TMP_Text moves = CreateLabel(parent, "MovesLabel", "0", 56, new Vector2(-320f, -120f), TextAlignmentOptions.Center);
            TMP_Text time = CreateLabel(parent, "TimeLabel", "00:00", 56, new Vector2(320f, -120f), TextAlignmentOptions.Center);

            GameObject barBackground = CreatePanel(parent, "TargetBar", new Color(1f, 1f, 1f, 0.15f), true);
            var barRect = (RectTransform)barBackground.transform;
            barRect.anchorMin = new Vector2(0.5f, 1f);
            barRect.anchorMax = new Vector2(0.5f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.sizeDelta = new Vector2(700f, 24f);
            barRect.anchoredPosition = new Vector2(0f, -200f);

            GameObject fill = CreatePanel(barRect, "Fill", ButtonColor, true);
            var fillRect = (RectTransform)fill.transform;

            // Left-pivoted so scaling x from 0..1 grows the bar rightwards from its left edge, which is
            // how LoadingOverlay drives its bar too — one technique, no uGUI Image.fillAmount dependency.
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(1f, 1f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillRect.localScale = new Vector3(0f, 1f, 1f);

            var stars = new GameObject[3];
            for (int i = 0; i < stars.Length; i++)
            {
                GameObject star = CreatePanel(parent, $"Star{i + 1}", new Color(0.98f, 0.80f, 0.25f), true);
                var starRect = (RectTransform)star.transform;
                starRect.anchorMin = new Vector2(0.5f, 1f);
                starRect.anchorMax = new Vector2(0.5f, 1f);
                starRect.pivot = new Vector2(0.5f, 1f);
                starRect.sizeDelta = new Vector2(48f, 48f);
                starRect.anchoredPosition = new Vector2((i - 1) * 64f, -250f);
                star.SetActive(false);
                stars[i] = star;
            }

            var pauseButton = AddButton(hud, "II", 0, hud.OnPausePressed);
            var pauseRect = (RectTransform)pauseButton.transform;
            pauseRect.anchorMin = new Vector2(1f, 1f);
            pauseRect.anchorMax = new Vector2(1f, 1f);
            pauseRect.pivot = new Vector2(1f, 1f);
            pauseRect.sizeDelta = new Vector2(120f, 120f);
            pauseRect.anchoredPosition = new Vector2(-40f, -40f);

            var serialized = new SerializedObject(hud);
            serialized.FindProperty("scoreLabel").objectReferenceValue = score;
            serialized.FindProperty("movesLabel").objectReferenceValue = moves;
            serialized.FindProperty("timeLabel").objectReferenceValue = time;
            serialized.FindProperty("targetProgressFill").objectReferenceValue = fillRect;

            SerializedProperty starList = serialized.FindProperty("starIcons");
            starList.arraySize = stars.Length;
            for (int i = 0; i < stars.Length; i++)
            {
                starList.GetArrayElementAtIndex(i).objectReferenceValue = stars[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static LoadingOverlay CreateLoadingOverlay(Transform parent)
        {
            GameObject overlayObject = CreatePanel(parent, "LoadingOverlay", OverlayColor, raycastTarget: true);

            // Its own Canvas with overrideSorting, so it draws above every screen regardless of sibling
            // order — the overlay must never end up behind a screen that was pushed after it.
            var canvas = overlayObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;
            overlayObject.AddComponent<GraphicRaycaster>();

            var canvasGroup = overlayObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;

            CreateLabel(overlayObject.transform, "LoadingLabel", "LOADING", 56, new Vector2(0f, 80f),
                TextAlignmentOptions.Center);

            GameObject barBackground = CreatePanel(overlayObject.transform, "ProgressBar",
                new Color(1f, 1f, 1f, 0.15f), true);
            var barRect = (RectTransform)barBackground.transform;
            barRect.anchorMin = new Vector2(0.5f, 0.5f);
            barRect.anchorMax = new Vector2(0.5f, 0.5f);
            barRect.pivot = new Vector2(0.5f, 0.5f);
            barRect.sizeDelta = new Vector2(700f, 24f);
            barRect.anchoredPosition = Vector2.zero;

            GameObject fill = CreatePanel(barRect, "Fill", Color.white, true);
            var fillRect = (RectTransform)fill.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillRect.localScale = new Vector3(0f, 1f, 1f);

            GameObject spinner = CreatePanel(overlayObject.transform, "Spinner", Color.white, true);
            var spinnerRect = (RectTransform)spinner.transform;
            spinnerRect.anchorMin = new Vector2(0.5f, 0.5f);
            spinnerRect.anchorMax = new Vector2(0.5f, 0.5f);
            spinnerRect.pivot = new Vector2(0.5f, 0.5f);
            spinnerRect.sizeDelta = new Vector2(48f, 48f);
            spinnerRect.anchoredPosition = new Vector2(0f, -100f);

            var overlay = overlayObject.AddComponent<LoadingOverlay>();

            var serialized = new SerializedObject(overlay);
            serialized.FindProperty("progressFill").objectReferenceValue = fillRect;
            serialized.FindProperty("spinner").objectReferenceValue = spinnerRect;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return overlay;
        }

        private static TScreen CreateScreen<TScreen>(Transform parent, ScreenId id, string title, bool fullScreen)
            where TScreen : UIScreen
        {
            Color background = fullScreen ? PanelColor : ModalColor;
            GameObject screenObject = CreatePanel(parent, $"{id}Screen", background, raycastTarget: true);

            // Per-screen Canvas so UIScreen can stop it being drawn entirely once hidden, rather than
            // leaving a fully transparent but still-rendered hierarchy in the batch.
            screenObject.AddComponent<Canvas>();
            screenObject.AddComponent<GraphicRaycaster>();
            screenObject.AddComponent<CanvasGroup>();

            var screen = screenObject.AddComponent<TScreen>();

            if (!string.IsNullOrEmpty(title))
            {
                CreateLabel(screenObject.transform, "Title", title, 96, new Vector2(0f, 520f),
                    TextAlignmentOptions.Center);
            }

            var serialized = new SerializedObject(screen);
            serialized.FindProperty("screenId").enumValueIndex = ScreenIdEnumIndex(id);
            serialized.FindProperty("isFullScreen").boolValue = fullScreen;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return screen;
        }

        /// <summary>
        /// <see cref="SerializedProperty.enumValueIndex"/> is the ordinal position in the enum's member
        /// list, not the member's value. They coincide for <see cref="ScreenId"/> today because it is
        /// numbered contiguously from zero, but relying on that silently writes the wrong screen id the
        /// day someone renumbers it.
        /// </summary>
        private static int ScreenIdEnumIndex(ScreenId id)
        {
            ScreenId[] values = (ScreenId[])System.Enum.GetValues(typeof(ScreenId));

            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] == id)
                {
                    return i;
                }
            }

            return 0;
        }

        private static Button AddButton(UIScreen screen, string label, int row, UnityAction action)
        {
            GameObject buttonObject = CreatePanel(screen.transform, $"{label}Button", ButtonColor, true);

            var rect = (RectTransform)buttonObject.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(520f, 130f);
            rect.anchoredPosition = new Vector2(0f, 150f - (row * 160f));

            var button = buttonObject.AddComponent<Button>();
            button.targetGraphic = buttonObject.GetComponent<Image>();

            CreateLabel(buttonObject.transform, "Label", label, 48, Vector2.zero, TextAlignmentOptions.Center);

            // A persistent listener, so the wiring is visible in the Inspector and survives as prefab
            // data — a runtime AddListener would vanish the moment anyone rebuilt the prefab by hand.
            UnityEventTools.AddPersistentListener(button.onClick, action);

            return button;
        }

        private static void AddLevelButton(LevelSelectionScreen screen, int levelIndex)
        {
            GameObject buttonObject = CreatePanel(screen.transform, $"Level{levelIndex}Button", ButtonColor, true);

            var rect = (RectTransform)buttonObject.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(520f, 130f);
            rect.anchoredPosition = new Vector2(0f, 150f - (levelIndex * 160f));

            var button = buttonObject.AddComponent<Button>();
            button.targetGraphic = buttonObject.GetComponent<Image>();

            CreateLabel(buttonObject.transform, "Label", $"LEVEL {levelIndex + 1}", 48, Vector2.zero,
                TextAlignmentOptions.Center);

            UnityEventTools.AddIntPersistentListener(
                button.onClick, screen.OnLevelSelected, levelIndex);
        }

        private static GameObject CreatePanel(Transform parent, string name, Color color, bool raycastTarget)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);

            var rect = (RectTransform)panel.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = panel.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycastTarget;

            return panel;
        }

        private static TMP_Text CreateLabel(
            Transform parent, string name, string text, float fontSize, Vector2 anchoredPosition,
            TextAlignmentOptions alignment)
        {
            var labelObject = new GameObject(name, typeof(RectTransform));
            labelObject.transform.SetParent(parent, false);

            var label = labelObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = alignment;
            label.color = Color.white;
            label.raycastTarget = false;

            var rect = (RectTransform)labelObject.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(900f, 140f);
            rect.anchoredPosition = anchoredPosition;

            return label;
        }

        /// <summary>
        /// Imports the TextMeshPro essential resources if they are missing.
        /// <para>
        /// TMP needs a default font asset and a settings asset under <c>Assets/TextMesh Pro</c>.
        /// Interactively, Unity offers to import them the first time a TMP component is added; in batch
        /// mode nothing asks. This must run <i>before</i> any label is created: a TMP component built
        /// while the default font is missing serializes a null font reference, and the prefab then renders
        /// blank text forever, even after the resources are imported later.
        /// </para>
        /// </summary>
        private static void EnsureTextMeshProResources()
        {
            if (TMP_Settings.instance != null)
            {
                return;
            }

            // (importEssentials, importExamples, interactive) — non-interactive so it works headlessly.
            // This is the supported path and is what runs when a human triggers setup from the editor.
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            AssetDatabase.Refresh();

            if (TMP_Settings.instance == null)
            {
                // ImportResources goes through AssetDatabase.ImportPackage, which queues the import and
                // returns; in batch mode the editor quits before the queue is drained, so nothing lands.
                // ImportPackageImmediately is the synchronous equivalent, but it is internal.
                ImportEssentialsImmediately();
                AssetDatabase.Refresh();
            }

            Debug.Log(TMP_Settings.instance != null
                ? "[Setup] Imported TextMeshPro essential resources."
                : "[Setup] TextMeshPro essential resources did not import; UI labels will render blank. " +
                  "Import them via Window > TextMeshPro > Import TMP Essential Resources, then run " +
                  "Tools > PuzzleGame > Rebuild UI Root Prefab.");
        }

        /// <summary>
        /// Calls <c>AssetDatabase.ImportPackageImmediately</c>, which imports synchronously but is
        /// internal. Reflection is contained here and failure is non-fatal — the caller falls back to
        /// telling the user to import the package by hand.
        /// </summary>
        private static void ImportEssentialsImmediately()
        {
            UnityEditor.PackageManager.PackageInfo package =
                UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMP_Settings).Assembly);

            if (package == null)
            {
                return;
            }

            string packagePath = $"{package.resolvedPath}/Package Resources/TMP Essential Resources.unitypackage";

            if (!System.IO.File.Exists(packagePath))
            {
                return;
            }

            System.Reflection.MethodInfo importImmediately = typeof(AssetDatabase).GetMethod(
                "ImportPackageImmediately",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Public);

            if (importImmediately == null)
            {
                return;
            }

            try
            {
                importImmediately.Invoke(null, new object[] { packagePath });
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"[Setup] Immediate TMP import failed: {exception.Message}");
            }
        }
    }
}
