using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    // Landmarks are measured on the project's 1400 x 600 backgrounds, from top left.
    internal sealed class HouseEntry
    {
        readonly Camera camera;
        readonly SpriteRenderer scene;
        readonly bool pool, roof;
        readonly GameObject layers = new GameObject("House entrance");
        readonly List<Mesh> slices = new List<Mesh>();
        readonly Vector3 cameraStart;
        readonly float sizeStart;
        readonly Transform door;
        readonly Vector3 hinge;
        internal const float Pace = .5f;

        public HouseEntry(SpriteRenderer scene, Camera camera, int map)
        {
            this.scene = scene;
            this.camera = camera;
            cameraStart = camera.transform.position;
            sizeStart = camera.orthographicSize;
            pool = map == 3 || map == 4;
            roof = map == 5;
            layers.transform.SetParent(scene.transform, false);
            if (roof)
            {
                Slice(0,0,new[]{new Vector2(0,0),new Vector2(152,0),new Vector2(217,340),
                    new Vector2(195,600),new Vector2(0,600)},300,Color.white);
                return;
            }

            // Each scan line is (height from top, left jamb, right jamb). The knob
            // projects beyond the leaf, so a triangle fan would pull wall pixels into it.
            var rows = pool ? new Vector3[] {
                new(159,88,89), new(222,67,99), new(280,50,109), new(307,40,105),
                new(342,49,99), new(353,52,97), new(415,70,85), new(445,79,80)
            } : new Vector3[] {
                new(236,115,121), new(240,111,127), new(247,106,131),
                new(257,102,134), new(270,99,137), new(283,97,140),
                new(284,97,145), new(288,97,147), new(292,97,146),
                new(295,97,142), new(310,98,145), new(330,102,149),
                new(350,107,145), new(380,116,135), new(411,125,126)
            };
            int x = pool ? 40 : 98, y = pool ? 307 : 310;
            hinge = new Vector3(pool ? .283f : .267f,-1,0).normalized;
            var panel = new Vector2[rows.Length*2];
            var jamb = new Vector2[panel.Length+4];
            jamb[0] = Vector2.zero;
            jamb[1] = new Vector2(rows[0].y,0);
            for (int i=0;i<rows.Length;i++)
            {
                var row = rows[i];
                panel[i*2] = new Vector2(row.y-x,row.x-y);
                panel[i*2+1] = new Vector2(row.z-x,row.x-y);
                jamb[i*2+2] = new Vector2(0,row.x);
                jamb[i*2+3] = new Vector2(row.y,row.x);
            }
            jamb[jamb.Length-2] = new Vector2(0,600);
            jamb[jamb.Length-1] = new Vector2(rows[rows.Length-1].y,600);
            var opening = (Vector2[])panel.Clone();
            if (!pool)
            {
                // The closed-door handle is baked into the background. Restore the wood
                // behind it from the adjacent jamb, keeping the handle on the moving leaf.
                Slice(139,282,new Vector2[]{new(0,0),new(9,0),new(9,14),new(0,14)},
                    -99,Color.white,sampleOffset:new Vector2(9,0)).name = "Jamb behind handle";
                for (int i=1;i<opening.Length;i+=2)
                {
                    float rowY = y + opening[i].y;
                    if (rowY > 283 && rowY < 295)
                        opening[i].x = Mathf.Lerp(140,142,(rowY-283)/12f)-x;
                }
            }
            Slice(x,y,opening,-98,Color.black,true).name = "Dark interior";
            door = Slice(x,y,panel,-97,Color.white,true);
            door.name = "Hinged door";
            Slice(0,0,jamb,300,Color.white,true).name = "Front wall";
        }

        Transform Slice(int x, int y, Vector2[] edge, int order, Color tint, bool strip = false,
            Vector2 sampleOffset = default)
        {
            var sprite = scene.sprite;
            var rect = sprite.rect;
            var tex = sprite.texture;
            var unit = new Vector2(rect.width/1400f, -rect.height/600f);
            var vertices = new Vector3[edge.Length];
            var uv = new Vector2[edge.Length];
            var colors = new Color[edge.Length];
            var origin = new Vector2(x,y);
            for (int i = 0; i < edge.Length; i++)
            {
                vertices[i] = Vector2.Scale(edge[i],unit)/sprite.pixelsPerUnit;
                Vector2 sample = Vector2.Scale(origin+edge[i]+sampleOffset,unit);
                uv[i] = new Vector2((rect.x+sample.x)/tex.width,(rect.yMax+sample.y)/tex.height);
                colors[i] = tint;
            }
            var triangles = new int[(edge.Length-2)*3];
            for (int i=0; i<edge.Length-2; i++)
            {
                bool reverse = strip && i%2==1;
                triangles[i*3]=strip ? i : 0;
                triangles[i*3+1]=reverse ? i+2 : i+1;
                triangles[i*3+2]=reverse ? i+1 : i+2;
            }
            var piece = new Mesh { vertices=vertices, uv=uv, colors=colors, triangles=triangles };
            slices.Add(piece);
            var renderer = new GameObject("Entrance layer").AddComponent<MeshRenderer>();
            renderer.transform.SetParent(layers.transform,false);
            renderer.transform.localPosition = (new Vector2(0,rect.height) + Vector2.Scale(origin,unit) - sprite.pivot)/sprite.pixelsPerUnit;
            renderer.gameObject.AddComponent<MeshFilter>().sharedMesh = piece;
            renderer.sharedMaterial = scene.sharedMaterial;
            var props = new MaterialPropertyBlock();
            props.SetTexture("_MainTex", tex);
            renderer.SetPropertyBlock(props);
            renderer.sortingLayerID = scene.sortingLayerID;
            renderer.sortingOrder = order;
            return renderer.transform;
        }

        public IEnumerator Play(ZombieController zombie)
        {
            var start = zombie.transform.position;
            var step = roof ? new Vector3(-4.91f,-.72f,0)
                : pool ? new Vector3(-5.74f,-.92f,0) : new Vector3(-5.32f,-.79f,0);
            // Cross the lawn edge before changing rows along the path.
            var corner = new Vector3(Mathf.Min(start.x,-4.74f),zombie.GroundY,0);
            // Enter diagonally across the mat, lifting the feet along the floor's perspective.
            var inside = roof ? new Vector3(-6.6f,step.y,0)
                : pool ? new Vector3(-7.36f,-.24f,0) : new Vector3(-6.84f,-.31f,0);
            float approach = .55f + Vector3.Distance(corner,step)*.45f;
            float duration = approach + 1.15f;
            Vector3 scale = zombie.transform.localScale;
            float fit = zombie.IsBoss || zombie.Data.zombieType == Data.ZombieType.Gargantuar ? .55f : .83f;
            for (float t=0; zombie && t<duration; t+=Time.deltaTime*Pace)
            {
                float u = Mathf.Clamp01((t-approach)/1.15f);
                var point = t < .55f ? Vector3.Lerp(start,corner,t/.55f)
                    : t < approach ? Vector3.Lerp(corner,step,(t-.55f)/(approach-.55f))
                    : Vector3.Lerp(step,inside,u);
                zombie.ApproachHouse(point,roof ? 0 : u);
                float atMat = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,approach+.24f,t));
                zombie.transform.localScale = scale * (roof ? Mathf.Lerp(1,.72f,u) : Mathf.Lerp(1,fit,atMat));
                if (door)
                {
                    float open = Mathf.SmoothStep(0,1,Mathf.InverseLerp(approach-.57f,approach-.06f,t));
                    door.localRotation = Quaternion.AngleAxis(90*open,hinge);
                }
                if (camera)
                {
                    float zoom = Mathf.SmoothStep(0,1,t/(approach+.25f));
                    float size = Mathf.Lerp(sizeStart,1.55f,zoom);
                    camera.orthographicSize = size;
                    var focus = new Vector3(-7+size*camera.aspect,step.y+.7f,cameraStart.z);
                    var view = Vector3.Lerp(cameraStart,focus,zoom);
                    // Pan ahead of the zoom so the hinge is in frame before the door opens.
                    view.x = Mathf.Lerp(cameraStart.x,focus.x,Mathf.SmoothStep(0,1,t/Mathf.Max(.4f,approach-.48f)));
                    view.x = Mathf.Max(view.x,scene.bounds.min.x + size*camera.aspect);
                    camera.transform.position = view;
                }
                yield return null;
            }
            if (zombie) zombie.gameObject.SetActive(false);
            if (door)
            {
                for (float t=0;t<.46f;t+=Time.deltaTime)
                {
                    door.localRotation = Quaternion.AngleAxis(Mathf.SmoothStep(90,0,t/.46f),hinge);
                    yield return null;
                }
            }
            layers.SetActive(false);
        }

        public void Dispose()
        {
            if (camera)
            {
                camera.transform.position = cameraStart;
                camera.orthographicSize = sizeStart;
                if (camera.TryGetComponent<CameraFitter2D>(out var fitter)) fitter.ApplyFit();
            }
            if (layers) { layers.SetActive(false); Object.Destroy(layers); }
            foreach (var slice in slices) Object.Destroy(slice);
        }
    }
}
