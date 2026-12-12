using System;
using System.Collections.Generic;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public sealed partial class RigZombieView
    {
        readonly HashSet<string> missing = new();
        // These pieces were baked into the old silhouettes or absent from the original rig.
        // Anchor new detachable layers to animated sockets so they follow every pose.
        readonly Dictionary<string,(SpriteRenderer part, SpriteRenderer parent, Vector2 offset)> equipment = new();
        SpriteRenderer puncture;
        float airLost;

        void AttachEquipment(ZombieData data)
        {
            if (data.breakParts == null) return;
            foreach (var rule in data.breakParts)
            {
                if (!rule.fragment) continue;
                void Bind(string socket,float size,float x=0,float y=0)
                {
                    var parent = socket == "Face" ? face : Part(socket);
                    if (!parent) return;
                    var part = Layer(rule.effect, socket == "Face" ? 60 : 48);
                    part.sprite = rule.fragment;
                    part.transform.localScale = Vector3.one * (size / part.sprite.bounds.size.x);
                    equipment.Add(rule.effect,(part,parent,new Vector2(x,y)));
                }
                switch (rule.effect)
                {
                    case "front_panel": Bind("zombie_zamboni_2",.44f,-.35f,.04f); break;
                    case "rear_panel": Bind("zombie_zamboni_2",.34f,.38f,.04f); break;
                    case "hubcap": Bind("zombie_zamboni_wheel1",.16f); break;
                    case "patch":
                        Bind("zombie_duckytube",.19f);
                        puncture = Layer("Puncture",47);
                        puncture.sprite = rule.fragment;
                        puncture.enabled = false;
                        break;
                    case "belt":
                        // Inherit the hip pose and draw behind the pole and near arm.
                        var waist = Part("zombie_gargantua_body2");
                        if (!waist) break;
                        var pole = Part("zombie_gargantuar_telephonepole");
                        var belt = Layer(rule.effect, pole ? pole.sortingOrder - 1 : waist.sortingOrder + 1);
                        belt.sprite = rule.fragment;
                        belt.transform.SetParent(waist.transform, false);
                        var bounds = belt.sprite.bounds;
                        belt.transform.localScale = new Vector3(.72f / bounds.size.x, .34f / bounds.size.y, 1);
                        belt.transform.localPosition = new Vector3(-.112f,.077f,0) -
                            Vector3.Scale(bounds.center, belt.transform.localScale);
                        equipment.Add(rule.effect,(belt,waist,Vector2.zero));
                        break;
                    case "front_shoulder": Bind("zombie_football_rightarm_upper",.31f,0,.10f); break;
                    case "rear_shoulder": Bind("zombie_football_leftarm_upper",.24f,0,.08f); break;
                    case "elbow_cloth": Bind("zombie_outerarm_lower",.18f); break;
                    case "sleeve":
                        if (kind == ZombieType.Gargantuar) Bind("zombie_gargantuar_innerarm_upper",.24f);
                        else if (kind == ZombieType.Newspaper) Bind("zombie_paper_leftarm_upper",.20f);
                        else Bind("zombie_outerarm_upper",.19f);
                        break;
                    case "goggles": if (!rig.headArt) Bind("Face",.37f,0,.27f); break;
                    case "flipper": Bind("zombie_snorkle_innerleg_foot",.32f,.06f,0); break;
                }
            }
        }

        void PoseDuckRing(float dt, Color tint)
        {
            if (!puncture || !equipment.TryGetValue("patch",out var slot)) return;
            var ring = slot.parent;
            puncture.enabled = ring.enabled && missing.Contains("patch");
            if (!ring.enabled) return;
            var tr = ring.transform;
            if (puncture.enabled)
            {
                airLost = Mathf.MoveTowards(airLost,1,dt/.38f);
                float u = Mathf.SmoothStep(0,1,airLost);
                tr.localScale = Vector3.Scale(tr.localScale,new Vector3(1+.04f*u,1-.29f*u,1));
                tr.localPosition += Vector3.down * (zombie.IsInPool ? .075f : .035f) * u;
                tr.localRotation *= Quaternion.Euler(0,0,-7*u);
            }
            // Both ring sprites have the seam at (74,39) from the upper left.
            var sprite = ring.sprite;
            Vector2 seam = (new Vector2(74,sprite.rect.height-39)-sprite.pivot)/sprite.pixelsPerUnit;
            var layer = puncture.enabled ? puncture : slot.part;
            layer.transform.SetPositionAndRotation(tr.TransformPoint(seam),tr.rotation);
            if (puncture.enabled)
            {
                puncture.transform.localScale = new Vector3(.21f,.13f,1)/puncture.sprite.bounds.size.x;
                puncture.color = tint * new Color(.37f,.23f,.14f);
            }
        }

        void PoseEquipment(Color tint)
        {
            foreach (var entry in equipment)
            {
                var slot = entry.Value;
                slot.part.enabled = slot.parent.enabled && !missing.Contains(entry.Key) && !(kind == ZombieType.Snorkel && zombie.IsSubmerged);
                if (!slot.part.enabled) continue;
                if (entry.Key == "patch" || entry.Key == "belt") { slot.part.color = tint; continue; }
                var socket = slot.parent.transform;
                slot.part.transform.SetLocalPositionAndRotation(socket.localPosition + socket.localRotation * (Vector3)slot.offset,socket.localRotation);
                slot.part.color = tint;
            }
        }

        public bool Equipped(string key) => equipment.ContainsKey(key);

        bool underwater, inAir, phaseStun, charging;
        public SpriteRenderer Part(string name)
        {
            if (equipment.TryGetValue(name,out var slot)) return slot.part;
            int i = Array.IndexOf(motion.names, name);
            return i < 0 ? null : parts[i];
        }

        public void RemovePart(string name)
        {
            missing.Add(name);
            if (name == "zombie_duckytube" && puncture) puncture.enabled = false;
            var part = Part(name);
            if (part != null) part.enabled = false;
        }

        void CueImp(ZombieController _, int lane) => Cue("imp_drop_cue");
        void Cue(string key)
        {
            if (!dead) Play(key, motion.Find(key).poses.Length / (float)(motion.fps * parts.Length));
        }

        void UpdateCues(float dt)
        {
            if (actionLeft > 0 && (actionLeft -= dt) <= 0)
            {
                switch (action)
                {
                    case "touchdown": Cue("canopy_fold"); break;
                    case "spore_release": case "fog_release": Cue("recover"); break;
                    case "recover" when kind == ZombieType.BossFogGargantuar: Cue("fog_dissipate"); break;
                }
            }
            if (kind == ZombieType.Bungee && inAir != zombie.IsBungeeDropping)
            {
                inAir = zombie.IsBungeeDropping;
                if (!inAir) Cue("touchdown");
            }
            if (kind == ZombieType.BossShark && underwater != zombie.IsSubmerged)
            {
                underwater = zombie.IsSubmerged;
                Cue(underwater ? "dive" : "resurface");
            }
            if (kind == ZombieType.BossZomboss && phaseStun != zombie.IsBossTransitionStunned)
            {
                phaseStun = zombie.IsBossTransitionStunned;
                if (phaseStun) Cue("phase_transition");
            }
            if (rider >= 0 && charging != zombie.IsWindingUp)
            {
                charging = zombie.IsWindingUp;
                if (charging) actionLeft = 0;
                else if (action != "spore_release" && action != "fog_release") Cue("interrupt_recover");
            }
        }

        string SupplementClip()
        {
            if (dead)
            {
                if (kind == ZombieType.BossShark) return "sink";
                if (kind == ZombieType.BossZomboss && age < .32f) return "shutdown";
                return "collapse";
            }
            if (actionLeft > 0) return action;
            if (charging) return "windup";
            switch (kind)
            {
                case ZombieType.BossZomboss: return zombie.IsEating ? "stomp" : walking ? "step" : "idle";
                case ZombieType.BossShark: return underwater ? "submerged" : zombie.IsEating ? "bite" : "surface_swim";
                case ZombieType.Bungee: if (inAir) return "airborne"; break;
                case ZombieType.BossFogGargantuar:
                case ZombieType.BossShroomGargantuar: return zombie.IsEating ? "stagger" : "walk";
            }
            return zombie.IsEating ? "eat" : "walk";
        }

        void SampleSupplement(float dt)
        {
            if (!dead) UpdateCues(dt);
            var key = SupplementClip();
            if (key != clip.name) { clip = motion.Find(key); frame = 0; }
            int count = clip.poses.Length / parts.Length;
            if (dead)
            {
                float start = kind == ZombieType.BossZomboss && key == "collapse" ? .32f : 0;
                frame = Mathf.InverseLerp(start,key == "shutdown" ? .32f : 1.18f,age) * (count - 1);
            }
            else if (actionLeft > 0)
            {
                // Gameplay makes the shark targetable on surfacing. Start at its first visible pose.
                int start = key == "resurface" ? 7 : 0;
                frame = Mathf.Lerp(start,count-1,1-actionLeft/actionLength);
            }
            else if (key == "windup") frame = Mathf.Min(count-1, frame + dt * motion.fps);
            else if (walking || inAir || zombie.IsEating || key == "idle" || kind == ZombieType.BossShark)
            {
                bool steps = key == "walk" || key == "step";
                float rate = steps ? Mathf.Clamp(zombie.VisualWalkSpeed/.38f, .15f,1.65f) : 1;
                frame = Mathf.Repeat(frame + dt * motion.fps * rate,count);
            }

            int index = (int)frame;
            float blend = frame-index;
            Color color = dead ? Color.white : Body.color;
            color.a = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.33f,2.02f,age));
            int skin = StateName == "damage1" ? 1 : StateName == "damage2" ? 2 : 0;
            for (int i=0;i<parts.Length;i++)
            {
                var label = motion.names[i];
                var layer = parts[i];
                var from = clip.poses[index*parts.Length+i];
                var to = clip.poses[((index+1)%count)*parts.Length+i];
                if (from.i != to.i) to = from;
                var position = new Vector3(Mathf.Lerp(from.x,to.x,blend),Mathf.Lerp(from.y,to.y,blend));
                if (label == "face_main" || label == "face_passenger")
                {
                    var mark = label == "face_main" ? Sign : passengerSign;
                    var owner = label == "face_main" ? face : passenger;
                    mark.enabled = visible && !dead && from.i >= 0 && owner.enabled && mark.sprite != null;
                    mark.transform.localPosition = position;
                    mark.transform.rotation = Quaternion.identity;
                    float diameter = Mathf.Lerp(from.sx,to.sx,blend);
                    mark.transform.localScale = Vector3.one * diameter * (1.12f+.04f*pop);
                    continue;
                }
                layer.enabled = from.i >= 0 && !missing.Contains(label)
                    && !(dead && (i == motion.head || i == rider || label == "passenger_body"))
                    && !(i == motion.head && underwater);
                if (!layer.enabled) continue;
                int sprite = from.i;
                float sx = Mathf.Lerp(from.sx,to.sx,blend), sy = Mathf.Lerp(from.sy,to.sy,blend);
                if (skin > 0 && motion.skins.Length == 3 && sprite == motion.skins[0])
                {
                    sprite = motion.skins[skin];
                    sx *= rig.parts[from.i].bounds.size.x / rig.parts[sprite].bounds.size.x;
                    sy *= rig.parts[from.i].bounds.size.y / rig.parts[sprite].bounds.size.y;
                }
                layer.sprite = rig.parts[sprite];
                layer.transform.SetLocalPositionAndRotation(position,Quaternion.Euler(0,0,Mathf.LerpAngle(from.r,to.r,blend)));
                layer.transform.localScale = new Vector3(sx,sy,1);
                var tint = color;
                tint.a *= Mathf.Lerp(from.a,to.a,blend);
                layer.color = tint;
            }
            if (rig.headArt) FitAuthoredHead(color);
        }
    }
}
