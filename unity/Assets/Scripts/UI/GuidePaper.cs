using UnityEngine;
using UnityEngine.UI;

namespace PlantTouchZombie.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public class GuidePaper : Image
    {
        internal static Sprite ButtonSkin(bool primary)
        {
            return primary
                ? PvZHudSkin.Rounded("guideGreen",96,24,6,new Color32(114,182,49,255),
                    new Color32(47,113,27,255),new Color32(37,68,15,255),.2f,false)
                : PvZHudSkin.Rounded("guideWood",96,18,5,new Color32(153,89,46,255),
                    new Color32(95,48,22,255),new Color32(72,39,19,255),.12f,true);
        }

        // Deterministic, torn paper edges. Keep gameplay's random sequence intact.
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var size = rectTransform.rect.size;
            System.Random random;
            const int nx=38, ny=20;
            for (int layer=0; layer<3; layer++)
            {
                random = new System.Random(17);
                int start = vh.currentVertCount;
                for (int y=0; y<=ny; y++)
                for (int x=0; x<=nx; x++)
                {
                    float u=x/(float)nx, v=y/(float)ny;
                    float jitter=(float)random.NextDouble();
                    float dx=(float)random.NextDouble()-.5f;
                    var p = new Vector2((u-.5f)*size.x+dx*17,(v-.5f)*size.y+(jitter-.5f)*16);
                    var c = Color.Lerp(new Color32(233,186,111,255),new Color32(255,240,186,255),
                        Mathf.Clamp01(Mathf.Min(u,1-u,v,1-v)*14)*.83f+.17f*jitter);
                    if (layer==0) {p.y-=18; c=new Color32(31,17,6,146);}
                    if (layer==1) {p+=new Vector2((u-.5f)*10,(v-.5f)*10); c=new Color32(72,39,19,255);}
                    vh.AddVert(p,c,Vector2.zero);
                    if (x==0 || y==0) continue;
                    int k=start+y*(nx+1)+x;
                    vh.AddTriangle(k-nx-2,k-1,k);
                    vh.AddTriangle(k-nx-2,k,k-nx-1);
                }
            }
        }
    }
}
