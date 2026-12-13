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

        static IEnumerator CheckShroomSpores(MethodInfo spawn)
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/BossShroomGargantuar.asset");
            var ws = game.waveSpawner;
            int previousRate = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 30;
                StartCheckedLevel(11);
                game.StopAllCoroutines();
                int n = 0;
                SymbolEntry Next(ZombieController _) => game.symbolDatabase.GetById(n++ % 2 == 0 ? "circle" : "wave");
                ws.StartLevel(game.levels[11], game.laneLayout, game.impZombieData, Next);
                ws.StopSpawning();
                ws.ClearAllZombies();
                yield return null;
                var heroes = SupportPlant.All.Where(p=>p.Kind==SupportPlantKind.Hero).OrderBy(p=>p.Lane).ToArray();
                Require(heroes.Length == 2,"Expected two mushrooms");
                foreach (bool parry in new[]{true,false})
                {
                    var pos = new Vector3(game.laneLayout.plantX+5,game.laneLayout.GetLaneY(1),0);
                    var boss = (ZombieController)spawn.Invoke(ws,new object[]{data,1,pos});
                    boss.TakeDamage(4,Next);
                    Require(boss.IsWindingUp && boss.GetSymbolChainIds().Length==3,"Shroom guard chain");
                    if (parry)
                    {
                        for (int i=0;i<3;i++) boss.TakeDamage(2,Next);
                        yield return null;
                        Require(!boss.IsWindingUp && boss.IsSymbolVisible &&
                            heroes.All(p=>!p.IsPoisoned && p.Hp==p.MaxHp),"Parry caused spores");
                        ws.ClearAllZombies();
                        yield return null;
                        continue;
                    }
                    float start = Time.time;
                    while (boss.IsWindingUp && Time.time-start<7f) yield return null;
                    Require(Mathf.Abs(Time.time-start-6.5f)<.1f && heroes.All(p=>p.IsPoisoned),"Shroom windup or poison");
                    float release = Time.time;
                    while (Time.time-release<.4f) yield return null;
                    Require(!boss.IsSymbolVisible && heroes.All(p=>p.Hp==p.MaxHp && p.GetComponent<PlantController>().CanShootNow),"Immediate damage or disabled plant");
                    game.OnSymbolRecognized(boss.CurrentSymbol.id);
                    while (Time.time-release<1.15f) yield return null;
                    Require(boss.CurrentHp==8 && heroes.All(p=>p.Hp==p.MaxHp-1),"Poison blocked shot or first tick");
                    game.OnSymbolRecognized("three");
                    while (Time.time-release<2.15f) yield return null;
                    Require(heroes[0].Lane==2 && !boss.IsSymbolVisible && heroes.All(p=>p.Hp==p.MaxHp-2),"Lane change or second tick");
                    while (Time.time-release<2.65f) yield return null;
                    Require(boss.IsSymbolVisible && heroes.All(p=>p.IsPoisoned),"Blind and poison durations");
                    while (Time.time-release<3.3f) yield return null;
                    Require(heroes.All(p=>!p.IsPoisoned && p.Hp==p.MaxHp-3),"Spore recovery");
                }
            }
            finally { Time.captureFramerate=previousRate; ws.ClearAllZombies(); }
        }

        static IEnumerator CheckMovingPlantBites(MethodInfo spawn, ZombieData basic)
        {
            var ws = game.waveSpawner;
            StartCheckedLevel(8); // 2-3, mushrooms in lanes 2 and 4
            game.StopAllCoroutines();
            ws.StartLevel(game.levels[8], game.laneLayout, game.impZombieData, _ => game.symbolDatabase.GetById("circle"));
            ws.StopSpawning();
            yield return null;
            var upper = SupportPlant.All.Single(p => p.Kind == SupportPlantKind.Hero && p.Lane == 1);
            var lower = SupportPlant.All.Single(p => p.Kind == SupportPlantKind.Hero && p.Lane == 3);
            float x = lower.transform.position.x + .35f;
            ZombieController At(int lane) => (ZombieController)spawn.Invoke(ws,
                new object[]{basic, lane, new Vector3(x,game.laneLayout.GetLaneY(lane),0)});
            var zombie = At(3);
            for (int i=0; i<10 && !zombie.IsEating; i++) yield return null;
            Require(zombie.IsEating && lower.Hp < lower.MaxHp, "Expected bite in lane 4");
            float hp = lower.Hp;
            float oldX = zombie.transform.position.x;
            game.OnSymbolRecognized("five");
            Require(lower.Lane == 4 && !SupportPlant.FindBlocking(3,x) && !SupportPlant.FindBlocking(4,x)
                && !SupportPlant.FindNearestAhead(4,x,2.4f), "Plant blocked combat mid-slide");
            yield return null;
            yield return null;
            Require(!zombie.IsEating && zombie.transform.position.x < oldX && lower.Hp == hp, "Bite continued in empty lane");
            ws.ClearAllZombies();
            lower.GetComponent<PlantController>().StepTimersForTest(2f);
            Require(SupportPlant.FindBlocking(4,x) == lower && !SupportPlant.FindBlocking(3,x), "Wrong blocker after arrival");
            game.OnSymbolRecognized("two");
            Require(!SupportPlant.FindBlocking(1,x) && !SupportPlant.FindBlocking(4,x), "Blocked during swap");
            foreach (var p in new[]{upper, lower}) p.GetComponent<PlantController>().StepTimersForTest(2f);
            Require(SupportPlant.FindBlocking(1,x) == lower && SupportPlant.FindBlocking(4,x) == upper, "Incorrect swap");
            zombie = At(1);
            for (int i=0; i<10 && !zombie.IsEating; i++) yield return null;
            Require(zombie.IsEating && lower.Hp < hp && upper.Hp == upper.MaxHp, "Bite hit wrong mushroom after swap");
            ws.ClearAllZombies();
        }

        static IEnumerator CheckGargantuarThrow(MethodInfo spawn)
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Gargantuar.asset");
            var ws = game.waveSpawner;
            var smash = typeof(ZombieController).GetMethod("Smash", PrivateInstance);
            int fps = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 30;
                game.StartLevel(5);
                game.StopAllCoroutines();
                ws.StartLevel(game.levels[5], game.laneLayout, game.impZombieData, _ => game.symbolDatabase.GetById("heart"));
                ws.StopSpawning();
                yield return null;
                var hero = SupportPlant.All.First(p => p.Kind == SupportPlantKind.Hero);
                var boss = (ZombieController)spawn.Invoke(ws, new object[]{data, 2, new Vector3(2,game.laneLayout.GetLaneY(2),0)});
                var pole = boss.GetComponent<RigZombieView>().Part("zombie_gargantuar_telephonepole");
                float hp = hero.Hp;
                boss.TakeDamage(5, null);
                Require(boss.IsWindingUp, "Expected first smash warning");
                for (int i=0; i<160 && boss.IsWindingUp; i++) yield return null;
                Require(!boss.IsWindingUp && boss.transform.position.x > 1.9f, "Unexpected forward jump");
                for (int i=0; i<27; i++) yield return null;
                Require(hero.Hp == hp && pole.transform.position.x < 1f, "Early hit or missing pole flight");
                Time.timeScale = 0;
                var frozen = pole.transform.position;
                for (int i=0; i<5; i++) yield return null;
                Require(hero.Hp == hp && Vector3.Distance(frozen,pole.transform.position)<.01f,"Paused throw");
                Time.timeScale = 1;
                var shooter = hero.GetComponent<PlantController>();
                Require(shooter.CanShootNow, "Stunned before impact");
                for (int i=0; i<40; i++)
                {
                    yield return null;
                    if (i==16 || i==26) Require(hero.Hp == hp-3 && !shooter.CanShootNow && !game.IsStunned, "Expected local stun after impact");
                    if (i==33) Require(shooter.CanShootNow, "Plant still stunned after 0.6 seconds");
                }
                Require(hero.Hp == hp-3 && pole.enabled && Mathf.Abs(pole.transform.position.x-boss.transform.position.x)<1f,"Impact or return");

                var extra = new GameObject("Throw target").AddComponent<SupportPlant>();
                extra.transform.position = new Vector3(-3,game.laneLayout.GetLaneY(2),0);
                extra.Init(SupportPlantKind.WallNut,2,1,50,new PlantContext{game=game,layout=game.laneLayout});
                var picks = Enumerable.Range(0,64).Select(_=>SupportPlant.PickThrowTarget(boss.gameObject)).Distinct().ToArray();
                Require(picks.Length == 2 && picks.Contains(hero) && picks.Contains(extra), "Random plant selection");
                smash.Invoke(boss,null);
                for (int i=0; i<65; i++) yield return null;
                Require(hero.Hp + extra.Hp == hp + extra.MaxHp - 6,"Exactly one plant takes three damage");
                extra.transform.position = boss.transform.position + Vector3.left;
                smash.Invoke(boss,null);
                Require(!extra.IsAlive,"Close smash no longer resolves");
                hp = hero.Hp;
                smash.Invoke(boss,null);
                for (int i=0; i<24; i++) yield return null;
                boss.TakeDamage(999,null);
                for (int i=0; i<36; i++) yield return null;
                Require(hero.Hp==hp,"Dead boss caused ranged damage");
            }
            finally
            {
                Time.timeScale = 1;
                Time.captureFramerate = fps;
                ws.ClearAllZombies();
            }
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
                var units = new[]{ZombieType.Basic,ZombieType.Conehead,ZombieType.Buckethead,ZombieType.Pogo,ZombieType.Imp}
                    .Select(kind=>SpawnOne(types,spawn,kind)).ToArray();
                for(int i=0;i<units.Length;i++)
                {
                    units[i].transform.position += Vector3.right*(1.45f*i-3.9f);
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
                var pogo = units[3].GetComponent<RigZombieView>();
                var patch = pogo.Part("elbow_cloth");
                Require(patch && (patch.transform.position-pogo.Part("zombie_outerarm_lower").transform.position).sqrMagnitude < .01f,
                    "Pogo elbow patch lost its animated anchor");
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
                            if (z.Data.zombieType == ZombieType.Snorkel && frameIndex == 87)
                            {
                                var parts = z.GetComponent<ZombieBreakParts>().Emitted;
                                Require(!z.IsAlive && parts.Contains("goggles") && parts.Contains("snorkel"), "Snorkel final gear");
                                continue;
                            }
                            z.SetSymbol(game.symbolDatabase.GetById(frameIndex==40 ? "wave" : "V"));
                        }
                    }
                    yield return null;
                    foreach (var z in units)
                    {
                        if (frameIndex >= 87 && z == units[Array.IndexOf(names, ZombieType.Snorkel)]) continue;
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
                            var belt = rig.Part("belt");
                            Require(belt && belt.transform.parent == rig.Part("zombie_gargantua_body2").transform &&
                                belt.sortingOrder < rig.Part("zombie_gargantuar_outerarm_upper").sortingOrder &&
                                belt.enabled == (frameIndex < 40), "Gargantuar belt pose or threshold");
                            var style = z.Data.motionRig.headArt.faceStyle;
                            Require(style && root.Find("Face").GetComponent<SpriteRenderer>().sprite == style.Selected.Image,
                                "Gargantuar face style");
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
            StartCheckedLevel(0);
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
