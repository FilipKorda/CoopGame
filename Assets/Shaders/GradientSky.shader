// Gradient sky for the island acts (A4 evening, A5 night). Drawn on the big sky dome mesh ("Style Test Island/Island_Glow")
// in place of its fogged glow material, so the sky gets a real gradient instead of the flat fog colour.
// Colour by view direction: below the horizon = _BelowColor (keep it equal to the fog colour so fogged far geometry blends in),
// a horizon band that warms up towards the main light, an upper sky and a zenith colour, a glow + disc around the
// main light direction (sun or moon), optional streaky clouds lit from the light side and optional twinkling stars.
// Optional (_MeshClouds, A6 morning): the cube clouds that are part of the Island_Glow dome mesh get their own lit colours.
// No fog, no shadows, no depth passes: the dome sits past the fog end anyway.
Shader "CoopGame/Gradient Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.16, 0.2, 0.42, 1)
        _UpperColor ("Upper Sky", Color) = (0.45, 0.42, 0.62, 1)
        _HorizonColor ("Horizon (away from the light)", Color) = (0.8, 0.55, 0.55, 1)
        _SunHorizonColor ("Horizon (towards the light)", Color) = (1, 0.62, 0.35, 1)
        _BelowColor ("Below Horizon (= fog colour)", Color) = (0.8, 0.55, 0.55, 1)
        _HorizonHeight ("Horizon Height (dir.y)", Range(-0.2, 0.2)) = 0
        _HorizonBand ("Horizon Band Height", Range(0.01, 1)) = 0.18
        _UpperBand ("Upper Band Height", Range(0.05, 1)) = 0.5
        _SunwardSpread ("Horizon Warmth Spread (power)", Range(0.5, 16)) = 2
        [Header(Light Glow)]
        _GlowColor ("Glow Colour", Color) = (1, 0.6, 0.3, 1)
        _GlowPower ("Glow Tightness", Range(1, 256)) = 12
        _GlowStrength ("Glow Strength", Range(0, 4)) = 0.8
        _HaloPower ("Wide Halo Tightness", Range(0.5, 32)) = 3
        _HaloStrength ("Wide Halo Strength", Range(0, 2)) = 0.25
        _DiscColor ("Disc Colour (HDR)", Color) = (4, 2.6, 1.6, 1)
        _DiscSize ("Disc Size (degrees)", Range(0, 10)) = 2.2
        _DiscSoftness ("Disc Edge Softness", Range(0.001, 1)) = 0.2
        _LightDirFallback ("Light Direction Fallback (towards the light)", Vector) = (-0.6, 0.15, -0.8, 0)
        [Header(Clouds)]
        _CloudCover ("Cloud Cover", Range(0, 1)) = 0.4
        _CloudLitColor ("Cloud Lit Colour", Color) = (1, 0.7, 0.55, 1)
        _CloudShadeColor ("Cloud Shade Colour", Color) = (0.45, 0.35, 0.5, 1)
        _CloudScale ("Cloud Scale", Range(0.5, 20)) = 4
        _CloudStretch ("Cloud Horizontal Stretch", Range(1, 12)) = 5
        _CloudHeight ("Cloud Band Top (dir.y)", Range(0.02, 1)) = 0.35
        _CloudSpeed ("Cloud Drift", Range(0, 0.05)) = 0.004
        [Header(Stars)]
        _StarDensity ("Star Density", Range(0, 1)) = 0
        _StarBrightness ("Star Brightness", Range(0, 8)) = 2
        _StarScale ("Star Grid", Range(50, 600)) = 260
        _StarTwinkle ("Star Twinkle", Range(0, 1)) = 0.5
        [Header(Mesh Clouds)]
        [Toggle] _MeshClouds ("Shade Mesh Clouds (off = they take the sky colour)", Float) = 0
        _MeshCloudLit ("Mesh Cloud Lit Colour", Color) = (1, 0.95, 0.85, 1)
        _MeshCloudShade ("Mesh Cloud Shade Colour", Color) = (0.62, 0.68, 0.8, 1)
        _MeshCloudRim ("Mesh Cloud Sun Rim", Range(0, 4)) = 0.8
        _MeshCloudHazeStart ("Mesh Cloud Haze Start (m)", Float) = 150
        _MeshCloudHazeEnd ("Mesh Cloud Haze End (m)", Float) = 600
        _MeshCloudHazeMax ("Mesh Cloud Haze Max", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+400" "PreviewType" = "Skybox" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _UpperColor, _HorizonColor, _SunHorizonColor, _BelowColor, _GlowColor, _DiscColor;
                half4 _CloudLitColor, _CloudShadeColor;
                float4 _LightDirFallback;
                half _HorizonHeight, _HorizonBand, _UpperBand, _SunwardSpread, _GlowPower, _GlowStrength, _HaloPower, _HaloStrength;
                half _DiscSize, _DiscSoftness, _CloudCover, _CloudScale, _CloudStretch, _CloudHeight, _CloudSpeed;
                half _StarDensity, _StarBrightness, _StarScale, _StarTwinkle;
                half4 _MeshCloudLit, _MeshCloudShade;
                half _MeshClouds, _MeshCloudRim, _MeshCloudHazeMax;
                float _MeshCloudHazeStart, _MeshCloudHazeEnd;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }
            float Fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 4; k++) { s += a * Noise(p); p = p * 2.03 + 17.1; a *= 0.5; } return s; }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.positionWS - _WorldSpaceCameraPos);
                float3 L = _MainLightPosition.xyz;
                if (dot(L, L) < 0.01 || _MainLightPosition.w > 0.5) L = _LightDirFallback.xyz;
                L = normalize(L);

                float h = d.y - _HorizonHeight;
                // Horizon colour turns warmer on the side of the light (azimuth only).
                float2 dh = normalize(d.xz + 1e-5), lh = normalize(L.xz + 1e-5);
                half sunward = pow(saturate(dot(dh, lh) * 0.5 + 0.5), _SunwardSpread);
                half3 horizon = lerp(_HorizonColor.rgb, _SunHorizonColor.rgb, sunward);
                half3 sky = lerp(horizon, _UpperColor.rgb, smoothstep(0, _HorizonBand, h));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(_HorizonBand * 0.5, _UpperBand, h));

                // Cube clouds that are part of the dome mesh (vertex alpha 0; the dome itself has alpha ~0.02): lit from the
                // main light side, a bright rim when seen against the light, hazed into the sky colour with distance.
                if (_MeshClouds > 0.5 && i.color.a < 0.01 && i.color.r > 0.05)   // r check: meshes without vertex colours are not clouds
                {
                    float3 N = normalize(i.normalWS);
                    half lit = saturate(dot(N, L) * 0.6 + 0.4 + saturate(N.y) * 0.25);
                    half3 cc = lerp(_MeshCloudShade.rgb, _MeshCloudLit.rgb, lit);
                    half rim = pow(1 - saturate(abs(dot(N, d))), 3) * pow(saturate(dot(d, L)), 4) * _MeshCloudRim;
                    cc += _GlowColor.rgb * rim;
                    float dist = length(i.positionWS - _WorldSpaceCameraPos);
                    half haze = saturate((dist - _MeshCloudHazeStart) / max(1, _MeshCloudHazeEnd - _MeshCloudHazeStart)) * _MeshCloudHazeMax;
                    return half4(lerp(cc, sky, haze), 1);
                }

                // Clouds: streaks in a band above the horizon (azimuth/elevation coordinates, stretched sideways).
                if (_CloudCover > 0.001)
                {
                    float az = atan2(d.x, d.z) / 6.2831853;
                    float el = saturate(h) / max(0.02, _CloudHeight);
                    float2 cp = float2(az * _CloudScale * 6.0 + _Time.y * _CloudSpeed, el * _CloudScale / _CloudStretch * 6.0);
                    float n = Fbm(cp + float2(0, Fbm(cp * 0.7) * 0.6));
                    half band = smoothstep(0.0, 0.08, h) * (1 - smoothstep(0.55, 1.0, el));
                    half c = smoothstep(1 - _CloudCover, 1 - _CloudCover + 0.25, n) * band;
                    half lit = saturate(dot(d, L) * 0.5 + 0.5);
                    half3 cloud = lerp(_CloudShadeColor.rgb, _CloudLitColor.rgb, lit * lit);
                    sky = lerp(sky, cloud, c);
                }

                // Stars (night): one per grid cell on a cube-ish projection, faded near the horizon.
                if (_StarDensity > 0.001)
                {
                    float3 ad = abs(d);
                    float2 sp = ad.y > ad.x && ad.y > ad.z ? d.xz / ad.y : ad.x > ad.z ? d.zy / ad.x : d.xy / ad.z;
                    sp += (ad.y > ad.x && ad.y > ad.z) ? (d.y > 0 ? 0 : 7) : ad.x > ad.z ? (d.x > 0 ? 13 : 19) : (d.z > 0 ? 29 : 37);
                    float2 g = sp * _StarScale * 0.5;
                    float2 cell = floor(g), f = frac(g) - 0.5;
                    float rnd = Hash21(cell);
                    float2 off = float2(Hash21(cell + 3.1), Hash21(cell + 7.7)) - 0.5;
                    float dist = length(f - off * 0.7);
                    half star = step(1 - _StarDensity * 0.35, rnd) * smoothstep(0.12, 0.0, dist);
                    half tw = lerp(1, 0.55 + 0.45 * sin(_Time.y * (2 + rnd * 5) + rnd * 40), _StarTwinkle);
                    sky += star * tw * _StarBrightness * (0.4 + 0.6 * frac(rnd * 13.7)) * smoothstep(0.02, 0.25, h);
                }

                // Glow around the light, a wide halo and the disc itself.
                half cosA = dot(d, L);
                sky += _GlowColor.rgb * pow(saturate(cosA), _GlowPower) * _GlowStrength;
                sky += _GlowColor.rgb * pow(saturate(cosA * 0.5 + 0.5), _HaloPower) * _HaloStrength * (1 - smoothstep(0, 0.6, abs(h)));
                float discCos = cos(radians(_DiscSize));
                float soft = (1 - discCos) * _DiscSoftness + 1e-5;
                half disc = smoothstep(discCos - soft, discCos + soft, cosA);
                sky = lerp(sky, _DiscColor.rgb, disc);

                // Below the horizon: fade into the fog colour so the fogged sea and far islands blend in.
                half below = smoothstep(0.0, -0.04, h);
                sky = lerp(sky, _BelowColor.rgb, below);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
