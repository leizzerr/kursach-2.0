Shader "IronSeraph/Arena City Haze"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _WinterRoadSurface ("Winter ground coating", Range(0, 1)) = 0
        [HideInInspector] _WinterRoofSurface ("Winter roof coating", Range(0, 1)) = 0
        [HideInInspector] _SignShake ("Impacted sign area", Vector) = (0, 0, 0, 0)
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma target 3.0
        #pragma editor_sync_compilation
        #pragma surface surf ArenaToon fullforwardshadows exclude_path:deferred exclude_path:prepass finalcolor:ApplyHaze vertex:MoveSign addshadow

        #include "ArenaSnowCoverage.cginc"

        half4 _Color;
        half _WinterRoadSurface, _WinterRoofSurface;
        half4 _EmissionColor;
        float4 _SignShake;
        float4 _IronSeraphCityPulse;

        void MoveSign(inout appdata_full vertex)
        {
            if (abs(_SignShake.w) < .0001) return;
            float3 world = mul(unity_ObjectToWorld, vertex.vertex).xyz;
            float fade = 1.0 - smoothstep(17.0, 43.0, distance(world.xz, _SignShake.xz));
            vertex.vertex.xyz += mul((float3x3)unity_WorldToObject, float3(0, _SignShake.w * fade, 0));
        }

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
        };

        half4 LightingArenaToon(SurfaceOutput s, half3 lightDir, half atten)
        {
            half facing = saturate(dot(s.Normal, lightDir));
            // Narrow transitions keep the drawn bands readable without shimmering at their edges.
            half midtone = smoothstep(.08h, .19h, facing);
            half highlight = smoothstep(.50h, .63h, facing);
            half direct = .46h * midtone + .39h * highlight;
            return half4(s.Albedo * _LightColor0.rgb * (direct * atten), s.Alpha);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = _Color.rgb;
            if (_WinterRoadSurface > .01h)
                o.Albedo = ApplyArenaRoadSnow(o.Albedo, IN.worldPos, IN.worldNormal.y, _WinterRoadSurface);
            if (_WinterRoofSurface > .01h)
                o.Albedo = ApplyArenaRoofSnow(o.Albedo, IN.worldPos, IN.worldNormal.y, _WinterRoofSurface);
            o.Alpha = 1;
            o.Emission = _EmissionColor.rgb;
        }

        void ApplyHaze(Input IN, SurfaceOutput o, inout fixed4 color)
        {
            float distanceToCity = distance(IN.worldPos.xz, _WorldSpaceCameraPos.xz);
            half lowerAir = 1.0h - smoothstep(6.0, 36.0, IN.worldPos.y);
            half haze = smoothstep(22.0, 114.0, distanceToCity) * lerp(.56h, .74h, lowerAir);
            #ifdef UNITY_PASS_FORWARDADD
                color.rgb *= 1.0h - haze;
            #else
                half3 tint = IsGammaSpace() ? half3(.437, .465, .709) : half3(.160, .183, .461);
                color.rgb = lerp(color.rgb, tint, haze);
                if (_IronSeraphCityPulse.w > 0.0)
                {
                    float radius = _IronSeraphCityPulse.w;
                    float delta = radius - distance(IN.worldPos.xz, _IronSeraphCityPulse.xz);
                    half front = smoothstep(-4.0, 1.0, delta) * (1.0 - smoothstep(3.0, 18.0, delta));
                    half fade = 1.0 - smoothstep(43.0, 85.0, radius);
                    half3 flash = IsGammaSpace() ? half3(.60, .28, .095) : half3(.47, .18, .045);
                    color.rgb += flash * (front * fade);
                }
            #endif
        }
        ENDCG
    }
    FallBack "Standard"
}
