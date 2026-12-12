using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.AnimationSample
{
    // Purely visual. Work in world units so heavy and light rigs share a lane floor.
    public sealed class DropMotion
    {
        readonly Transform root;
        readonly Quaternion rotation;
        readonly Vector3 center, pivot, initialScale;
        readonly float floor, flight, travel, spin, bounce, radius, roll, gravity, lift;
        readonly bool flutters;
        readonly SpriteRenderer shadow;
        readonly IList<SpriteRenderer> pieces;
        readonly bool cropped, water;
        static Sprite softOval;
        // Stretch only the airborne trajectory. Keep the same arc and ground response.
        const float FlightDurationScale = 1.25f;
        public const float Hold = .68f, Fade = .42f;
        public float SettledAt => flight + bounce;
        public bool Resting { get; private set; }

        public static float Recoil(float progress)
        {
            // Fast compression, then a small counter-swing before returning to stride.
            float t = Mathf.Clamp01(progress);
            return t < .22f ? 1 - Mathf.Pow(1-t/.22f,3) :
                t < .72f ? Mathf.SmoothStep(1,-.13f,(t-.22f)/.5f) : Mathf.SmoothStep(-.13f,0,(t-.72f)/.28f);
        }

        public DropMotion(Transform root, IList<SpriteRenderer> pieces, float floor, string kind,
            float travel, float spin, bool cropped = false, bool water = false)
        {
            this.root = root;
            this.floor = floor;
            this.pieces = pieces;
            this.cropped = cropped;
            this.water = water;
            rotation = root.rotation;
            initialScale = root.localScale;
            var box = pieces[0].bounds;
            if (kind != "head")
                for (int i=1;i<pieces.Count;i++) box.Encapsulate(pieces[i].bounds);
            center = cropped ? root.position : box.center;
            pivot = root.position-center;
            radius = cropped ? .19f : Mathf.Clamp(Mathf.Min(box.extents.x,box.extents.y)*.9f,.025f,.42f);
            bool heavy = kind=="heavy" || kind=="frame";
            bool hard = kind=="metal" || kind=="wheel" || kind=="hat";
            flutters = kind=="paper" || kind=="cloth" || kind=="rope";
            gravity = flutters ? 5.2f : 13.5f;
            lift = kind=="hat" ? 2.45f : heavy ? .45f : kind=="head" ? 1.35f : 1.65f;
            flight = FlightDurationScale * (lift + Mathf.Sqrt(lift*lift + 2*gravity*Mathf.Max(0,center.y-floor-radius)))/gravity;
            bounce = flutters ? .09f : hard ? .31f : heavy ? .13f : .21f;
            roll = kind=="wheel" ? .42f : hard ? .16f : heavy || flutters ? .025f : .09f;
            this.travel = travel;
            this.spin = spin;
            if (kind=="arm" && pieces.Count>1)
            {
                // Align wrist and elbow with the ground rather than planting a hand upright.
                Vector3 axis = pieces[1].bounds.center-pieces[0].bounds.center;
                float angle = Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg;
                this.spin = 180*Mathf.Round((angle+spin)/180)-angle;
            }
            if (!water) shadow = Shadow(pieces[0]);
        }

        internal static Sprite SoftOval()
        {
            if (!softOval)
            {
                const int n=32;
                var tex = new Texture2D(n,n,TextureFormat.RGBA32,false) { hideFlags=HideFlags.HideAndDontSave, wrapMode=TextureWrapMode.Clamp };
                for(int y=0;y<n;y++) for(int x=0;x<n;x++)
                {
                    float a = Mathf.Clamp01(1-new Vector2((x+.5f)/16-1,(y+.5f)/16-1).sqrMagnitude);
                    tex.SetPixel(x,y,new Color(0,0,0,a*a));
                }
                tex.Apply(false,true);
                softOval = Sprite.Create(tex,new Rect(0,0,n,n),Vector2.one*.5f,n,0,SpriteMeshType.FullRect);
                softOval.hideFlags=HideFlags.HideAndDontSave;
            }
            return softOval;
        }

        static SpriteRenderer Shadow(SpriteRenderer first)
        {
            var r = new GameObject("Contact shadow").AddComponent<SpriteRenderer>();
            r.sprite=SoftOval();
            r.sortingLayerID=first.sortingLayerID;
            var group=first.GetComponentInParent<UnityEngine.Rendering.SortingGroup>();
            r.sortingOrder=(group ? group.sortingOrder : first.sortingOrder)-1;
            return r;
        }

        public void Dispose()
        {
            if (shadow) Object.Destroy(shadow.gameObject);
        }

        public bool Sample(float seconds)
        {
            float t = Mathf.Clamp01(seconds/flight);
            float b = Mathf.Clamp01((seconds-flight)/bounce);
            float after = seconds-SettledAt;
            Resting = after>=0;
            float alpha = 1-Mathf.SmoothStep(0,1,(after-Hold)/Fade);
            float settle = 1-(1-b)*(1-b);
            float x = travel*t + Mathf.Sign(travel)*roll*settle;
            if (flutters) x += .11f*Mathf.Sin(3*Mathf.PI*t)*Mathf.Sin(Mathf.PI*t);
            float angle = spin*(.91f*t + .09f*settle);
            float squash = Mathf.Sin(2*Mathf.PI*b)*(1-b)*.10f;
            root.localScale = Vector3.Scale(initialScale,new Vector3(1+squash,1-squash,1));
            var turn = Quaternion.Euler(0,0,angle);
            float airTime = Mathf.Min(seconds,flight) / FlightDurationScale;
            float y = center.y + lift*airTime - .5f*gravity*airTime*airTime;
            var position = new Vector3(center.x+x,Mathf.Max(floor+radius,y),center.z) + turn*pivot;
            root.SetPositionAndRotation(position,turn*rotation);
            // Correct for tilted, off-centre sprites (particularly forearm + hand and shields).
            float bottom = cropped ? position.y-radius : pieces[0].bounds.min.y;
            if (!cropped)
                for (int i=1;i<pieces.Count;i++) bottom=Mathf.Min(bottom,pieces[i].bounds.min.y);
            float arc = water ? 0 : bounce*bounce*gravity*.5f*b*(1-b);
            float target = floor+arc;
            float dy = Mathf.Lerp(Mathf.Max(0,target-bottom),target-bottom,Mathf.SmoothStep(0,1,(t-.78f)/.22f));
            root.position += Vector3.up*dy;
            if (water)
            {
                float sink = Mathf.SmoothStep(0,1,(seconds-flight)/.65f);
                root.position += Vector3.down * (sink * (radius+.13f));
                alpha = 1-sink;
            }
            else
            {
                float proximity = 1/(1+3*Mathf.Max(0,bottom+dy-floor));
                shadow.transform.position = new Vector3(center.x+x,floor,center.z);
                shadow.transform.localScale = new Vector3(.16f+radius*2.9f,.06f+radius*.48f,1);
                shadow.color = new Color(1,1,1,.52f*alpha*proximity);
            }
            for(int i=0;i<pieces.Count;i++)
            {
                var c=pieces[i].color;
                c.a=alpha;
                pieces[i].color=c;
            }
            return water ? seconds>=flight+.65f : after>=Hold+Fade;
        }
    }
}
