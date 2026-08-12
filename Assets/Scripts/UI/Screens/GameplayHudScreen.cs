using PuzzleGame.Core.Events;
using TMPro;
using UnityEngine;

namespace PuzzleGame.UI.Screens
{
    /// <summary>
    /// Non-blocking HUD shown during play. Owns the pause entry point and mirrors the level scoreboard.
    /// <para>
    /// It reads the board through <see cref="LevelProgressEvent"/> and nothing else. The UI assembly does
    /// not reference Gameplay — a HUD that reached into the board for a score would make the two
    /// impossible to build, test or replace separately, and this screen has to keep working in contexts
    /// where there is no board at all.
    /// </para>
    /// </summary>
    public sealed class GameplayHudScreen : GameScreenBase
    {
        [SerializeField]
        [Tooltip("Displays the current score. Optional — leave empty on a HUD that does not show one.")]
        private TMP_Text scoreLabel;

        [SerializeField]
        [Tooltip("Displays moves remaining. Hidden automatically on a level with no move limit.")]
        private TMP_Text movesLabel;

        [SerializeField]
        [Tooltip("Displays time remaining. Hidden automatically on an untimed level.")]
        private TMP_Text timeLabel;

        [SerializeField]
        [Tooltip("Optional. Horizontally scaled from 0..1 as the score approaches the one-star target.")]
        private RectTransform targetProgressFill;

        [SerializeField]
        [Tooltip("Star icons enabled as each threshold is passed, in ascending order.")]
        private GameObject[] starIcons;

        /// <summary>Hooked to the Pause button.</summary>
        public void OnPausePressed() => GameFlow.SetPaused(true);

        private void OnEnable() => EventBus.Subscribe<LevelProgressEvent>(OnProgressChanged);

        private void OnDisable() => EventBus.Unsubscribe<LevelProgressEvent>(OnProgressChanged);

        private void OnProgressChanged(LevelProgressEvent progress)
        {
            // Progress arrives once per scored move and once per displayed second, so plain formatting
            // here is a handful of small strings per level rather than a per-frame allocation.
            if (scoreLabel != null)
            {
                scoreLabel.text = progress.Score.ToString();
            }

            if (movesLabel != null)
            {
                movesLabel.gameObject.SetActive(progress.HasMoveLimit);

                if (progress.HasMoveLimit)
                {
                    movesLabel.text = progress.MovesRemaining.ToString();
                }
            }

            if (timeLabel != null)
            {
                timeLabel.gameObject.SetActive(progress.HasTimeLimit);

                if (progress.HasTimeLimit)
                {
                    int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(progress.SecondsRemaining));
                    timeLabel.text = $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
                }
            }

            if (targetProgressFill != null)
            {
                // Scaled rather than filled, matching LoadingOverlay: it keeps this assembly free of the
                // uGUI assembly and works whatever the bar is made of.
                float fill = progress.TargetScore > 0 && progress.TargetScore != int.MaxValue
                    ? Mathf.Clamp01(progress.Score / (float)progress.TargetScore)
                    : 0f;

                Vector3 scale = targetProgressFill.localScale;
                targetProgressFill.localScale = new Vector3(fill, scale.y, scale.z);
            }

            if (starIcons == null)
            {
                return;
            }

            for (int i = 0; i < starIcons.Length; i++)
            {
                if (starIcons[i] != null)
                {
                    starIcons[i].SetActive(i < progress.Stars);
                }
            }
        }

        /// <inheritdoc />
        public override bool HandleBackRequest()
        {
            // Back during play means pause, not "leave the level". Losing progress to a stray
            // back-swipe is one of the most common complaints about Android games.
            GameFlow.SetPaused(true);
            return true;
        }
    }
}
