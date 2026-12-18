Shader "IronSeraph/Arena Asphalt"
{
    Properties
    {
        [NoScaleOffset] _AsphaltColor ("Asphalt color", 2D) = "gray" {}
        _TileSize ("Texture repeat (meters)", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma target 3.0
        #pragma editor_sync_compilation
        #pragma surface surf BlinnPhong fullforwardshadows
        #include "ArenaSnowCoverage.cginc"
        sampler2D _AsphaltColor;
        float _TileSize;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
        };

        void surf(Input IN, inout SurfaceOutput o)
        {
            float2 uv = IN.worldPos.xz / max(_TileSize, .01);
            half3 aggregate = tex2D(_AsphaltColor, uv).rgb;
            half grain = saturate(dot(aggregate, half3(.21h, .72h, .07h)) * 4.0h);
            half3 asphalt = lerp(half3(.048h, .054h, .079h), half3(.074h, .083h, .105h), grain);
            half3 snowed = ApplyArenaRoadSnow(asphalt, IN.worldPos, IN.worldNormal.y, .47h);
            float2 p = IN.worldPos.xz;
            half openRoad = 1.0h - smoothstep(.02h, .19h, dot(snowed - asphalt, half3(.21h, .72h, .07h)));
            half withinPlaza = 1.0h - smoothstep(29.65, 30.55, max(abs(p.x), abs(p.y)));
            half lowSurface = 1.0h - smoothstep(.08, .20, abs(IN.worldPos.y));
            half damp = smoothstep(.31h, .70h, RoadSnowNoise(p * float2(.51, .29) + 71.4));
            half sheen = damp * openRoad * withinPlaza * lowSurface * smoothstep(.72h, .94h, IN.worldNormal.y);
            o.Albedo = snowed * lerp(1.0h, .65h, sheen);
            o.Specular = .34h;
            o.Gloss = sheen * .29h;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
