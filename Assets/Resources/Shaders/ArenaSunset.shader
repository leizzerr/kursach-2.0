Shader "IronSeraph/Arena Sunset"
{
    Properties
    {
        _SunDirection ("Sun direction", Vector) = (-.23, .38, 1, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _BLUE_HOUR
            #include "UnityCG.cginc"
            float4 _SunDirection;
            struct Input { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Input v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.ray = v.vertex.xyz;
                return o;
            }
            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float4 frag(Varyings i) : SV_Target
            {
                float3 ray=normalize(i.ray);
                float3 sun=normalize(_SunDirection.xyz);
                float alignment=saturate(dot(ray,sun));
                float height=saturate(ray.y);
                #if defined(_BLUE_HOUR)
                float3 horizon = lerp(float3(.127, .198, .482), float3(.435, .250, .634), alignment * alignment);
                float3 dusk = float3(.072, .105, .363);
                float3 zenith = float3(.017, .035, .170);
                float3 sky = lerp(horizon, dusk, smoothstep(0.0, .39, height));
                sky = lerp(sky, zenith, smoothstep(.25, .92, height));
                float glow = pow(alignment, 8.0);
                sky += float3(.147, .036, .131) * glow * (1.0 - smoothstep(.0, .43, height));
                #else
                float3 horizon = lerp(float3(.47,.23,.29), float3(.82,.40,.24), alignment * alignment);
                float3 dusk = float3(.265,.132,.293);
                float3 zenith = float3(.042,.072,.189);
                float3 sky = lerp(horizon, dusk, smoothstep(0.0,.36,height));
                sky = lerp(sky, zenith, smoothstep(.25,.87,height));
                float glow = pow(alignment, 8.0);
                sky += float3(.52,.237,.086) * glow * (1.0 - .72 * height);
                #endif
                float2 p = ray.xz / max(.09, ray.y + .18) * float2(3.8, 8.6);
                p.y += .34 * p.x;
                float cloud = noise(p) * .74 + noise(p * 2.15 + 7.4) * .26;
                float cloudBand = smoothstep(.035,.17,height) * (1.0 - smoothstep(.46,.81,height));
                float coverage = smoothstep(.47,.77,cloud) * cloudBand;
                #if defined(_BLUE_HOUR)
                float3 cloudTint = lerp(float3(.044, .041, .177), float3(.278, .136, .377), glow);
                sky = lerp(sky, cloudTint, coverage * .54);
                #else
                float3 cloudTint = lerp(float3(.078,.076,.164), float3(.43,.182,.175), glow);
                sky = lerp(sky, cloudTint, coverage * .77);
                sky += float3(.94,.46,.20) * pow(alignment, 78.0) * .44;
                sky += float3(1.7,1.08,.62) * smoothstep(.99967,.99989,alignment);
                #endif
                return float4(sky,1);
            }
            ENDCG
        }
    }
}
