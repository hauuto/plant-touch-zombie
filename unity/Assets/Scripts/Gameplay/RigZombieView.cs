using System;
using UnityEngine;
using UnityEngine.Rendering;
using PlantTouchZombie.Data;
using Clip = PlantTouchZombie.Data.ZombieMotionRig.Clip;

namespace PlantTouchZombie.Gameplay
{
    [DefaultExecutionOrder(55)]
    public sealed partial class RigZombieView : ZombieVisualView
    {
        public override string CurrentId { get; protected set; }
        public override SpriteRenderer Body { get; protected set; }
        public override Vector2 QueueOffset { get; protected set; }
        public override float QueueScale { get; protected set; }
        public string StateName => BakedZombieView.SelectState(zombie);
        public SpriteRenderer Sign { get; private set; }
        public string Playing => clip?.name;

        ZombieController zombie;
        ZombieType kind;
        ZombieMotionRig rig;
        ZombieMotionRig.Timeline motion;
        Transform root;
        SpriteRenderer[] parts;
        SpriteRenderer face, passenger, passengerSign, special;
        readonly System.Collections.Generic.List<Sprite> slices = new();
        int order, rider = -1;
        bool walking, removed, dead, visible = true, popped, floating;
        float frame, age, hit, elapsed, actionLeft, actionLength, dive, pop;
        string action;
        Vector3 launch;
        Clip clip;
        public Color FrostTint { get; internal set; } = Color.white;
        internal bool UseCombatTint { get; set; }
        private Color PoseTint => UseCombatTint ? Body.color : FrostTint;

        SpriteRenderer Layer(string label, int z)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(root, false);
            var layer = obj.AddComponent<SpriteRenderer>();
            layer.sortingOrder = z;
            return layer;
        }

        SpriteRenderer Mark(int z)
        {
            var sign = Layer("CurrentSymbol", z);
            sign.sharedMaterial = rig.inkMaterial;
            var block = new MaterialPropertyBlock();
            block.SetFloat("_InkExpand", 2.5f);
            sign.SetPropertyBlock(block);
            return sign;
        }

        public override void Initialize(ZombieData data, int sortingOrder)
        {
            zombie = GetComponent<ZombieController>();
            kind = data.zombieType;
            rig = data.motionRig ? data.motionRig : data.damagedBody;
            if (kind == ZombieType.Basic) missing.Add("anim_cone");
            motion = rig.Motion;
            order = sortingOrder;
            root = new GameObject("Animated layers").transform;
            root.SetParent(transform, false);
            root.gameObject.AddComponent<SortingGroup>().sortingOrder = order;
            // Combat writes hit, windup and frost colours to this shared tint channel.
            Body = root.gameObject.AddComponent<SpriteRenderer>();
            QueueOffset = new Vector2(0, 1.95f);
            QueueScale = .24f;
            parts = new SpriteRenderer[motion.names.Length];
            for (int i = 0; i < parts.Length; i++) parts[i] = Layer(motion.names[i], i);
            if (!motion.authored)
            {
                face = Layer("Face", 60);
                face.sprite = rig.headArt ? rig.headArt.Selected.Image : rig.headSprite;
                BindHead();
            }
            Sign = Mark(61);
            rider = Array.IndexOf(motion.names, "zombie_imp_head");
            if (rider >= 0)
            {
                passenger = Layer("ImpFace", 55);
                passenger.sprite = passengerArt ? passengerArt.Selected.Image : rig.headSprite;
                passengerSign = Mark(56);
            }
            if (motion.authored)
            {
                face = parts[motion.head];
                face.name = "Face";
                if (rig.headArt) BindHead();
                rider = Array.IndexOf(motion.names, "passenger_head");
                if (rider >= 0)
                {
                    passenger = parts[rider];
                    passengerSign = Mark(56);
                }
                if (kind == ZombieType.BossShroomGargantuar) ApplyShroomSkin();
                zombie.OnZombossBungeeImp += CueImp;
            }
            else { PrepareSpecial(data); AttachEquipment(data); }
            zombie.OnBossSmashExecuted += Smash;
            zombie.OnZombossIceball += Ice;
            clip = motion.clips[0];
            frame = Mathf.Repeat(GetHashCode() * .317f, 1f) * (clip.poses.Length / parts.Length);
            Sample(0);
        }

