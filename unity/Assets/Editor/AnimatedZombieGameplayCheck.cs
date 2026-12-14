using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Input;
using PlantTouchZombie.Network;

namespace PlantTouchZombie.EditorTools
{
    [InitializeOnLoad]
    public static partial class AnimatedZombieGameplayCheck
    {
        const string Key = "PTZ.AnimationCheck";
        static IEnumerator steps;
        static string error = "";
        static int frame;
        static GameManager game;

        static void StartCheckedLevel(int index)
        {
            game.StartLevel(index);
            var guide = UnityEngine.Object.FindAnyObjectByType<UI.FirstLevelGuide>();
            if (!guide) return;
            var next = guide.transform.Find("Next").GetComponent<UnityEngine.UI.Button>();
            int pages = index == 0 ? 3 : 1;
            for (int page = 0; page < pages; page++)
            {
                Require(!game.IsPlaying && next.isActiveAndEnabled, "Gameplay started before guide confirmation");
                next.onClick.Invoke();
            }
            Require(game.IsPlaying && !guide.isActiveAndEnabled, "Guide did not start gameplay");
        }
        static string Output => Environment.GetEnvironmentVariable("PTZ_ANIMATION_OUTPUT")
            ?? Path.GetFullPath("../.utmp/animation-gameplay");
        static AnimatedZombieGameplayCheck()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key, false)) {
                    SessionState.SetBool(Key, false);
                    if (Application.isBatchMode) EditorApplication.Exit(string.IsNullOrEmpty(error) ? 0 : 1);
                }
            };
        }
        // The catapult arm lives under the plant visual, so search the whole hierarchy.
        static Transform FindLoadedCabbage(Transform plant)
        {
            foreach (var part in plant.GetComponentsInChildren<SpriteRenderer>(true))
                if (part.name == "Loaded cabbage") return part.transform;
            return null;
        }

        [MenuItem("PlantTouchZombie/Check Animated Zombie Gameplay")]
        public static void Run()
        {
            if (Application.isBatchMode) CreateDropSample();
            EditorSceneManager.OpenScene("Assets/Scenes/Gameplay.unity");
            foreach (var a in UnityEngine.Object.FindObjectsByType<ApiClient>(FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(a.gameObject);
            foreach (var a in UnityEngine.Object.FindObjectsByType<SentisSymbolRecognizer>(FindObjectsSortMode.None)) a.enabled = false;
            foreach (var a in UnityEngine.Object.FindObjectsByType<TouchDrawCanvas>(FindObjectsSortMode.None)) a.enabled = false;
            Camera.main.GetComponent<CameraFitter2D>().introHoldSeconds = 0;
            Camera.main.GetComponent<CameraFitter2D>().introPanSeconds = 0;
            Directory.CreateDirectory(Output);
            SessionState.SetBool(Key, true);
            SessionState.SetString(Key + "Start", DateTime.UtcNow.ToString("O"));
            EditorApplication.isPlaying = true;
        }
        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
            if (Application.isBatchMode && EditorApplication.isPaused) EditorApplication.isPaused = false;
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            try {
                if (DateTime.UtcNow - DateTime.Parse(SessionState.GetString(Key + "Start", "")).ToUniversalTime() > TimeSpan.FromMinutes(4))
                    throw new Exception("Animation check timed out");
                if (steps == null) steps = Check();
                if (steps.MoveNext()) return;
            } catch (Exception e) { error = e.ToString(); Debug.LogError(error); }
            File.WriteAllText(Path.Combine(Output, "result.json"),
                JsonUtility.ToJson(new Result { passed = error == "", error = error }, true));
            EditorApplication.isPlaying = false;
        }
        [Serializable] class Result { public bool passed; public string error; public string scope = "Classic A/B/Olive, 170 collar anchors, split bucket, layered heads, gear and passenger transitions, 18 x 2 direct sequences, special hits, 6 supplied rigs, 47 clip bindings, damage threshold checks at 1/2 HP, 30 stage wave rosters, 17 rigs with symbol and hit checks, Basic in real Gameplay, 5 lanes, 15 symbols, walk, slow, attack, head snapshots, death. Android not tested."; }
        static void Require(bool ok, string message) { if (!ok) throw new Exception(message); }
        static IEnumerator CheckRepeater(MethodInfo spawn)
        {
            StartCheckedLevel(15);
            game.StopAllCoroutines();
            game.waveSpawner.StartLevel(game.levels[15], game.laneLayout, game.impZombieData,
                _ => game.symbolDatabase.GetById("circle"));
            game.waveSpawner.StopSpawning();
            yield return null;
            var plant = UnityEngine.Object.FindObjectsByType<PlantController>()
                .Single(p => p.Data.plantType == PlantType.Repeater);
            var hit = typeof(GameManager).GetMethod("HandleProjectileImpact", PrivateInstance);
            var cone = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Conehead.asset");
            var z = (ZombieController)spawn.Invoke(game.waveSpawner,
                new object[]{cone,1,new Vector3(.15f,game.laneLayout.GetLaneY(1),0)});
            z.enabled = false;
            var targets = new System.Collections.Generic.List<ZombieController>{z};
            int fps = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 40;
                var body = plant.MainRenderer;
                yield return null;
                Require(body.sprite.name.StartsWith("Pea_"), "Repeater idle art");
                Capture("repeater-idle.png");
                int impacts = 0;
                void Impact(Projectile p, ZombieController target, PlantData data)
                {
                    Require(p.Damage == 1 && target == z && p.TraceCastId == 123, "Repeater target or damage");
                    hit.Invoke(game,new object[]{p,target,data});
                    impacts++;
                    Require(z.CurrentHp == 3-impacts && z.PendingIncomingDamage == 2-impacts, "Repeater damage timing");
                }
                z.AddPendingDamage(plant.Data.damage);
                plant.FireAtTargets(targets, Impact, 123);
                for (int i=0;i<32;i++)
                {
                    yield return null;
                    if (i==2) Require(UnityEngine.Object.FindObjectsByType<Projectile>().Count(p=>p.TraceCastId==123)==1,"First pea");
                    if (i==8)
                    {
                        Require(UnityEngine.Object.FindObjectsByType<Projectile>().Count(p=>p.TraceCastId==123)==2 &&
                            z.CurrentHp==3 && z.PendingIncomingDamage==2, "Second pea before impact");
                        Capture("repeater-burst.png");
                    }
                }
                Require(impacts==2 && plant.Data.damage==2, "Incomplete repeater burst");
                z.AddPendingDamage(2);
                plant.FireAtTargets(targets, (p,t,d)=>hit.Invoke(game,new object[]{p,t,d}),124);
                plant.Daze(.3f);
                for (int i=0;i<9;i++) yield return null;
                Require(z.PendingIncomingDamage==1, "Interrupted burst retained its second pea");
                for (int i=0;i<12;i++) yield return null;
                Require(!z.IsAlive && z.PendingIncomingDamage==0, "Interrupted burst lost first pea");
            }
            finally { Time.captureFramerate = fps; }
            game.waveSpawner.ClearAllZombies();
            yield return null;
        }

        static IEnumerator CheckFireSplash(MethodInfo spawn)
        {
            var fire = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/FirePeashooter.asset");
            var cone = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Conehead.asset");
            var door = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/ScreenDoor.asset");
            var impact = typeof(GameManager).GetMethod("HandleProjectileImpact", BindingFlags.Instance | BindingFlags.NonPublic);
            StartCheckedLevel(14);
            game.StopAllCoroutines();
            game.waveSpawner.StartLevel(game.levels[14],game.laneLayout,game.impZombieData,
                _ => game.symbolDatabase.GetById("circle"));
            game.waveSpawner.StopSpawning();
            ZombieController Target(ZombieData data, float col, int lane)
            {
                var pos = new Vector3(col * game.laneLayout.columnWidth,game.laneLayout.GetLaneY(lane),0);
                var z = (ZombieController)spawn.Invoke(game.waveSpawner,new object[]{data,lane,pos});
                z.enabled = false;
                return z;
            }
            yield return null;
            var cabbage = UnityEngine.Object.FindObjectsByType<PlantController>()
                .Single(p => p.Data.plantType == PlantType.CabbagePult);
            var raft = game.PoolLilyPads.Single(p => p.name == "PoolLilyPad_Lane3").transform;
            var victim = Target(cone,1,2);
            var loaded = FindLoadedCabbage(cabbage.transform);
            Require(loaded && loaded.GetComponent<SpriteRenderer>().enabled,"Missing loaded cabbage");
            int fps = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 30;
                Directory.CreateDirectory(Path.Combine(Output,"cabbage"));
                int impacts = 0;
                cabbage.FireAtTargets(new System.Collections.Generic.List<ZombieController>{victim},
                    (p,z,d) => { impacts++; impact.Invoke(game,new object[]{p,z,d}); });
                for (int i=0;i<36;i++)
                {
                    float expectedRaftY = game.laneLayout.GetHeroY(3, true) - 0.02f;
                    Require(raft && raft.gameObject.activeInHierarchy && Mathf.Abs(raft.position.y - expectedRaftY) < .08f,
                        "Lower lily pad left the water during throw");
                    Capture($"cabbage/{i:D3}.png");
                    if (i == 3) Require(loaded.parent && victim.CurrentHp==3,"Cabbage left early");
                    if (i == 10) Require(!loaded.parent && loaded.GetComponent<Projectile>() && victim.CurrentHp==3,"Basket release");
                    if (i == 21) Require(FindLoadedCabbage(cabbage.transform) && victim.CurrentHp==3,"Reload / early hit");
                    yield return null;
                }
                Require(impacts==1 && victim.CurrentHp==2,"Cabbage impact");
                var second = Target(cone,2,2);
                for (int n=0; n<2; n++)
                {
                    second.AddPendingDamage(1);
                    cabbage.FireAtTargets(new System.Collections.Generic.List<ZombieController>{second},
                        (p,z,d) => { impacts++; impact.Invoke(game,new object[]{p,z,d}); });
                }
                for (int i=0; i<60; i++) yield return null;
                Require(impacts==3 && second.CurrentHp==1 && second.PendingIncomingDamage==0,"Queued cabbage throws");
            }
            finally { Time.captureFramerate = fps; }
            game.waveSpawner.ClearAllZombies();
            yield return null;
            foreach (var c in new[] {
                (dx:0f, lane:4, hit:false), (1.51f,0,false), (1.5f,0,true),
                (1f,1,true), (1.2f,1,false), (0f,2,false)
            })
            {
                var primary = Target(cone,0,0);
                var other = Target(cone,c.Item1,c.Item2);
                var farther = c.Item3 ? Target(cone,-1.5f,0) : null;
                var shield = c.Item2 == 4 ? Target(door,.6f,0) : null;
                int shieldHp = shield ? shield.CurrentHp : 0;
                var pea = new GameObject("FireCheck").AddComponent<Projectile>();
                pea.transform.position = primary.HitPoint + Vector3.left * 3;
                pea.Launch(fire, primary, (p,z,d) => impact.Invoke(game,new object[]{p,z,d}));
                Require(primary.CurrentHp == 3 && other.CurrentHp == 3,"Early fire damage");
                float deadline = Time.time + 2;
                while (primary.CurrentHp == 3 && Time.time < deadline) yield return null;
                Require(primary.CurrentHp == 1 && other.CurrentHp == (c.Item3 ? 2 : 3) &&
                    (!farther || farther.CurrentHp == 3) && (!shield || shield.CurrentHp == shieldHp),
                    "Fire radius / nearest target " + c);
                if (c.Item2 == 1 && c.Item3)
                {
                    float flash = Time.time + .06f;
                    while (Time.time < flash) yield return null;
                    Capture("fire-blast.png");
                }
                game.waveSpawner.ClearAllZombies();
                yield return null;
            }
        }

        static IEnumerator CheckSnorkel(ZombieData data,MethodInfo spawn)
        {
            game.StartLevel(13);
            game.StopAllCoroutines();
            var pick = (Func<ZombieController,SymbolEntry>)Delegate.CreateDelegate(
                typeof(Func<ZombieController,SymbolEntry>),game,typeof(GameManager).GetMethod("PickSymbolForZombie",PrivateInstance));
            game.waveSpawner.StartLevel(game.levels[13],game.laneLayout,game.impZombieData,pick);
            game.waveSpawner.StopSpawning();
            var layout=game.laneLayout;
            var z=(ZombieController)spawn.Invoke(game.waveSpawner,new object[]{data,2,new Vector3(layout.poolRightX+.41f,layout.GetLaneY(2),0)});
            var rig=z.GetComponent<RigZombieView>();
            Require(rig.Playing=="walk" && !z.IsSubmerged && Mathf.Approximately(z.EffectiveSpeedMultiplier,.4f),"Snorkel on bank");
            var last=z.CurrentSymbol.id;
            var rows=new System.Collections.Generic.List<string>{"frame,x,phase,symbol"};
            int fps=Time.captureFramerate, breaths=0;
            try
            {
                Time.captureFramerate=20;
                Directory.CreateDirectory(Path.Combine(Output,"snorkel"));
                yield return null;
                float previous=z.transform.position.x;
                bool under=false;
                int previousTransition=-1;
                for(int i=0;i<288;i++)
                {
                    yield return null;
                    Require(z.transform.position.x<previous,"Snorkel stopped "+i);
                    previous=z.transform.position.x;
                    Require(rig.Sign.enabled==!z.IsSubmerged && z.IsTargetable==!z.IsSubmerged,"Snorkel visibility "+i);
                    Require(z.transform.Find("Ground shadow").GetComponent<SpriteRenderer>().enabled == !z.IsSubmerged,"Snorkel shadow "+i);
                    if (i==0 || under!=z.IsSubmerged)
                    {
                        var phase = !z.IsInPool ? "walk" : z.IsSubmerged ? "dive" : "surface";
                        rows.Add(FormattableString.Invariant($"{i},{previous:F3},{phase},{(z.IsSubmerged?"-":z.CurrentSymbol.id)}"));
                        if (previousTransition>=0)
                            Require(i-previousTransition==60,"Snorkel phase duration "+i);
                        if (i>0) previousTransition=i;
                        if (under)
                        {
                            Require(z.CurrentSymbol.id!=last && rig.CurrentId==z.CurrentSymbol.id,"Repeat breath");
                            last=z.CurrentSymbol.id;
                            breaths++;
                        }
                        under=z.IsSubmerged;
                    }
                    if (z.IsSubmerged)
                    {
                        var visible = rig.transform.GetComponentsInChildren<SpriteRenderer>()
                            .Where(r=>r.enabled && r.sprite!=null).ToArray();
                        Require(visible.Length==1 && visible[0].name=="Snorkel and ripples","Visible submerged parts");
                    }
                    Capture($"snorkel/{i:D3}.jpg");
                }
                File.WriteAllLines(Path.Combine(Output,"snorkel.csv"),rows);
                Require(breaths==2 && z.CurrentHp==2,"Snorkel cycles");
                z.StepSpecialTimersForTest(z.BreathTimeLeft+SubmergeCycle.SnorkelSurfaceSeconds-.1f);
                Require(z.IsTargetable,"Missing final shot window");
                var cabbage = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/CabbagePult.asset");
                var impact = typeof(GameManager).GetMethod("HandleProjectileImpact",PrivateInstance);
                var shot = new GameObject("Late cabbage").AddComponent<Projectile>();
                z.AddPendingDamage(cabbage.damage);
                shot.Launch(cabbage,z,(p,target,d)=>impact.Invoke(game,new object[]{p,target,d}));
                z.StepSpecialTimersForTest(.2f);
                shot.Step(1);
                Require(z.IsSubmerged && z.CurrentHp==2 && z.PendingIncomingDamage==0,"Hit after diving");
                z.StepSpecialTimersForTest(z.BreathTimeLeft + .1f);
                z.TakeDamage(1, _ => game.symbolDatabase.GetById("circle"));
                Require(z.IsAlive && z.CurrentHp==1, "Snorkel first hit");
                z.TakeDamage(1, null);
                Require(!z.IsAlive, "Snorkel second hit");
            }
            finally { Time.captureFramerate=fps; }
            game.waveSpawner.ClearAllZombies();
            yield return null;
        }

        static IEnumerator Check()
        {
            yield return null;
            game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            game.StopAllCoroutines(); StartCheckedLevel(0); game.StopAllCoroutines();
            game.waveSpawner.StartLevel(game.levels[0], game.laneLayout, game.impZombieData,
                _ => game.symbolDatabase.GetById("circle"));
            game.waveSpawner.StopSpawning(); game.waveSpawner.ClearAllZombies();
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            var spawn = typeof(WaveSpawner).GetMethod("SpawnZombie", BindingFlags.NonPublic | BindingFlags.Instance);
            Require(game.levels.Count == 30, "Expected 30 stages");
            var moving = CheckMovingPlantBites(spawn, basic);
            while (moving.MoveNext()) yield return moving.Current;
            var spores = CheckShroomSpores(spawn);
            while (spores.MoveNext()) yield return spores.Current;
            var ranged = CheckGargantuarThrow(spawn);
            while (ranged.MoveNext()) yield return ranged.Current;
            var defeat = CheckHouseEntry(spawn,basic);
            while (defeat.MoveNext()) yield return defeat.Current;
            var fireCheck = CheckFireSplash(spawn);
            while (fireCheck.MoveNext()) yield return fireCheck.Current;
            var repeaterCheck = CheckRepeater(spawn);
            while (repeaterCheck.MoveNext()) yield return repeaterCheck.Current;
            var types = new System.Collections.Generic.HashSet<ZombieData>();
            var duckChecks = new System.Collections.Generic.List<string>{"level,lane,spawn,arm_layers,remaining_hp"};
            for (int levelIdx = 0; levelIdx < game.levels.Count; levelIdx++)
            {
                var level = game.levels[levelIdx];
                if (level == null)
                {
                    int map = (levelIdx / 6) + 1;
                    int stage = (levelIdx % 6) + 1;
                    level = AssetDatabase.LoadAssetAtPath<LevelData>($"Assets/Data/Levels/Map{map}/M{map}S{stage}.asset");
                }
                Require(level != null, $"Missing LevelData for index {levelIdx}");
                game.waveSpawner.StartLevel(level, game.laneLayout, game.impZombieData, _ => game.symbolDatabase.GetById("wave"));
                game.waveSpawner.StopSpawning();
                foreach (var data in level.waves.SelectMany(w => w.entries).Select(e => e.zombie).Distinct())
                {
                    types.Add(data);
                    int lane = WaveSpawner.GetValidLanesForTerrain(level.laneTerrain, data.movementTerrain, level.activeLanes)[0];
                    var z = (ZombieController)spawn.Invoke(game.waveSpawner,new object[]{data,lane,new Vector3(1,game.laneLayout.GetLaneY(lane),0)});
                    Require(data == basic ? z.GetComponent<AnimatedZombieView>() != null : z.GetComponent<RigZombieView>() != null, "No animation " + data.name);
                    if (data.zombieType == ZombieType.Snorkel)
                    {
                        z.enabled = false;
                        Require(z.IsSubmerged && !z.IsTargetable && !z.IsSymbolVisible,"Pool spawn "+level.name);
                        z.StepSpecialTimersForTest(2.99f);
                        Require(z.IsSubmerged,"Early breath "+level.name);
                        z.StepSpecialTimersForTest(.02f);
                        Require(!z.IsSubmerged && z.IsTargetable && z.IsSymbolVisible,"Missing breath "+level.name);
                        z.StepSpecialTimersForTest(SubmergeCycle.SnorkelSurfaceSeconds - .02f);
                        Require(!z.IsSubmerged,"Short breath "+level.name);
                        z.StepSpecialTimersForTest(.02f);
                        Require(z.IsSubmerged,"Late dive "+level.name);
                        z.transform.position = new Vector3(-4.6f,z.transform.position.y,0);
                        z.StepSpecialTimersForTest(0);
                        Require(!z.IsSubmerged && !z.IsTargetable && !z.IsSymbolVisible,"Left bank past defense "+level.name);
                    }
                    if (data.zombieType == ZombieType.DuckyTube)
                    {
                        var extra = game.waveSpawner.SpawnExtraZombie(data,lane,z.transform.position);
                        foreach (var unit in new[]{z,extra})
                        {
                            unit.enabled = false;
                            unit.TakeDamage(1,null);
                            var arm = UnityEngine.Object.FindObjectsByType<ZombieFragment>()
                                .First(f=>f.Effect=="front_arm" && f.gameObject.activeInHierarchy);
                            Require(unit.IsInPool && unit.CurrentHp==1 && arm.LayerCount==3 &&
                                !unit.GetComponent<RigZombieView>().Part("zombie_outerarm_upper").enabled,
                                "Duck damage in "+level.name);
                            duckChecks.Add($"{level.name},{lane},{(unit==z?"wave":"extra")},{arm.LayerCount},{unit.CurrentHp}");
                        }
                    }
                }
                game.waveSpawner.ClearAllZombies();
                yield return null;
            }
            types.Add(game.impZombieData);
            File.WriteAllLines(Path.Combine(Output,"duck-checks.csv"),duckChecks);
            Require(types.Count == 18, "Types " + types.Count);
            var snorkelCheck = CheckSnorkel(types.Single(d=>d.zombieType==ZombieType.Snorkel),spawn);
            while (snorkelCheck.MoveNext()) yield return snorkelCheck.Current;
            var duck = types.Single(d => d.zombieType == ZombieType.DuckyTube);
            foreach (int index in new[] { 12, 18 })
            {
                StartCheckedLevel(index);
                game.StopAllCoroutines();
                game.waveSpawner.StartLevel(game.levels[index], game.laneLayout, game.impZombieData,
                    _ => game.symbolDatabase.GetById("wave"));
                game.waveSpawner.StopSpawning();
                var move = typeof(GameManager).GetMethod("ExecuteLaneMoveCommand",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                foreach (int row in new[] { 2, 3, 4 })
                {
                    move.Invoke(game, new object[] { row });
                    yield return null;
                    var hero = UnityEngine.Object.FindObjectsByType<PlantController>().Single(p => p.CurrentLane == row);
                    while (hero.IsSliding) yield return null;
                    Require(game.PoolLilyPads.Count == 2 && !hero.transform.Find("WaterRaft"), "Fixed pads only");
                    var pad = game.PoolLilyPads.SingleOrDefault(p => p.name == $"PoolLilyPad_Lane{row}");
                    if (row == 4)
                        Require((!pad || !pad.gameObject.activeInHierarchy) &&
                            Mathf.Abs(hero.transform.position.y - game.laneLayout.GetLaneY(row)) < .01f, "Return to grass");
                    else
                    {
                        float expectedPadY = game.laneLayout.GetHeroY(row, true) - 0.02f;
                        Require(pad && pad.activeInHierarchy && Mathf.Abs(hero.transform.position.y - pad.transform.position.y) < .05f &&
                            Mathf.Abs(pad.transform.position.x - hero.transform.position.x - LaneLayout.LilyPadOffsetX) <= .05f &&
                            Mathf.Abs(pad.transform.position.y - expectedPadY) < .06f &&
                            pad.transform.position.y > LaneLayout.PoolWaterWorldMinY &&
                            pad.transform.position.y < LaneLayout.PoolWaterWorldMaxY, "Pool placement " + index + "/" + row);
                        Capture($"lily-{index}-{row}.png");
                    }
                }
                RigZombieView At(float x, int lane)
                {
                    var z = (ZombieController)spawn.Invoke(game.waveSpawner,
                        new object[]{duck,lane,new Vector3(x,game.laneLayout.GetLaneY(lane),0)});
                    z.enabled = false;
                    var view = z.GetComponent<RigZombieView>();
                    view.SetWalking(true);
                    return view;
                }
                foreach (var swimmerData in new[]{duck,types.Single(d=>d.zombieType==ZombieType.Snorkel)})
                {
                    var pad = game.PoolLilyPads.Single(p=>p.name=="PoolLilyPad_Lane2");
                    float rim = pad.GetComponent<SpriteRenderer>().bounds.max.x;
                    var z = (ZombieController)spawn.Invoke(game.waveSpawner,new object[]{swimmerData,2,
                        new Vector3(rim+.35f,game.laneLayout.GetLaneY(2),0)});
                    z.enabled = false;
                    var padView = z.GetComponent<RigZombieView>();
                    padView.SetWalking(true);
                    yield return null;
                    Require(z.IsInPool && padView.Playing=="swim","Expected approach by water");
                    z.transform.position += Vector3.left*.22f;
                    z.StepSpecialTimersForTest(.01f);
                    yield return null;
                    Require(!z.IsSubmerged && z.IsInPool,"Surface beside pad");
                    z.transform.position += Vector3.left*.36f;
                    z.StepSpecialTimersForTest(.01f);
                    yield return null;
                    Require(!z.IsInPool && padView.Playing=="walk" && z.IsTargetable,"Stand on pad");
                    float settlePad = Time.time + .4f;
                    while (Time.time < settlePad) yield return null;
                    Require(pad.transform.position.y < game.laneLayout.GetHeroY(2,true)-.045f,"Pad did not lower");
                    z.transform.position = new Vector3(game.laneLayout.poolLeftX-.1f,z.transform.position.y);
                    yield return null;
                    Require(!z.IsInPool && padView.Playing=="walk","Return to bank");
                    game.waveSpawner.ClearAllZombies();
                    yield return null;
                }
                var bank = At(3.35f,2);
                Require(!UnityEngine.Object.FindObjectsByType<WaterSplashEffect>().Any(
                    fx => fx.transform.position.x > game.laneLayout.poolRightX), "Splash on shore");
                var pool = At(1.55f,3);
                yield return null;
                Require(bank.Playing == "walk" && pool.Playing == "swim","Duck spawn");
                float settled = Time.time + .85f;
                while (Time.time < settled) yield return null;
                Capture("duck-" + index + ".png");
                foreach (var duckView in new[] {bank, pool})
                {
                    var face = duckView.transform.Find("Animated layers/Face").GetComponent<SpriteRenderer>();
                    Require(face.sprite.name == "DuckyTube" && face.sprite.texture.width == 512, "Duck head");
                    var z = duckView.GetComponent<ZombieController>();
                    z.SetSymbol(game.symbolDatabase.GetById("circle"));
                    typeof(ZombieController).GetProperty("IsEating").SetValue(z,true);
                }
                float bite = Time.time + .28f;
                while (Time.time < bite) yield return null;
                Require(bank.Playing == "eat" && pool.Playing == "water_eat","Duck bite");
                Capture("duck-bite-" + index + ".png");
                foreach (var duckView in new[] {bank, pool})
                    typeof(ZombieController).GetProperty("IsEating").SetValue(duckView.GetComponent<ZombieController>(),false);
                bank.transform.position += Vector3.left * 1.6f;
                pool.transform.position = new Vector3(-4.55f,pool.transform.position.y,0);
                yield return null;
                Require(bank.Playing == "swim" && pool.Playing == "walk","Duck crossed banks");
                Require(UnityEngine.Object.FindObjectsByType<WaterSplashEffect>().Any(
                    fx => Vector3.Distance(fx.transform.position,bank.transform.position) < .65f), "No entry splash");
                var grass = At(1,0);
                Require(grass.Playing == "walk","Dry lane");
                var crossing = At(3.4f,2);
                crossing.GetComponent<ZombieController>().TakeDamage(1,null);
                crossing.transform.position += Vector3.left*2;
                yield return null;
                Require(crossing.Playing=="swim" && !crossing.Part("zombie_outerarm_hand").enabled &&
                    !crossing.Part("patch").enabled,"Duck recovered lost parts on entry");
                bank.PlayDeath();
                pool.PlayDeath();
                Require(bank.Playing == "waterdeath" && pool.Playing == "death2","Duck death");
                game.waveSpawner.ClearAllZombies();
                yield return null;
                var shore = At(3.27f,2);
                var swimmer = At(1.3f,3);
                var pair = new[]{shore,swimmer};
                var actors = pair.Select(v => v.GetComponent<ZombieController>()).ToArray();
                int fps = Time.captureFramerate;
                try
                {
                    Time.captureFramerate = 24;
                    Directory.CreateDirectory(Path.Combine(Output,"duck-damage"));
                    for (int frameNo=0;frameNo<90;frameNo++)
                    {
                        if (frameNo==9 || frameNo==44)
                        {
                            foreach (var z in actors)
                                z.TakeDamage(1,_=>game.symbolDatabase.GetById("circle"));
                        }
                        if (frameNo==26)
                            foreach (var z in actors) typeof(ZombieController).GetProperty("IsEating").SetValue(z,true);
                        yield return null;
                        if (frameNo>=9)
                            foreach (var v in pair)
                                foreach (var part in new[]{"zombie_outerarm_upper","zombie_outerarm_lower","zombie_outerarm_hand"})
                                    Require(!v.Part(part).enabled,"Duck arm returned "+part);
                        if (frameNo==28)
                        {
                            foreach (var v in pair)
                                Require(v.Part("zombie_duckytube").enabled && !v.Part("patch").enabled &&
                                    v.transform.Find("Animated layers/Puncture").GetComponent<SpriteRenderer>().enabled,"Damaged duck ring");
                            Require(actors.All(z=>z.CurrentHp==1),"Duck HP");
                        }
                        if (frameNo==45)
                        {
                            var fragments = UnityEngine.Object.FindObjectsByType<ZombieFragment>();
                            Require(fragments.Count(f=>f.Effect=="deflated_ring" && f.ProfileName=="heavy")==1 &&
                                fragments.Count(f=>f.Effect=="deflated_ring" && f.ProfileName=="sink")==1 &&
                                fragments.Count(f=>f.Effect=="bubbles")==1,"Duck water/land effects");
                            Require(shore.Playing=="death2" && swimmer.Playing=="waterdeath","Duck actual death");
                        }
                        if (index==12) Capture($"duck-damage/{frameNo:D3}.png");
                        else if (frameNo==30 || frameNo==54) Capture($"duck-night-{frameNo}.png");
                    }
                }
                finally { Time.captureFramerate = fps; }
                game.waveSpawner.ClearAllZombies();
                yield return null;
                var edge = At(game.laneLayout.poolRightX + .214f, 3);
                Require(edge.Playing == "walk", "Duck must walk until its feet reach the water");
                foreach (var v in new[]{At(3.35f,2),At(1.55f,3),edge})
                {
                    var z=v.GetComponent<ZombieController>();
                    z.TakeDamage(2,null);
                    z.TakeDamage(1,null);
                    bool sinks = v == edge || z.IsInPool;
                    Require((v.GetComponentInChildren<SpriteMask>() != null) == sinks, "Duck death waterline");
                    Require(!z.IsAlive && z.GetComponent<ZombieBreakParts>().Emitted.SequenceEqual(
                        new[]{"front_arm","patch","deflated_ring"}),"Duck one-shot");
                }
                float splashAt = Time.time + .46f;
                while (Time.time < splashAt) yield return null;
                Require(edge.Body.transform.position.x < game.laneLayout.poolRightX &&
                    !edge.transform.Find("Ground shadow").GetComponent<SpriteRenderer>().enabled,
                    "Fatal hit beside the pool must carry the duck into the water");
                game.waveSpawner.ClearAllZombies();
                yield return null;
            }
            StartCheckedLevel(0); game.StopAllCoroutines();
            game.waveSpawner.StartLevel(game.levels[0], game.laneLayout, game.impZombieData, _ => game.symbolDatabase.GetById("wave"));
            game.waveSpawner.StopSpawning();
            var roster = types.Where(d => d != basic).OrderBy(d => d.zombieType).ToArray();
            for (int i=0; i<roster.Length; i+=4)
            {
                var group = new System.Collections.Generic.List<RigZombieView>();
                foreach (var data in roster.Skip(i).Take(4))
                {
                    Require(data.motionRig.parts.All(s => s != null), "Missing parts " + data.name);
                    var z = (ZombieController)spawn.Invoke(game.waveSpawner,new object[]{data,2,new Vector3(-3+group.Count*2.3f,game.laneLayout.GetLaneY(2),0)});
                    z.enabled = false;
                    var rig = z.GetComponent<RigZombieView>();
                    group.Add(rig);
                    rig.SetWalking(true);
                    foreach (var id in new[] {"dash","I","circle","wave","V","L","heart","triangle","N","lightning","M","square","E","star","hexagon"})
                    {
                        z.SetSymbol(game.symbolDatabase.GetById(id));
                        Require(rig.Sign.sprite && rig.CurrentId == id && rig.Sign.sprite == data.motionRig.symbolSprites[BakedZombieVisuals.SymbolIndex(id)],"Sign " + data.name + id);
                    }
                    z.SetSymbol(game.symbolDatabase.GetById("wave"));
                    if (data.zombieType == ZombieType.Bungee) z.StartBungeeDrop(.25f);
                }
                yield return null;
                Capture("rig-" + i + "-a.png");
                float end = Time.time + .35f;
                while (Time.time < end) yield return null;
                Capture("rig-" + i + "-b.png");
                Capture("wide-" + i + ".png");
                Capture("small-" + i + ".png");
                foreach (var rig in group)
                {
                    Require(rig.Sign.enabled && Quaternion.Angle(rig.Sign.transform.rotation, Quaternion.identity)<.1f,"Tilted or missing " + rig.name);
                    var z = rig.GetComponent<ZombieController>();
                    var shadow = z.transform.Find("Ground shadow").GetComponent<SpriteRenderer>();
                    float expectedShadowY = z.Data != null && z.Data.zombieType == ZombieType.BossShark
                        ? z.transform.position.y : game.laneLayout.GetLaneY(2);
                    Require(shadow.enabled && shadow.sprite && shadow.color.a > .1f &&
                        Mathf.Abs(shadow.transform.position.y - expectedShadowY) < .08f, "Ground shadow " + z.name);
                    z.SetExternalSymbolHidden(true);
                    Require(!rig.Sign.enabled,"Fog " + rig.name);
                    z.SetExternalSymbolHidden(false);
                    if (z.IsBungeeDropping) z.StepSpecialTimersForTest(.6f);
                    var previousHeads = UnityEngine.Object.FindObjectsByType<FallingZombieHead>().Length;
                    z.TakeDamage(0,null);
                    Require(UnityEngine.Object.FindObjectsByType<FallingZombieHead>().Length == previousHeads,"Zero hit " + rig.name);
                    z.TakeDamage(1,_ => game.symbolDatabase.GetById("circle"));
                    Require(UnityEngine.Object.FindObjectsByType<FallingZombieHead>().Length == previousHeads+1,"Missing head " + rig.name);
                    if (z.IsAlive) Require(rig.CurrentId == z.CurrentSymbol.id,"Wrong replacement sign " + rig.name);
                }
                end = Time.time + .62f;
                while(Time.time < end) yield return null;
                Capture("rig-" + i + "-hit.png");
                foreach (var rig in group)
                {
                    var z = rig.GetComponent<ZombieController>();
                    if (z.Data.zombieType == ZombieType.Snorkel || z.Data.zombieType == ZombieType.BossShark)
                    {
                        if (z.Data.zombieType == ZombieType.Snorkel)
                        {
                            z.transform.position = new Vector3(1,z.transform.position.y,0);
                            z.SetLaneTerrain(LaneTerrain.Water,game.laneLayout);
                        }
                        else
                        {
                            z.SetLaneTerrain(LaneTerrain.Water, game.laneLayout);
                            z.StepSpecialTimersForTest(6.1f);
                        }
                        yield return null;
                        Require(z.IsSubmerged && !rig.Sign.enabled, "Dive " + rig.name);
                        int hp = z.CurrentHp;
                        z.TakeDamage(1,null);
                        Require(z.CurrentHp == hp, "Damage while submerged");
                        Require(!rig.transform.Find("Animated layers/Face").GetComponent<SpriteRenderer>().enabled, "Floating face while diving");
                        Capture("rig-" + i + "-dive.png");
                        z.StepSpecialTimersForTest(3.1f);
                        yield return null;
                        Require(!z.IsSubmerged && rig.Sign.enabled,"Resurface " + rig.name);
                    }
                    if (z.Data.zombieType == ZombieType.Balloon)
                    {
                        Require(rig.Playing == "walk" && z.IsBalloonPopped && z.CurrentHp == 1, "Balloon landing");
                        Require(rig.transform.Find("Animated layers/Face").GetComponent<SpriteRenderer>().sprite.name == "Balloon",
                            "Balloon head after landing");
                        Capture("balloon-landed.png");
                    }
                    if (z.Data.zombieType == ZombieType.Newspaper) Require(rig.Playing == "walk_nopaper","Rage");
                    if (z.Data.zombieType == ZombieType.Bungee) Require(!z.IsBungeeDropping,"Landing");
                    if (z.Data.zombieType == ZombieType.Gargantuar)
                    {
                        z.TakeDamage(z.CurrentHp - 3,null);
                        yield return null;
                        Require(rig.Playing == "throw" && UnityEngine.Object.FindObjectsByType<RigZombieView>().Any(v => v.Playing == "thrown"), "Imp throw");
                        Capture("rig-throw.png");
                    }
                }
                foreach (var rig in group)
                {
                    rig.GetComponent<ZombieController>().TakeDamage(999,null);
                    Require(!rig.Sign.enabled, "Death sign " + rig.name);
                }
                end = Time.time + 1.12f;
                while(Time.time < end) yield return null;
                Capture("rig-" + i + "-ground.png");
                game.waveSpawner.ClearAllZombies();
                foreach (var rig in group) if (rig != null) UnityEngine.Object.Destroy(rig.gameObject);
                yield return null;
            }
            int authoredCount = 0, clipCount = 0;
            int oldCaptureRate = Time.captureFramerate;
            if (Application.isBatchMode) Time.captureFramerate = 15;
            Directory.CreateDirectory(Path.Combine(Output,"milestones"));
            var rows = new System.Collections.Generic.List<string>{"type,damage,hit,hp_before,hp_after,old_sign,new_sign,effects,fragments,heads"};
            foreach (var data in types)
            {
                if (data.motionRig != null && data.motionRig.Motion.authored)
                {
                    authoredCount++;
                    clipCount += data.motionRig.Motion.clips.Length;
                }
                if (data.breakParts == null || data.breakParts.Length == 0)
                {
                    Require(data.zombieType == ZombieType.Imp,"Missing break rules " + data.name);
                }
                var rules = data.breakParts ?? Array.Empty<ZombieData.BreakPart>();
                Require(rules.All(rule => rule.fragment != null && !string.IsNullOrEmpty(rule.profile)), "Missing debris " + data.name);
                foreach (int power in new[]{1,2})
                {
                    var unit = (ZombieController)spawn.Invoke(game.waveSpawner,
                        new object[]{data,2,new Vector3(1,game.laneLayout.GetLaneY(2),0)});
                    unit.enabled = false;
                    unit.SetSymbol(game.symbolDatabase.GetById("wave"));
                    int throws = 0, blasts = 0;
                    unit.OnThrowImpsTriggered += _ => throws++;
                    unit.OnBombCartExploded += _ => blasts++;
                    yield return null;
                    if (power == 1) Capture($"milestones/{data.zombieType}-00.jpg");
                    unit.TakeDamage(0,null);
                    Require(unit.GetComponent<ZombieBreakParts>() == null,"Debris on rejected hit");
                    for (int step = 0; unit.IsAlive && step < data.maxHp; step++)
                    {
                        int hp = unit.CurrentHp, count = HeadCount();
                        string sign = unit.CurrentSymbol.id;
                        var prior = unit.GetComponent<ZombieBreakParts>();
                        int fragments = prior ? prior.Emitted.Count : 0;
                        var effects = rules.Where(r => !prior || !prior.Has(r.effect)).ToArray();
                        unit.TakeDamage(power,_ => game.symbolDatabase.GetById(sign == "circle" ? "wave" : "circle"));
                        var damage = unit.GetComponent<ZombieBreakParts>();
                        if (data.zombieType == ZombieType.Gargantuar)
                            Require(throws == (unit.CurrentHp < 8 ? 1 : 0),"Imp throw boundary");
                        if (data.zombieType == ZombieType.BossShroomGargantuar)
                        {
                            bool released = unit.CurrentHp < 5;
                            Require(throws == (released ? 1 : 0) && data.throwImpCount == 1, "Mushroom Imp release");
                            var carrier = unit.GetComponent<RigZombieView>();
                            if (released)
                                Require(!carrier.Part("passenger_body").enabled && !carrier.Part("passenger_head").enabled,
                                    "Mushroom Imp still on back");
                        }
                        if (data.zombieType == ZombieType.ScreenDoor && unit.CurrentHp==2)
                            Require(unit.GetComponent<RigZombieView>().StateName=="damage2","Door skipped state");
                        if (data.zombieType == ZombieType.BossZomboss)
                            Require(unit.BossPhase==(unit.CurrentHp<=13 ? 2 : 1) &&
                                (unit.CurrentHp>6 || unit.GetComponent<RigZombieView>().StateName=="damage2"),"Phase or damaged skin");
                        int hitHeads = HeadCount()-count;
                        string next = unit.IsAlive ? unit.CurrentSymbol.id : "-";
                        string triggered = string.Join("+",effects.Where(r => damage && damage.Has(r.effect)).Select(r=>r.effect));
                        string debris = damage ? string.Join("+",damage.Emitted.Skip(fragments)) : "";
                        rows.Add($"{data.zombieType},{power},{step+1},{hp},{Math.Max(0,unit.CurrentHp)},{sign},{next},{triggered},{debris},{hitHeads}");
                        Require(hitHeads==1 && Math.Max(0,unit.CurrentHp)==Math.Max(0,hp-power), $"Hit {data.name} {step} heads={hitHeads} hp={unit.CurrentHp}");
                        if (power == 1 && (triggered.Length > 0 || !unit.IsAlive)) {
                            float settle = Time.time + .39f;
                            while (Time.time < settle) yield return null;
                            Capture($"milestones/{data.zombieType}-{step+1:D2}.jpg");
                        }
                        int expected = rules.Count(rule => rule.lost == -1 ||
                            (rule.lost == -2 ? !unit.IsAlive : rule.lost <= data.maxHp-unit.CurrentHp));
                        Require((damage ? damage.ProcessedCount : 0) == expected,"Wrong thresholds " + data.name + " HP " + unit.CurrentHp);
                        if (unit.IsAlive && data.zombieType == ZombieType.Conehead)
                            Require(!unit.GetComponent<RigZombieView>().Part("anim_cone").enabled,"Cone stayed attached");
                    }
                    Require(!unit.IsAlive,"Damage sequence incomplete " + data.name);
                    int finalHeads = HeadCount();
                    unit.TakeDamage(2,null);
                    Require(HeadCount()==finalHeads && throws == (data.canThrowImps ? 1 : 0) &&
                        blasts == (data.zombieType == ZombieType.BombCart ? 1 : 0), "Duplicate event " + data.name);
                    if (data.zombieType == ZombieType.BossZomboss) Require(unit.BossPhase==2,"Missing phase");
                    game.waveSpawner.ClearAllZombies();
                    UnityEngine.Object.Destroy(unit.gameObject);
                    yield return null;
                }
            }
            Time.captureFramerate = oldCaptureRate;
            File.WriteAllLines(Path.Combine(Output,"hits.csv"),rows);
            var classicCheck = CheckClassic(types.ToArray(),spawn);
            while (classicCheck.MoveNext()) yield return classicCheck.Current;
            var headsCheck = CheckHeads(types.ToArray(),spawn);
            while (headsCheck.MoveNext()) yield return headsCheck.Current;
            var special = CheckSpecial(types.ToArray(),spawn);
            while (special.MoveNext()) yield return special.Current;
            Require(authoredCount == 6 && clipCount == 47,"Supplement rig count");
            float clearAt = Time.time + 2.25f;
            while (Time.time < clearAt) yield return null;
            var old = UnityEngine.Object.Instantiate(basic);
            old.animatedVisualPrefab = null;
            for (int lane = 0; lane < 5; lane++)
                spawn.Invoke(game.waveSpawner, new object[] {old,lane,new Vector3(1,game.laneLayout.GetLaneY(lane),0)});
            yield return null;
            Capture("00-before.png");
            game.waveSpawner.ClearAllZombies();
            ZombieController middle = null;
            for (int lane = 0; lane < 5; lane++) {
                var z = (ZombieController)spawn.Invoke(game.waveSpawner, new object[] {basic,lane,new Vector3(1,game.laneLayout.GetLaneY(lane),0)});
                Require(z.GetComponent<AnimatedZombieView>() != null, "Spawner did not choose animated visuals");
                if (lane == 2) middle = z;
            }
            yield return null;
            var view = middle.GetComponent<AnimatedZombieView>();
            var first = view.Body.sprite; float x = middle.transform.position.x;
            float until = Time.time + .35f;
            while (Time.time < until) yield return null;
            Require(view.Body.sprite != first && middle.transform.position.x < x, "Walk must move limbs and root");
            var underfoot = middle.transform.Find("Ground shadow").GetComponent<SpriteRenderer>();
            Require(underfoot.enabled && underfoot.color.a > .5f &&
                Mathf.Abs(underfoot.transform.position.x - middle.transform.position.x) < .15f, "Basic walking shadow");
            Capture("01-walking.png");
            middle.SetSymbol(game.symbolDatabase.GetById("wave"));
            until = Time.time + 5f;
            while (Quaternion.Angle(view.Animation.HeadAnchor.rotation, Quaternion.identity) < 24f && Time.time < until)
                yield return null;
            Require(Quaternion.Angle(view.Animation.HeadAnchor.rotation, Quaternion.identity) >= 24f, "Missing tilted pose");
            Require(Quaternion.Angle(view.Animation.SymbolAnchor.rotation, Quaternion.identity) < .1f, "Wave tilted with head");
            Capture("wave-upright.png");
            float rate = view.Animation.PlaybackRate;
            middle.ApplySlow(.5f, 2);
            yield return null; yield return null;
            Require(Mathf.Abs(view.Animation.PlaybackRate / rate - .5f) < .02f, "Slow gait mismatch");
            foreach (var id in new[] {"dash","I","circle","wave","V","L","heart","triangle","N","lightning","M","square","E","star","hexagon"}) {
                middle.SetSymbol(game.symbolDatabase.GetById(id));
                yield return null;
                Require(Quaternion.Angle(view.Animation.SymbolAnchor.rotation, Quaternion.identity) < .1f, "Sign rotated: " + id);
                Require(view.CurrentId == id && view.Animation.SymbolAnchor.IsChildOf(view.Animation.HeadAnchor), "Face mapping/attachment");
            }
            var nut = new GameObject("CheckNut"); nut.transform.position = middle.transform.position + Vector3.left * .2f;
            nut.AddComponent<SupportPlant>().Init(SupportPlantKind.WallNut,2,5,20,null);
            yield return null; yield return null;
            Require(view.Animation.IsAttacking && middle.IsEating, "Eating animation not connected");
            Capture("02-eating.png");
            UnityEngine.Object.Destroy(nut);
            yield return null; yield return null;
            foreach (var other in UnityEngine.Object.FindObjectsByType<ZombieController>(FindObjectsSortMode.None))
                if (other != middle) UnityEngine.Object.DestroyImmediate(other.gameObject);
            middle.SetSymbol(game.symbolDatabase.GetById("dash"));
            int heads = view.Animation.DetachedHeadCount;
            game.OnSymbolRecognized("dash");
            until = Time.time + 6;
            while (middle.CurrentHp == 2 && Time.time < until) yield return null;
            Require(middle.CurrentHp == 1 && view.CurrentId == middle.CurrentSymbol.id && view.Animation.DetachedHeadCount == heads + 1, "Nonlethal head/symbol");
            var detached = UnityEngine.Object.FindObjectsByType<PlantTouchZombie.AnimationSample.DetachedHeadVisual>(FindObjectsSortMode.None);
            Require(detached.Length == 1 && detached[0].name.EndsWith("_0"), "Dropped head lost OLD symbol");
            Capture("03-hit.png");
            game.OnSymbolRecognized(middle.CurrentSymbol.id);
            until = Time.time + 6;
            while (middle.IsAlive && Time.time < until) yield return null;
            Require(!middle.IsAlive && view.Animation.IsDead && view.Animation.DetachedHeadCount == heads + 2, "Lethal head duplicated");
            Require(!view.Animation.HeadAnchor.gameObject.activeSelf, "Dead replacement head still visible");
            Capture("04-death.png");
            float deathStart = Time.time;
            while (Time.time < deathStart + .45f) yield return null;
            Require(view.Body.sprite.name.StartsWith("Collapse_"), "No collapse animation");
            Capture("05-kneeling.png");
            while (Time.time < deathStart + 1.1f) yield return null;
            Require(view.Body.sprite.name == "Collapse_32" && view.Body.color.a > .95f, "Body did not settle before fade");
            Capture("06-ground.png");
            while (Time.time < deathStart + 2.06f) yield return null;
            Require(view.Body.color.a < .01f, "Corpse did not fade");
            if (Environment.GetEnvironmentVariable("PTZ_RECORD_DAMAGE") == "1") {
                var demo = RecordDamage(types.ToArray(),spawn);
                while (demo.MoveNext()) yield return demo.Current;
            }
            if (Environment.GetEnvironmentVariable("PTZ_RECORD_RIGS") == "1")
            {
                var record = Record(roster,spawn,basic,old);
                while (record.MoveNext()) yield return record.Current;
            }
        }
        // Optional capture for review. Real Update/LateUpdate and controller timers run between frames.
        static IEnumerator Record(ZombieData[] roster, MethodInfo spawn, ZombieData basic, ZombieData old)
        {
            string folder = Path.Combine(Output, "frames");
            Directory.CreateDirectory(folder);
            int previous = Time.captureFramerate;
            Time.captureFramerate = 15;
            try
            {
                int number = 0;
                for (int group = -1; group < 5; group++)
                {
                    game.waveSpawner.ClearAllZombies();
                    yield return null;
                    var lineup = group < 0 ? new[]{old,basic} : roster.Skip(group*4).Take(4).ToArray();
                    var actors = new ZombieController[lineup.Length];
                    for (int i=0; i<lineup.Length; i++)
                    {
                        var data = lineup[i];
                        int lane = group < 0 ? i*2+1 : 2;
                        float x = group < 0 ? 1 : 1.1f + (i - (lineup.Length-1)*.5f)*2.12f;
                        var z = actors[i] = (ZombieController)spawn.Invoke(game.waveSpawner,
                            new object[]{data,lane,new Vector3(x,game.laneLayout.GetLaneY(lane),0)});
                        z.SetSymbol(game.symbolDatabase.GetById("wave"));
                        if (data.zombieType == ZombieType.Bungee) z.StartBungeeDrop(1.65f);
                        if (data.zombieType == ZombieType.BossShark) z.StepSpecialTimersForTest(5.2f);
                        if (data.zombieType == ZombieType.Snorkel) z.StepSpecialTimersForTest(2.2f);
                        if (z.IsBoss) z.SetSmashWindupOverride(.72f);
                    }
                    for (int j=0;j<74;j++)
                    {
                        foreach (var z in actors)
                        {
                            if (z == null || !z.IsAlive) continue;
                            if (j == 18 && !z.IsSubmerged)
                            {
                                int damage = z.Data.zombieType == ZombieType.Gargantuar ? 10 :
                                    z.Data.zombieType == ZombieType.BossZomboss ? 13 : z.IsBoss ? z.CurrentHp / 3 : 1;
                                z.TakeDamage(damage,_ => game.symbolDatabase.GetById("circle"));
                            }
                            if (j == 26 && z.IsSubmerged) z.StepSpecialTimersForTest(2.4f);
                            if (j == 30 && z.Data.zombieType == ZombieType.BossShark) z.TakeDamage(z.CurrentHp/2,null);
                            if (j == 35 && z.Data.zombieType == ZombieType.ScreenDoor) z.TakeDamage(1,null);
                            if (j == 47) z.TakeDamage(999,null);
                        }
                        yield return null;
                        Capture("frames/" + (number++).ToString("D4") + ".jpg");
                    }
                }
            }
            finally { Time.captureFramerate = previous; }
        }
        static IEnumerator CheckHouseEntry(MethodInfo spawn, ZombieData basic)
        {
            int fps = Time.captureFramerate;
            var hud = UnityEngine.Object.FindAnyObjectByType<PlantTouchZombie.UI.GameplayHUD>();
            var canvas = hud.gameOverPanel.GetComponentInParent<Canvas>(true);
            var mode = canvas.renderMode;
            var originalCamera = canvas.worldCamera;
            float distance = canvas.planeDistance;
            int overlayOrder = canvas.sortingOrder;
            int losses = 0;
            void Lost() => losses++;
            game.OnGameOver += Lost;
            try
            {
                Time.captureFramerate = 24;
                Camera.main.aspect = 16f/9f;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = Camera.main;
                canvas.planeDistance = 1;
                // Match Gameplay's overlay canvas when capturing through the camera.
                canvas.sortingOrder = 500;
                foreach (int level in new[]{0,6,12,18,24})
                {
                    StartCheckedLevel(level); game.StopAllCoroutines();
                    hud.gameOverPanel.SetActive(false);
                    game.waveSpawner.StartLevel(game.levels[level],game.laneLayout,game.impZombieData,
                        _=>game.symbolDatabase.GetById("circle"));
                    game.waveSpawner.StopSpawning();
                    yield return null;
                    int lane = level == 6 ? 2 : level == 0 ? 4 : 0;
                    var start = game.laneLayout.GetCellPosition(lane,0) + Vector3.right*.12f;
                    var z = (ZombieController)spawn.Invoke(game.waveSpawner,new object[]{basic,lane,start});
                    Require(game.IsPlaying && z.IsTargetable && !game.EnteringHouse,"Retry before breach");
                    var pea = UnityEngine.Object.FindAnyObjectByType<PlantController>();
                    int hits = 0;
                    var shot = new GameObject("Late shot").AddComponent<Projectile>();
                    shot.Launch(pea.Data,z,(p,t,d)=>hits++);
                    int before=losses;
                    if (level==6)
                        pea.GetComponent<SupportPlant>().TakeBite(100,z);
                    else
                    {
                        z.transform.position -= Vector3.right*.14f;
                        Require(!z.IsTargetable && !z.TakeDamage(1,null),"Damage past defense");
                        z.CheckLoseLine();
                    }
                    shot.Step(5);
                    game.OnSymbolRecognized("circle");
                    Require(!game.IsPlaying && game.EnteringHouse && !z.IsSymbolVisible && hits==0 &&
                        !hud.gameOverPanel.activeSelf && losses==before,"Combat continued past defense");
                    var pane = GameObject.Find("House entrance/Sliding glass");
                    bool pool = game.CurrentMapIndex == 3 || game.CurrentMapIndex == 4;
                    Require((pane != null) == pool, "Wrong patio door on level " + level);
                    var mesh = pane ? pane.GetComponent<MeshFilter>().sharedMesh : null;
                    var closed = mesh ? mesh.vertices : null;
                    bool opened = false, closing = false, sliding = false;
                    int frame=0;
                    while(game.EnteringHouse && frame<240)
                    {
                        yield return null;
                        if (mesh)
                        {
                            var v = mesh.vertices;
                            Require(v[1] == closed[1] && v[3] == closed[3] && pane.transform.localRotation == Quaternion.identity,
                                "Fixed glass or rail moved");
                            float fraction = (v[0].x - closed[0].x) / (closed[1].x - closed[0].x);
                            sliding |= !opened && fraction > .2f && fraction < .8f;
                            opened |= fraction > .99f && v[2] == v[3];
                            closing |= opened && fraction < .1f;
                        }
                        if (level==0 || frame%6==0) Capture($"entry-{level}-{frame:D3}.jpg");
                        frame++;
                    }
                    Require(!pool || (sliding && opened && closing), "Incomplete patio slide on level " + level);
                    Require(frame >= 90 && !game.EnteringHouse && losses==before+1 && hud.gameOverPanel.activeSelf &&
                        !z.gameObject.activeSelf,"Defeat did not finish "+level);
                    yield return null;
                    Capture($"entry-{level}-end.png");
                }
            }
            finally
            {
                game.OnGameOver -= Lost;
                Camera.main.ResetAspect();
                Time.captureFramerate = fps;
                canvas.renderMode = mode;
                canvas.worldCamera = originalCamera;
                canvas.planeDistance = distance;
                canvas.sortingOrder = overlayOrder;
                hud.gameOverPanel.SetActive(false);
            }
        }

        static void Capture(string name)
        {
            var cam = Camera.main;
            if (!name.StartsWith("entry-")) cam.GetComponent<CameraFitter2D>().ApplyFit();
            bool video = name.EndsWith(".jpg");
            bool wide = name.StartsWith("wide-"), small = name.StartsWith("small-");
            int width = wide ? 1600 : small ? 640 : video ? 960 : 1280;
            var rt = RenderTexture.GetTemporary(width,small ? 360 : video ? 540 : 720,24);
            var oldTarget = cam.targetTexture; var oldActive = RenderTexture.active;
            var tex = new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            try {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0); tex.Apply();
                File.WriteAllBytes(Path.Combine(Output,name),video ? tex.EncodeToJPG(92) : tex.EncodeToPNG());
            } finally { cam.targetTexture = oldTarget; RenderTexture.active = oldActive; UnityEngine.Object.DestroyImmediate(tex); RenderTexture.ReleaseTemporary(rt); }
        }
    }
}
