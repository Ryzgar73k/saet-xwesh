Shader "MobileTacticalFPS/SearchlightBeam"
{
    Properties
    {
        _Color ("Beam Color", Color) = (1.0, 0.90, 0.68, 0.34)
        _Intensity ("Intensity", Range(0.1, 4.0)) = 1.25
        _EdgeSoftness ("Silhouette Softness", Range(0.1, 6.0)) = 1.6
        _DepthFade ("Scene Depth Fade (m)", Range(0.05, 4.0)) = 0.9
        _NearFade ("Source Fade", Range(0.0, 0.3)) = 0.03
        _FarFade ("Far Fade", Range(0.0, 0.5)) = 0.22
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+20"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SearchlightBeam"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _EdgeSoftness;
                half _DepthFade;
                half _NearFade;
                half _FarFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionVS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float4 screenPos : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.positionVS = positionInputs.positionVS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 1e-5);
                float rawDepth = SampleSceneDepth(screenUV);
                // Fallback to 1.0 when the URP Depth Texture is disabled or cleared on mobile tiers.
                float depthFade = 1.0;
                #if UNITY_REVERSED_Z
                    if (rawDepth > 0.00001)
                #else
                    if (rawDepth > 0.00001 && rawDepth < 0.99999)
                #endif
                {
                    float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float fragEyeDepth = -input.positionVS.z;
                    float depthDelta = sceneEyeDepth - fragEyeDepth;
                    depthFade = saturate(depthDelta / max(_DepthFade, 0.001));
                }

                // Softly fade the cone where it meets real scene geometry (no clip() to preserve mobile Early-Z).
                float3 rawView = GetWorldSpaceViewDir(input.positionWS);
                float3 viewDirWS = rawView * rsqrt(max(dot(rawView, rawView), 1e-8));
                float3 nrmWS = input.normalWS * rsqrt(max(dot(input.normalWS, input.normalWS), 1e-8));
                float facing = saturate(dot(nrmWS, viewDirWS));
                float silhouette = pow(max(facing, 1e-4), _EdgeSoftness);

                float along = input.uv.y;
                float nearFade = smoothstep(0.0, max(_NearFade, 0.001), along);
                float farFade = 1.0 - smoothstep(1.0 - max(_FarFade, 0.001), 1.0, along) * 0.75;
                // A subtle bright dust band close to the source keeps the emitter readable.
                float sourceGlow = lerp(1.35, 0.85, saturate(along));

                half alpha = _Color.a * silhouette * depthFade * nearFade * farFade;
                half3 color = _Color.rgb * _Intensity * sourceGlow;
                // Attenuate additive haze in distance fog while keeping beams readable in pre-dawn mist.
                half fogAtten = saturate(1.0 - ComputeFogIntensity(input.fogFactor) * 0.52);
                return half4(color * fogAtten, saturate(alpha * fogAtten));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
