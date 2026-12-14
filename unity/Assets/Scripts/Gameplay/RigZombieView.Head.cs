using System.Collections.Generic;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public sealed partial class RigZombieView
    {
        SpriteRenderer neckSkin, collarSkin, gearBack, gearFront, tube;
        ZombieHeadArt passengerArt => rig.passengerArt;
        bool fitted, dentedBucket;
        int markIndex;
        public bool SplitBucket => kind==ZombieType.Buckethead && rig.headArt && rig.headArt.Classic;

        void ApplyShroomSkin()
        {
            // Vertex colours clamp at 1. A per-renderer tint lifts blue without changing shared sprites.
            var skin = new MaterialPropertyBlock();
            skin.SetColor("_Color", new Color(1.06f, .66f, 1.34f, 1));
            face.SetPropertyBlock(skin);
            if (passenger) passenger.SetPropertyBlock(skin);
            if (kind != ZombieType.Imp) return;
            if (neckSkin) neckSkin.SetPropertyBlock(skin);
            Part("zombie_imp_innerarm_lower")?.SetPropertyBlock(skin);
            Part("zombie_outerarm_lower")?.SetPropertyBlock(skin);
        }

        void BindHead()
        {
            var art = rig.headArt;
            if (!art) return;
            // The mushroom boss already has a neck and a separate hat brim in its animation.
            if (motion.authored && art.Classic) return;
            // DuckyTube already animates its own neck between the collar and jaw.
            if (kind == ZombieType.DuckyTube) return;
            if (kind == ZombieType.Balloon)
            {
                // Keep the original cap above the head and the arms in front.
                face.sortingOrder = motion.head;
                return;
            }
            SpriteRenderer Create(string label, ZombieHeadArt.Layer layer, int depth)
            {
                var part = Layer(label,depth);
                part.sprite = layer.Image;
                return part;
            }
            fitted = kind==ZombieType.Football || kind==ZombieType.Snorkel || kind==ZombieType.Gargantuar;
            neckSkin = Create("Neck",art.neck,fitted ? art.bodyIndex+1 : -1);
            if (art.Classic)
            {
                missing.Add("zombie_neck");
                if (SplitBucket) gearBack = Create("BucketHandle",art.back,59);
            }
            if (kind==ZombieType.Gargantuar)
                collarSkin = Create("Collar",art.collar,art.bodyIndex+2);
            if (kind==ZombieType.Football || kind==ZombieType.Snorkel)
            {
                missing.Add(kind==ZombieType.Football ? "zombie_football_helmet" : "anim_head_snorkle");
                gearBack = Create("GearBack",art.back,59);
                gearFront = Create("GearFront",art.front,62);
                if (kind==ZombieType.Snorkel) tube = Create("Tube",art.tube,63);
            }
            if (kind==ZombieType.BombCart) face.sortingOrder=motion.head;
        }

        public void DentBucket()
        {
            dentedBucket = true;
            PoseClassic(Body.color);
        }

        void PoseClassic(Color tint)
        {
            var art = rig.headArt;
            var tr = parts[motion.head].transform;
            var turn = tr.localRotation;
            Vector3 origin = tr.localPosition;
            if (kind == ZombieType.Pogo) origin += turn * new Vector3(.015f, -.035f);
            if (kind == ZombieType.Newspaper) origin += turn * new Vector3(-.03f, -.07f);
            Vector3 center = origin;
            var scale = new Vector2(tr.localScale.x,tr.localScale.y)*art.units;
            // Imp has a smaller body and its head track is scaled up in the source poses.
            if (kind == ZombieType.Imp) scale *= .76f;
            float unit = Mathf.Min(scale.x,scale.y);
            var hat = kind == ZombieType.Conehead || SplitBucket ? parts[parts.Length-1] : null;
            bool equipped = hat && hat.enabled && !dead;
            if (gearBack) gearBack.enabled = equipped && !missing.Contains("bucket_handle");
            face.enabled = neckSkin.enabled = !dead;
            if (dead) return;
            void Fit(SpriteRenderer renderer,ZombieHeadArt.Layer layer)
            {
                renderer.sprite = layer.Image;
                renderer.transform.SetLocalPositionAndRotation(center+turn*(Vector3)Vector2.Scale(layer.offset,scale),turn);
                renderer.transform.localScale = new Vector3(scale.x*layer.Height,scale.y*layer.Height,1);
                renderer.color = tint;
            }
            Fit(face,art.Selected);
            face.color = shroomLaunch ? tint : tint * art.SkinTint;
            if (art.UseOlive) center += turn*Vector3.up*(22*scale.y);
            if (kind == ZombieType.Pogo || kind == ZombieType.Imp || kind == ZombieType.Newspaper)
            {
                // Track the jaw throughout both walk and attack clips.
                // Track 3 on these rigs is a leg or lower body, not the collar.
                Fit(neckSkin, art.neck);
                neckSkin.color = face.color;
            }
            else
            {
                neckSkin.transform.localPosition = parts[3].transform.localPosition +
                    (Vector3)((art.neck.offset-art.neckBase)*art.rigNeckUnit);
                neckSkin.transform.localScale = Vector3.one*(art.neck.size.y*art.rigNeckUnit);
                neckSkin.color=tint;
            }
            float radius = art.safeRadius;
            var markCenter = art.MarkCenter;
            if (equipped)
            {
                hat.sortingOrder = 61;
                if (SplitBucket)
                {
                    radius=art.bucketRadius;
                    Fit(hat,dentedBucket ? art.dentFront : art.front);
                    if (gearBack.enabled) Fit(gearBack,dentedBucket ? art.dentBack : art.back);
                }
                else
                {
                    radius=art.coneRadius;
                    // Seat the brim on the olive skull. Keep the ink clear only while the cone is worn.
                    var coneOffset = art.coneOffset;
                    if (art.UseOlive)
                    {
                        coneOffset.y -= 38f;
                        markCenter.y -= 24f;
                    }
                    hat.transform.SetLocalPositionAndRotation(center+turn*(Vector3)Vector2.Scale(coneOffset,scale),
                        turn*Quaternion.Euler(0,0,art.coneAngle));
                    hat.transform.localScale = Vector3.one*(art.coneHeight*unit/hat.sprite.bounds.size.y);
                }
            }
            Sign.sortingOrder=62;
            Sign.transform.localPosition = origin + turn*(Vector3)Vector2.Scale(markCenter,scale);
            Sign.transform.rotation = Quaternion.identity;
            Sign.transform.localScale = Vector3.one*(art.Ink(markIndex,radius)*unit);
        }

        // Use each animated head's pose and opacity, leaving the brim and spores on their own tracks.
        void FitClassicLayer(SpriteRenderer head, SpriteRenderer mark)
        {
            if (!head || !head.enabled) return;
            var style = rig.headArt;
            var layer = style.Selected;
            var tr = head.transform;
            float height = head.sprite.bounds.size.y * tr.localScale.y;
            float unit = height / layer.Height;
            head.sprite = layer.Image;
            if (kind != ZombieType.BossShroomGargantuar) head.color *= style.SkinTint;
            tr.localScale = Vector3.one * height;
            bool underBrim = head == face && !missing.Contains("brim_front");
            if (head == face) tr.localPosition += tr.localRotation * Vector3.down * (.11f * height);
            Vector2 center = style.MarkCenter - layer.offset;
            if (underBrim) center.y -= layer.Height * .10f;
            mark.transform.localPosition = tr.localPosition + tr.localRotation *
                (Vector3)(center * unit);
            float radius = style.safeRadius * (underBrim ? .67f : 1f);
            mark.transform.localScale = Vector3.one * (style.Ink(markIndex, radius) * unit);
        }

        // Keep the existing animation's centre and size for the door and parachute rigs.
        void FitAuthoredHead(Color tint)
        {
            var art = rig.headArt;
            if (art.Classic)
            {
                FitClassicLayer(face, Sign);
                FitClassicLayer(passenger, passengerSign);
                return;
            }
            neckSkin.enabled = face.enabled;
            if (!face.enabled) return;
            var tr = face.transform;
            float height = face.sprite.bounds.size.y*tr.localScale.y;
            Vector3 center = tr.localPosition;
            var turn = tr.localRotation;
            face.sprite = art.skull.Image;
            tr.localScale = Vector3.one*height;
            art.Pose(neckSkin,art.neck,center,turn,height/art.skull.size.y,tint);
            Sign.transform.localPosition = center+turn*(art.MarkOffset*height);
            Sign.transform.localScale = Vector3.one*(height*art.MarkSize*(1.42f+.08f*pop));
        }

        void PoseHead(Vector3 center,float size,Color tint)
        {
            var art = rig.headArt;
            var anchor = parts[motion.head].transform;
            var turn = face.transform.localRotation;
            bool show = !dead && !zombie.IsSubmerged;
            face.enabled = show;
            if (neckSkin) neckSkin.enabled = show;
            if (collarSkin) collarSkin.enabled = show;
            if (gearBack) gearBack.enabled = gearFront.enabled = show && !missing.Contains("headGear");
            if (tube) tube.enabled = show && !missing.Contains("snorkel");
            if (!show) return;
            float scale = size/art.skull.size.y;
            if (kind == ZombieType.DuckyTube || kind == ZombieType.Balloon)
            {
                scale = art.units;
                center = anchor.localPosition;
                turn = anchor.localRotation;
            }
            else if (fitted)
            {
                scale = art.units;
                center = anchor.localPosition;
                turn = anchor.localRotation;
                var body = parts[art.bodyIndex].transform;
                bool swim = kind==ZombieType.Snorkel && clip.name=="aquarium_swim";
                var rotation = body.localRotation * Quaternion.Euler(0,0,swim ? art.swimTilt : 0);
                var collar = body.localPosition + body.localRotation*(Vector3)((swim ? art.swimOffset : art.bodyOffset)*scale);
                var origin = collar - rotation*(Vector3)(art.neckBase*scale);
                art.Pose(neckSkin,art.neck,origin,rotation,scale,tint);
                if (collarSkin) art.Pose(collarSkin,art.collar,origin,rotation,scale,tint);
                if (gearFront && gearFront.enabled)
                {
                    art.Pose(gearBack,art.back,center,turn,scale,tint);
                    art.Pose(gearFront,art.front,center,turn,scale,tint);
                }
                if (tube && tube.enabled) art.Pose(tube,art.tube,center,turn,scale,tint);
            }
            else
            {
                if (kind!=ZombieType.Conehead && kind!=ZombieType.Buckethead) center += new Vector3(.02f,-.035f);
                art.Pose(neckSkin,art.neck,center,turn,scale,tint);
            }
            // BombCart shares the Football source sheet but keeps its original driver.
            var style = kind == ZombieType.BombCart ? null : art.faceStyle;
            if (style)
            {
                var layer = style.Selected;
                float height = art.skull.Height * scale;
                float unit = height / layer.Height;
                bool football = kind == ZombieType.Football;
                bool helmet = football && gearFront.enabled;
                var skullCenter = center;
                if (football)
                {
                    // Seat the jaw behind the guard and leave the back of the skull against the collar.
                    skullCenter += turn * new Vector3(-12, 5) * scale;
                    neckSkin.color = tint * style.SkinTint;
                }
                face.sprite = layer.Image;
                face.color = tint * style.SkinTint;
                face.transform.SetLocalPositionAndRotation(skullCenter, turn);
                face.transform.localScale = Vector3.one * height;
                Sign.transform.localPosition = helmet
                    ? center + turn * (Vector3)(art.sign * scale)
                    : skullCenter + turn * (Vector3)((style.MarkCenter - layer.offset) * unit);
                Sign.transform.rotation = Quaternion.identity;
                float radius = helmet ? art.safeRadius * scale / unit : style.safeRadius;
                Sign.transform.localScale = Vector3.one * (style.Ink(markIndex, radius) * unit);
                return;
            }
            art.Pose(face,art.skull,center,turn,scale,tint);
            Sign.transform.localPosition = center + turn*(Vector3)(art.sign*scale);
            Sign.transform.rotation = Quaternion.identity;
            Sign.transform.localScale = Vector3.one * (2*art.safeRadius*scale*(1.42f+.08f*pop));
        }

        public bool DetachHeadGear(string effect,List<SpriteRenderer> layers)
        {
            if (SplitBucket && effect=="bucket_handle")
            {
                missing.Add(effect);
                if (gearBack.enabled) layers.Add(gearBack);
                gearBack.enabled=false;
                return true;
            }
            if (gearFront && ((kind==ZombieType.Football && effect=="helmet") ||
                              (kind==ZombieType.Snorkel && effect=="goggles")))
            {
                missing.Add("headGear");
                layers.Add(gearBack);
                layers.Add(gearFront);
                gearBack.enabled = gearFront.enabled = false;
                return true;
            }
            if (tube && effect=="snorkel")
            {
                missing.Add("snorkel");
                layers.Add(tube);
                tube.enabled=false;
                return true;
            }
            return false;
        }
    }
}
