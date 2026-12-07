// Animated world-space grid for detected AR planes and the playfield build area.
Shader "MarbleRush/PlaneGrid"
{
    Properties
    {
        _Color ("Color", Color) = (0.4,0.75,1,0.6)
        _CellSize ("Cell Size (m)", Float) = 0.05
        _LineWidth ("Line Width", Range(0.005,0.2)) = 0.05
        _FillAlpha ("Fill Alpha", Range(0,1)) = 0.12
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -1, -1

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _CellSize;
            float _LineWidth;
            float _FillAlpha;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.world.xz / _CellSize;
                float2 g = abs(frac(uv - 0.5) - 0.5) / fwidth(uv);
                float lineMask = 1 - saturate(min(g.x, g.y) - _LineWidth * 10);
                // Slow radial pulse makes the scan state feel "alive".
                float pulse = 0.75 + 0.25 * sin(_Time.y * 2.5 - length(i.world.xz) * 12);
                float a = max(lineMask * pulse, _FillAlpha) * _Color.a;
                return fixed4(_Color.rgb, a);
            }
            ENDCG
        }
    }
}
