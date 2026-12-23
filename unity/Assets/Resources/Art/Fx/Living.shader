// Живая картинка истории: места из _Area качаются на _Push, огни _Fire мерцают и освещают всё рядом, по _Mist ползёт туман.
// Точки и размеры — доли картинки, x слева, y снизу. Размеры массивов совпадают с StoryPicture.
Shader "Keepers/Living"
{
    Properties
    {
        _MainTex ("Картинка", 2D) = "white" {}
        _Mist ("Туман: середина, половина высоты, густота", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off ZTest Always Cull Off Lighting Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #define MOVES 6
            #define FIRES 3
            #define TALL 0.5625 // ширина картинки к высоте: круг света остаётся круглым
            sampler2D _MainTex; float4 _Area[MOVES], _Push[MOVES], _Fire[FIRES], _Mist;
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct input { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            v2f vert (input v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; o.uv = v.uv; return o; }

            float hash (float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 7.13); }
            float noise (float2 p)
            {
                float2 c = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(c), hash(c + float2(1, 0)), f.x), lerp(hash(c + float2(0, 1)), hash(c + float2(1, 1)), f.x), f.y);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y; float2 uv = i.uv;
                for (int m = 0; m < MOVES; m++)
                {
                    float2 d = (i.uv - _Area[m].xy) / _Area[m].zw;
                    uv -= _Push[m].xy * (exp(-dot(d, d)) * sin(t * _Push[m].z + _Push[m].w));
                }
                half3 c = tex2D(_MainTex, uv).rgb;
                for (int k = 0; k < FIRES; k++)
                {
                    float2 d = (i.uv - _Fire[k].xy) / float2(_Fire[k].z, _Fire[k].z * TALL);
                    float flicker = 0.4 + 0.18 * sin(t * 7 + k * 2.1) + 0.1 * sin(t * 17 + k);
                    c += (c + 0.12) * half3(1, 0.5, 0.14) * (exp(-dot(d, d)) * flicker * _Fire[k].w);
                }
                float2 drift = float2(i.uv.x * 3 + t * 0.09, i.uv.y * 9);
                float band = (i.uv.y - _Mist.x) / _Mist.y, fog = noise(drift) * 0.65 + noise(drift * 2.3 + float2(t * 0.07, 5)) * 0.35;
                c = lerp(c, half3(0.62, 0.72, 0.82), saturate(exp(-band * band) * fog * fog * _Mist.z));
                return fixed4(c, i.color.a);
            }
            ENDCG
        }
    }
}