        void OnDestroy()
        {
            if (zombie != null)
            {
                zombie.OnBossSmashExecuted -= Smash;
                zombie.OnZombossIceball -= Ice;
                zombie.OnZombossBungeeImp -= CueImp;
            }
            foreach (var sprite in slices) Destroy(sprite);
        }

        void Smash(ZombieController _)
        {
            if (motion.authored)
            {
                switch (kind)
                {
                    case ZombieType.BossShark: Cue("breach"); break;
                    case ZombieType.BossZomboss: Cue("stomp"); break;
                    case ZombieType.BossShroomGargantuar: Cue("spore_release"); break;
                    case ZombieType.BossFogGargantuar: Cue("fog_release"); break;
                }
                return;
            }
            if (kind == ZombieType.BossShark) Play("ride", .68f);
            else if (kind == ZombieType.BossZomboss) Play("stomp_3", .85f);
            else if (rider >= 0) Play("smash", .85f);
        }
        void Ice(ZombieController _, int lane)
        {
            if (motion.authored) Cue("iceball_cast");
            else Play("stomp_3", .8f);
        }
        public override bool SetSymbol(string id)
        {
            CurrentId = id;
            int index = BakedZombieVisuals.SymbolIndex(id);
            markIndex = index;
            Sign.sprite = index < 0 ? null : rig.symbolSprites[index];
            if (passengerSign) passengerSign.sprite = Sign.sprite;
            SetSymbolVisibility(visible);
            return index >= 0;
        }
        public override void SetSymbolVisibility(bool value)
        {
            visible = value;
            Sign.enabled = value && !dead && Sign.sprite != null;
            if (passengerSign) passengerSign.enabled = Sign.enabled && !removed && passenger.enabled;
        }
        public override void SetWalking(bool value) => walking = value;
        public override void SetFeedback(bool windingUp, bool inDanger, float amount) => pop = Mathf.Clamp01(amount);
        public override void RemovePassenger()
        {
            removed = true;
            if (passenger) passenger.enabled = passengerSign.enabled = false;
            if (motion.authored)
            {
                RemovePart("passenger_body");
                RemovePart("passenger_head");
                return;
            }
            if (zombie.ActiveThrow == null) Play("throw", .8f);
        }
        public override void DropHead()
        {
            if (dead) return;
            // A projectile can arrive on the first surfaced frame, before LateUpdate poses the gear.
            if (kind == ZombieType.Snorkel && !zombie.IsSubmerged && !face.enabled) Sample(0);
            bool wet = zombie.WaterImpact || zombie.IsInPool;
            FallingZombieHead.Snapshot(face, Sign, CurrentId, transform.position.y + (wet ? .24f - SwimDrop : .025f),
                order + 1, wet, wet ? zombie.PoolLandingX + .16f : (float?)null);
            hit = .28f;
            if (motion.authored && actionLeft <= 0) Cue(zombie.IsBungeeDropping && kind == ZombieType.Bungee ? "airborne_hit" : "hit");
        }
        public override void BeginPendingDeath() => PlayDeath();
        public override void PlayDeath()
        {
            if (dead) return;
            dead = true;
            if (zombie.FallsInPool) BeginSinking();
            face.enabled = false;
            SetSymbolVisibility(false);
            actionLeft = 0;
            Sample(0);
            if (sinking) Sink();
        }

        bool sinking, splashed;
        float contact, drift;
        Transform waterline;
        static Sprite maskSprite;

        float SwimDrop => zombie.IsInPool && (kind == ZombieType.DuckyTube || kind == ZombieType.Snorkel)
            ? LaneLayout.WaterSwimmerDrop : 0f;

        void BeginSinking()
        {
            sinking = true;
            contact = zombie.IsInPool ? .08f : .35f;
            drift = zombie.PoolLandingX - transform.position.x;
            // The shark already has an authored sink with bubbles.
            if (motion.authored) return;
            if (!maskSprite)
            {
                maskSprite = Sprite.Create(Texture2D.whiteTexture,
                    new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                    Vector2.one * .5f, Texture2D.whiteTexture.width, 0, SpriteMeshType.FullRect);
                maskSprite.hideFlags = HideFlags.HideAndDontSave;
            }
            // Keep the mask inside this rig's SortingGroup so adjacent swimmers are unaffected.
            var mask = new GameObject("Waterline").AddComponent<SpriteMask>();
            waterline = mask.transform;
            waterline.SetParent(root, false);
            waterline.localScale = Vector3.one * 6;
            mask.sprite = maskSprite;
            foreach (var layer in root.GetComponentsInChildren<SpriteRenderer>(true))
                layer.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
        }

