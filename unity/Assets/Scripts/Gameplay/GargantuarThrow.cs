using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    // The existing smash clip reaches the forward swing around frame 19 of 33.
    internal sealed class GargantuarThrow
    {
        const int Damage = 3;
        const float StunSeconds = .6f;
        const float Release = .5f;
        const float Flight = .8f;
        const float Return = .55f;
        readonly SupportPlant _target;
        Vector3 _aim, _start;
        Quaternion _rotation;
        float _elapsed;
        bool _released, _impacted;

        public GargantuarThrow(SupportPlant target)
        {
            _target = target;
            _aim = target.transform.position + Vector3.up * .42f;
        }

        public bool Tick(float delta)
        {
            if (!_impacted)
            {
                if (!_target || !_target.isActiveAndEnabled || !_target.IsAlive) return false;
                _aim = _target.transform.position + Vector3.up * .42f;
            }
            _elapsed += delta;
            if (!_impacted && _elapsed >= Release + Flight)
            {
                // Render one frame at the plant before starting the return.
                _elapsed = Release + Flight;
                _impacted = true;
                _target.TakeThrowHit(Damage, StunSeconds); // A ranged hit must not trigger a walk into the house.
                var juice = JuiceManager.Instance;
                if (juice)
                {
                    var color = new Color(1f, .35f, .16f);
                    juice.SpawnHitBurst(_aim, color, 8);
                    juice.SpawnFloatingPopup(_aim + Vector3.up * .4f, $"-{Damage} HP", color, 40);
                    juice.Shake(.08f);
                }
            }
            return _elapsed < Release + Flight + Return;
        }

        // Sample the animated hand first, then move the same sprite along the arc.
        public void Pose(Transform pole)
        {
            if (!_released)
            {
                _start = pole.position;
                _rotation = pole.rotation;
                if (_elapsed < Release) return;
                _released = true;
            }
            float t = Mathf.Clamp01(_impacted ? (_elapsed - Release - Flight) / Return : (_elapsed - Release) / Flight);
            Vector3 from = _impacted ? _aim : _start;
            Vector3 to = _impacted ? pole.position : _aim;
            float arc = (_impacted ? .64f : .85f) * 4f * t * (1f - t);
            var spin = Quaternion.Euler(0f, 0f, 360f * t);
            var rotation = _impacted ? Quaternion.Slerp(_rotation, pole.rotation, t) : _rotation;
            pole.SetPositionAndRotation(Vector3.Lerp(from, to, t) + Vector3.up * arc, spin * rotation);
        }
    }
}
