Shader "MobileTacticalFPS/DesertSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.12, 0.14, 0.30, 1)
        _HorizonColor ("Horizon Color", Color) = (0.86, 0.56, 0.38, 1)
        _GroundColor ("Ground Haze Color", Color) = (0.40, 0.28, 0.26, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.86, 0.56, 1)
        _SunDirection ("Sun Direction", Vector) = (0.35, 0.42, 0.84, 0)
        _SunSize ("Sun Disc Size", Range(0.001, 0.12)) = 0.0024
        _SunGlow ("Sun Glow", Range(0.0, 6.0)) = 0.85
        _CloudColor ("Cloud Color", Color) = (0.94, 0.72, 0.58, 1)
        _CloudCover ("Cloud Cover", Range(0.0, 1.0)) = 0.42
        _CloudOpacity ("Cloud Opacity", Range(0.0, 1.0)) = 0.55
        _Exposure ("Exposure", Range(0.2, 2.0)) = 1.0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            float4 _ZenithColor;
            float4 _HorizonColor;
            float4 _GroundColor;
            float4 _SunColor;
            float4 _CloudColor;
            float4 _SunDirection;
            float _SunSize;
            float _SunGlow;
            float _CloudCover;
            float _CloudOpacity;
            float _Exposure;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = i.dir * rsqrt(max(dot(i.dir, i.dir), 1e-8));
                float h = saturate(dir.y);

                // Clean stylized graphic gradient: golden-peach horizon -> dusty coral mid -> twilight indigo zenith.
                float tSmooth = pow(max(h, 1e-4), 0.44);
                float tBand = lerp(tSmooth, floor(tSmooth * 14.0) / 14.0, 0.18);
                float3 midColor = lerp(_HorizonColor.rgb, _CloudColor.rgb, 0.42);
                float3 sky = lerp(_HorizonColor.rgb, midColor, smoothstep(0.0, 0.34, tBand));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.24, 1.0, tBand));

                // Subtle lower ground haze below the mountain horizon.
                float below = saturate(-dir.y);
                sky = lerp(sky, _GroundColor.rgb, smoothstep(0.0, 0.28, below));

                // Warm horizon band focused along the sun azimuth behind the faceted ridges.
                float3 sunDir = _SunDirection.xyz * rsqrt(max(dot(_SunDirection.xyz, _SunDirection.xyz), 1e-8));
                float2 dirXZ = dir.xz;
                float2 sunXZ = sunDir.xz;
                float horizDot = max(0.0, dot(
                    dirXZ / max(length(dirXZ), 1e-4),
                    sunXZ / max(length(sunXZ), 1e-4)));
                float azimGlow = pow(max(1.0 - h, 1e-4), 4.8) * (0.30 + 0.70 * pow(max(horizDot, 1e-4), 2.8));
                sky += lerp(_HorizonColor.rgb, _SunColor.rgb, 0.65) * azimGlow * 0.46 * _Exposure;

                // Crisp geometric stylized sun disc + 2 subtle concentric solar halo rings.
                float s = saturate(dot(dir, sunDir));
                float sunR = max(_SunSize, 0.0018);
                float disc = smoothstep(1.0 - sunR, 1.0 - sunR * 0.72, s);
                float haloInner = smoothstep(1.0 - sunR * 5.2, 1.0 - sunR * 4.5, s) * 0.14;
                float haloOuter = smoothstep(1.0 - sunR * 12.5, 1.0 - sunR * 11.2, s) * 0.065;
                float softGlow = pow(max(s, 1e-4), 30.0) * _SunGlow * 0.65 + pow(max(s, 1e-4), 6.5) * 0.14;
                sky += _SunColor.rgb * (disc * 1.35 + haloInner + haloOuter + softGlow) * _Exposure;

                return fixed4(sky, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
