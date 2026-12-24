Shader "MobileTacticalFPS/DesertSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.10, 0.28, 0.55, 1)
        _HorizonColor ("Horizon Color", Color) = (0.82, 0.70, 0.54, 1)
        _GroundColor ("Ground Haze Color", Color) = (0.56, 0.46, 0.34, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.93, 0.76, 1)
        _SunDirection ("Sun Direction", Vector) = (0.35, 0.42, 0.84, 0)
        _SunSize ("Sun Disc Size", Range(0.001, 0.12)) = 0.028
        _SunGlow ("Sun Glow", Range(0.0, 6.0)) = 1.35
        _CloudColor ("Cloud Color", Color) = (1.0, 0.96, 0.90, 1)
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

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * valueNoise(p);
                    p = p * 2.03 + 17.1;
                    a *= 0.5;
                }
                return v;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = saturate(dir.y);

                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(h, 0.36));

                float below = saturate(-dir.y);
                sky = lerp(sky, _GroundColor.rgb, smoothstep(0.0, 0.30, below));

                float3 sunDir = normalize(_SunDirection.xyz);
                float s = saturate(dot(dir, sunDir));
                // Warm golden-peach horizon glow band concentrated toward the sun azimuth.
                float2 dirXZ = dir.xz;
                float2 sunXZ = sunDir.xz;
                float horizDot = max(0.0, dot(
                    dirXZ / max(length(dirXZ), 1e-4),
                    sunXZ / max(length(sunXZ), 1e-4)));
                float azimGlow = pow(1.0 - h, 5.5) * (0.35 + 0.65 * pow(horizDot, 3.0));
                sky += lerp(_HorizonColor.rgb, _SunColor.rgb, 0.62) * azimGlow * 0.42 * _Exposure;

                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.45, s);
                float glow = pow(s, 36.0) * _SunGlow + pow(s, 7.5) * 0.16;
                sky += _SunColor.rgb * (disc * 1.25 + glow) * _Exposure;

                // Crisp two-tone stylized painted cloud bands (cool plum tops vs warm sunlit undersides).
                float2 uv = dir.xz / max(0.12, dir.y + 0.12);
                uv = uv * 0.55 + 0.3;
                float cloudBase = fbm(uv * 2.0);
                float cloudDetail = fbm(uv * 5.8 + 3.7);
                float cloud = cloudBase * 0.78 + cloudDetail * 0.22;
                float cloudMaskShape = smoothstep(_CloudCover, _CloudCover + 0.055, cloud);

                float sunSample = fbm((uv + sunXZ * 0.04) * 2.0) * 0.78 + fbm((uv + sunXZ * 0.04) * 5.8 + 3.7) * 0.22;
                float litSide = saturate(0.5 + (cloud - sunSample) * 4.5);
                float3 cloudTop = _ZenithColor.rgb * 1.45;
                float3 cloudBottom = _CloudColor.rgb * (1.0 + 0.28 * pow(s, 3.0));
                float3 cloudCol = lerp(cloudTop, cloudBottom, litSide);

                float band = smoothstep(0.04, 0.14, dir.y) * (1.0 - smoothstep(0.50, 0.86, dir.y));
                float cloudMask = cloudMaskShape * band * _CloudOpacity;
                sky = lerp(sky, cloudCol, cloudMask);

                sky = lerp(sky, _HorizonColor.rgb * 1.08, pow(1.0 - h, 10.0) * 0.30);

                return fixed4(sky, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
