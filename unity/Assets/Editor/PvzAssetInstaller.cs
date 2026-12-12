using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.UI;

namespace PlantTouchZombie.EditorTools
{
    /// <summary>
    /// Slices the baked PvZ lawn sheets (Sun, SunFlower, WallNut 3 stages, CherryBomb),
    /// configures 9-slice borders on PvZ UI sprites, builds AnimatorControllers, creates
    /// Assets/Resources/PvZUiAssets.asset, and wires Lawn Plant Art + Menu Decor into both scenes.
    /// Runs automatically once when Assets/Resources/PvZUiAssets.asset does not exist yet,
    /// or manually via Menu: PlantTouchZombie -> Apply Real PvZ HUD & Lawn Assets.
    /// </summary>
    [InitializeOnLoad]
    public static class PvzAssetInstaller
    {
        private struct SheetSpec
        {
            public string character;
            public string anim;
            public string assetPath;
            public int cellW, cellH, cols, sheetW, sheetH, frameCount;
            public float fps, pivotY;
        }

        private static readonly SheetSpec[] LawnSheets = new[]
        {
            new SheetSpec { character = "Sun",        anim = "Idle",    assetPath = "Assets/Art/Plants/Sun/Sun_Idle.png",               cellW = 154, cellH = 154, cols = 3, sheetW = 462, sheetH = 616, frameCount = 12, fps = 18f, pivotY = 0.50f },
            new SheetSpec { character = "SunFlower",  anim = "Idle",    assetPath = "Assets/Art/Plants/SunFlower/SunFlower_Idle.png",   cellW = 87,  cellH = 88,  cols = 5, sheetW = 435, sheetH = 440, frameCount = 24, fps = 20f, pivotY = 0.10f },
            new SheetSpec { character = "WallNut",    anim = "Stage0",  assetPath = "Assets/Art/Plants/WallNut/WallNut_Stage0.png",       cellW = 90,  cellH = 87,  cols = 4, sheetW = 360, sheetH = 348, frameCount = 16, fps = 16f, pivotY = 0.10f },
            new SheetSpec { character = "WallNut",    anim = "Stage1",  assetPath = "Assets/Art/Plants/WallNut/WallNut_Stage1.png",       cellW = 90,  cellH = 87,  cols = 4, sheetW = 360, sheetH = 348, frameCount = 16, fps = 16f, pivotY = 0.10f },
            new SheetSpec { character = "WallNut",    anim = "Stage2",  assetPath = "Assets/Art/Plants/WallNut/WallNut_Stage2.png",       cellW = 90,  cellH = 87,  cols = 4, sheetW = 360, sheetH = 348, frameCount = 16, fps = 16f, pivotY = 0.10f },
            new SheetSpec { character = "CherryBomb", anim = "Explode", assetPath = "Assets/Art/Plants/CherryBomb/CherryBomb_Explode.png",cellW = 141, cellH = 107, cols = 3, sheetW = 423, sheetH = 535, frameCount = 14, fps = 16f, pivotY = 0.12f },
        };

