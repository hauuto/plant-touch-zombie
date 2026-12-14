using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using PlantTouchZombie.AnimationSample;
using UnityEngine.SceneManagement;

namespace PlantTouchZombie.Gameplay
{
    // Independent of the zombie lifetime. No collider or gameplay callbacks.
    public sealed class ZombieFragment : MonoBehaviour
    {
        [Serializable] struct Key
        {
            public float time, x, y, angle, scaleX, scaleY, alpha;
        }
        [Serializable] sealed class Profile
        {
            public string name;
            public int fps;
            public float duration;
            public Key[] frames;
        }
        [Serializable] sealed class Library { public Profile[] profiles; }
        static TextAsset loaded;
        static readonly Dictionary<string, Profile> curves = new();
        readonly List<SpriteRenderer> layers = new();
        Profile motion;
        Vector3 start;
        float age, direction, floor, spread;
        DropMotion drop;
        public bool Resting => drop != null && drop.Resting;
        public int LayerCount => layers.Count;
        Sprite ringSlice;
        void OnDestroy()
        {
            drop?.Dispose();
            if (ringSlice) Destroy(ringSlice);
        }
        bool sinks, water;
        float? waterLandingX;
        public string Effect { get; private set; }
        public string ProfileName => motion?.name;

        // Only assigned on the drag-and-play example prefab.
        public PlantTouchZombie.Data.ZombieData sampleData;
        void Start()
        {
            if (motion != null || !sampleData) return;
            var rule = Array.Find(sampleData.breakParts,r=>r.effect=="bucket");
            Init(sampleData.dropMotions,rule.effect,rule.profile,transform.position,transform.position.y-1,50,0);
            Add(rule.fragment,transform.position,Quaternion.identity,Vector3.one*(.52f/rule.fragment.bounds.size.x),0);
        }

        public static void ClearScene(Scene scene)
        {
            foreach (var item in FindObjectsByType<ZombieFragment>())
                if (item.gameObject.scene == scene)
                {
                    item.gameObject.SetActive(false);
                    Destroy(item.gameObject);
                }
        }

        public void Init(TextAsset source,string effect,string profile,Vector3 anchor,float floor,int order,int index,float width=1,bool water=false,float? landingX=null)
        {
            if (!source) throw new InvalidOperationException("Missing DropMotions.json for " + effect);
            if (loaded != source)
            {
                curves.Clear();
                foreach (var p in JsonUtility.FromJson<Library>(source.text).profiles) curves.Add(p.name,p);
                loaded = source;
            }
            motion = curves[profile];
            Effect = effect;
            start = transform.position = anchor;
            this.water = water;
            waterLandingX = landingX;
            this.floor = floor + (water ? .24f : .025f);
            direction = index % 2 == 0 ? 1 : -1;
            spread = width;
            sinks = (profile == "sink" && effect == "deflated_ring") || profile == "bubbles" || profile == "pop";
            gameObject.AddComponent<SortingGroup>().sortingOrder = order;
        }

        public void Add(Sprite sprite,Vector3 position,Quaternion rotation,Vector3 scale,int order)
        {
            var part = new GameObject("Part").AddComponent<SpriteRenderer>();
            part.transform.SetParent(transform,false);
            part.transform.SetPositionAndRotation(position,rotation);
            part.transform.localScale = scale;
            part.sprite = sprite;
            part.sortingOrder = order;
            layers.Add(part);
        }

        public void AddCollapsedRing(Sprite source, Vector3 position, float width, int order)
        {
            // The upper quarter of the supplied ring has stray pixels above the rubber.
            Rect rect = source.rect;
            rect.height *= .74f;
            ringSlice = Sprite.Create(source.texture,rect,Vector2.one*.5f,source.pixelsPerUnit,0,SpriteMeshType.FullRect);
            float scale = width/ringSlice.bounds.size.x;
            Add(ringSlice,position,Quaternion.identity,new Vector3(scale,scale*.65f,1),order);
        }

        void Update()
        {
            if (motion == null) return;
            age += Time.deltaTime;
            if (!sinks)
            {
                if (drop == null)
                {
                    var end = motion.frames[motion.frames.Length-1];
                    // Keep authored travel and spin. Leave room for the head on the right.
                    float dxEnd = motion.name == "arm" ? -.62f : end.x*direction*spread*.68f;
                    if (ringSlice) dxEnd = -.38f;
                    if (waterLandingX.HasValue)
                        dxEnd = waterLandingX.Value - start.x + Mathf.Clamp(dxEnd,-.2f,.12f);
                    drop = new DropMotion(transform,layers,floor,motion.name,dxEnd,ringSlice ? -15f : end.angle*direction*.74f,water:water);
                }
                if (drop.Sample(age)) Destroy(gameObject);
                return;
            }
            if (age >= motion.duration) { Destroy(gameObject); return; }
            var frames = motion.frames;
            int i = Mathf.Min((int)(age * motion.fps),frames.Length-2);
            var a = frames[i];
            var b = frames[i+1];
            float u = Mathf.InverseLerp(a.time,b.time,age);
            float dx = Mathf.Lerp(a.x,b.x,u)*direction*spread;
            float dy = Mathf.Lerp(a.y,b.y,u);
            // The ring floats briefly, then slips below the surface within its lane.
            float angle = direction*Mathf.Lerp(a.angle,b.angle,u);
            if (water && ringSlice)
            {
                dx = Mathf.Clamp(dx, -.14f, .14f);
                dy = -.11f * Mathf.SmoothStep(0,1,age/motion.duration) + .035f*Mathf.Sin(9*age);
                angle *= .14f;
            }
            transform.position = start + new Vector3(dx,dy,0);
            transform.rotation = Quaternion.Euler(0,0,angle);
            transform.localScale = new Vector3(Mathf.Lerp(a.scaleX,b.scaleX,u),Mathf.Lerp(a.scaleY,b.scaleY,u),1);
            var tint = new Color(1,1,1,Mathf.Lerp(a.alpha,b.alpha,u));
            foreach (var part in layers) part.color = tint;
        }
    }
}
