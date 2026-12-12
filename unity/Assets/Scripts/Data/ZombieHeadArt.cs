using System;
using UnityEngine;

namespace PlantTouchZombie.Data
{
    // Shared across instances. Rectangles are in pixels from the lower left.
    public sealed class ZombieHeadArt : ScriptableObject
    {
        [Serializable] public sealed class Layer
        {
            public Sprite source;
            public Vector2 origin, size, offset;
            public float height;
            public float Height => height > 0 ? height : size.y;
            [NonSerialized] Sprite slice;
            public Sprite Image
            {
                get
                {
                    if (!source) return null;
                    if (!slice)
                    {
                        slice = Sprite.Create(source.texture,new Rect(origin,size),Vector2.one*.5f,size.y,0,SpriteMeshType.FullRect);
                        slice.name = source.name;
                        slice.hideFlags = HideFlags.HideAndDontSave;
                    }
                    return slice;
                }
            }
        }

        public Layer skull, neck, collar, back, front, tube;
        // Optional shared face, keeping the rig's original neck and collar anchors.
        public ZombieHeadArt faceStyle;
        // Stage 1 A/B use the same collar track and interchangeable equipment.
        public enum FaceOption { A, B, Olive }
        public FaceOption variant;
        public Layer wide, dentFront, dentBack, olive;
        public Vector2[] collars;
        public float[] inkScale;
        public float basicUnit, basicNeckUnit, rigNeckUnit, coneRadius, bucketRadius, coneAngle, coneHeight;
        public Vector2 coneOffset;
        public bool Classic => basicUnit>0;
        public bool UseOlive => Classic && variant==FaceOption.Olive && olive?.source != null;
        public Layer Selected => UseOlive ? olive : Classic && variant==FaceOption.B ? wide : skull;
        public Vector2 MarkCenter => UseOlive ? new Vector2(-13,18) : sign;
        // Match the midtone of PvZ_FlagHead (109,124,95) from the olive texture (120,131,101).
        public Color SkinTint => UseOlive ? new Color(109f/120,124f/131,95f/101) : Color.white;
        public float Ink(int index,float radius) => (radius-3)*inkScale[Mathf.Clamp(index,0,inkScale.Length-1)];
        public int bodyIndex;
        public float units, safeRadius, swimTilt, tubeScale;
        public Vector2 sign, neckBase, bodyOffset, swimOffset;

        public Vector3 MarkOffset => (sign-skull.offset)/skull.size.y;
        public float MarkSize => 2*safeRadius/skull.size.y;
        public void Pose(SpriteRenderer layer,Layer art,Vector3 point,Quaternion rotation,float scale,Color tint)
        {
            var tr = layer.transform;
            tr.SetLocalPositionAndRotation(point+rotation*(Vector3)(art.offset*scale),rotation);
            tr.localScale = Vector3.one*(scale*art.size.y*(art==tube ? tubeScale : 1));
            layer.color=tint;
        }
    }
}
