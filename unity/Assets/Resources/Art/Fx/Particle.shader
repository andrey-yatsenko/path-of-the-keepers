// Частицы поверх интерфейса. Один шейдер на всё: _Add = 0 — обычная прозрачность (дым, камни), 1 — чистый свет (искры, пламя).
Shader "Keepers/Particle"
{
    Properties
    {
        _MainTex ("Раскадровка", 2D) = "white" {}
        _Add ("Свечение", Range(0, 1)) = 0
        _Bright ("Яркость", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One OneMinusSrcAlpha
        ZWrite Off ZTest Always Cull Off Lighting Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; fixed _Add; half _Bright;
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct input { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            v2f vert (input v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; o.uv = v.uv; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                return fixed4(c.rgb * c.a * _Bright, c.a * (1 - _Add));
            }
            ENDCG
        }
    }
}
