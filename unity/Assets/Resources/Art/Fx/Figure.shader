// Фигура на сцене боя: дышит и чуть покачивается, снизу стоит твёрдо. _White — белая вспышка от удара.
// Движение считает видеокарта: холст Unity при этом не пересобирается.
Shader "Keepers/Figure"
{
    Properties
    {
        _MainTex ("Картинка", 2D) = "white" {}
        _White ("Вспышка", Range(0, 1)) = 0
        _Breath ("Размах дыхания", Float) = 0.012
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
            sampler2D _MainTex; fixed _White; float _Breath;
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct input { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            v2f vert (input v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; o.uv = v.uv; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y; float2 uv = i.uv;
                uv.y *= 1 + _Breath * (1 + sin(t * 1.9));
                uv.x += _Breath * 0.8 * sin(t * 0.85) * uv.y * uv.y;
                fixed4 c = tex2D(_MainTex, uv) * i.color;
                c.rgb = lerp(c.rgb, fixed3(1, 0.96, 0.88), _White);
                return c;
            }
            ENDCG
        }
    }
}
