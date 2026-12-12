using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Data;
using PlantTouchZombie.AnimationSample;
using Obj = UnityEngine.Object;

namespace PlantTouchZombie.EditorTools
{
    public static partial class AnimatedZombieGameplayCheck
    {
        const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
        static int HeadCount() => Obj.FindObjectsByType<FallingZombieHead>().Length +
            Obj.FindObjectsByType<DetachedHeadVisual>().Length;

        static ZombieController SpawnOne(ZombieData[] types, MethodInfo spawn, ZombieType type)
        {
            var data = types.Single(t => t.zombieType == type);
            var z = (ZombieController)spawn.Invoke(game.waveSpawner,
                new object[]{data,2,new Vector3(1,game.laneLayout.GetLaneY(2),0)});
            z.SetSymbol(game.symbolDatabase.GetById("wave"));
            return z;
        }

        static IEnumerator CheckClassic(ZombieData[] types,MethodInfo spawn)
        {
            var art = AssetDatabase.LoadAssetAtPath<ZombieHeadArt>("Assets/ZombieAnimation/Rigs/HeadArt/Classic.asset");
            Require(art && art.collars.Length==170 && art.inkScale.Length==15,"Missing classic head data");
            var original = art.variant;
            float speed = Time.timeScale;
            try
            {
                game.waveSpawner.ClearAllZombies();
                yield return null;
                var units = new[]{ZombieType.Basic,ZombieType.Conehead,ZombieType.Buckethead}
                    .Select(kind=>SpawnOne(types,spawn,kind)).ToArray();
                for(int i=0;i<3;i++)
                {
                    units[i].transform.position += Vector3.right*(2*i-2.6f);
                    units[i].enabled=false;
                    units[i].SetSymbol(game.symbolDatabase.GetById("wave"));
                }
                yield return null;
                Time.timeScale=0;
                foreach(var option in new[]{ZombieHeadArt.FaceOption.A,ZombieHeadArt.FaceOption.B,ZombieHeadArt.FaceOption.Olive})
                {
                    art.variant=option;
                    if (option==ZombieHeadArt.FaceOption.Olive)
                        Require(art.UseOlive && art.olive.source.texture.width==512,"Olive texture import");
                    yield return null;
                    foreach(var z in units)
                    {
                        var anim=z.GetComponent<AnimatedZombieView>();
                        var skull=anim ? anim.Animation.HeadAnchor : z.transform.Find("Animated layers/Face");
                        Require(skull.GetComponent<SpriteRenderer>().sprite==art.Selected.Image,"Head selection "+z.name);
                    }
                    Capture("classic-"+option+".png");
                    if (art.UseOlive)
                    {
                        foreach (var id in new[]{"circle","I","M","lightning","L","star","triangle","hexagon","heart","square","V","dash","E","N","wave"})
                        {
                            foreach(var z in units) z.SetSymbol(game.symbolDatabase.GetById(id));
                            yield return null;
                            Capture("olive-"+id+".png");
                        }
                    }
                }
                art.variant=original;
                Time.timeScale=speed;
                var bucket=units[2];
                var rig=bucket.GetComponent<RigZombieView>();
                var handle=bucket.transform.Find("Animated layers/BucketHandle").GetComponent<SpriteRenderer>();
                for(int lost=0;lost<=3;lost++)
                {
                    if(lost>0) bucket.TakeDamage(1,_=>game.symbolDatabase.GetById("wave"));
                    yield return null;
                    var shell=rig.Part("anim_bucket");
                    Require(handle.enabled==(lost<2) && shell.enabled==(lost<3),"Bucket layers "+lost);
                    if (lost<3) Require(shell.sprite==(lost==0 ? art.front.Image : art.dentFront.Image),"Bucket skin");
                    if (lost<2) Require(handle.sprite==(lost==0 ? art.back.Image : art.dentBack.Image),"Bucket wire");
                }
            }
            finally { Time.timeScale=speed; art.variant=original; game.waveSpawner.ClearAllZombies(); }
            yield return null;
        }

