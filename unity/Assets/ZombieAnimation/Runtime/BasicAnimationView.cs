using System;
using UnityEngine;

namespace PlantTouchZombie.AnimationSample
{
    // Visual-only AN-04 component. It never changes root position, HP, score or damage.
    public sealed class BasicAnimationView : MonoBehaviour
    {
        [Serializable] public sealed class Pose { public float sourceFrame, headX, headY, headAngle, headScaleX, headScaleY; }
        [Serializable] public sealed class Clip { public string name; public float fps; public bool loop; public Pose[] frames; }
        [Serializable] public sealed class Config
        {
            public string targetUnity; public float pixelsPerUnit, faceLocalX, faceLocalY;
            public float symbolWorldSizeBeforeHeadScale, referenceWalkSpeed, hitDuration, deathHold, deathFade, headDropLifetime;
            public Clip[] clips;
        }
        public TextAsset animationJson;
        public Sprite[] walkBodies, attackBodies;
        public Sprite[] collapseBodies;
        public Material inkMaterial;
        const float CollapseSeconds = 1.05f;
        public PlantTouchZombie.Data.ZombieHeadArt headArt;
        public Sprite headSprite;
        public Sprite[] symbolSprites;
        public int startingSymbol;
        public int sortingOrder;
        public Color normalColor = Color.white;
        public Color FrostTint { get; set; } = Color.white;
        public float PlaybackRate { get; private set; } = 1f;
        public bool IsDead { get; private set; }
        public bool IsAttacking { get; private set; }
        public int SymbolIndex { get; private set; }
        public Transform HeadAnchor => head;
        public Transform SymbolAnchor => symbol;
        public SpriteRenderer BodyRenderer => bodyRenderer;
        public int PoseFrame { get; private set; }
        public bool Paused { get; set; }
        public int DetachedHeadCount { get; private set; }
        public void SetSymbolVisible(bool visible) { if (symbolRenderer != null) symbolRenderer.enabled = visible; }
        public void DetachHead() { SpawnDetachedHead(); }
        public void RandomizePhase() { phase = UnityEngine.Random.value * config.clips[0].frames.Length / config.clips[0].fps; }
        public float ReferenceWalkSpeed => config == null ? 0.27065f : config.referenceWalkSpeed;
        public string CurrentState => IsDead ? "Death" : hitRemaining > 0 ? "Hit" : IsAttacking ? "Attack" : "Walk";
        Config config;
        Transform visual, head, symbol;
        SpriteRenderer bodyRenderer, headRenderer, symbolRenderer, neckRenderer;
        float phase, hitRemaining, deathElapsed;
        int frozenFrame;