        static PvzAssetInstaller()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (AssetDatabase.LoadAssetAtPath<PvZUiAssets>("Assets/Resources/PvZUiAssets.asset") == null)
                {
                    InstallAll();
                }
            };
        }

        [MenuItem("PlantTouchZombie/Apply Real PvZ HUD & Lawn Assets")]
        public static void InstallAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[PvzAssetInstaller] Exit Play Mode first, then run again.");
                return;
            }

            try
            {
                AssetDatabase.StartAssetEditing();
                ConfigureUiSprites();
                SliceLawnSheets();
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
            }

            var controllers = BuildLawnAnimations();
            var uiAssets = BuildUiAssetsScriptableObject();
            WireScenes(controllers, uiAssets);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PvzAssetInstaller] Done! Applied all real PvZ HUD, Menu & Lawn Plant assets.");
        }

        private static void ConfigureUiSprites()
        {
            var slicedBorders = new Dictionary<string, Vector4>
            {
                { "Assets/Art/UI/PvZ_WoodBoard.png",             new Vector4(20, 14, 20, 14) },
                { "Assets/Art/UI/SeedPacket_Larger.png",         new Vector4(14, 14, 14, 14) },
                { "Assets/Art/UI/SeedChooser_Button.png",        new Vector4(18, 12, 18, 12) },
                { "Assets/Art/UI/SeedChooser_Button2.png",       new Vector4(14, 8,  14, 8)  },
                { "Assets/Art/UI/options_backtogamebutton0.png", new Vector4(26, 20, 26, 20) },
                { "Assets/Art/UI/Challenge_Window.png",          new Vector4(16, 16, 16, 16) },
            };

            string[] simpleSprites = new[]
            {
                "Assets/Art/UI/PvZ_OptionsMenuBack.png",
                "Assets/Art/UI/PvZ_Tombstone.png",
                "Assets/Art/UI/PvZ_FlagMeter_Empty.png",
                "Assets/Art/UI/PvZ_FlagMeter_Full.png",
                "Assets/Art/UI/PvZ_FlagHead.png",
                "Assets/Art/UI/PvZ_FlagPole.png",
                "Assets/Art/UI/PvZ_FlagCloth.png",
                "Assets/Art/UI/lock.png",
                "Assets/Art/UI/lock_open.png",
                "Assets/Art/UI/AwardScreen_Back.jpg",
                "Assets/Art/Projectiles/Particles/ExplosionCloud.png",
                "Assets/Art/Projectiles/Particles/ExplosionPowie.png",
                "Assets/Art/Projectiles/Particles/Pow.png",
            };

            foreach (var kv in slicedBorders)
                ConfigureSingleSprite(kv.Key, kv.Value);
            foreach (var p in simpleSprites)
                ConfigureSingleSprite(p, Vector4.zero);
        }

        private static void ConfigureSingleSprite(string path, Vector4 border)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 100f;
            imp.filterMode = FilterMode.Bilinear;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.spriteBorder = border;
            imp.SaveAndReimport();
        }

        private static void SliceLawnSheets()
        {
            foreach (var s in LawnSheets)
            {
                var imp = AssetImporter.GetAtPath(s.assetPath) as TextureImporter;
                if (imp == null) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Multiple;
                imp.spritePixelsPerUnit = 100f;
                imp.filterMode = FilterMode.Bilinear;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.maxTextureSize = 2048;

                var metas = new SpriteMetaData[s.frameCount];
                for (int i = 0; i < s.frameCount; i++)
                {
                    int c = i % s.cols;
                    int r = i / s.cols;
                    metas[i] = new SpriteMetaData
                    {
                        name = $"{s.character}_{s.anim}_{i:D2}",
                        rect = new Rect(c * s.cellW, s.sheetH - (r + 1) * s.cellH, s.cellW, s.cellH),
                        alignment = (int)SpriteAlignment.Custom,
                        pivot = new Vector2(0.5f, s.pivotY)
                    };
                }
#pragma warning disable 0618
                imp.spritesheet = metas;
#pragma warning restore 0618
                imp.SaveAndReimport();
            }
        }

        private static Dictionary<string, RuntimeAnimatorController> BuildLawnAnimations()
        {
            EnsureFolder("Assets/Animations");
            var clipsByChar = new Dictionary<string, Dictionary<string, AnimationClip>>();

            foreach (var s in LawnSheets)
            {
                var sprites = LoadSortedSprites(s.assetPath);
                if (sprites.Count == 0) continue;

                var clip = new AnimationClip { frameRate = s.fps };
                var binding = new EditorCurveBinding
                {
                    type = typeof(SpriteRenderer),
                    path = "",
                    propertyName = "m_Sprite"
                };
                var keys = new ObjectReferenceKeyframe[sprites.Count];
                for (int i = 0; i < sprites.Count; i++)
                    keys[i] = new ObjectReferenceKeyframe { time = i / s.fps, value = sprites[i] };
                AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = (s.anim != "Explode");
                AnimationUtility.SetAnimationClipSettings(clip, settings);

                string folder = "Assets/Animations/" + s.character;
                EnsureFolder(folder);
                string clipPath = $"{folder}/{s.character}_{s.anim}.anim";
                if (AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath) != null)
                    AssetDatabase.DeleteAsset(clipPath);
                AssetDatabase.CreateAsset(clip, clipPath);

                if (!clipsByChar.ContainsKey(s.character))
                    clipsByChar[s.character] = new Dictionary<string, AnimationClip>();
                clipsByChar[s.character][s.anim] = clip;
            }

            var ctrls = new Dictionary<string, RuntimeAnimatorController>();
            foreach (var kv in clipsByChar)
            {
                string ch = kv.Key;
                var anims = kv.Value;
                string ctrlPath = $"Assets/Animations/{ch}/{ch}.controller";
                if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
                    AssetDatabase.DeleteAsset(ctrlPath);
                var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                var sm = ctrl.layers[0].stateMachine;

                if (ch == "WallNut")
                {
                    ctrl.AddParameter("Stage", AnimatorControllerParameterType.Int);
                    var st0 = sm.AddState("Stage0"); st0.motion = anims["Stage0"];
                    var st1 = sm.AddState("Stage1"); st1.motion = anims["Stage1"];
                    var st2 = sm.AddState("Stage2"); st2.motion = anims["Stage2"];
                    sm.defaultState = st0;

                    AddIntTransition(st0, st1, "Stage", 1);
                    AddIntTransition(st0, st2, "Stage", 2);
                    AddIntTransition(st1, st2, "Stage", 2);
                    AddIntTransition(st1, st0, "Stage", 0);
                    AddIntTransition(st2, st0, "Stage", 0);
                }
                else
                {
                    foreach (var akv in anims)
                    {
                        var st = sm.AddState(akv.Key);
                        st.motion = akv.Value;
                        if (sm.defaultState == null) sm.defaultState = st;
                    }
                }
                ctrls[ch] = ctrl;
            }
            return ctrls;
        }

        private static void AddIntTransition(AnimatorState from, AnimatorState to, string param, int val)
        {
            var tr = from.AddTransition(to);
            tr.hasExitTime = false;
            tr.duration = 0f;
            tr.AddCondition(AnimatorConditionMode.Equals, val, param);
        }

        private static PvZUiAssets BuildUiAssetsScriptableObject()
        {
            EnsureFolder("Assets/Resources");
            const string path = "Assets/Resources/PvZUiAssets.asset";
            var ui = AssetDatabase.LoadAssetAtPath<PvZUiAssets>(path);
            if (ui == null)
            {
                ui = ScriptableObject.CreateInstance<PvZUiAssets>();
                AssetDatabase.CreateAsset(ui, path);
            }

            ui.woodBoard       = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/PvZ_WoodBoard.png");
            ui.stoneDialog     = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/PvZ_OptionsMenuBack.png");
            ui.victoryBack     = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/AwardScreen_Back.jpg");
            ui.seedPacket      = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/SeedPacket_Larger.png");
            ui.greenButton     = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/SeedChooser_Button.png");
            ui.stoneButton     = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/options_backtogamebutton0.png");
            ui.flagMeterEmpty  = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/PvZ_FlagMeter_Empty.png");
            ui.flagMeterFull   = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/PvZ_FlagMeter_Full.png");
            ui.flagHead        = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/PvZ_FlagHead.png");
            ui.flagPole        = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/PvZ_FlagPole.png");
            ui.flagCloth       = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/PvZ_FlagCloth.png");
            ui.tombstone       = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/PvZ_Tombstone.png");
            ui.challengeWindow = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Challenge_Window.png");
            ui.lockIcon        = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/lock.png");
            ui.sun = null;
            ui.sunflower = null;
            ui.wallNut = null;
            ui.cherryBomb = null;
            ui.explosionPowie  = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Projectiles/Particles/ExplosionPowie.png");

            EditorUtility.SetDirty(ui);
            return ui;
        }

        private static void WireScenes(Dictionary<string, RuntimeAnimatorController> ctrls, PvZUiAssets ui)
        {
            string prevScene = EditorSceneManager.GetActiveScene().path;

            // 1. Gameplay.unity
            var gp = EditorSceneManager.OpenScene("Assets/Scenes/Gameplay.unity");
            var gm = UnityEngine.Object.FindFirstObjectByType<GameManager>();
            if (gm != null)
            {
                if (gm.enablePlanting)
                {
                    gm.sunSprite = LoadFirstSprite("Assets/Art/Plants/Sun/Sun_Idle.png");
                    gm.sunflowerSprite = LoadFirstSprite("Assets/Art/Plants/SunFlower/SunFlower_Idle.png");
                    gm.wallNutSprites = new[]
                    {
                        LoadFirstSprite("Assets/Art/Plants/WallNut/WallNut_Stage0.png"),
                        LoadFirstSprite("Assets/Art/Plants/WallNut/WallNut_Stage1.png"),
                        LoadFirstSprite("Assets/Art/Plants/WallNut/WallNut_Stage2.png"),
                    };
                    gm.cherryBombSprite = LoadFirstSprite("Assets/Art/Plants/CherryBomb/CherryBomb_Explode.png");
                    if (ctrls.TryGetValue("SunFlower", out var sfC)) gm.sunflowerAnimator = sfC;
                    if (ctrls.TryGetValue("WallNut", out var wnC)) gm.wallNutAnimator = wnC;
                    if (ctrls.TryGetValue("CherryBomb", out var cbC)) gm.cherryBombAnimator = cbC;
                }

                gm.chompSfx   = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/chomp.ogg");
                gm.explodeSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/cherrybomb.ogg");
                gm.plantSfx   = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/buttonclick.ogg");
                EditorUtility.SetDirty(gm);
            }
            var hud = UnityEngine.Object.FindFirstObjectByType<GameplayHUD>();
            if (hud != null)
            {
                hud.meterHeadSprite = ui.flagHead;
                EditorUtility.SetDirty(hud);
            }
            EditorSceneManager.SaveScene(gp);

            // 2. MainMenu.unity
            var mm = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
            var mc = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
            if (mc != null)
            {
                mc.decorPlants = new[]
                {
                    LoadFirstSprite("Assets/Art/Plants/Peashooter/Peashooter_Idle.png"),
                    LoadFirstSprite("Assets/Art/Plants/SnowPea/SnowPea_Idle.png"),
                    LoadFirstSprite("Assets/Art/Plants/Threepeater/Threepeater_Idle.png"),
                };
                mc.decorZombies = new[]
                {
                    LoadFirstSprite("Assets/Art/Zombies/Basic/Basic_Walk.png"),
                    LoadFirstSprite("Assets/Art/Zombies/Conehead/Conehead_Walk.png"),
                    LoadFirstSprite("Assets/Art/Zombies/Buckethead/Buckethead_Walk.png"),
                    LoadFirstSprite("Assets/Art/Zombies/Football/Football_Walk.png"),
                };
                EditorUtility.SetDirty(mc);
            }
            EditorSceneManager.SaveScene(mm);

            if (!string.IsNullOrEmpty(prevScene))
                EditorSceneManager.OpenScene(prevScene);
        }

        private static List<Sprite> LoadSortedSprites(string path)
        {
            var list = new List<Sprite>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is Sprite sp) list.Add(sp);
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return list;
        }

        private static Sprite LoadFirstSprite(string path)
        {
            var list = LoadSortedSprites(path);
            return list.Count > 0 ? list[0] : null;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
