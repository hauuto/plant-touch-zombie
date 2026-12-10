using System;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public class ZombieController : MonoBehaviour
    {
        public ZombieData Data { get; private set; }
        public int LaneIndex { get; private set; }
        public int CurrentHp { get; private set; }
        public SymbolEntry CurrentSymbol { get; private set; }
        public bool IsAlive { get; private set; }
        public bool IsSlowed => _slowTimer > 0f;

        public Vector3 HitPoint => transform.position + new Vector3(0f, 0.65f * (Data != null ? Data.visualScale : 1f), 0f);

        public event Action<ZombieController> OnDied;
        public event Action<ZombieController> OnReachedLoseLine;
        public event Action<ZombieController> OnThrowImpsTriggered;

        private SpriteRenderer _bodyRenderer;
        private Animator _animator;
        private SpriteRenderer _symbolBadgeBg;
        private SpriteRenderer _symbolIconRenderer;

        private float _baseWalkSpeed;
        private float _loseLineX;
        private float _slowMultiplier = 1f;
        private float _slowTimer = 0f;
        private float _hitFlashTimer = 0f;
        private float _symbolPopTimer = 0f;
        private bool _hasThrownImps = false;
        private float _laneY;
        private float _hopClock;

        private static Sprite _circleBadgeSprite;

        public void Initialize(
            ZombieData data,
            int laneIndex,
            float baseWalkSpeed,
            float loseLineX,
            int sortingOrder,
            SymbolEntry initialSymbol)
        {
            Data = data;
            LaneIndex = laneIndex;
            CurrentHp = data.maxHp;
            _baseWalkSpeed = baseWalkSpeed;
            _loseLineX = loseLineX;
            IsAlive = true;
            _laneY = transform.position.y;
            _hopClock = UnityEngine.Random.Range(0f, 0.3f);

            transform.localScale = Vector3.one * data.visualScale;

            _bodyRenderer = GetComponent<SpriteRenderer>();
            if (_bodyRenderer == null) _bodyRenderer = gameObject.AddComponent<SpriteRenderer>();
            _bodyRenderer.sprite = data.defaultSprite;
            _bodyRenderer.sortingOrder = sortingOrder;

            _animator = GetComponent<Animator>();
            if (_animator == null) _animator = gameObject.AddComponent<Animator>();
            _animator.runtimeAnimatorController = data.animatorController;

            BuildSymbolBadge(sortingOrder + 5);
            SetSymbol(initialSymbol);
        }

        private void BuildSymbolBadge(int sortingOrder)
        {
            var badgeObj = new GameObject("SymbolBadge");
            badgeObj.transform.SetParent(transform, false);
            badgeObj.transform.localPosition = new Vector3(Data.symbolOffset.x, Data.symbolOffset.y, 0f);

            // Soft white circle backdrop for high mobile readability
            _symbolBadgeBg = badgeObj.AddComponent<SpriteRenderer>();
            _symbolBadgeBg.sprite = GetOrCreateCircleBadgeSprite();
            _symbolBadgeBg.color = new Color(1f, 1f, 1f, 0.88f);
            _symbolBadgeBg.sortingOrder = sortingOrder;
            badgeObj.transform.localScale = Vector3.one * 0.62f;

            var iconObj = new GameObject("SymbolIcon");
            iconObj.transform.SetParent(badgeObj.transform, false);
            iconObj.transform.localPosition = Vector3.zero;
            iconObj.transform.localScale = Vector3.one * 0.42f;

            _symbolIconRenderer = iconObj.AddComponent<SpriteRenderer>();
            _symbolIconRenderer.sortingOrder = sortingOrder + 1;
        }

        public void SetSymbol(SymbolEntry symbol)
        {
            CurrentSymbol = symbol;
            if (_symbolIconRenderer != null)
            {
                _symbolIconRenderer.sprite = symbol != null ? symbol.icon : null;
            }
            _symbolPopTimer = 0.22f;
        }

        public bool TakeDamage(int amount, Func<ZombieController, SymbolEntry> nextSymbolProvider)
        {
            if (!IsAlive) return false;

            CurrentHp -= amount;
            _hitFlashTimer = 0.14f;
            // No knockback: pushing zombies back made multi-HP zombies effectively slower (too easy).

            if (CurrentHp <= 0)
            {
                Die();
                return true;
            }

            // Gargantuar special: when HP drops below threshold (< 5), throw 3 Imps once
            if (Data.canThrowImps && !_hasThrownImps && CurrentHp < Data.throwHpThreshold)
            {
                _hasThrownImps = true;
                if (_animator != null) _animator.SetTrigger("Throw");
                OnThrowImpsTriggered?.Invoke(this);
            }

            // Still alive -> assign a fresh symbol
            if (nextSymbolProvider != null)
            {
                SetSymbol(nextSymbolProvider(this));
            }
            return false;
        }

        public void ApplySlow(float speedMultiplier, float duration)
        {
            if (!IsAlive) return;
            // Design rule: do NOT stack slow factor; refresh timer only.
            _slowMultiplier = Mathf.Min(_slowMultiplier, speedMultiplier);
            _slowTimer = duration;
        }

        private void Die()
        {
            IsAlive = false;
            if (Data.hops)
            {
                transform.position = new Vector3(transform.position.x, _laneY, transform.position.z);
                transform.localScale = Vector3.one * Data.visualScale;
            }
            if (_symbolBadgeBg != null) _symbolBadgeBg.gameObject.SetActive(false);
            if (_animator != null) _animator.SetTrigger("Die");
            OnDied?.Invoke(this);
            Destroy(gameObject, 2.2f);
        }

        private void Update()
        {
            if (!IsAlive) return;

            if (_slowTimer > 0f)
            {
                _slowTimer -= Time.deltaTime;
                if (_slowTimer <= 0f) _slowMultiplier = 1f;
            }

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= Time.deltaTime;
            }

            // Visual tint priority: hit flash > slow tint > normal
            if (_bodyRenderer != null)
            {
                if (_hitFlashTimer > 0f)
                    _bodyRenderer.color = new Color(1f, 0.7f, 0.7f, 1f);
                else if (_slowTimer > 0f)
                    _bodyRenderer.color = new Color(0.55f, 0.85f, 1f, 1f);
                else
                    _bodyRenderer.color = Color.white;
            }

            // Pop animation on symbol change + danger pulse when close to lose line
            if (_symbolBadgeBg != null)
            {
                bool inDanger = transform.position.x < _loseLineX + 2.6f;
                if (_symbolPopTimer > 0f)
                {
                    _symbolPopTimer -= Time.deltaTime;
                    float t = 1f - Mathf.Clamp01(_symbolPopTimer / 0.22f);
                    float scale = Mathf.Lerp(0.88f, 0.64f, Ease.OutBack(t));
                    _symbolBadgeBg.transform.localScale = Vector3.one * scale;
                }
                else if (inDanger)
                {
                    float pulse = 0.64f + Mathf.Sin(Time.time * 10f) * 0.06f;
                    _symbolBadgeBg.transform.localScale = Vector3.one * pulse;
                    _symbolBadgeBg.color = new Color(1f, 0.78f, 0.78f, 0.95f);
                }
                else
                {
                    _symbolBadgeBg.transform.localScale = Vector3.one * 0.64f;
                    _symbolBadgeBg.color = new Color(1f, 1f, 1f, 0.90f);
                }
            }

            // Move right-to-left
            float speed = _baseWalkSpeed * Data.speedMultiplier * _slowMultiplier;
            if (Data.hops) UpdateHop(speed);
            else transform.position += Vector3.left * (speed * Time.deltaTime);

            if (transform.position.x <= _loseLineX)
            {
                IsAlive = false;
                OnReachedLoseLine?.Invoke(this);
            }
        }

        // PvZ pogo: bounces continuously (no resting on the ground), moving forward at a constant
        // pace; quick squash at each stick contact, slight stretch at the top of the bounce.
        private void UpdateHop(float speed)
        {
            float air = Mathf.Max(0.1f, Data.hopAirTime);
            float slowStretch = 1f / Mathf.Max(0.2f, _slowMultiplier);
            _hopClock += Time.deltaTime / slowStretch;
            float u = (_hopClock % air) / air;

            Vector3 pos = transform.position;
            pos.x -= speed * Time.deltaTime;
            pos.y = _laneY + 4f * Data.hopHeight * u * (1f - u);
            transform.position = pos;

            float s = Data.visualScale;
            float contact = Mathf.Max(0f, 1f - Mathf.Min(u, 1f - u) / 0.12f); // 1 at contact, 0 mid-air
            float squash = contact * 0.12f - (1f - contact) * 0.03f;
            transform.localScale = new Vector3(s * (1f + squash), s * (1f - squash), 1f);
        }

        private static Sprite GetOrCreateCircleBadgeSprite()
        {
            if (_circleBadgeSprite != null) return _circleBadgeSprite;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            float outerR = size * 0.48f;
            float innerR = size * 0.42f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    if (d <= innerR)
                        tex.SetPixel(x, y, Color.white);
                    else if (d <= outerR)
                        tex.SetPixel(x, y, new Color(0.15f, 0.15f, 0.15f, 0.95f));
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            _circleBadgeSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _circleBadgeSprite;
        }
    }
}