        void Awake()
        {
            if (animationJson == null || headSprite == null || walkBodies == null || walkBodies.Length == 0)
            { Debug.LogError("BasicAnimationView: missing sample assets", this); enabled = false; return; }
            config = JsonUtility.FromJson<Config>(animationJson.text);
            visual = Child(transform, "Visual_Only");
            bodyRenderer = Child(visual, "Body_Headless").gameObject.AddComponent<SpriteRenderer>();
            head = Child(visual, "Head_Detachable");
            headRenderer = head.gameObject.AddComponent<SpriteRenderer>(); headRenderer.sprite = headArt ? headArt.Selected.Image : headSprite;
            if (headArt)
            {
                neckRenderer = Child(visual,"Neck").gameObject.AddComponent<SpriteRenderer>();
                neckRenderer.sprite = headArt.neck.Image;
            }
            symbol = Child(head, "Symbol_Anchor");
            symbolRenderer = symbol.gameObject.AddComponent<SpriteRenderer>();
            symbol.localPosition = headArt ? headArt.MarkOffset : new Vector3(config.faceLocalX, config.faceLocalY, 0);
            if (inkMaterial != null)
            {
                symbolRenderer.sharedMaterial = inkMaterial;
                var ink = new MaterialPropertyBlock();
                ink.SetFloat("_InkExpand", 2.5f);
                symbolRenderer.SetPropertyBlock(ink);
            }
            float size = headArt ? headArt.MarkSize * 1.40f : config.symbolWorldSizeBeforeHeadScale * 1.16f;
            symbol.localScale = new Vector3(size, size, 1);
            SetSymbol(startingSymbol); SetSortingOrder(sortingOrder); ApplyPose(0);
        }
        static Transform Child(Transform parent, string name)
        { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }
        public void SetSortingOrder(int value)
        {
            sortingOrder = value;
            if (bodyRenderer == null) return;
            bodyRenderer.sortingOrder = value;
            if (neckRenderer) neckRenderer.sortingOrder = value-1;
            headRenderer.sortingOrder = value + 2; symbolRenderer.sortingOrder = value + 3;
        }
        public void SetSymbol(int index)
        {
            if (symbolSprites == null || symbolSprites.Length == 0) return;
            SymbolIndex = ((index % symbolSprites.Length) + symbolSprites.Length) % symbolSprites.Length;
            if (symbolRenderer != null) symbolRenderer.sprite = symbolSprites[SymbolIndex];
            if (headArt && headArt.Classic && symbol) FitMark();
        }
        public void SetPlaybackRate(float rate) { PlaybackRate = Mathf.Max(0, rate); }
        public void SetAttacking(bool value)
        {
            if (IsDead || IsAttacking == value) return;
            IsAttacking = value; phase = 0; ApplyPose(0);
        }
        // Call once per visual hit. Snapshot old sign BEFORE choosing the next one.
        // This is a preview interface, not a second damage system.
        public void PlayHit(bool detachOldHead = false, int nextSymbol = -1)
        {
            if (IsDead) return;
            if (detachOldHead) SpawnDetachedHead();
            if (nextSymbol >= 0) SetSymbol(nextSymbol);
            hitRemaining = config.hitDuration;
        }
        public void DropHeadWhileAlive(int nextSymbol)
        { PlayHit(true, nextSymbol); }
        public void PlayDeath(bool detachHead = true)
        {
            if (IsDead) return;
            if (detachHead) SpawnDetachedHead();
            IsDead = true; deathElapsed = 0;
            frozenFrame = FrameIndex(); head.gameObject.SetActive(false);
            if (neckRenderer) neckRenderer.enabled = false;
            hitRemaining = 0; visual.localPosition = Vector3.zero; visual.localRotation = Quaternion.identity;
        }
        public void ResetPreview(int symbolIndex = 0)
        {
            IsDead = false; IsAttacking = false; phase = 0; deathElapsed = 0; hitRemaining = 0; PlaybackRate = 1;
            if (neckRenderer) neckRenderer.enabled = true;
            head.gameObject.SetActive(true); visual.localPosition = Vector3.zero; visual.localRotation = Quaternion.identity;
            SetSymbol(symbolIndex); SetColor(1); ApplyPose(0);
        }
        void LateUpdate()
        {
            if (config == null) return;
            if (IsDead)
            {
                deathElapsed += Time.deltaTime;
                if (collapseBodies != null && collapseBodies.Length > 0)
                {
                    int frame = Mathf.FloorToInt(Mathf.Clamp01(deathElapsed / CollapseSeconds) * (collapseBodies.Length - 1));
                    PoseFrame = frame;
                    bodyRenderer.sprite = collapseBodies[frame];
                    float fade = Mathf.InverseLerp(CollapseSeconds + config.deathHold, 2.05f, deathElapsed);
                    SetColor(1 - Mathf.SmoothStep(0, 1, fade));
                }
                else
                {
                    ApplyPose(frozenFrame);
                    SetColor(1 - Mathf.Clamp01((deathElapsed - config.deathHold) / config.deathFade));
                }
                return;
            }
            var clip = config.clips[IsAttacking ? 1 : 0];
            if (!Paused) phase = Mathf.Repeat(phase + Time.deltaTime * PlaybackRate, clip.frames.Length / clip.fps);
            ApplyPose(FrameIndex());
            if (hitRemaining > 0)
            {
                hitRemaining = Mathf.Max(0, hitRemaining - Time.deltaTime);
                float u = 1 - hitRemaining / config.hitDuration;
                float impulse = DropMotion.Recoil(u);
                visual.localPosition = new Vector3(.022f,-.025f,0) * impulse;
                visual.localRotation = Quaternion.Euler(0, 0, impulse * -6);
                SetColor(1, Color.Lerp(normalColor, new Color(1, 0.65f, 0.65f), impulse));
            }
            else
            { visual.localPosition = Vector3.zero; visual.localRotation = Quaternion.identity; SetColor(1); }
            // Follow the face anchor but cancel head tilt and hit recoil on the live sign.
            symbol.rotation = Quaternion.identity;
        }
        int FrameIndex()
        {
            var clip = config.clips[IsAttacking ? 1 : 0];
            return Mathf.FloorToInt(phase * clip.fps) % clip.frames.Length;
        }
        void ApplyPose(int index)
        {
            int c = IsAttacking ? 1 : 0; var clip = config.clips[c]; var sprites = c == 1 ? attackBodies : walkBodies;
            index = Mathf.Clamp(index, 0, Mathf.Min(clip.frames.Length, sprites.Length) - 1);
            PoseFrame = index;
            var p = clip.frames[index]; bodyRenderer.sprite = sprites[index];
            head.localPosition = new Vector3(p.headX, p.headY, 0);
            head.localRotation = Quaternion.Euler(0, 0, p.headAngle);
            head.localScale = new Vector3(p.headScaleX, p.headScaleY, 1);
            if (headArt && headArt.Classic)
            {
                var layer = headArt.Selected;
                headRenderer.sprite = layer.Image;
                var xy = new Vector2(p.headScaleX,p.headScaleY)*headArt.basicUnit;
                head.localPosition += head.localRotation*(Vector3)Vector2.Scale(xy,layer.offset);
                head.localScale = new Vector3(xy.x*layer.Height,xy.y*layer.Height,1);
                var collar = headArt.collars[index+(IsAttacking ? config.clips[0].frames.Length : 0)];
                neckRenderer.transform.localPosition = collar + (headArt.neck.offset-headArt.neckBase)*headArt.basicNeckUnit;
                neckRenderer.transform.localScale = Vector3.one*(headArt.neck.size.y*headArt.basicNeckUnit);
                FitMark();
            }
            else if (neckRenderer)
            {
                // Keep the collar under the jaw while the skull rolls around it.
                head.localPosition += new Vector3(.018f,-.038f,0);
                head.localScale = new Vector3(p.headScaleX*1.065f,p.headScaleY*1.065f,1);
                var socket = head.localPosition + head.localRotation * new Vector3(.19f,-.255f);
                var collar = new Vector3(-.04f,1.88f);
                neckRenderer.transform.localPosition = Vector3.Lerp(socket,collar,.46f);
                neckRenderer.transform.localRotation = Quaternion.Euler(0,0,.4f*p.headAngle);
                neckRenderer.transform.localScale = Vector3.one*.32f;
            }
            symbol.rotation = Quaternion.identity;
        }
        void FitMark()
        {
            var layer = headArt.Selected;
            symbol.localPosition = (headArt.MarkCenter-layer.offset)/layer.Height;
            float side = headArt.Ink(SymbolIndex,headArt.safeRadius)/layer.Height;
            float min = Mathf.Min(head.localScale.x,head.localScale.y);
            symbol.localScale = new Vector3(side*min/head.localScale.x,side*min/head.localScale.y,1);
        }

        void SetColor(float alpha, Color? tint = null)
        {
            Color c = tint ?? (normalColor * FrostTint);
            c.a *= alpha; bodyRenderer.color = c; headRenderer.color = headArt ? c*headArt.SkinTint : c;
            if (neckRenderer) neckRenderer.color = c;
            symbolRenderer.color = new Color(1, 1, 1, alpha);
        }
        void SpawnDetachedHead()
        {
            if (head == null || !head.gameObject.activeSelf) return;
            DetachedHeadCount++;
            var copy = Instantiate(head.gameObject, head.position, head.rotation);
            copy.name = "Dropped_Head_Sign_" + SymbolIndex; copy.transform.localScale = head.lossyScale;
            foreach (var r in copy.GetComponentsInChildren<SpriteRenderer>()) r.sortingOrder += 3;
            var fall = copy.AddComponent<DetachedHeadVisual>();
            fall.groundY = transform.position.y + .025f;
        }
    }
}
