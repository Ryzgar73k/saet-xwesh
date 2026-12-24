Shader "MobileTacticalFPS/StylizedCloud"
{
    Properties
    {
        _TopColor ("Top Lit Color", Color) = (0.98, 0.80, 0.66, 1)
        _BottomColor ("Bottom Shade Color", Color) = (0.68, 0.46, 0.48, 1)
        _Opacity ("Opacity", Range(0.1, 1.0)) = 0.96
    }

    SubShader
    {
        Tags { "Queue"="Geometry+50" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        LOD 100

        Pass
        {
            Name "StylizedCloudForward"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _BottomColor;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half up = saturate(n.y * 0.65h + 0.35h);
                // Crisp stylized two-tone cloud facets floating above linear valley fog.
                half3 col = lerp(_BottomColor.rgb, _TopColor.rgb, smoothstep(0.18h, 0.72h, up));
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
