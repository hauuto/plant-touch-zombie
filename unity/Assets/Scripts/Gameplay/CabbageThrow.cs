using System;
using System.Collections.Generic;
using PlantTouchZombie.Data;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    // Coordinates are pixels in the supplied 175 x 144 CabbagePult art, measured from the top left.
    public sealed class CabbageThrow : MonoBehaviour
    {
        const float Release = .24f, Reload = .46f, Cycle = .61f;
        const int Samples = 12;
        readonly Queue<(ZombieController target, Action<Projectile,ZombieController,PlantData> impact, int id)> shots = new();
        readonly List<Sprite> slices = new();
        SpriteRenderer body, leaf, payload;
        MeshRenderer front, back;
        Mesh rim;
        Material basketMaterial;
        Color basketTint;
        LineRenderer outline, stalk;
        Transform cup, arm;
        PlantData data;
        float ppu, phase;
        Vector2 pivot;
        bool throwing, released;
        public Vector3 PayloadPosition => cup.TransformPoint(0, 14 / ppu, 0);

        SpriteRenderer Layer(string label, Transform parent, Sprite sprite)
        {
            var part = new GameObject(label).AddComponent<SpriteRenderer>();
            part.transform.SetParent(parent, false);
            part.sprite = sprite;
            return part;
        }

        LineRenderer Stem(string label, float width)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(arm, false);
            line.useWorldSpace = false;
            line.positionCount = Samples + 1;
            line.widthMultiplier = width / ppu;
            line.sharedMaterial = body.sharedMaterial;
            line.numCapVertices = 3;
            return line;
        }

        public void Bind(SpriteRenderer renderer, PlantData plant)
        {
            body = renderer;
            // The arm follows the body so water-lane fitting moves and scales the whole catapult.
            arm = new GameObject("CatapultArm").transform;
            arm.SetParent(body.transform, false);
            data = plant;
            var source = data.defaultSprite;
            ppu = source.pixelsPerUnit;
            pivot = source.pivot;
            Sprite Cut(int x, int y, int w, int h, Vector2 anchor)
            {
                var rect = new Rect(source.rect.x+x,source.rect.y+144-y-h,w,h);
                var sprite = Sprite.Create(source.texture,rect,anchor,ppu,0,SpriteMeshType.FullRect);
                slices.Add(sprite);
                return sprite;
            }
            // Preserve the original foot pivot when removing the loaded stalk from the body.
            body.sprite = Cut(71,53,104,91,new Vector2((pivot.x-71)/104, pivot.y/91));
            outline = Stem("Stem outline", 8);
            stalk = Stem("Stem", 4);
            leaf = Layer("Leaf",arm,Cut(104,22,32,29,new Vector2(.18f,.08f)));
            cup = new GameObject("Basket").transform;
            cup.SetParent(arm,false);
            // Trace the curved lip so the ball sits inside the basket and can leave it empty.
            Vector2[] edge = {new(0,31),new(8,32),new(14,38),new(24,42),new(38,43),
                new(49,40),new(57,38),new(64,31),new(69,29)};
            var vertices = new Vector3[edge.Length*2];
            var uv = new Vector2[vertices.Length];
            var colors = new Color[vertices.Length];
            var indices = new int[(edge.Length-1)*6];
            for (int i=0; i<edge.Length; i++)
            {
                int j=2*i;
                vertices[j]=new Vector2(edge[i].x-35,38-edge[i].y)/ppu;
                vertices[j+1]=new Vector2(edge[i].x-35,-27)/ppu;
                if (i==0) continue;
                int k=(i-1)*6;
                indices[k]=j-2; indices[k+1]=j; indices[k+2]=j-1;
                indices[k+3]=j-1; indices[k+4]=j; indices[k+5]=j+1;
            }
            for (int i=0;i<vertices.Length;i++)
            {
                uv[i] = new Vector2((source.rect.x + 35 + vertices[i].x*ppu)/source.texture.width,
                    (source.rect.y + 106 + vertices[i].y*ppu)/source.texture.height);
                colors[i] = Color.white;
            }
            rim = new Mesh { name="Basket rim", vertices=vertices, uv=uv, colors=colors, triangles=indices };
            basketMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture=source.texture };
            MeshRenderer BasketSide(string label)
            {
                var side = new GameObject(label);
                side.transform.SetParent(cup,false);
                side.AddComponent<MeshFilter>().sharedMesh = rim;
                var surface = side.AddComponent<MeshRenderer>();
                surface.sharedMaterial = basketMaterial;
                return surface;
            }
            back = BasketSide("Basket inside");
            back.transform.localScale = new Vector3(.98f,-.52f,1);
            back.transform.localPosition = Vector3.down * (9/ppu);
            var shade = new MaterialPropertyBlock();
            shade.SetColor("_RendererColor",new Color(.45f,.39f,.27f));
            back.SetPropertyBlock(shade);
            front = BasketSide("Basket lip");
            Load();
            Pose(0,1);
        }

        void Load()
        {
            payload = Layer("Loaded cabbage",cup,data.projectileSprite);
            payload.transform.localPosition = Vector3.up * (14/ppu);
        }

        public void Enqueue(ZombieController target, Action<Projectile,ZombieController,PlantData> impact, int id)
            => shots.Enqueue((target,impact,id));

        void LateUpdate()
        {
            if (!throwing && shots.Count > 0)
            {
                phase = 0;
                throwing = true;
                released = false;
            }
            if (!throwing)
            {
                if (basketTint != body.color || front.sortingOrder != body.sortingOrder+3 || arm.hasChanged) { arm.hasChanged = false; Pose(0,1); }
                return;
            }
            phase += Time.deltaTime;
            if (!released && phase >= Release)
            {
                // Sample the exact release pose even when a slow frame skips over the key.
                Pose(Release,1);
                phase = Release;
                var shot = shots.Dequeue();
                released = true;
                if (shot.target && shot.target.IsTargetable)
                {
                    var ball = payload.gameObject;
                    payload.color = Color.white;
                    ball.transform.SetParent(null,true);
                    ball.name = "Projectile_CabbagePult";
                    payload = null;
                    if (data.shootSfx && AudioManager.Instance) AudioManager.Instance.PlaySfx(data.shootSfx);
                    ball.AddComponent<Projectile>().Launch(data,shot.target,shot.impact,shot.id);
                }
                else
                {
                    if (shot.target) shot.target.ClearPendingDamage(data.damage);
                    payload.enabled = false;
                }
                return;
            }
            if (phase >= Reload && !payload) Load();
            Pose(phase, released ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(Reload,Cycle,phase)) : 1);
            if (phase >= Cycle) throwing = false;
        }

        void Pose(float t, float load)
        {
            // Pull back, whip forward, follow through and settle before loading the next shot.
            float angle;
            if (t < .115f) angle = Mathf.SmoothStep(0,21,t/.115f);
            else if (t < Release) angle = 21 - 83 * Mathf.Pow((t-.115f)/(Release-.115f),2);
            else if (t < .33f) angle = Mathf.Lerp(-62,-94,1-Mathf.Pow(1-(t-Release)/.09f,2));
            else if (t < .53f) angle = Mathf.SmoothStep(-94,5,(t-.33f)/.20f);
            else angle = Mathf.SmoothStep(5,0,(t-.53f)/.08f);
            var rotation = Quaternion.Euler(0,0,angle);
            Vector3 root = (new Vector2(118,66)-pivot)/ppu;
            Vector3 end = root + rotation * new Vector3(-83,40,0)/ppu;
            cup.SetLocalPositionAndRotation(end,rotation);
            var tip = end + rotation * new Vector3(30,-1,0)/ppu;
            var bend = root + Quaternion.Euler(0,0,angle*.85f) * new Vector3(-8,57,0)/ppu;
            Vector3 Curve(float u) => (1-u)*(1-u)*root + 2*u*(1-u)*bend + u*u*tip;
            for (int i=0; i<=Samples; i++)
            {
                var point = Curve((float)i/Samples);
                outline.SetPosition(i,point);
                stalk.SetPosition(i,point);
            }
            leaf.transform.SetLocalPositionAndRotation(Curve(.36f),Quaternion.Euler(0,0,angle*.78f));
            // LineRenderer width ignores transform scale, so follow the water-lane fit explicitly.
            float fit = arm.lossyScale.x / Mathf.Max(.0001f, transform.lossyScale.x);
            outline.widthMultiplier = 8 / ppu * fit;
            stalk.widthMultiplier = 4 / ppu * fit;
            int order = body.sortingOrder;
            outline.sortingOrder = order-3;
            stalk.sortingOrder = order-2;
            leaf.sortingOrder = order-1;
            back.sortingOrder = order+1;
            front.sortingOrder = order+3;
            outline.startColor = outline.endColor = new Color(.035f,.09f,.01f)*body.color;
            stalk.startColor = stalk.endColor = new Color(.34f,.68f,.035f)*body.color;
            leaf.color = body.color;
            if (basketTint != body.color) basketMaterial.color = basketTint = body.color;
            if (payload)
            {
                payload.sortingOrder = order+2;
                payload.enabled = load > 0;
                payload.transform.localScale = Vector3.one * (57*load/(ppu*payload.sprite.bounds.size.x));
                payload.color = Color.Lerp(body.color,Color.white,.55f);
            }
        }

        void OnDestroy()
        {
            foreach (var shot in shots)
                if (shot.target) shot.target.ClearPendingDamage(data.damage);
            foreach (var sprite in slices) Destroy(sprite);
            if (rim) Destroy(rim);
            if (basketMaterial) Destroy(basketMaterial);
        }
    }
}