        static IEnumerator CheckHeads(ZombieData[] types, MethodInfo spawn)
        {
            var names = new[]{ ZombieType.Basic, ZombieType.Football, ZombieType.Gargantuar, ZombieType.Snorkel };
            int prev = Time.captureFramerate;
            Directory.CreateDirectory(Path.Combine(Output,"head-frames"));
            Time.captureFramerate = 20;
            try
            {
                game.waveSpawner.ClearAllZombies();
                yield return null;
                var units = names.Select(kind=>SpawnOne(types,spawn,kind)).ToArray();
                for (int i=0;i<units.Length;i++)
                {
                    var z = units[i];
                    z.transform.position += Vector3.right * (i*2.1f-3.8f);
                    z.enabled=false;
                    z.GetComponent<ZombieVisualView>().SetWalking(true);
                    z.SetSymbol(game.symbolDatabase.GetById("circle"));
                }
                for(int frameIndex=0;frameIndex<145;frameIndex++)
                {
                    if (frameIndex==40 || frameIndex==87)
                    {
                        for(int i=0;i<units.Length;i++)
                        {
                            var z=units[i];
                            if(i==0 && frameIndex==87) continue;
                            int damage = frameIndex==87 ? (i==1 ? 3 : 1) : (i==2 ? 8 : 1);
                            z.TakeDamage(damage,_=>game.symbolDatabase.GetById("wave"));
                            z.SetSymbol(game.symbolDatabase.GetById(frameIndex==40 ? "wave" : "V"));
                        }
                    }
                    yield return null;
                    foreach (var z in units)
                    {
                        var rig = z.GetComponent<RigZombieView>();
                        if (!rig)
                        {
                            var basic=z.GetComponent<AnimatedZombieView>().Animation;
                            Require(basic.headArt && basic.HeadAnchor.GetComponent<SpriteRenderer>().sprite == basic.headArt.Selected.Image,"Basic skull");
                            continue;
                        }
                        var root = rig.transform.Find("Animated layers");
                        bool Visible(string name) => root.Find(name).GetComponent<SpriteRenderer>().enabled;
                        Require(Visible("Face") && Visible("Neck") && rig.Sign.enabled &&
                            Quaternion.Angle(rig.Sign.transform.rotation, Quaternion.identity)<.1f,"Head pose "+z.name);
                        if (z.Data.zombieType==ZombieType.Gargantuar)
                        {
                            Require(Visible("Collar") && Visible("ImpFace")== (frameIndex<87),"Collar or passenger");
                            continue;
                        }
                        Require(Visible("GearBack")== (frameIndex<87) && Visible("GearFront")== (frameIndex<87),"Gear threshold "+z.name);
                        if (z.Data.zombieType==ZombieType.Snorkel) Require(Visible("Tube"),"Lost tube with goggles");
                    }
                    if (Environment.GetEnvironmentVariable("PTZ_RECORD_DAMAGE")=="1")
                        Capture($"head-frames/{frameIndex:D4}.jpg");
                }
            }
            finally { Time.captureFramerate=prev; game.waveSpawner.ClearAllZombies(); }
            yield return null;
        }

