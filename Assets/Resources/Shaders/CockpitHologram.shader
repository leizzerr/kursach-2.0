Shader "IronSeraph/CockpitHologram"
{
    Properties
    {
        _Color ("Tint", Color) = (0.1, 0.83, 0.72, 1)
        [HideInInspector] _BootReveal ("Reveal mode and progress", Vector) = (0, 1, 0, 0)
        [HideInInspector] _BootX ("Reveal horizontal coordinate", Vector) = (0, 0, 0, 0)
        [HideInInspector] _BootY ("Reveal vertical coordinate", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 revealPosition : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float4 _Color;
            float4 _BootReveal, _BootX, _BootY;
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                float4 world = mul(unity_ObjectToWorld, v.vertex);
                o.revealPosition = float2(dot(world, _BootX), dot(world, _BootY));
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                if (_BootReveal.x < .5 || _BootReveal.y >= 1.0) return _Color;
                float2 panelCoordinate = i.revealPosition;
                float at = _BootReveal.x < 1.5 ? panelCoordinate.y * .5 + .5 : max(abs(panelCoordinate.x), abs(panelCoordinate.y));
                if (_BootReveal.x > 2.5) at = 1.0 - saturate(at);
                float remaining = _BootReveal.y - at;
                clip(remaining);
                float trail = 1.0 - smoothstep(0.0, .12, remaining);
                float4 color = _Color;
                color.rgb = lerp(color.rgb, float3(.96, .95, 1.0), trail * .34);
                color.a *= smoothstep(0.0, .04, remaining);
                return color;
            }
            ENDCG
        }
    }
}
