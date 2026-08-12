using UnityEngine;

namespace PuzzleGame.Audio
{
    /// <summary>
    /// Converts between the linear 0..1 volume a UI slider produces and the decibels an AudioMixer expects.
    /// <para>
    /// Wiring a slider straight to a mixer parameter is a classic bug: the mixer's range is roughly
    /// -80..0 dB and is logarithmic, so a linear slider spends most of its travel in a range the ear
    /// barely distinguishes. The logarithmic mapping here makes the slider's midpoint sound like half
    /// volume.
    /// </para>
    /// </summary>
    public static class VolumeConversion
    {
        /// <summary>Decibel value the mixer treats as silence.</summary>
        public const float SilenceDecibels = -80f;

        /// <summary>Converts a linear 0..1 volume to decibels.</summary>
        public static float LinearToDecibels(float linear)
        {
            // Below this the result is inaudible, and Log10(0) is negative infinity.
            if (linear <= 0.0001f)
            {
                return SilenceDecibels;
            }

            return Mathf.Log10(Mathf.Clamp01(linear)) * 20f;
        }

        /// <summary>Converts a decibel value back to linear 0..1, for restoring a slider from the mixer.</summary>
        public static float DecibelsToLinear(float decibels)
        {
            if (decibels <= SilenceDecibels)
            {
                return 0f;
            }

            return Mathf.Clamp01(Mathf.Pow(10f, decibels / 20f));
        }
    }
}