        static IEnumerator CheckSpecial(ZombieData[] types,MethodInfo spawn)
        {
            foreach (var kind in new[]{ZombieType.Basic,ZombieType.Conehead,ZombieType.Buckethead})
            {
                game.waveSpawner.ClearAllZombies();
                yield return null;
                var z = SpawnOne(types,spawn,kind);
                yield return null;
                Capture(kind+"-intact.jpg");
                z.TakeDamage(z.CurrentHp-1,_=>game.symbolDatabase.GetById("V"));
                var arms = Obj.FindObjectsByType<ZombieFragment>().Where(f=>f.Effect=="front_forearm").ToArray();
                Require(arms.Length==1 && arms[0].LayerCount==2,"Expected one wrist + hand "+kind);
                var arm = arms[0];
                var layers = z.GetComponentsInChildren<SpriteRenderer>(true);
                var removed = layers.Where(p=>p.name=="zombie_outerarm_lower" || p.name=="zombie_outerarm_hand").ToArray();
                Require(removed.Length==2,"Arm layer names "+kind);
                var start = Time.time;
                bool hit=false, rested=false, faded=false;
                var detached = Obj.FindObjectsByType<FallingZombieHead>().SingleOrDefault();
                var basic = Obj.FindObjectsByType<DetachedHeadVisual>().SingleOrDefault();
                while (Time.time-start < 2.65f)
                {
                    yield return null;
                    float t = Time.time-start;
                    Require(removed.All(p=>!p.enabled),"Regrew arm "+kind);
                    if (!hit && t>.35f) {
                        Capture(kind+"-air.jpg");
                        z.SetSymbol(game.symbolDatabase.GetById("circle"));
                        hit=true;
                    }
                    if (!rested && t>1.16f) {
                        Require(arm && arm.Resting && arm.GetComponentInChildren<SpriteRenderer>().color.a>.99f,"Missing resting arm "+kind);
                        Require((basic && basic.Resting)||(detached && detached.Resting),"Head not grounded "+kind);
                        Require(layers.Any(p=>p.name.StartsWith("anim_innerarm") && p.enabled),"Other arm missing "+kind);
                        Capture(kind+"-rest.jpg");
                        rested=true;
                    }
                    if (arm && arm.Resting && arm.GetComponentInChildren<SpriteRenderer>().color.a<.95f) faded=true;
                }
                Require(rested && faded && !arm && HeadCount()==0,"Cleanup "+kind);
                Capture(kind+"-clear.jpg");
            }
            game.waveSpawner.ClearAllZombies();
            yield return null;
            var eater = SpawnOne(types,spawn,ZombieType.Basic);
            var nut = new GameObject("DamageTestBlocker");
            nut.transform.position = eater.transform.position + Vector3.left*.2f;
            nut.AddComponent<SupportPlant>().Init(SupportPlantKind.WallNut,2,5,20,null);
            yield return null; yield return null;
            Require(eater.IsEating,"No blocker");
            eater.TakeDamage(1,_=>game.symbolDatabase.GetById("circle"));
            float until = Time.time + .52f;
            while (Time.time < until) yield return null;
            Require(eater.IsEating && !eater.GetComponent<AnimatedZombieView>().Body.enabled &&
                eater.GetComponent<ZombieBreakParts>().Has("front_forearm"),"Arm regrew while eating");
            Capture("eating-hit.jpg");
            Obj.Destroy(nut);
            game.waveSpawner.ClearAllZombies();
            yield return null;
            foreach (var kind in new[]{ZombieType.ScreenDoor,ZombieType.Conehead})
            {
                var legacy = Obj.Instantiate(types.Single(t=>t.zombieType==kind));
                legacy.motionRig = null;
                var test = SpawnOne(new[]{legacy},spawn,kind);
                var original = test.GetComponent<ZombieVisualView>();
                test.TakeDamage(1,_=>game.symbolDatabase.GetById("circle"));
                yield return null;
                var replacement = test.GetComponent<RigZombieView>();
                Require(original.Body.forceRenderingOff && replacement && replacement.CurrentId==test.CurrentSymbol.id,"Legacy handover "+kind);
                if (kind==ZombieType.Conehead) Require(!replacement.Part("anim_cone").enabled,"Legacy hat");
                game.waveSpawner.ClearAllZombies();
                Obj.Destroy(legacy);
                yield return null;
            }
            foreach (var type in new[]{ZombieType.Buckethead,ZombieType.ScreenDoor,ZombieType.Newspaper,
                ZombieType.Balloon,ZombieType.Snorkel,ZombieType.Basic})
            {
                game.waveSpawner.ClearAllZombies();
                yield return null;
                Require(HeadCount()==0 && Obj.FindObjectsByType<ZombieFragment>().Length==0,"Restart debris");
                var z = SpawnOne(types,spawn,type);
                z.enabled = false;
                Require(!z.GetComponent<ZombieBreakParts>(), "Dirty spawn");
                if (type==ZombieType.Buckethead)
                {
                    foreach (int hit in new[]{1,2,2}) z.TakeDamage(hit,_=>game.symbolDatabase.GetById("dash"));
                    var pieces = z.GetComponent<ZombieBreakParts>().Emitted;
                    foreach (var id in new[]{"bucket_handle","bucket","front_forearm"})
                        Require(pieces.Count(s=>s==id)==1,"Bucket 1+2+2 "+id);
                }
                else if (type==ZombieType.Snorkel)
                {
                    z.SetLaneTerrain(LaneTerrain.Water,game.laneLayout);
                    z.TakeDamage(2,_=>game.symbolDatabase.GetById("dash"));
                    Require(z.IsSubmerged && z.CurrentHp==z.Data.maxHp && !z.GetComponent<ZombieBreakParts>() && HeadCount()==0,"Submerged");
                }
                else if (type==ZombieType.Basic)
                {
                    z.TakeDamageImmediate(2,_=>game.symbolDatabase.GetById("circle"),true);
                    z.TakeDamage(2,null);
                    Require(z.IsPendingDeath && HeadCount()==1 && z.GetComponent<ZombieBreakParts>().Emitted.Count==1,"Pending hit");
                    z.CompletePendingDeath();
                    Require(HeadCount()==1 && !z.IsAlive,"Second death");
                }
                else
                {
                    var sign = z.CurrentSymbol;
                    typeof(GameManager).GetMethod("ApplyAdjacentLaneSplash",PrivateInstance).Invoke(game,new object[]{1,1,null});
                    if (type==ZombieType.ScreenDoor)
                        Require(z.CurrentHp==z.Data.maxHp && HeadCount()==0 && !z.GetComponent<ZombieBreakParts>(),"Door splash");
                    else
                    {
                        Require(z.CurrentHp==z.Data.maxHp-1 && z.CurrentSymbol==sign && !z.IsBalloonPopped && !z.IsNewspaperBroken,"Splash "+type);
                        z.TakeDamage(1,_=>game.symbolDatabase.GetById("dash"));
                        Require(type==ZombieType.Balloon ? z.IsBalloonPopped : z.IsNewspaperBroken,"Direct "+type);
                    }
                }
            }
            game.waveSpawner.ClearAllZombies();
        }

