Shader "IronSeraph/Cockpit Panorama"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Exterior camera", 2D) = "black" {}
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

            sampler2D _MainTex;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 screenPosition : TEXCOORD0;
            };

            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.screenPosition = ComputeScreenPos(o.position);
                return o;
            }

            fixed4 frag(Varyings i) : SV_Target
            {
                return tex2Dproj(_MainTex, UNITY_PROJ_COORD(i.screenPosition));
            }
            ENDCG
        }
    }
}
