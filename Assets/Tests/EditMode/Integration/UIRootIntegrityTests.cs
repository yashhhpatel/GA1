using System.Collections.Generic;
using NUnit.Framework;
using PuzzleGame.Core.Services;
using PuzzleGame.UI.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PuzzleGame.Tests.EditMode.Integration
{
    /// <summary>
    /// Asserts the UI root prefab is structurally sound and that its buttons are actually connected.
    /// <para>
    /// A button with no persistent listener looks completely correct in the Inspector and in a
    /// screenshot. It is only wrong when a player taps it and nothing happens, which is the kind of
    /// defect that survives all the way to a store review.
    /// </para>
    /// </summary>
    [TestFixture]
    public sealed class UIRootIntegrityTests
    {
        private const string UIRootPath = "Assets/Prefabs/UI/UIRoot.prefab";

        /// <summary>Screens the game's flow actually navigates to, and therefore cannot be missing.</summary>
        private static readonly ScreenId[] RequiredScreens =
        {
            ScreenId.MainMenu, ScreenId.LevelSelection, ScreenId.GameplayHud,
            ScreenId.Pause, ScreenId.Settings, ScreenId.LevelComplete, ScreenId.LevelFailed
        };

        private static GameObject LoadUIRoot()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIRootPath);
            Assert.IsNotNull(prefab, $"No UI root prefab at '{UIRootPath}'. Run the Project Setup Wizard.");
            return prefab;
        }

        private static UIScreen[] LoadScreens()
            => LoadUIRoot().GetComponentsInChildren<UIScreen>(includeInactive: true);

        [Test]
        public void UIRoot_HasAUIManagerWithItsReferencesAssigned()
        {
            var manager = LoadUIRoot().GetComponent<UIManager>();
            Assert.IsNotNull(manager, "UIInstaller instantiates this prefab as a UIManager.");

            var serialized = new SerializedObject(manager);
            Assert.IsNotNull(serialized.FindProperty("screenRoot").objectReferenceValue,
                "Without a screen root the manager registers zero screens and every navigation call fails.");
            Assert.IsNotNull(serialized.FindProperty("loadingOverlay").objectReferenceValue,
                "Without the overlay, scene transitions have nothing to fade.");
        }

        [Test]
        public void UIRoot_HasNoMissingScriptReferences()
        {
            var missing = 0;

            foreach (Component component in LoadUIRoot().GetComponentsInChildren<Component>(true))
            {
                // Unity reports a component whose script could not be bound as a null entry rather than
                // as an error, so a prefab full of them loads "successfully" and does nothing.
                if (component == null)
                {
                    missing++;
                }
            }

            Assert.That(missing, Is.Zero,
                $"The UI root prefab has {missing} component(s) with an unresolvable script. " +
                "The usual cause is two MonoBehaviour classes sharing one .cs file.");
        }

        [Test]
        public void UIRoot_HasExactlyOneEventSystem()
        {
            EventSystem[] eventSystems = LoadUIRoot().GetComponentsInChildren<EventSystem>(true);

            // Zero means no button ever receives a click; more than one means Unity disables the extras
            // and logs, which is a confusing way to lose input.
            Assert.That(eventSystems.Length, Is.EqualTo(1));
        }

        [Test]
        public void UIRoot_ContainsEveryScreenTheFlowNavigatesTo()
        {
            var present = new HashSet<ScreenId>();

            foreach (UIScreen screen in LoadScreens())
            {
                present.Add(screen.Id);
            }

            foreach (ScreenId required in RequiredScreens)
            {
                Assert.That(present, Contains.Item(required),
                    $"UIManager.ShowScreenAsync({required}) would log an error and show nothing.");
            }
        }

        [Test]
        public void Screens_HaveUniqueNonDefaultIds()
        {
            var seen = new Dictionary<ScreenId, string>();

            foreach (UIScreen screen in LoadScreens())
            {
                Assert.That(screen.Id, Is.Not.EqualTo(ScreenId.None),
                    $"Screen '{screen.name}' has no id and would be skipped at registration.");

                Assert.That(seen.ContainsKey(screen.Id), Is.False,
                    $"'{screen.name}' and '{(seen.TryGetValue(screen.Id, out string other) ? other : "?")}' " +
                    $"share id '{screen.Id}'; the second is dropped at registration.");

                seen[screen.Id] = screen.name;
            }
        }

        [Test]
        public void Screens_AllHaveACanvasGroup()
        {
            foreach (UIScreen screen in LoadScreens())
            {
                // UIScreen fades through a CanvasGroup; without one, show and hide silently do nothing.
                Assert.IsNotNull(screen.GetComponent<CanvasGroup>(), $"'{screen.name}' has no CanvasGroup.");
            }
        }

        [Test]
        public void TheGameplayHud_IsNotFullScreen()
        {
            UIScreen hud = FindScreen(ScreenId.GameplayHud);

            // A full-screen HUD makes the UI manager hide the screen beneath it, and the board is what is
            // beneath it.
            Assert.That(hud.IsFullScreen, Is.False);
        }

        [Test]
        public void EveryButton_InvokesAMethodOnItsOwnScreen()
        {
            int checkedButtons = 0;

            foreach (UIScreen screen in LoadScreens())
            {
                foreach (Button button in screen.GetComponentsInChildren<Button>(true))
                {
                    int listeners = button.onClick.GetPersistentEventCount();

                    Assert.That(listeners, Is.GreaterThan(0),
                        $"'{button.name}' on {screen.Id} has no persistent listener — tapping it does nothing.");

                    for (int i = 0; i < listeners; i++)
                    {
                        Object target = button.onClick.GetPersistentTarget(i);
                        string method = button.onClick.GetPersistentMethodName(i);

                        Assert.IsNotNull(target,
                            $"'{button.name}' on {screen.Id} points at a missing object.");
                        Assert.That(string.IsNullOrEmpty(method), Is.False,
                            $"'{button.name}' on {screen.Id} has a listener with no method.");

                        // The method must exist on the target, or the click is a silent no-op at runtime.
                        Assert.IsNotNull(target.GetType().GetMethod(method),
                            $"'{button.name}' calls '{method}', which {target.GetType().Name} does not declare.");
                    }

                    checkedButtons++;
                }
            }

            Assert.That(checkedButtons, Is.GreaterThan(0), "No buttons were found to verify.");
        }

        [Test]
        public void TheMainMenu_CanStartTheGame()
        {
            AssertScreenHasListenerFor(ScreenId.MainMenu, "OnPlayPressed");
        }

        [Test]
        public void ThePauseScreen_CanResumeRestartAndQuit()
        {
            AssertScreenHasListenerFor(ScreenId.Pause, "OnResumePressed");
            AssertScreenHasListenerFor(ScreenId.Pause, "OnRestartPressed");
            AssertScreenHasListenerFor(ScreenId.Pause, "OnQuitToMenuPressed");
        }

        [Test]
        public void TheResultScreens_CanContinueAndRetry()
        {
            AssertScreenHasListenerFor(ScreenId.LevelComplete, "OnNextPressed");
            AssertScreenHasListenerFor(ScreenId.LevelComplete, "OnReplayPressed");
            AssertScreenHasListenerFor(ScreenId.LevelFailed, "OnRetryPressed");
        }

        [Test]
        public void TheHud_CanPause()
        {
            AssertScreenHasListenerFor(ScreenId.GameplayHud, "OnPausePressed");
        }

        [Test]
        public void TheHud_HasItsLabelsBound()
        {
            var serialized = new SerializedObject(FindScreen(ScreenId.GameplayHud));

            foreach (string field in new[] { "scoreLabel", "movesLabel", "timeLabel", "targetProgressFill" })
            {
                Assert.IsNotNull(serialized.FindProperty(field).objectReferenceValue,
                    $"HUD field '{field}' is unbound, so that part of the HUD never updates.");
            }

            SerializedProperty stars = serialized.FindProperty("starIcons");
            Assert.That(stars.arraySize, Is.EqualTo(3), "Three star icons are expected.");

            for (int i = 0; i < stars.arraySize; i++)
            {
                Assert.IsNotNull(stars.GetArrayElementAtIndex(i).objectReferenceValue, $"Star icon {i} is unbound.");
            }
        }

        [Test]
        public void TheLoadingOverlay_HasAProgressBar()
        {
            var overlay = LoadUIRoot().GetComponentInChildren<LoadingOverlay>(true);
            Assert.IsNotNull(overlay);

            Assert.IsNotNull(new SerializedObject(overlay).FindProperty("progressFill").objectReferenceValue,
                "Scene load progress would be reported to nothing.");
        }

        private static UIScreen FindScreen(ScreenId id)
        {
            foreach (UIScreen screen in LoadScreens())
            {
                if (screen.Id == id)
                {
                    return screen;
                }
            }

            Assert.Fail($"No screen with id '{id}' in the UI root prefab.");
            return null;
        }

        private static void AssertScreenHasListenerFor(ScreenId id, string methodName)
        {
            UIScreen screen = FindScreen(id);

            foreach (Button button in screen.GetComponentsInChildren<Button>(true))
            {
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                {
                    if (button.onClick.GetPersistentMethodName(i) == methodName)
                    {
                        return;
                    }
                }
            }

            Assert.Fail($"No button on {id} calls '{methodName}', so that action is unreachable by the player.");
        }
    }
}
