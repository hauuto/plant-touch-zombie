using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    public sealed class WaveProgressTracker
    {
        const float CatchUpSeconds = .4f;
        int _count, _index;
        float _elapsed, _duration, _from;
        public float Progress { get; private set; }

        public void Reset(int count)
        {
            _count = count;
            _index = -1;
            Progress = _duration = 0f;
        }

        public void Warn(int index)
        {
            if (index < 0 || index >= _count) return;
            _duration = 0f;
            Progress = Mathf.Max(Progress, (float)index / _count);
        }

        public void Begin(int index, float duration)
        {
            if (index < 0 || index >= _count || index <= _index) return;
            _index = index;
            _duration = Mathf.Max(.1f, duration);
            _elapsed = 0f;
            _from = Progress;
        }

        public void Tick(float delta)
        {
            if (delta <= 0f || _duration <= 0f) return;
            _elapsed += delta;
            float target = WaveGate.TimedProgress(_index, _count, _elapsed, _duration);
            Progress = Mathf.Max(Progress, Mathf.Lerp(_from, target, _elapsed / CatchUpSeconds));
        }

        public void Complete()
        {
            _duration = 0f;
            Progress = 1f;
        }
    }
}
