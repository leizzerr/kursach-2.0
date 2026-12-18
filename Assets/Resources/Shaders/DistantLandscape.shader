Shader "IronSeraph/Distant Landscape"
{
    Properties
    {
        _Color ("Terrain color", Color) = (0.2, 0.25, 0.3, 1)
        _ArenaHaze ("Arena haze", Range(0, 1)) = 0
        _WinterTerrain ("Snow on terrain", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "ArenaSnowCoverage.cginc"

            fixed4 _Color;
            half _ArenaHaze, _WinterTerrain;

            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Input v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.vertex);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                half distanceFade = smoothstep(75.0, 215.0, length(world.xz));
                half valley = 1.0 - smoothstep(4.0, 36.0, world.y);
                half3 normal = UnityObjectToWorldNormal(v.normal);
                half exposure = saturate(dot(normal, half3(-0.21, 0.35, 0.91)) * .5 + .5);
                half3 shaded = _Color.rgb * lerp(.69, 1.15, exposure);
                if (_WinterTerrain > .01h)
                {
                    half ridgeSnow = smoothstep(.30h, .79h, normal.y) *
                        smoothstep(2.0, 18.0, world.y + (RoadSnowNoise(world.xz * .088) - .5h) * 11.0h);
                    half3 ridgeColor = IsGammaSpace() ? half3(.72, .79, .88) : half3(.477, .587, .748);
                    shaded = lerp(shaded, ridgeColor, ridgeSnow * _WinterTerrain);
                }
                half3 air = IsGammaSpace() ? half3(0.42, 0.40, 0.48) : half3(0.148, 0.133, 0.196);
                o.color = lerp(shaded, air, (0.25 + 0.30 * distanceFade) * (0.32 + 0.68 * valley));
                half aerial = smoothstep(32.0, 195.0, distance(_WorldSpaceCameraPos.xz, world.xz));
                half finalHaze = _ArenaHaze * aerial * lerp(.38, .67, valley);
                half3 duskMist = IsGammaSpace() ? half3(.437, .465, .709) : half3(.160, .183, .461);
                o.color = lerp(o.color, duskMist, finalHaze);
                return o;
            }

            fixed4 frag(Varyings i) : SV_Target
            {
                return fixed4(i.color, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
