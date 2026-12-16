// The mystic book (A1 mysterious item): the Stylized Low Poly look (vertex colours, alpha = shine) made into polished,
// glowing gold. Shiny parts get a metallic gold gloss (tinted highlights and environment reflections), and the whole
// object glows in HDR like the old Actor_MysteryItem cube (Lit, emission 1.6/0.6/2.4), so it blooms. A soft glint band
// sweeps across it (object space, so it moves with the book) and the glow breathes a little.
Shader "CoopGame/Mystic Gold"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _ShadowColor ("Shadow Color", Color) = (0.45, 0.4, 0.6, 1)
        _RampSoftness ("Light/Shadow Edge Softness", Range(0.01, 1)) = 0.35
        _AmbientStrength ("Ambient Strength", Range(0, 2)) = 1
        [Header(Gold Gloss)]
        _GoldColor ("Gold (highlights, reflections)", Color) = (1, 0.78, 0.32, 1)
        _Gloss ("Gloss Power", Range(4, 256)) = 90
        _SpecStrength ("Gloss Strength", Range(0, 6)) = 3
        _Sheen ("Broad Sheen", Range(0, 2)) = 0.6
        _Reflection ("Environment Reflection", Range(0, 2)) = 0.9
        _BaseShine ("Shine of non-metal parts", Range(0, 1)) = 0.25
        _RimStrength ("Gold Rim", Range(0, 2)) = 0.6
        [Header(Glow)]
        [HDR] _EmissionColor ("Glow Color (HDR)", Color) = (1.7, 1.15, 0.3, 1)
        _BodyGlow ("Glow of non-metal parts (0..1 of the gold parts)", Range(0, 1)) = 0.3
        _AlbedoGlow ("Own colour glow", Range(0, 2)) = 0.35
        _Pulse ("Glow Pulse", Range(0, 1)) = 0.15
        _PulseSpeed ("Pulse Speed", Float) = 1.6
        [Header(Glint)]
        [HDR] _GlintColor ("Glint Color (HDR)", Color) = (2.6, 2.0, 0.9, 1)
        _GlintWidth ("Glint Width (m)", Range(0.01, 0.5)) = 0.08
        _GlintPeriod ("Glint Repeat (m)", Float) = 1.6
        _GlintSpeed ("Glint Speed (m/s)", Float) = 0.45
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _ShadowColor, _GoldColor, _EmissionColor, _GlintColor;
                half _RampSoftness, _AmbientStrength, _Gloss, _SpecStrength, _Sheen, _Reflection, _BaseShine, _RimStrength;
                half _BodyGlow, _AlbedoGlow, _Pulse, _PulseSpeed;
                float _GlintWidth, _GlintPeriod, _GlintSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half4 color : TEXCOORD2; float fog : TEXCOORD3; float3 positionOS : TEXCOORD4; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.positionOS = v.positionOS.xyz;
                return o;
            }

            half Ramp(half ndl) { return smoothstep(0.5 - _RampSoftness * 0.5, 0.5 + _RampSoftness * 0.5, ndl * 0.5 + 0.5); }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 albedo = i.color.rgb * _BaseColor.rgb;
                half metal = i.color.a;                       // 1 = gold, ~0.1 leather, 0 pages / backing
                half shine = max(metal, _BaseShine * step(0.001, metal + Luminance(albedo)));
                half3 specTint = lerp(_GoldColor.rgb, albedo * 1.6 + _GoldColor.rgb * 0.2, metal);   // gold-tinted highlights

                Light main = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = dot(n, main.direction);
                half lit = Ramp(ndl) * main.shadowAttenuation;
                half3 direct = lerp(_ShadowColor.rgb * 0.35, 1, lit) * main.color;
                float3 h = normalize(main.direction + viewDir);
                half nh = saturate(dot(n, h));
                half3 spec = (pow(nh, _Gloss) * _SpecStrength + pow(nh, 8) * _Sheen * metal) * shine * lit * main.color;

                #if defined(_ADDITIONAL_LIGHTS) || USE_CLUSTER_LIGHT_LOOP
                InputData inputData = (InputData)0; inputData.positionWS = i.positionWS; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    uint li = lightIndex;
                {
                    Light l = GetAdditionalLight(li, i.positionWS, half4(1, 1, 1, 1));
                    half a = l.distanceAttenuation * l.shadowAttenuation;
                    half r = Ramp(dot(n, l.direction));
                    half lnh = saturate(dot(n, normalize(l.direction + viewDir)));
                    direct += l.color * a * r;
                    spec += l.color * a * r * (pow(lnh, _Gloss) * _SpecStrength + pow(lnh, 8) * _Sheen * metal) * shine;
                }
                LIGHT_LOOP_END
                #endif

                half3 ambient = SampleSH(n) * _AmbientStrength;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                ambient *= ao.indirectAmbientOcclusion; direct *= ao.directAmbientOcclusion;
                #endif

                // polished metal: the surroundings reflected in gold, strongest at grazing angles
                half nv = saturate(dot(n, viewDir));
                half fres = pow(1 - nv, 4);
                half3 env = GlossyEnvironmentReflection(reflect(-viewDir, n), 0.25h, 1.0h);
                half3 refl = env * _GoldColor.rgb * _Reflection * shine * (0.35 + 0.65 * fres) * (0.4 + 0.6 * metal);

                half3 color = albedo * (direct + ambient * lerp(_ShadowColor.rgb, 1, 0.5)) * (1 - 0.5 * metal);
                color += spec * specTint + refl + fres * _RimStrength * _GoldColor.rgb * (0.3 + 0.7 * metal);

                // glow like the old mystery cube: gold parts fully, the rest dimmer; breathing; a glint sweeping across
                half pulse = 1 + _Pulse * sin(_Time.y * _PulseSpeed * 6.2832);
                half3 glow = _EmissionColor.rgb * lerp(_BodyGlow, 1, metal) * pulse + albedo * _AlbedoGlow;
                float d = dot(i.positionOS, normalize(float3(0.7, 1, 0.25))) - _Time.y * _GlintSpeed;
                float m = abs(frac(d / _GlintPeriod) - 0.5) * _GlintPeriod;   // distance to the nearest band centre
                half glint = saturate(1 - m / _GlintWidth);
                glow += _GlintColor.rgb * glint * glint * (0.25 + 0.75 * shine);
                color += glow;

                color = MixFog(color, i.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
