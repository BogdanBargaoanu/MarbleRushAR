// Transparent surface that is invisible except where virtual objects cast shadows,
// so the marble track appears to shadow the real table in the camera feed.
Shader "MarbleRush/ShadowCatcher"
{
    Properties
    {
        _Color ("Shadow Color", Color) = (0,0,0,1)
        _Strength ("Shadow Strength", Range(0,1)) = 0.55
    }
    SubShader
    {
        // Rendered with opaques (before transparents) so it is part of the shadow-receiving pass.
        Tags { "Queue"="AlphaTest+49" "RenderType"="Opaque" "IgnoreProjector"="True" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"

            fixed4 _Color;
            half _Strength;

            struct v2f
            {
                float4 pos : SV_POSITION;
                SHADOW_COORDS(0)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed atten = SHADOW_ATTENUATION(i);
                return fixed4(_Color.rgb, (1 - atten) * _Strength);
            }
            ENDCG
        }
    }
    Fallback "VertexLit"
}
