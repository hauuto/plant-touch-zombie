using System;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Reusable periodic submerge/surface cycle shared by Snorkel (3s down / 3s up)
    /// and BossShark (3s down / 6s up).
    /// </summary>
    public sealed class SubmergeCycle
    {
        public const float SnorkelSubmergeSeconds = 3f;
        public const float SnorkelSurfaceSeconds = 3f;
        public const float SharkSubmergeSeconds = 3f;
        public const float SharkSurfaceSeconds = 6f;

        private readonly float _submergeDuration;
        private readonly float _surfaceDuration;
        // Accumulate frame deltas without rounding the remaining duration every frame.
        private double _timer;
        public float TimeLeft => (float)_timer;

        public bool IsSubmerged { get; private set; }

        public SubmergeCycle(float submergeDuration, float surfaceDuration, bool startSubmerged = false)
        {
            _submergeDuration = Math.Max(0.1f, submergeDuration);
            _surfaceDuration = Math.Max(0.1f, surfaceDuration);
            IsSubmerged = startSubmerged;
            _timer = startSubmerged ? _submergeDuration : _surfaceDuration;
        }

        /// <summary>Advances the cycle by dt seconds. Sets justSurfaced=true when transitioning from submerged to surfaced.</summary>
        public void Step(float dt, out bool justSurfaced)
        {
            justSurfaced = false;
            if (dt <= 0f) return;

            _timer -= dt;
            while (_timer <= 0f)
            {
                if (IsSubmerged)
                {
                    IsSubmerged = false;
                    justSurfaced = true;
                    _timer += _surfaceDuration;
                }
                else
                {
                    IsSubmerged = true;
                    _timer += _submergeDuration;
                }
            }
        }
    }
}
