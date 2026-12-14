using System;
using UnityEngine;
using UnityEngine.UI;
using PlantTouchZombie.Gameplay;

namespace PlantTouchZombie.UI
{
    // The paper lives on the gameplay canvas, above the HUD and its input targets.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FirstLevelGuide : GuidePaper
    {
        static readonly Color Ink = new Color32(72, 39, 19, 255);
        static readonly Color Forest = new Color32(39, 91, 39, 255);
        static readonly Color Cream = new Color32(255, 249, 218, 255);
        RectTransform backdrop;
        Font font;
        Action confirm;
        Text title, instructions, tip, counter, nextLabel;
        RawImage picture;
        Button previous;
        RectTransform example, meter;
        readonly Image[] strokes = new Image[40];
        readonly Image[] dots = new Image[3];
        float started;
        int page;

        public static bool Supports(Data.LevelData level)
        {
            if (level.mapIndex == 4 && level.stageIndex == 1)
                return level.heroPlants?.Count == 2 && level.heroPlants[1]
                    && level.heroPlants[1].plantType == Data.PlantType.LobShroom;
            if (level.mapIndex == 3 && level.stageIndex == 3)
                return level.PrimaryPlant && level.PrimaryPlant.plantType == Data.PlantType.FirePeashooter;
            if (level.mapIndex == 3 && level.stageIndex == 1)
                return level.heroPlants?.Count == 2 && level.heroPlants[0] && level.heroPlants[1]
                    && level.heroPlants[0].plantType == Data.PlantType.Threepeater
                    && level.heroPlants[1].plantType == Data.PlantType.MelonPult;
            if (level.mapIndex == 2)
            {
                if (!level.PrimaryPlant || level.PrimaryPlant.plantType != Data.PlantType.StraightShroom) return false;
                return level.stageIndex == 1 || (level.stageIndex == 3 && level.heroPlants?.Count == 2
                    && level.heroPlants[1] && level.heroPlants[1].plantType == Data.PlantType.StraightShroom);
            }
            if (level.mapIndex != 1) return false;
            if (level.stageIndex == 1) return true;
            var plant = level.PrimaryPlant;
            return plant && ((level.stageIndex == 3 && plant.plantType == Data.PlantType.SnowPea) ||
                             (level.stageIndex == 5 && plant.plantType == Data.PlantType.Threepeater));
        }

        public static FirstLevelGuide Open(GameplayHUD hud, Action onConfirm)
        {
            var canvas = hud.GetComponentInParent<Canvas>().rootCanvas;
            var shade = Box(canvas.transform, "GuideOverlay", 0, 0, 0, 0, new Color32(8, 23, 13, 175));
            shade.raycastTarget = true;
            var root = shade.rectTransform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            var guide = Node(root, "FirstLevelGuide", 0, 0, 1480, 790).gameObject.AddComponent<FirstLevelGuide>();
            guide.backdrop = root;
            guide.font = hud.levelTitleText.font;
            guide.confirm = onConfirm;
            guide.Build(hud);
            guide.Fit();
            return guide;
        }

        public void Close()
        {
            confirm = null;
            if (!backdrop) return;
            backdrop.gameObject.SetActive(false);
            Destroy(backdrop.gameObject);
        }

        static RectTransform Node(Transform parent, string label, float x, float y, float w, float h)
        {
            var r = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }

        static Image Box(Transform parent, string name, float x, float y, float w, float h, Color tint, Sprite sprite = null)
        {
            var img = Node(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            img.color = tint;
            img.sprite = sprite;
            if (sprite && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        Text Label(Transform parent, string name, float x, float y, float w, float h, int size, Color color, bool center = false)
        {
            var text = Node(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            return text;
        }

        void Build(GameplayHUD hud)
        {
            var level = hud.gameManager.CurrentLevel;
            bool pair = level.mapIndex == 2 && level.stageIndex == 3;
            bool introducePlant = level.mapIndex != 1 || level.stageIndex != 1;
            var wood = ButtonSkin(false);
            var head = Box(transform, "Header", 0, 372, 530, 104, Color.white, wood);
            Label(head.transform, "Name", 0, 0, 500, 94, 48, Cream, true).text = introducePlant && !pair ? "CÂY MỚI" : "HƯỚNG DẪN";
            var frame = Node(transform, "Snapshot", -385, 55, 560, 420);
            frame.localRotation = Quaternion.Euler(0,0,2);
            Box(frame, "Shadow", 4, -9, 584, 446, new Color32(80,41,10,90));
            Box(frame, "Border", 0, 0, 586, 446, Ink);
            Box(frame, "Mat", 0, 0, 580, 440, Color.white);
            picture = Node(frame, "Example", 0, 0, 560, 420).gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            Box(frame, "Tape", -12, 220, 164, 50, new Color32(229,194,121,211)).transform.localRotation = Quaternion.Euler(0,0,-6);
            title = Label(transform,"Title",307,218,710,112,66,Forest);
            title.fontStyle = FontStyle.Bold;
            instructions = Label(transform,"Instructions",307,63,710,200,46,Ink);
            Box(transform,"Rule",307,-55,710,3,new Color32(171,111,42,110));
            tip = Label(transform,"Tip",307,-127,710,132,39,new Color32(121,61,23,255));
            Box(transform,"Divider",0,-212,1320,3,new Color32(171,111,42,110));
            var green = ButtonSkin(true);
            if (introducePlant)
            {
                var plant = level.PrimaryPlant;
                if (plant.plantType == Data.PlantType.FirePeashooter) ShowFirePea(plant);
                else if (level.mapIndex == 4) ShowLobShroom(frame, level.heroPlants[1]);
                else if (level.mapIndex == 3) ShowMelonPult(frame, level.heroPlants[1]);
                else if (pair) ShowShroomPair(frame);
                else if (plant.plantType == Data.PlantType.StraightShroom) ShowStraightShroom(frame, plant);
                else if (plant.plantType == Data.PlantType.Threepeater) ShowThreepeater(plant);
                else ShowSnowPea(frame, plant);
                MakeButton("Next",0,green,StartPlaying,out nextLabel);
                nextLabel.text = "Bắt đầu chơi";
                return;
            }
            example = Node(frame, "Trace", -127, 8, 160, 160);
            for (int i = 0; i < strokes.Length; i++)
            {
                float angle = i * 2 * Mathf.PI / strokes.Length;
                var stroke = Box(example, "Ink", 76*Mathf.Sin(angle), 76*Mathf.Cos(angle), 15, 13, Color.white);
                stroke.transform.localRotation = Quaternion.Euler(0,0,-i*360f/strokes.Length);
                strokes[i] = stroke;
            }
            var art = PvZUiAssets.Instance;
            meter = Node(frame, "Progress", 0, -128, 430, 56);
            if (art && art.flagMeterFull)
            {
                Box(meter,"Track",0,0,430,56,Color.white,art.flagMeterEmpty);
                var fill = Box(meter,"Fill",0,0,416,42,Color.white,art.flagMeterFull);
                new FlagMeterView(fill,art.flagHead).Render(hud.gameManager.CurrentLevel,1f);
            }
            previous = MakeButton("Previous",-483,wood, () => Show(page-1), out var back);
            back.text = "Quay lại";
            MakeButton("Next",483,green,Advance,out nextLabel);
            var dot = PvZHudSkin.Rounded("guideDot",32,16,0,Color.white,Color.white,Color.clear,0,false);
            for (int i=0; i<dots.Length; i++)
                dots[i] = Box(transform,"Step",(i-1)*42,-267,24,24,Ink,dot);
            counter = Label(transform,"Page",0,-315,280,60,34,Ink,true);
            Show(0);
        }

        void ShowFirePea(Data.PlantData plant)
        {
            picture.texture = Resources.Load<Texture2D>("FirstLevelGuide/FirePeashooter");
            title.text = "Đậu Lửa";
            title.color = new Color32(165, 53, 16, 255);
            instructions.fontSize = 40;
            instructions.text = $"Vẽ ký hiệu trên mặt zombie, ví dụ hình tròn trong ảnh. Đậu Lửa bắn thẳng, khiến nó mất {plant.damage} máu.";
            var radius = plant.fireRadiusTiles.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
            tip.fontSize = 36;
            tip.text = $"Zombie gần nhất trong bán kính {radius} ô cũng mất {plant.splashDamage} máu dù khác ký hiệu.";
        }

        void ShowMelonPult(RectTransform frame, Data.PlantData plant)
        {
            picture.texture = Resources.Load<Texture2D>("FirstLevelGuide/MelonPult");
            title.text = "Dưa Hấu";
            instructions.fontSize = 40;
            instructions.text = $"Vẽ ký hiệu của zombie dưới nước (ví dụ: hình tròn). Dưa Hấu ném trúng khiến nó mất {plant.damage} máu.";
            tip.fontSize = 36;
            tip.text = $"Tối đa {plant.extraSplashTargets} zombie gần đó mất {plant.splashDamage} máu mỗi con, kể cả khi khác ký hiệu.";

            var dot = PvZHudSkin.Rounded("guideDot",32,16,0,Color.white,Color.white,Color.clear,0,false);
            for (int i = 0; i <= 14; i++)
            {
                float t = i / 14f;
                float x = Mathf.Lerp(-180, 8, t);
                float y = Mathf.Lerp(1, 15, t) + 380 * t * (1 - t);
                if (i == 8) Box(frame, "Melon", x, y, 55, 48, Color.white, plant.projectileSprite);
                else if (Mathf.Abs(i - 8) > 2) Box(frame, "Arc", x, y, 9, 9, Cream, dot);
            }
        }

        void ShowLobShroom(RectTransform frame, Data.PlantData plant)
        {
            picture.texture = Resources.Load<Texture2D>("FirstLevelGuide/LobShroom");
            title.color = new Color32(73, 48, 129, 255);
            title.text = "Nấm Cầu";
            instructions.fontSize = 40;
            instructions.text = "Vẽ số hàng để chuyển nấm. Vẽ ký hiệu của zombie cùng hàng (như hình tròn trong ảnh) để bắn vòng cầu.";
            tip.fontSize = 36;
            tip.text = $"Mục tiêu mất {plant.damage} máu. Zombie ở hai hàng kề bên có thể mất {plant.adjacentLaneSplash} máu.";

            var dot = PvZHudSkin.Rounded("guideDot",32,16,0,Color.white,Color.white,Color.clear,0,false);
            for (int i = 0; i <= 14; i++)
            {
                float t = i / 14f;
                float x = Mathf.Lerp(-128, 138, t);
                float y = Mathf.Lerp(-21, 15, t) + 430 * t * (1 - t);
                if (i == 7) Box(frame, "Spore", x, y, 43, 35, Color.white, plant.projectileSprite);
                else if (Mathf.Abs(i - 7) > 1) Box(frame, "Arc", x, y, 9, 9, Cream, dot);
            }
        }

        void ShowShroomPair(RectTransform frame)
        {
            picture.texture = Resources.Load<Texture2D>("FirstLevelGuide/StraightShroomPair");
            title.color = new Color32(101, 43, 119, 255);
            title.text = "Điều khiển hai nấm";
            instructions.fontSize = 39;
            instructions.text = "Vẽ số hàng để chuyển nấm gần nhất. Nếu cách đều, nấm trên sẽ đi. Hàng đã có nấm thì hai cây đổi chỗ.";
            tip.text = "Vẽ số 3, chờ nấm ở hàng 2 đi xuống rồi vẽ hình tròn để bắn.";
            ShowRowMove(frame, 3, -1);
        }

        void ShowStraightShroom(RectTransform frame, Data.PlantData plant)
        {
            picture.texture = Resources.Load<Texture2D>("FirstLevelGuide/StraightShroom");
            title.color = new Color32(101, 43, 119, 255);
            title.text = "Nấm Thẳng";
            instructions.text = "Nấm chỉ bắn cùng hàng. Vẽ I, 2, 3, 4 hoặc 5 để đổi hàng, tính từ trên xuống.";
            tip.text = $"Vẽ số 2, chờ nấm lên hàng 2 rồi vẽ hình tròn để zombie mất {plant.damage} máu.";

            ShowRowMove(frame, 2, 1);
        }

        void ShowRowMove(RectTransform frame, int row, int direction)
        {
            var gold = new Color32(255, 226, 99, 255);
            float y = direction > 0 ? 90 : -36;
            Box(frame, "TargetRow", -142, y, 182, 72, Color.white, ButtonSkin(true));
            Label(frame, "Row", -142, y, 170, 68, 39, Cream, true).text = $"Hàng {row}";
            float arrowY = direction > 0 ? 0 : 24;
            Box(frame, "MoveArrow", -142, arrowY, 11, direction > 0 ? 72 : 48, gold);
            for (int side = -1; side <= 1; side += 2)
                Box(frame, "ArrowWing", -142 + side * 13, direction > 0 ? 23 : 13, 11, 46, gold)
                    .transform.localRotation = Quaternion.Euler(0, 0, direction * side * 45);
        }

        void ShowThreepeater(Data.PlantData plant)
        {
            picture.texture = Resources.Load<Texture2D>("FirstLevelGuide/Threepeater");
            title.text = "Đậu 3 Tia";
            instructions.text = $"Vẽ một ký hiệu để bắn tối đa {plant.maxMatchingTargets} zombie mang ký hiệu đó. Mỗi con trúng đạn mất {plant.damage} máu.";
            tip.text = $"Nếu có hơn {plant.maxMatchingTargets} mục tiêu, cây ưu tiên những con gần nhà nhất.";
        }

        void ShowSnowPea(RectTransform frame, Data.PlantData plant)
        {
            picture.texture = Resources.Load<Texture2D>("FirstLevelGuide/SnowPea");
            var blue = new Color32(16,75,105,255);
            title.color = blue;
            title.text = "Đậu Băng";
            instructions.text = $"Vẽ đúng ký hiệu để bắn. Mỗi phát trúng khiến zombie mất {plant.damage} máu.";
            tip.text = "Khi hạ một zombie, Đậu Băng làm chậm zombie còn sống gần nó nhất.";
            var badge = PvZHudSkin.Rounded("guideIce",64,22,4,new Color32(185,245,255,255),
                new Color32(102,203,244,255),blue,.1f,false);
            Box(frame,"Frost",0,-113,510,123,Color.white,badge);
            int percent = Mathf.RoundToInt((1f-plant.slowSpeedMultiplier)*100f);
            Label(frame,"Slow",0,-113,490,115,39,blue,true).text =
                $"Giảm {percent}% tốc độ\ntrong {plant.slowDuration:0.#} giây";
        }

        Button MakeButton(string name, float x, Sprite skin, Action click, out Text label)
        {
            var image = Box(transform,name,x,-291,350,111,Color.white,skin);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() =>
            {
                if (AudioManager.Instance) AudioManager.Instance.PlayButtonClick();
                click();
            });
            label = Label(image.transform,"Label",0,0,338,96,47,Cream,true);
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(32,40,11,225);
            outline.effectDistance = new Vector2(2,-2);
            return button;
        }

        void Advance()
        {
            if (page < 2) { Show(page+1); return; }
            StartPlaying();
        }

        void StartPlaying()
        {
            var start = confirm;
            Close();
            start?.Invoke();
        }

        void Show(int index)
        {
            page = index;
            started = Time.unscaledTime;
            previous.gameObject.SetActive(page > 0);
            nextLabel.text = page == 2 ? "Bắt đầu chơi" : "Tiếp theo";
            counter.text = $"Trang {page+1} / 3";
            for (int i=0; i<dots.Length; i++)
                dots[i].color = i == page ? Forest : new Color32(182,139,78,255);
            example.gameObject.SetActive(page == 0);
            meter.gameObject.SetActive(page == 1);
            title.color = page == 2 ? new Color32(154,49,25,255) : Forest;
            picture.uvRect = page == 2 ? new Rect(.266f,.12f,.72f,.72f) : new Rect(0,0,1,1);
            string photo;
            switch (page)
            {
                case 0:
                    photo = "Draw";
                    title.text = "Vẽ để tấn công";
                    instructions.text = "Vẽ lại ký hiệu trên mặt zombie ở bất kỳ đâu trên sân. Nhấc tay để cây bắn.";
                    tip.text = "Zombie còn sống? Hãy vẽ ký hiệu trên mặt nó để tiêu diệt";
                    break;
                case 1:
                    photo = "Win";
                    title.text = "Cách chiến thắng";
                    instructions.text = "Tiêu diệt hết zombie trong tất cả các đợt để bảo vệ ngôi nhà.";
                    tip.text = "Theo dõi các đợt tấn công ở thanh tiến trình góc dưới bên phải.";
                    break;
                default:
                    photo = "Loss";
                    title.text = "Khi nào bạn thua?";
                    instructions.text = "Bạn thua khi zombie vào nhà hoặc khi cây đậu bị ăn hết.";
                    tip.text = "Hãy hạ tất cả zombie trước khi chúng vượt qua hàng cây";
                    break;
            }
            picture.texture = Resources.Load<Texture2D>("FirstLevelGuide/"+photo);
        }

        void Fit()
        {
            // GameplayCanvas scales against a 1080-unit reference height.
            float width = 1080f * Screen.width / Mathf.Max(1,Screen.height);
            rectTransform.localScale = Vector3.one * Mathf.Min(width/1570f, 1.12f);
        }

        void Update()
        {
            Fit();
            if (!example || page != 0) return;
            float cursor = Mathf.Repeat(Time.unscaledTime-started, 2.4f)*strokes.Length/1.65f;
            for (int i=0; i<strokes.Length; i++)
                strokes[i].color = i <= cursor ? Color.white :
                    i%2 == 0 ? new Color(1,1,.38f,.82f) : Color.clear;
        }
    }
}
