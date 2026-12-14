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
                case ZombieType.BossFogGargantuar: return zombie.IsEating ? "stagger" : "walk";
                case ZombieType.BossShroomGargantuar: return "walk"; // Base pose for the procedural bite.
            }
            return zombie.IsEating ? "eat" : "walk";
        }

        void SampleSupplement(float dt)
        {
            // Keep the nose and wake in the pool without moving the gameplay defense line.
            if (kind == ZombieType.BossShark && zombie.IsInPool)
                root.localPosition = Vector3.right * ((zombie.PoolLandingX - transform.position.x) / transform.lossyScale.x);
            if (!dead) UpdateCues(dt);
            // Lift the shark so its hull, not its belly fin, sits on the pool row.
            if (!dead && kind == ZombieType.BossShark)
                root.localPosition = new Vector3(0, zombie.IsInPool ? .09f / Mathf.Max(.01f, Mathf.Abs(transform.lossyScale.y)) : 0);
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
            else if ((walking || inAir || zombie.IsEating || key == "idle" || kind == ZombieType.BossShark)
                     && !(kind == ZombieType.BossShroomGargantuar && zombie.IsEating))
            {
                bool steps = key == "walk" || key == "step";
                float rate = steps ? Mathf.Clamp(zombie.VisualWalkSpeed/.38f, .15f,1.65f) : 1;
                frame = Mathf.Repeat(frame + dt * motion.fps * rate,count);
            }

            int index = (int)frame;
            float blend = frame-index;
            Color color = dead ? Color.white : PoseTint;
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
                if (label == "weapon" && kind == ZombieType.BossShroomGargantuar)
                    layer.sortingOrder = i;
                layer.sprite = rig.parts[sprite];
                layer.transform.SetLocalPositionAndRotation(position,Quaternion.Euler(0,0,Mathf.LerpAngle(from.r,to.r,blend)));
                layer.transform.localScale = new Vector3(sx,sy,1);
                var tint = color;
                // Match the grey face to the rider's olive hands while retaining the red hood.
                if (kind == ZombieType.BossShark && i == motion.head)
                    tint *= new Color(.97f, 1f, .74f);
                tint.a *= Mathf.Lerp(from.a,to.a,blend);
                layer.color = tint;
            }
            if (kind == ZombieType.BossShark) PoseSharkMouth(key, dt);
            if (kind == ZombieType.BossShroomGargantuar) PoseShroomBite(dt);
            if (rig.headArt) FitAuthoredHead(color);
        }

        float sharkWake;

        void PoseSharkMouth(string key, float dt)
        {
            // Both jaw sprites already contain teeth. The separate tooth hangs through the chin.
            Part("tooth").enabled = false;
            var fish = Part("fish");
            var ripple = Part("water_ripple");
            // Leave the full wake around the dorsal fin while submerged.
            sharkWake = fish.enabled ? 1f : Mathf.MoveTowards(sharkWake, 0f, dt * 6f);
            if (ripple.enabled)
            {
                ripple.transform.localPosition += new Vector3(.33f, -.064f) * sharkWake;
                ripple.transform.localScale = Vector3.Scale(ripple.transform.localScale,
                    new Vector3(1f - .33f * sharkWake, 1f - .35f * sharkWake, 1f));
                ripple.color *= new Color(1f, 1f, 1f, 1f - .36f * sharkWake);
            }

            if (!fish.enabled) return;
            var upper = Part("jaw_upper");
            var lower = Part("jaw_lower");
            var body = fish.transform;
            var turn = body.localRotation;
            // Reuse the bite clip's opening angle, rotating the chin about a fixed hinge.
            float open = key == "bite" ? Mathf.Max(0f, Mathf.DeltaAngle(body.localEulerAngles.z,
                lower.transform.localEulerAngles.z)) : 0f;
            var hinge = body.localPosition + turn * new Vector3(-.045f, -.226f);
            upper.sortingOrder = fish.sortingOrder - 1;
            lower.sortingOrder = fish.sortingOrder - 2;
            upper.transform.SetLocalPositionAndRotation(body.localPosition + turn * new Vector3(-.282f, -.157f),
                turn * Quaternion.Euler(0, 0, -12f));
            var jawTurn = turn * Quaternion.Euler(0, 0, open - 12f);
            lower.transform.SetLocalPositionAndRotation(hinge + jawTurn * new Vector3(-.204f, -.031f), jawTurn);
        }

        float shroomReach, shroomPhase;
        SpriteRenderer morsel;

        // Both arms use the same clock as the plant's hit feedback. Keep the legs planted.
        void PoseShroomBite(float dt)
        {
            if (morsel) morsel.enabled = false;
            if (dead) return;
            if (zombie.IsEating)
            {
                shroomReach = Mathf.Clamp01(zombie.ShroomBiteTime / ZombieController.ShroomReachSeconds);
                shroomPhase = Mathf.Repeat(Mathf.Max(0, zombie.ShroomBiteTime - ZombieController.ShroomReachSeconds),
                    2 * ZombieController.ChompSeconds) / ZombieController.ChompSeconds;
            }
            else shroomReach = Mathf.MoveTowards(shroomReach, 0, dt / .23f);
            if (shroomReach <= 0) return;

            float blend = Mathf.SmoothStep(0,1,shroomReach);
            float t = shroomPhase;
            // One continuous loop: pick up at phase 0, strike at 1, return at 2.
            float lift = .5f - .5f * Mathf.Cos(Mathf.PI*t);
            float windup = .5f + .5f * Mathf.Cos(Mathf.PI*(t-.51f));
            float punch = t < 1 ? Mathf.SmoothStep(0,1,(t-.48f)/.52f)
                                : Mathf.SmoothStep(1,0,(t-1)/.71f);
            float nod = lift * lift;
            Vector3 hip = new Vector3(0,.88f);
            var turn = Quaternion.Euler(0,0,blend * (10 + 6*punch + 3*nod));
            Vector3 Lean(Vector3 p) => hip + turn * (p-hip);
            for (int i=0; i<parts.Length; i++)
            {
                var tr = parts[i].transform;
                switch (motion.names[i])
                {
                    case "torso": case "passenger_body": case "passenger_head": case "shoulder_cluster":
                    case "head": case "cap_back": case "brim_front": case "glow":
                        tr.localPosition = Lean(tr.localPosition);
                        tr.localRotation *= turn;
                        break;
                    case "weapon":
                        // Rest the pole along the back while both hands are in use.
                        if (blend > .5f) parts[i].sortingOrder = -1;
                        tr.localPosition = Vector3.Lerp(tr.localPosition, new Vector3(.50f,.93f), blend);
                        tr.localRotation = Quaternion.Slerp(tr.localRotation,Quaternion.Euler(0,0,-74),blend);
                        break;
                }
            }

            // In this left-facing rig the far hand appears on the left of the screen.
            float x = zombie.ShroomTargetX;
            Vector3 mouth = face.transform.localPosition + new Vector3(-.155f,-.29f);
            Vector3 scoop = Vector3.Lerp(new Vector3(Mathf.Min(x-.18f,-.42f),.9f),mouth,lift);
            scoop.x -= .14f * Mathf.Sin(lift * Mathf.PI);
            Vector3 ready = new Vector3(-.10f-.105f*windup,1.12f+.32f*windup);
            Vector3 fist = Vector3.Lerp(ready,new Vector3(x+.15f,.90f),punch);
            fist.x -= .095f * Mathf.Sin(punch * Mathf.PI);
            PoseShroomArm(false,Lean(new Vector3(-.18f,1.59f)),scoop,blend);
            PoseShroomArm(true,Lean(new Vector3(.29f,1.58f)),fist,blend);

            var leftHand = Part("hand_far");
            if (zombie.IsEating && t < 1.08f && leftHand.enabled && Part("cap_back").sprite)
            {
                if (!morsel) morsel = Layer("Mushroom bite", 21);
                morsel.enabled = true;
                morsel.sprite = Part("cap_back").sprite;
                morsel.color = face.color;
                morsel.transform.localPosition = leftHand.transform.localPosition + new Vector3(.065f,.09f);
                morsel.transform.localRotation = Quaternion.Euler(0,0,-20+40*lift);
                float size = .21f * Mathf.SmoothStep(0,1,t/.18f) * (1-Mathf.SmoothStep(0,1,(t-.84f)/.24f));
                morsel.transform.localScale = Vector3.one * (size / morsel.sprite.bounds.size.x);
            }
        }

        // Keep the elbow below the palm as it rises, without switching IK branches.
        void PoseShroomArm(bool near, Vector3 shoulder, Vector3 palm, float blend)
        {
            var upper = Part(near ? "upper_arm_near" : "upper_arm_far").transform;
            var lower = Part(near ? "forearm_near" : "forearm_far").transform;
            var hand = Part(near ? "hand_near" : "hand_far").transform;
            Vector3 delta = palm - shoulder;
            float length = Mathf.Max(.001f,delta.magnitude);
            Vector3 axis = delta / length;
            const float arm = .43f, forearm = .49f;
            float along = Mathf.Clamp((arm*arm-forearm*forearm+length*length)/(2*length),0,arm);
            float arc = Mathf.Sqrt(Mathf.Max(0,arm*arm-along*along));
            Vector3 elbow = shoulder + axis*along + new Vector3(-axis.y,axis.x) * arc;
            void PlaceBone(Transform part, Vector3 pos, Vector3 direction, float correction)
            {
                float angle = Mathf.Atan2(direction.x,-direction.y) * Mathf.Rad2Deg + correction;
                part.localPosition = Vector3.Lerp(part.localPosition,pos,blend);
                part.localRotation = Quaternion.Slerp(part.localRotation,Quaternion.Euler(0,0,angle),blend);
            }
            PlaceBone(upper,(shoulder+elbow)*.5f,elbow-shoulder,12);
            PlaceBone(lower,Vector3.Lerp(elbow,palm,.41f),palm-elbow,6);
            PlaceBone(hand,palm,palm-elbow,0);
            hand.localScale = Vector3.Scale(hand.localScale,new Vector3(near ? 1+.12f*blend : 1,1-blend*(near ? .30f : .16f),1));
            if (near)
            {
                var sleeve = Part("sleeve").transform;
                sleeve.localPosition = upper.localPosition + upper.localRotation * Vector3.up * .05f;
                sleeve.localRotation = upper.localRotation;
            }
        }
    }
}
