// Cave dome for A7_Start (ActMoodLightingBuilder.RunA7): the inside of a huge cavern drawn around the whole level in
// place of a sky. The mesh (Assets/Meshes/Mood/A7_Cave_Dome.asset) is a voxel shell of cube rock with stalactites,
// stalagmites and ledges; vertex colour rgb = rock albedo (alpha 0) or crystal glow colour (alpha 1).
// Rock is lit by a fake hemisphere (cold from above, a faint warm bounce from below), plus a warm glow from the lit
// level in the middle on the faces that look at it, darkened toward the ceiling and hazed into the fog colour with
// distance. Crystals glow (HDR, slow pulse) and keep some of their colour through the haze.
// Unity fog is not applied (the dome sits past where the scene fog would swallow it), no shadows, no depth passes.
Shader "CoopGame/Cave Dome"
{
    Properties
    {
        _RockTint ("Rock Tint", Color) = (1, 1, 1, 1)
        _UpLight ("Light on up-facing faces", Color) = (0.10, 0.12, 0.15, 1)
        _SideLight ("Light on walls", Color) = (0.06, 0.065, 0.075, 1)
        _DownLight ("Light on down-facing faces (bounce)", Color) = (0.07, 0.05, 0.04, 1)
        [Header(Glow from the level)]
        _GlowCenter ("Glow Centre (world)", Vector) = (0, 30, 0, 0)
        _GlowColor ("Glow Colour", Color) = (1, 0.55, 0.3, 1)
        _GlowStrength ("Glow Strength", Range(0, 2)) = 0.2
        _GlowRange ("Glow Range (m)", Float) = 300
        [Header(Depth)]
        _DarkStartY ("Ceiling Darkening Start (world y)", Float) = 60
        _DarkEndY ("Ceiling Darkening End (world y)", Float) = 200
        _TopDarken ("Ceiling Brightness", Range(0, 1)) = 0.35
        _HazeColor ("Haze Colour (= fog colour)", Color) = (0.03, 0.04, 0.05, 1)
        _HazeStart ("Haze Start (m)", Float) = 60
        _HazeEnd ("Haze End (m)", Float) = 420
        _HazeMax ("Haze Max", Range(0, 1)) = 0.75
        [Header(Crystals)]
        _CrystalIntensity ("Crystal Intensity (HDR)", Range(0, 10)) = 2.5
        _CrystalPulse ("Crystal Pulse", Range(0, 1)) = 0.25
        _CrystalHaze ("Crystal Haze Share", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+400" }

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

            CBUFFER_START(UnityPerMaterial)
                half4 _RockTint, _UpLight, _SideLight, _DownLight, _GlowColor, _HazeColor;
                float4 _GlowCenter;
                half _GlowStrength, _TopDarken, _HazeMax, _CrystalIntensity, _CrystalPulse, _CrystalHaze;
                float _GlowRange, _DarkStartY, _DarkEndY, _HazeStart, _HazeEnd;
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

            float Hash31(float3 p) { p = frac(p * 0.1031); p += dot(p, p.yzx + 33.33); return frac((p.x + p.y) * p.z); }

            half4 frag(Varyings i) : SV_Target
            {
                float3 P = i.positionWS;
                float3 N = normalize(i.normalWS);
                float camDist = length(P - _WorldSpaceCameraPos);
                half haze = saturate((camDist - _HazeStart) / max(1, _HazeEnd - _HazeStart)) * _HazeMax;

                if (i.color.a > 0.5)
                {
                    // Crystal: glow colour, slow pulse per cluster (hash of a coarse cell so a cluster pulses together).
                    half ph = Hash31(floor(P / 12.0)) * 6.2831853;
                    half pulse = 1 + _CrystalPulse * sin(_Time.y * 0.9 + ph);
                    half facing = 0.65 + 0.35 * saturate(abs(dot(N, normalize(_WorldSpaceCameraPos - P))));
                    half3 cc = i.color.rgb * _CrystalIntensity * pulse * facing;
                    return half4(lerp(cc, _HazeColor.rgb, haze * _CrystalHaze), 1);
                }

                half3 light = _UpLight.rgb * saturate(N.y) + _DownLight.rgb * saturate(-N.y) + _SideLight.rgb * (1 - abs(N.y));
                float3 toG = _GlowCenter.xyz - P;
                float gd = length(toG);
                half g = saturate(dot(N, toG / max(gd, 1e-3))) * _GlowStrength * pow(saturate(1 - gd / max(1, _GlowRange)), 2);
                light += _GlowColor.rgb * g;
                half3 col = i.color.rgb * _RockTint.rgb * light;
                col *= lerp(1, _TopDarken, smoothstep(_DarkStartY, _DarkEndY, P.y));
                return half4(lerp(col, _HazeColor.rgb, haze), 1);
            }
            ENDHLSL
        }
    }
}