        static IEnumerator RecordDamage(ZombieData[] types,MethodInfo spawn)
        {
            Directory.CreateDirectory(Path.Combine(Output,"damage-frames"));
            game.StartLevel(0);
            game.StopAllCoroutines();
            game.waveSpawner.StartLevel(game.levels[0],game.laneLayout,game.impZombieData,_=>game.symbolDatabase.GetById("wave"));
            game.waveSpawner.StopSpawning();
            game.waveSpawner.ClearAllZombies();
            yield return null;
            int oldRate = Time.captureFramerate, n = 0;
            Time.captureFramerate = 15;
            try
            {
                foreach (var type in new[]{ZombieType.Basic,ZombieType.Conehead,ZombieType.Buckethead,ZombieType.ScreenDoor,ZombieType.Newspaper})
                {
                    var z = SpawnOne(types,spawn,type);
                    for (int j=0;j<8;j++) { Capture($"damage-frames/{n++:D4}.jpg"); yield return null; }
                    while (z && z.IsAlive)
                    {
                        int hp = z.CurrentHp;
                        game.OnSymbolRecognized(z.CurrentSymbol.id);
                        Require(hp==z.CurrentHp,"Early damage "+type);
                        int limit=55;
                        while (z && hp==z.CurrentHp && --limit>0) {
                            Capture($"damage-frames/{n++:D4}.jpg"); yield return null;
                        }
                        Require(limit>0 && z && z.CurrentHp==hp-1,"Missed projectile "+type);
                        int delay = z.IsAlive ? 23 : 35;
                        for (int j=0;j<delay;j++) { Capture($"damage-frames/{n++:D4}.jpg"); yield return null; }
                    }
                    game.waveSpawner.ClearAllZombies();
                    yield return null;
                }
                File.WriteAllText(Path.Combine(Output,"frame-count.txt"),n.ToString());
            }
            finally { Time.captureFramerate = oldRate; }
        }

        [MenuItem("PlantTouchZombie/Create Bucket Drop Sample")]
        static void CreateDropSample()
        {
            const string path="Assets/ZombieAnimation/Prefabs/BucketDropSample.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path)) return;
            var obj = new GameObject("BucketDropSample");
            obj.AddComponent<ZombieFragment>().sampleData = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Buckethead.asset");
            PrefabUtility.SaveAsPrefabAsset(obj,path);
            Obj.DestroyImmediate(obj);
        }
    }
}
