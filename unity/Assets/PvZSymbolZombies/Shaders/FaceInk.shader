Shader "PvZ Symbols/Unlit Sprite Ink"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Toggle] _WhiteToAlpha ("Remove white paper", Float) = 0
        [PerRendererData] _InkColor ("Ink Color", Color) = (0,0,0,1)
        [PerRendererData] _InkExpand ("Ink expansion in source texels", Range(0, 3)) = 0
        [PerRendererData] _HidePassenger ("Hide Gargantuar Passenger", Float) = 0
        [PerRendererData] _FaceEnlarge ("Face growth", Float) = 1
        [PerRendererData] _FaceWarp0 ("Main face UV center and radius", Vector) = (0,0,0,0)
        [PerRendererData] _FaceWarp1 ("Passenger face UV center and radius", Vector) = (0,0,0,0)
        [PerRendererData] _HeadRect ("Head rectangle UV bounds", Vector) = (0,0,0,0)
        [PerRendererData] _HeadMode ("Head mask: normal, detached, removed", Float) = 0
        [PerRendererData] _BakedSymbol ("Symbols baked into body", Float) = 0
        [PerRendererData] _TrimCockpit ("Hide static legs below cockpit", Float) = 0
        [PerRendererData] _SymbolsHidden ("Hide baked face symbols", Float) = 0
        [PerRendererData] _FaceTintStrength ("Baked face ink tint strength", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            float _WhiteToAlpha;
            fixed4 _InkColor;
            float _HidePassenger;
            float _InkExpand;
            float _FaceEnlarge;
            float4 _FaceWarp0;
            float4 _FaceWarp1;
            float4 _HeadRect;
            float _HeadMode;
            float _BakedSymbol;
            float _SymbolsHidden;
            float _TrimCockpit;
            float _FaceTintStrength;
            float2 GrowFaceUV(float2 uv, float4 face)
            {
                if (face.z <= 0.0 || face.w <= 0.0) return uv;
                float distance = length((uv - face.xy) / face.zw);
                float inverseScale = lerp(1.0 / _FaceEnlarge, 1.0, smoothstep(1.8, 3.0, distance));
                return face.xy + (uv - face.xy) * inverseScale;
            }
            fixed InkAt(float2 uv)
            {
                fixed4 sample = tex2D(_MainTex, uv);
                return sample.a * (1.0 - dot(sample.rgb, fixed3(0.299, 0.587, 0.114)));
            }
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 bodyUV = i.uv;
                if (_TrimCockpit > 0.5 && abs(bodyUV.x - 0.5) < 0.30 && bodyUV.y < 0.337)
                    discard;
                if (_WhiteToAlpha < 0.5 && _FaceEnlarge > 1.0)
                {
                    bodyUV = GrowFaceUV(bodyUV, _FaceWarp0);
                    bodyUV = GrowFaceUV(bodyUV, _FaceWarp1);
                }
                fixed4 c = tex2D(_MainTex, bodyUV);
                if (_BakedSymbol > 0.5)
                {
                    float mainFace = length((bodyUV - _FaceWarp0.xy) / max(_FaceWarp0.zw, float2(0.0001, 0.0001)));
                    float otherFace = length((bodyUV - _FaceWarp1.xy) / max(_FaceWarp1.zw, float2(0.0001, 0.0001)));
                    if (min(mainFace, otherFace) < 0.88)
                    {
                        if (_SymbolsHidden > 0.5)
                        {
                            c.rgb = fixed3(0.57, 0.57, 0.57);
                        }
                        else if (_FaceTintStrength > 0.001)
                        {
                            fixed inkMask = smoothstep(0.18, 0.55, 1.0 - dot(c.rgb, fixed3(0.299, 0.587, 0.114)));
                            c.rgb = lerp(c.rgb, _InkColor.rgb, inkMask * _FaceTintStrength);
                        }
                    }
                }
                // Animated face signs already have transparent backgrounds.
                if (_WhiteToAlpha < 0.5 && _InkExpand > 0.0)
                {
                    float2 delta = _MainTex_TexelSize.xy * _InkExpand;
                    c.a = max(c.a, max(tex2D(_MainTex, i.uv + float2(delta.x,0)).a,
                                       tex2D(_MainTex, i.uv - float2(delta.x,0)).a));
                    c.a = max(c.a, max(tex2D(_MainTex, i.uv + float2(0,delta.y)).a,
                                       tex2D(_MainTex, i.uv - float2(0,delta.y)).a));
                    c.rgb = 0;
                }
                if (_WhiteToAlpha > 0.5)
                {
                    // The supplied icons are black ink on opaque white RGB images.
                    // Remove only the white paper at rendering time; keep PNGs unchanged.
                    fixed ink = InkAt(i.uv);
                    if (_InkExpand > 0.0)
                    {
                        float2 d = _MainTex_TexelSize.xy * _InkExpand;
                        ink = max(ink, InkAt(i.uv + float2(d.x, 0)));
                        ink = max(ink, InkAt(i.uv - float2(d.x, 0)));
                        ink = max(ink, InkAt(i.uv + float2(0, d.y)));
                        ink = max(ink, InkAt(i.uv - float2(0, d.y)));
                        ink = max(ink, InkAt(i.uv + d));
                        ink = max(ink, InkAt(i.uv - d));
                        ink = max(ink, InkAt(i.uv + float2(d.x, -d.y)));
                        ink = max(ink, InkAt(i.uv + float2(-d.x, d.y)));
                    }
                    c.a *= ink;
                    c.rgb = _InkColor.rgb;
                    c.a *= _InkColor.a;
                }
                // Authored for the original 1172x1342 Gargantuar PNG; leaves the basket behind.
                // Normalized UVs preserve this cutout if an Android importer resizes the texture.
                if (_HidePassenger > 0.5)
                {
                    float2 pixel = float2(bodyUV.x * 1172.0, (1.0 - bodyUV.y) * 1342.0);
                    float edge = lerp(205.0, 305.0, saturate((pixel.x - 600.0) / 170.0));
                    edge -= 35.0 * saturate((pixel.x - 840.0) / 120.0);
                    c.a *= 1.0 - step(600.0, pixel.x) * step(pixel.y, edge);
                }
                float head = step(_HeadRect.x, i.uv.x) * step(i.uv.x, _HeadRect.z)
                    * step(_HeadRect.y, i.uv.y) * step(i.uv.y, _HeadRect.w);
                if (_HeadMode > 0.5 && _HeadMode < 1.5) c.a *= head;
                if (_HeadMode > 1.5) c.a *= 1.0 - head;
                return c * i.color;
            }
            ENDCG
        }
    }
}
