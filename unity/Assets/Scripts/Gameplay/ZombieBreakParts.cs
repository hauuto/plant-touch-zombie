using System.Collections.Generic;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    // Called only on an accepted hit, while the old pose and HP are still available.
    [DefaultExecutionOrder(60)]
    public sealed class ZombieBreakParts : MonoBehaviour
    {
        readonly HashSet<string> processed = new();
        readonly List<SpriteRenderer> dented = new();
        readonly Dictionary<SpriteRenderer,Sprite> replacements = new();
        readonly List<string> emitted = new();
        public IReadOnlyList<string> Emitted => emitted;
        ZombieData data;
        public int StateChanges { get; private set; }
        public int ProcessedCount => processed.Count;
        public bool Has(string effect) => processed.Contains(effect);

        public void Apply(ZombieController z, ZombieVisualView view, int damage, bool direct)
        {
            data = z.Data;
            if (view is AnimatedZombieView basic && z.Data.damagedBody && bodyLayers == null)
                BindBasicBody(basic,z.Data.damagedBody);
            int before = z.Data.maxHp - z.CurrentHp;
            int after = Mathf.Min(z.Data.maxHp, before + Mathf.Min(damage,z.CurrentHp));
            foreach (var rule in z.Data.breakParts)
            {
                bool due = rule.lost == -1 ? direct : rule.lost == -2 ? after == z.Data.maxHp :
                    before < rule.lost && rule.lost <= after;
                if (!due || !processed.Add(rule.effect)) continue;
                if (rule.effect == "remaining_paper" && Has("paper_burst") ||
                    rule.effect == "remaining_rope" && Has("balloon_rope") ||
                    rule.effect == "pogo_stick" && !z.IsOnPogo) continue;
                Detach(rule,view,z.WaterImpact ? z.PoolLandingX : (float?)null, after == z.Data.maxHp);
            }
        }

        static string LegacyLayers(string effect)
        {
            switch (effect)
            {
                case "cone": return "anim_cone";
                case "bucket": return "anim_bucket";
                case "front_forearm": return "zombie_outerarm_lower,zombie_outerarm_hand";
                case "free_forearm": return "zombie_gargantuar_innerarm_lower,zombie_gargantuar_innerarm_hand,zombie_gargantuar_innerarm_thumb";
                case "helmet": return "zombie_football_helmet";
                case "glove": return "zombie_football_rightarm_hand";
                case "paper_burst": case "remaining_paper": return "zombie_paper_paper";
                case "balloon_rope": case "remaining_rope": return "zombie_balloon_string";
                case "balloon_pop": return "zombie_balloon_top,zombie_balloon_bottom";
                case "pogo_stick": return "zombie_pogo_stick,zombie_pogo_stick2,zombie_pogo_stick3";
                case "deflated_ring": return "zombie_duckytube";
                case "held_object": return "zombie_gargantuar_telephonepole";
                case "snorkel": return "anim_head_snorkle";
                case "wheel": return "zombie_zamboni_wheel1";
                default: return "";
            }
        }

        static string Attachment(string effect)
        {
            switch (effect)
            {
                case "mesh_corner": case "large_mesh": return "mesh";
                case "bucket_handle": case "bucket_dent": return "anim_bucket";
                case "paper_torn": return "zombie_paper_paper";
                case "rear_shoulder": case "front_shoulder": return "zombie_football_upperbody";
                case "patch": return "zombie_duckytube";
                case "flipper": return "zombie_snorkle_innerleg_foot";
                case "goggles": return "anim_head_snorkle";
                case "front_panel": return "zombie_zamboni_1";
                case "car_dent": return "zombie_zamboni_2";
                case "hubcap": return "zombie_zamboni_wheel1";
                case "rear_panel": return "zombie_zamboni_2";
                case "elbow_cloth": return "zombie_outerarm_lower";
                default: return "zombie_outerarm_upper";
            }
        }

        void Detach(ZombieData.BreakPart rule,ZombieVisualView view,float? landingX,bool lethal)
        {
            bool inPool = landingX.HasValue;
            var rig = view as RigZombieView;
            var socket = rig?.Part(Attachment(rule.effect));
            if (rule.stateOnly)
            {
                StateChanges++;
                if (rule.effect=="bucket_dent" && rig && rig.SplitBucket) rig.DentBucket();
                else if (socket && rule.fragment) Replace(socket,rule.fragment);
                if (socket && rule.effect == "car_dent") dented.Add(socket);
                return;
            }
            // The sink clip already emits bubbles; its animation owns this effect.
            if (rule.effect == "bubbles") return;
            if (rule.effect == "bucket_handle" && socket && socket.sprite && !rig.SplitBucket)
                Replace(socket,WithoutHandle(socket.sprite));
            string nodes = string.IsNullOrEmpty(rule.nodes) ? LegacyLayers(rule.effect) : rule.nodes;
            if (rig && rig.Equipped(rule.effect)) nodes = rule.effect;
            if (rule.effect == "door_frame") nodes = "door_frame,mesh";
            // Keep the chassis under the pilot while the remaining shell flakes off.
            if (rule.effect == "remaining_shell") nodes = "";
            var layers = new List<SpriteRenderer>();
            if (rig && rig.DetachHeadGear(rule.effect,layers)) nodes = "";
            if (rig && nodes.Length != 0)
            {
                foreach (var node in nodes.Split(','))
                {
                    var part = rig.Part(node);
                    if (part && part.enabled && part.sprite) layers.Add(part);
                    rig.RemovePart(node);
                }
            }
            if (basicView && rule.effect == "front_forearm")
            {
                foreach (string label in nodes.Split(','))
                {
                    int i = System.Array.IndexOf(bodyRig.Motion.names,label);
                    if (i < 0 || !bodyLayers[i]) continue;
                    var limb = bodyLayers[i];
                    if (limb.enabled && limb.sprite) layers.Add(limb);
                    limb.enabled = false;
                    bodyLayers[i] = null;
                }
            }
            var origin = layers.Count > 0 ? layers[0].bounds.center :
                socket && socket.enabled ? socket.bounds.center : transform.TransformPoint(new Vector3(-.18f,.84f));
            if (rule.profile == "arm" && layers.Count > 0)
            {
                var limb = layers[0];
                if (layers.Count > 1)
                    origin += Vector3.ClampMagnitude(origin-layers[1].bounds.center,limb.bounds.extents.magnitude*.65f);
                else origin += (Vector3)limb.transform.up * limb.bounds.extents.y*.65f;
            }
            if (rule.profile == "frame" && layers.Count > 0) origin.y = layers[0].bounds.min.y;
            emitted.Add(rule.effect);
#if UNITY_EDITOR
            GameplayTrace.Record(new GameplayTrace.Entry {
                kind="part_detached", before=GameplayTrace.Snapshot(GetComponent<ZombieController>()),
                detail=rule.effect+" ("+string.Join(",",layers.ConvertAll(p=>p.name))+")"
            });
#endif
            var piece = new GameObject("Fragment_"+rule.effect).AddComponent<ZombieFragment>();
            var group = view.Body.GetComponentInParent<UnityEngine.Rendering.SortingGroup>();
            int order = group ? group.sortingOrder : view.Body.sortingOrder;
            bool ring = rule.effect == "deflated_ring";
            if (ring && inPool) origin = new Vector3(landingX.Value, transform.position.y + .34f);
            string profile = rule.profile == "sink" && !inPool ? "heavy" : rule.profile;
            piece.Init(data.dropMotions,rule.effect,profile,origin,transform.position.y,order+1,processed.Count,water:inPool,landingX:landingX);
            if (inPool && !lethal && rule.effect == "front_arm")
                WaterSplashEffect.Spawn(transform.TransformPoint(-.32f,.34f,0),order+2,.39f);
            if (ring && rule.fragment)
            {
                // The live ring is one layer. Use the collapsed artwork for the loose piece.
                piece.AddCollapsedRing(rule.fragment,origin,.98f*Mathf.Abs(transform.lossyScale.x),order);
                if (inPool && data.extraDebris)
                {
                    var foam = new GameObject("Duck bubbles").AddComponent<ZombieFragment>();
                    var surface = origin;
                    foam.Init(data.dropMotions,"bubbles","bubbles",surface,transform.position.y,order+2,0);
                    foam.Add(data.extraDebris,surface,Quaternion.identity,
                        Vector3.one*(.36f/data.extraDebris.bounds.size.x),0);
                }
                return;
            }
            if (rule.effect == "paper_burst" && data.extraDebris)
            {
                for (int i=0; i<3; i++)
                {
                    var scrap = new GameObject("PaperScrap").AddComponent<ZombieFragment>();
                    var position = origin + new Vector3(.06f*i,.08f*(i-1));
                    scrap.Init(data.dropMotions,rule.effect,"paper",position,transform.position.y,order+1,i,.65f+i*.45f);
                    scrap.Add(data.extraDebris,position,Quaternion.Euler(0,0,65*i),Vector3.one * (.14f/data.extraDebris.bounds.size.x),0);
                }
            }
            if (layers.Count > 0 && rule.effect != "paper_burst" && rule.effect != "balloon_pop")
            {
                foreach (var part in layers)
                    piece.Add(part.sprite,part.transform.position,part.transform.rotation,part.transform.lossyScale,order++);
            }
            else if (rule.fragment)
            {
                var bounds = rule.fragment.bounds.size;
                float scale = (rule.effect == "large_mesh" || rule.effect == "balloon_pop" ? .44f : .25f) / Mathf.Max(bounds.x,bounds.y);
                Vector3 delta = Vector2.Scale(Vector2.one*.5f-rule.pivot,bounds);
                piece.Add(rule.fragment,origin+delta*scale,Quaternion.identity,Vector3.one*scale,order);
            }
        }

        AnimatedZombieView basicView;
        ZombieMotionRig bodyRig;
        SpriteRenderer[] bodyLayers;

        // Basic's baked frames and the hatless Conehead share the same reanim keys.
        // Render only the surviving layers after the forearm comes off.
        void BindBasicBody(AnimatedZombieView view,ZombieMotionRig rig)
        {
            basicView = view;
            bodyRig = rig;
            var root = new GameObject("Damaged body").transform;
            root.SetParent(view.Body.transform.parent,false);
            // Source 48px reanim units per world unit vs the normalized Conehead rig.
            root.localScale = Vector3.one * (5f/3f);
            root.localPosition = new Vector3(.027f,-.038f);
            root.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = view.Body.sortingOrder;
            view.Body.enabled = false;
            bodyLayers = new SpriteRenderer[rig.Motion.names.Length];
            for (int i=0;i<bodyLayers.Length;i++)
            {
                string label = rig.Motion.names[i];
                if (i == rig.Motion.head || label == "anim_cone" || (label=="zombie_neck" && view.Animation.headArt && view.Animation.headArt.Classic)) continue;
                var part = new GameObject(label).AddComponent<SpriteRenderer>();
                part.transform.SetParent(root,false);
                part.sortingOrder = i;
                bodyLayers[i] = part;
            }
            DrawBasicBody();
        }

        void DrawBasicBody()
        {
            var anim = basicView.Animation;
            var clip = bodyRig.Motion.Find(anim.IsDead ? "death2" : anim.IsAttacking ? "eat" : "walk");
            float frame = Mathf.Min(anim.PoseFrame*(anim.IsDead ? 1 : .5f),clip.poses.Length/bodyLayers.Length-1);
            int first = (int)frame;
            float f = frame-first;
            for (int i=0;i<bodyLayers.Length;i++)
            {
                var part = bodyLayers[i];
                if (!part) continue;
                int index = first*bodyLayers.Length+i;
                var a = clip.poses[index];
                part.enabled = a.i >= 0;
                if (!part.enabled) continue;
                var b = f == 0 ? a : clip.poses[index+bodyLayers.Length];
                if (b.i < 0) b = a;
                part.sprite = bodyRig.parts[a.i];
                part.color = basicView.Body.color;
                part.transform.SetLocalPositionAndRotation(new Vector3(Mathf.Lerp(a.x,b.x,f),Mathf.Lerp(a.y,b.y,f)),
                    Quaternion.Euler(0,0,Mathf.LerpAngle(a.r,b.r,f)));
                part.transform.localScale = new Vector3(Mathf.Lerp(a.sx,b.sx,f),Mathf.Lerp(a.sy,b.sy,f),1);
            }
        }

        // The wire hangs below the dented rim. Use a sub-rectangle of the supplied
        // standalone texture and keep its original origin relative to the socket.
        static Sprite bucketShell;
        static Sprite WithoutHandle(Sprite dent)
        {
            if (bucketShell) return bucketShell;
            var rect = dent.rect;
            var trim = new Vector2(Mathf.Round(rect.width*.16f),Mathf.Round(rect.height*.27f));
            rect.min += trim;
            var pivot = dent.pivot - trim;
            bucketShell = Sprite.Create(dent.texture,rect,new Vector2(pivot.x/rect.width,pivot.y/rect.height),
                dent.pixelsPerUnit,0,SpriteMeshType.FullRect);
            bucketShell.hideFlags = HideFlags.HideAndDontSave;
            return bucketShell;
        }

        void Replace(SpriteRenderer socket,Sprite replacement)
        {
            replacements[socket] = replacement;
            ApplyReplacement(socket,replacement);
        }

        static void ApplyReplacement(SpriteRenderer socket,Sprite replacement)
        {
            if (!socket || !socket.enabled || !socket.sprite || socket.sprite == replacement) return;
            var scale = socket.transform.localScale;
            var size = replacement.bounds.size;
            if (replacement == bucketShell)
                size = new Vector2(replacement.texture.width,replacement.texture.height) / replacement.pixelsPerUnit;
            scale.x *= socket.sprite.bounds.size.x / size.x;
            scale.y *= socket.sprite.bounds.size.y / size.y;
            socket.sprite = replacement;
            socket.transform.localScale = scale;
        }

        void LateUpdate()
        {
            if (basicView) DrawBasicBody();
            foreach (var pair in replacements) ApplyReplacement(pair.Key,pair.Value);
            foreach (var part in dented)
                if (part && part.enabled) part.color *= new Color(.82f,.69f,.58f);
        }
    }
}
