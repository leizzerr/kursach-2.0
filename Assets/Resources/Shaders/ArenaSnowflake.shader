Shader "IronSeraph/Arena Snowflake"
{
    Properties
    {
        [HideInInspector] _GroundBurst ("Ground burst", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Input
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                half2 uv : TEXCOORD0;
                half2 fade : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half _GroundBurst;

            Varyings vert(Input v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv * 2.0h - 1.0h;
                o.color = v.color;
                half eyeDepth = -UnityObjectToViewPos(v.vertex).z;
                half groundHeight = mul(unity_ObjectToWorld, v.vertex).y;
                half heightFade = lerp(smoothstep(.05h, .70h, groundHeight),
                    smoothstep(.02h, .14h, groundHeight), _GroundBurst);
                o.fade.x = smoothstep(.70h, 2.25h, eyeDepth) * heightFade;
                o.fade.x *= 1.0h - .55h * smoothstep(13.0h, 19.0h, eyeDepth);
                // Nearby flakes can show their arms. At a distance they read as soft specks.
                o.fade.y = (1.0h - smoothstep(3.2h, 7.5h, eyeDepth)) * (1.0h - _GroundBurst);
                return o;
            }

            fixed4 frag(Varyings i) : SV_Target
            {
                half2 uv = i.uv;
                half radiusSquared = dot(uv, uv);
                half soft = 1.0h - smoothstep(.09h, .98h, radiusSquared);
                half armDistance = min(abs(uv.y),
                    min(abs(dot(uv, half2(.866h, .5h))), abs(dot(uv, half2(.866h, -.5h)))));
                half arms = (1.0h - smoothstep(.026h, .13h, armDistance)) *
                    (1.0h - smoothstep(.57h, .92h, radiusSquared));
                half crystal = max(soft * .44h, arms);
                half shape = lerp(soft, crystal, i.fade.y * .72h);
                return fixed4(i.color.rgb, i.color.a * shape * i.fade.x);
            }
            ENDCG
        }
    }
}