        void Sink()
        {
            float reach = Mathf.SmoothStep(0, 1, age / contact);
            float depth = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(contact, contact + .78f, age));
            if (!splashed && age >= contact)
            {
                splashed = true;
                WaterSplashEffect.PlayEntry(transform.position + new Vector3(drift, .19f - SwimDrop), order + 3);
            }
            if (motion.authored)
            {
                root.localPosition = new Vector3(drift / transform.lossyScale.x, -SwimDrop / transform.lossyScale.y);
                return;
            }
            root.localPosition += new Vector3(drift * reach / transform.lossyScale.x,
                .055f * Mathf.Sin(reach * Mathf.PI) - 1.55f * depth);
            if (kind != ZombieType.DuckyTube || !zombie.IsInPool)
                root.localRotation *= Quaternion.Euler(0, 0, 32 * reach + 22 * depth);
            float surface = Mathf.Lerp(-.28f, .19f, reach);
            waterline.SetPositionAndRotation(transform.position +
                Vector3.up * (surface - SwimDrop - 3 * transform.lossyScale.y), Quaternion.identity);
        }

        internal Vector3 ThrowOrigin { get; private set; }
        internal float ThrowProgress => actionLength > 0 ? Mathf.Clamp01(1 - actionLeft / actionLength) : 1;

        bool shroomLaunch;
        internal bool IsShroomImpAirborne => shroomLaunch && actionLeft > 0 && action == "thrown";

        public void LaunchFrom(Vector3 world, Vector3 ground, bool fromShroom = false)
        {
            shroomLaunch = fromShroom;
            if (fromShroom) ApplyShroomSkin();
            ThrowOrigin = ground;
            launch = transform.InverseTransformPoint(world);
            Play("thrown", fromShroom ? .66f : .43f);
        }
        void Play(string name, float seconds)
        {
            action = name;
            actionLeft = actionLength = seconds;
        }

        string Select()
        {
            if (dead)
            {
                if (sinking && (kind != ZombieType.DuckyTube || !zombie.IsInPool)) return clip.name;
                switch (kind)
                {
                    case ZombieType.Bungee:
                    case ZombieType.ScreenDoor:
                    case ZombieType.Conehead:
                    case ZombieType.Buckethead: return "death2";
                    case ZombieType.DuckyTube: return zombie.IsInPool ? "waterdeath" : "death2";
                    case ZombieType.BombCart: return "wheelie2";
                    case ZombieType.BossShark: return "ride";
                    case ZombieType.BossZomboss: return "idle";
                    default: return "death";
                }
            }
            if (actionLeft > 0) return action;
            bool eat = zombie.IsEating;
            switch (kind)
            {
                case ZombieType.Gargantuar:
                case ZombieType.BossShroomGargantuar:
                case ZombieType.BossFogGargantuar: return eat ? "smash" : "walk";
                case ZombieType.BossZomboss: return eat ? "stomp_3" : "idle";
                case ZombieType.BombCart: return eat ? "wheelie1" : "drive";
                case ZombieType.Pogo: if (zombie.IsOnPogo) return "pogo"; break;
                case ZombieType.BossShark: return "ride";
                case ZombieType.DuckyTube:
                    if (zombie.IsInPool) return eat ? "water_eat" : "swim";
                    return eat ? "eat" : "walk";
                case ZombieType.Snorkel:
                    if (!zombie.IsInPool) return "walk";
                    return zombie.IsSubmerged ? "swim" : "eat";
                case ZombieType.Balloon: if (!zombie.IsBalloonPopped) return "swing"; break;
                case ZombieType.Newspaper: if (zombie.IsNewspaperBroken) return eat ? "eat_nopaper" : "walk_nopaper"; break;
            }
            return eat ? "eat" : "walk";
        }

        float climb;

        void LateUpdate()
        {
            Sample(Time.deltaTime);
            if (sinking) Sink();
        }
        void Sample(float dt)
        {
            elapsed += dt;
            hit = Mathf.Max(0, hit - dt);
            if (dead) age += dt;
            if (motion.authored) { SampleSupplement(dt); return; }
            if (!dead && zombie.IsBalloonPopped && !popped)
            {
                popped = true;
                Play("pop", .55f);
            }
            if (actionLeft > 0 && (actionLeft -= dt) <= 0 && action == "thrown") Play("land", .22f);
            string name = Select();
            if ((kind == ZombieType.DuckyTube || kind == ZombieType.Snorkel) && !dead)
            {
                if (!floating && zombie.IsInPool)
                {
                    dive = .34f;
                    WaterSplashEffect.PlayEntry(transform.TransformPoint(-.24f, .32f, 0) + Vector3.down * SwimDrop, order + 3);
                }
                if (floating && zombie.OnLilyPad)
                {
                    climb = .34f;
                    WaterSplashEffect.PlayEntry(transform.TransformPoint(-.12f,.12f,0), order + 1);
                }
                floating = zombie.IsInPool;
            }
            if (clip.name != name) { clip = motion.Find(name); frame = 0; }
            int count = clip.poses.Length / parts.Length;
            float u = actionLeft > 0 ? 1 - actionLeft / actionLength : 0;
            float fall = Mathf.Clamp01(age / 1.05f);
            if (dead && sinking && name != "waterdeath") frame = Mathf.Min(frame, count - 1);
            else if (dead) frame = fall * (count - 1);
            else if (actionLeft > 0) frame = u * (count - 1);
            else if (name == "pogo") frame = zombie.HopPhase * count;
            else if (walking || zombie.IsEating || zombie.IsSubmerged)
            {
                float rate = zombie.IsEating ? 1.25f : Mathf.Clamp(zombie.VisualWalkSpeed / .45f, .12f, 2.5f);
                // _ground is the distance travelled by one full authored step cycle.
                float fps = clip.stride > .001f
                    ? count * zombie.VisualWalkSpeed / (clip.stride * Mathf.Max(.01f, Mathf.Abs(transform.lossyScale.x)))
                    : motion.fps * rate;
                frame = Mathf.Repeat(frame + dt * Mathf.Min(42f, fps), count);
            }

            int first = (int)frame;
            float f = frame - first;
            float recoil = PlantTouchZombie.AnimationSample.DropMotion.Recoil(1-hit/.28f);
            Vector3 offset = new Vector3(.023f,-.025f,0) * recoil;
            float angle = -6 * recoil;
            if (kind == ZombieType.Snorkel && !dead && zombie.IsInPool && !zombie.IsSubmerged)
            {
                float up = Mathf.Clamp01((SubmergeCycle.SnorkelSurfaceSeconds - zombie.BreathTimeLeft)/.17f);
                float down = zombie.SurfacingAtPad ? 1 : Mathf.Clamp01(zombie.BreathTimeLeft/.13f);
                offset.y += .045f*Mathf.Sin(6*elapsed) - .28f*(1 - Mathf.SmoothStep(0,1,Mathf.Min(up,down)));
            }
            if (kind == ZombieType.DuckyTube && dive > 0)
            {
                dive = Mathf.Max(0, dive - dt);
                if (name == "swim")
                    offset.y -= .085f * Mathf.Sin(Mathf.PI * dive / .34f);
            }
            if (name == "thrown")
            {
                float lift = shroomLaunch ? 4 * u * (1-u) * 1.45f : .6f * Mathf.Sin(u * Mathf.PI);
                offset += launch * (1-u) + Vector3.up * (lift - .7f);
            }
            if (kind == ZombieType.BossShark)
            {
                dive = Mathf.MoveTowards(dive, zombie.IsSubmerged || dead ? 1 : 0, dt * 3);
                offset.y += .05f * Mathf.Sin(elapsed * 5) - dive * .16f;
                if (actionLeft > 0 && !dead)
                {
                    float breach = Mathf.Sin(u * Mathf.PI);
                    angle += 18 * breach;
                    offset += new Vector3(-.42f,.4f) * breach;
                }
                angle += (zombie.IsEating ? 7 : 2) * Mathf.Sin(elapsed * 5);
            }
            if (kind == ZombieType.Bungee && zombie.IsBungeeDropping) angle += 5 * Mathf.Sin(elapsed * 6);
            if (dead && (kind == ZombieType.BossZomboss || kind == ZombieType.BombCart))
            {
                offset.y += .12f * Mathf.Sin(fall * Mathf.PI);
                angle += 9 * fall;
                if (kind == ZombieType.BombCart) offset.y -= .24f * fall;
            }
            offset.y -= SwimDrop / Mathf.Max(.01f, Mathf.Abs(transform.lossyScale.y));
            // The flipper walk has its sole above the rig origin, unlike the duck.
            if (kind == ZombieType.Snorkel && name == "walk" && !dead)
                offset.y -= .32f;
            if (zombie.OnLilyPad)
            {
                offset.y += zombie.PadHeight / Mathf.Max(.01f, transform.lossyScale.y);
                if (kind == ZombieType.DuckyTube)
                    offset.x -= .14f * zombie.PadWeight;
                if (!dead && climb > 0)
                {
                    climb = Mathf.Max(0,climb-dt);
                    float step = 1 - climb/.34f;
                    offset.y += .14f * Mathf.Sin(Mathf.PI*step) - .16f*(1-step);
                    angle += 8 * Mathf.Sin(Mathf.PI*step);
                }
                if (!dead && kind == ZombieType.Snorkel && zombie.IsEating)
                {
                    // The submerged bite clip has no legs. Keep the flippers planted.
                    float lean = .5f + .5f * Mathf.Sin(elapsed * 8);
                    angle += 11 + 7 * lean;
                    offset.y -= .05f * lean;
                }
            }
            root.localPosition = offset;
            root.localRotation = Quaternion.Euler(0,0,angle);
            Color tint = dead ? Color.white : PoseTint;
            tint.a = 1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.33f,2.02f,age));
            if (sinking)
                tint.a *= 1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(contact + .32f, contact + .78f, age));
            for (int i = 0; i < parts.Length; i++)
            {
                var a = clip.poses[first * parts.Length + i];
                var b = clip.poses[((first+1)%count) * parts.Length + i];
                var layer = parts[i];
                string label = motion.names[i];
                bool hide = i == motion.head || i == rider || (rider >= 0 && (removed || dead) && label.StartsWith("zombie_imp_"))
                    || (dead && (label == "anim_bucket" || label == "anim_cone" || label.Contains("helmet") || label.Contains("beanie") || label == "hat" || label.Contains("head_snorkle")))
                    || (kind == ZombieType.BossShark && label.Contains("dolphininwater"));
                layer.enabled = a.i >= 0 && !hide && !missing.Contains(label);
                if (a.i < 0) continue;
                if (b.i < 0 || b.i != a.i) b = a;
                if (layer.sprite != rig.parts[a.i]) layer.sprite = rig.parts[a.i];
                var tr = layer.transform;
                tr.SetLocalPositionAndRotation(new Vector3(Mathf.Lerp(a.x,b.x,f), Mathf.Lerp(a.y,b.y,f), 0),
                    Quaternion.Euler(0,0,Mathf.LerpAngle(a.r,b.r,f)));
                tr.localScale = new Vector3(Mathf.Lerp(a.sx,b.sx,f), Mathf.Lerp(a.sy,b.sy,f),1);
                if (kind == ZombieType.BossZomboss && label.Contains("leg"))
                {
                    bool rear = label.Contains("inner");
                    float step = (rear ? -1 : 1) * Mathf.Sin(elapsed*4) * (walking && !dead ? 1 : 0);
                    tr.localPosition += new Vector3((rear ? -.34f : .25f) + .17f * step,
                        (rear ? -.34f : 0) + .09f * Mathf.Max(0,step) - .35f * fall, 0);
                }
                var color = tint;
                color.a *= Mathf.Lerp(a.a,b.a,f);
                if (label.Contains("gargantua") && !label.Contains("pole"))
                {
                    if (kind == ZombieType.BossFogGargantuar) color *= new Color(.53f,.93f,1);
                    if (kind == ZombieType.BossShroomGargantuar) color *= new Color(1,.55f,.93f);
                }
                if (label == "anim_screendoor" && zombie.CurrentHp < 4)
                    color *= zombie.CurrentHp == 3 ? new Color(1,.82f,.6f) : new Color(.7f,.5f,.42f);
                layer.color = color;
            }
            Vector3 center = parts[motion.head].transform.localPosition;
            float size = kind == ZombieType.Imp ? .54f : .62f;
            if (rig.headArt && rig.headArt.Classic)
            {
                PoseClassic(tint);
                PoseEquipment(tint);
                SetSymbolVisibility(visible);
                return;
            }
            if (kind == ZombieType.Football) { center += new Vector3(-.17f,-.08f); size = .54f; }
            if (kind == ZombieType.Conehead || kind == ZombieType.Buckethead) center.y -= .045f;
            SpecialPose(ref center,ref size,tint,fall);
            var neck = parts[motion.head].transform;
            float tilt = Mathf.DeltaAngle(0, neck.localEulerAngles.z);
            face.transform.localRotation = Quaternion.Euler(0,0,Mathf.Clamp(tilt,-30,30));
            if (kind == ZombieType.Conehead || kind == ZombieType.Buckethead)
            {
                center += new Vector3(.035f,-.025f);
                size = .61f;
                // The bucket handle is painted into its sprite and must stay behind the glyph.
                face.sortingOrder = parts.Length;
                var hat = parts[parts.Length-1];
                bool bucket = kind == ZombieType.Buckethead;
                hat.sortingOrder = parts.Length + (bucket ? -1 : 1);
                if (hat.enabled) hat.transform.localPosition += Vector3.up * (bucket ? .04f : .045f);
            }
            if (rig.headArt) PoseHead(center,size,tint);
            else Place(face,Sign,center,size,tint);
            if (kind == ZombieType.DuckyTube) PoseDuckRing(dt,tint);
            PoseEquipment(tint);
            if (zombie.ActiveThrow != null && !dead)
            {
                var pole = Part("zombie_gargantuar_telephonepole");
                if (pole) zombie.ActiveThrow.Pose(pole.transform);
            }
            if (passenger)
            {
                passenger.enabled = !removed && !dead && clip.poses[first * parts.Length + rider].i >= 0;
                Place(passenger,passengerSign,parts[rider].transform.localPosition,.36f,tint);
                if (passengerArt && passengerArt.Classic)
                {
                    float unit = .36f / passengerArt.Selected.Height;
                    passenger.color = tint * passengerArt.SkinTint;
                    passengerSign.transform.localPosition += (Vector3)((passengerArt.MarkCenter - passengerArt.Selected.offset) * unit);
                    passengerSign.transform.localScale = Vector3.one * (passengerArt.Ink(markIndex, passengerArt.safeRadius) * unit);
                }
                else if (passengerArt)
                {
                    passengerSign.transform.localPosition += passengerArt.MarkOffset*.36f;
                    passengerSign.transform.localScale = Vector3.one * .215f;
                }
            }
            SetSymbolVisibility(visible);
        }

        void Place(SpriteRenderer head, SpriteRenderer sign, Vector3 center, float size, Color color)
        {
            head.transform.localPosition = sign.transform.localPosition = center;
            head.transform.localScale = Vector3.one * (size / head.sprite.bounds.size.y);
            head.color = color;
            if (kind == ZombieType.Conehead || kind == ZombieType.Buckethead)
                sign.transform.localPosition += new Vector3(-.024f,-.04f);
            sign.transform.rotation = Quaternion.identity;
            sign.transform.localScale = Vector3.one * (size * (.69f + .045f * pop));
        }

        // Slice existing textures at runtime. No read/write texture import or duplicate PNGs.
        Sprite Slice(Sprite sprite, float bottom, float top, float height)
        {
            var t = sprite.texture;
            var rect = new Rect(0, t.height * bottom, t.width, t.height * (top-bottom));
            var slice = Sprite.Create(t,rect,new Vector2(.5f,.5f),t.height/height,0,SpriteMeshType.FullRect);
            slices.Add(slice);
            return slice;
        }

        string armor;
        readonly LineRenderer[] cords = new LineRenderer[4];
        void PrepareSpecial(ZombieData data)
        {
            if (kind == ZombieType.Bungee)
            {
                special = Layer("Parachute",-1);
                for (int i=0; i<cords.Length; i++)
                {
                    var cord = cords[i] = new GameObject("Suspension cord").AddComponent<LineRenderer>();
                    cord.transform.SetParent(root,false);
                    cord.useWorldSpace = false;
                    cord.sharedMaterial = special.sharedMaterial;
                    cord.sortingOrder = -2;
                    cord.startColor = cord.endColor = new Color(.28f,.18f,.06f);
                    cord.startWidth = cord.endWidth = .018f;
                    cord.positionCount = 2;
                    float side = i < 2 ? -1 : 1;
                    cord.SetPosition(0,new Vector3(.1f + side * (i%2 == 0 ? .71f : .43f),1.78f));
                    cord.SetPosition(1,new Vector3(.1f + side * .18f,.98f));
                }
                special.sprite = Slice(data.bakedVisuals.Find("airborne").symbols[0],.67f,1,2.65f);
            }
            if (kind == ZombieType.Snorkel)
            {
                special = Layer("Snorkel and ripples",1);
                special.sprite = data.bakedVisuals.Find("submerged").hiddenSprite;
                special.transform.localScale = Vector3.one * (1.6f / special.sprite.bounds.size.y);
            }
            if (kind == ZombieType.BossShark)
            {
                special = Layer("Shark",6);
                special.sprite = Slice(data.bakedVisuals.Find("surface").symbols[0],0,.47f,1.92f);
                special.transform.localPosition = new Vector3(0,.46f);
            }
            if (kind == ZombieType.BossZomboss)
            {
                special = Layer("Cockpit",45);
                special.sharedMaterial = data.bakedVisuals.material;
                foreach (var key in new[]{"intact","damage1","damage2"})
                {
                    // Keep the hands at both edges, cut away the original static thighs in the middle.
                    Slice(data.bakedVisuals.Find(key).symbols[0],.225f,1,2.65f);
                }
            }
        }

        void SpecialPose(ref Vector3 center, ref float size, Color tint, float fall)
        {
            if (special == null) return;
            special.color = tint;
            switch (kind)
            {
                case ZombieType.Bungee:
                    special.enabled = zombie.IsBungeeDropping && !dead;
                    special.transform.localPosition = new Vector3(.1f,2.02f);
                    foreach (var cord in cords) cord.enabled = special.enabled;
                    break;
                case ZombieType.Snorkel:
                    special.enabled = zombie.IsSubmerged && !dead;
                    face.enabled = !special.enabled && !dead;
                    if (special.enabled)
                    {
                        foreach (var part in parts) part.enabled = false;
                        special.transform.localPosition = new Vector3(-.22f,.32f+.035f*Mathf.Sin(elapsed*6));
                    }
                    break;
                case ZombieType.BossShark:
                    if (zombie.IsSubmerged && !dead)
                    {
                        special.sprite = zombie.Data.bakedVisuals.Find("submerged").hiddenSprite;
                        special.transform.localScale = Vector3.one * (1.9f / special.sprite.bounds.size.x);
                        special.transform.localPosition = new Vector3(0,.54f);
                        foreach (var p in parts) p.enabled = false;
                        face.enabled = false;
                    }
                    else
                    {
                        special.sprite = slices[0];
                        special.transform.localScale = new Vector3(.86f,1.27f,1);
                        special.transform.localPosition = new Vector3(0,.48f);
                        face.enabled = !dead;
                        if (dead)
                        {
                            root.localRotation = Quaternion.Euler(0,0,32*fall);
                            root.localPosition += Vector3.down * (.14f*fall);
                        }
                    }
                    break;
                case ZombieType.BossZomboss:
                    if (armor != StateName)
                    {
                        armor = StateName;
                        special.sprite = slices[armor == "intact" ? 0 : armor == "damage1" ? 1 : 2];
                        var block = new MaterialPropertyBlock();
                        block.SetFloat("_TrimCockpit",1);
                        block.SetFloat("_BakedSymbol",1);
                        block.SetFloat("_SymbolsHidden",1);
                        block.SetVector("_FaceWarp0",zombie.Data.bakedVisuals.Find(armor).face0);
                        special.SetPropertyBlock(block);
                    }
                    float sink = Mathf.SmoothStep(0,.78f,fall);
                    special.transform.localPosition = new Vector3(center.x,center.y + .35f - sink);
                    special.transform.localRotation = Quaternion.Euler(0,0,2*Mathf.Sin(elapsed*3)*(1-fall));
                    center = special.transform.localPosition + new Vector3(-.23f,0);
                    size = .63f;
                    break;
            }
        }
    }
}
