// Unlit translucent material with a fresnel rim, used for the green/red ghost preview
// and the faint fill of registered real objects.
Shader "MarbleRush/Ghost"
{
    Properties
    {
        _Color ("Color", Color) = (0.2,1,0.4,0.45)
        _Rim ("Rim Strength", Range(0,3)) = 1.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            half _Rim;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 viewDir : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.viewDir = WorldSpaceViewDir(v.vertex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float r = 1 - saturate(dot(normalize(i.normal), normalize(i.viewDir)));
                float pulse = 0.85 + 0.15 * sin(_Time.y * 6);
                fixed4 c = _Color;
                c.rgb += r * _Rim * 0.5;
                c.a = saturate(c.a * pulse + r * _Rim * c.a);
                return c;
            }
            ENDCG
        }
    }
}
