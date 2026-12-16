// Stylized sea for the island acts with a mood grade (A4 evening, A5 night): same flat vertex-colour look and two-tone
// lighting as "CoopGame/Stylized Low Poly" (deep blue, turquoise shallows and foam stay as painted in the mesh), plus
// - a Fresnel sky reflection (horizon / zenith colours, warmer towards the main light), so the sea mirrors the sky grade;
// - a sun/moon glint path broken up by small animated ripple normals, and glints from extra lights (lanterns, fire);
// - optional ship water cut (_SHIP_WATER_CUT, ShipWaterCut.hlsl): pixels inside a ship hull are discarded in every pass.
// Used through per-act material copies only; the shared Island_Solid material is not touched.
Shader "CoopGame/Stylized Sea"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _ShadowColor ("Shadow Color", Color) = (0.45, 0.4, 0.6, 1)
        _RampSoftness ("Light/Shadow Edge Softness", Range(0.01, 1)) = 0.35
        _AmbientStrength ("Ambient Strength", Range(0, 2)) = 1
        [Header(Sky Reflection)]
        _ReflZenith ("Reflected Zenith", Color) = (0.2, 0.25, 0.45, 1)
        _ReflHorizon ("Reflected Horizon", Color) = (0.8, 0.55, 0.55, 1)
        _ReflSunColor ("Reflected Horizon Towards The Light", Color) = (1, 0.6, 0.35, 1)
        _ReflSunSpread ("Light-Side Spread (power)", Range(0.5, 16)) = 3
        _ReflStrength ("Reflection Strength", Range(0, 1)) = 0.6
        _ReflMin ("Reflection Looking Straight Down", Range(0, 1)) = 0.08
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 4
        [Header(Glint)]
        _GlintColor ("Glint Tint (x light colour)", Color) = (1, 0.9, 0.75, 1)
        _GlintGloss ("Glint Tightness", Range(4, 2048)) = 220
        _GlintStrength ("Glint Strength", Range(0, 20)) = 4
        _ExtraLightGlint ("Extra Lights Glint", Range(0, 4)) = 1
        _RippleScale ("Ripple Size (m)", Range(0.2, 20)) = 3
        _RippleStrength ("Ripple Strength", Range(0, 0.6)) = 0.12
        _RippleSpeed ("Ripple Speed", Range(0, 3)) = 0.6
        [Toggle(_SHIP_WATER_CUT)] _ShipWaterCut ("Ship Water Cut (sea tiles near a ship)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ShipWaterCut.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _ShadowColor, _ReflZenith, _ReflHorizon, _ReflSunColor, _GlintColor;
            half _RampSoftness, _AmbientStrength, _ReflSunSpread, _ReflStrength, _ReflMin, _FresnelPower;
            half _GlintGloss, _GlintStrength, _ExtraLightGlint, _RippleScale, _RippleStrength, _RippleSpeed, _ShipWaterCut;
        CBUFFER_END
        void SeaClip(float3 positionWS)
        {
            #if defined(_SHIP_WATER_CUT)
            ShipWaterCutClip(positionWS);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SHIP_WATER_CUT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half4 color : TEXCOORD2; float fog : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half Ramp(half ndl) { return smoothstep(0.5 - _RampSoftness * 0.5, 0.5 + _RampSoftness * 0.5, ndl * 0.5 + 0.5); }

            // Small crossing sine ripples -> a perturbed normal, so the glint becomes a broken path instead of one blob.
            float3 RippleNormal(float3 n, float3 p)
            {
                float2 q = p.xz / _RippleScale; float t = _Time.y * _RippleSpeed;
                float2 g = float2(0, 0);
                g += float2(0.8, 0.6) * cos(dot(q, float2(0.8, 0.6)) * 6.2 + t * 1.3);
                g += float2(-0.5, 0.86) * cos(dot(q, float2(-0.5, 0.86)) * 9.7 - t * 1.7) * 0.6;
                g += float2(0.97, -0.24) * cos(dot(q, float2(0.97, -0.24)) * 15.1 + t * 2.3) * 0.35;
                float3 r = normalize(float3(-g.x * _RippleStrength, 1, -g.y * _RippleStrength));
                // Only tilt up-facing water; side faces of the tiles keep their normal.
                return normalize(lerp(n, r, saturate(n.y * 4 - 3)));
            }

            half4 frag(Varyings i) : SV_Target
            {
                SeaClip(i.positionWS);
                float3 nFlat = normalize(i.normalWS);
                float3 n = RippleNormal(nFlat, i.positionWS);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 albedo = i.color.rgb * _BaseColor.rgb;

                Light main = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half lit = Ramp(dot(nFlat, main.direction)) * main.shadowAttenuation;
                half3 direct = lerp(_ShadowColor.rgb * 0.35, 1, lit) * main.color;
                half3 glint = pow(saturate(dot(n, normalize(main.direction + viewDir))), _GlintGloss) * _GlintStrength * main.color * _GlintColor.rgb * main.shadowAttenuation;

                #if defined(_ADDITIONAL_LIGHTS) || USE_CLUSTER_LIGHT_LOOP
                InputData inputData = (InputData)0; inputData.positionWS = i.positionWS; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    uint li = lightIndex;
                {
                    Light l = GetAdditionalLight(li, i.positionWS, half4(1, 1, 1, 1));
                    half a = l.distanceAttenuation * l.shadowAttenuation;
                    direct += l.color * a * Ramp(dot(nFlat, l.direction));
                    glint += l.color * a * pow(saturate(dot(n, normalize(l.direction + viewDir))), _GlintGloss * 0.25) * _ExtraLightGlint;
                }
                LIGHT_LOOP_END
                #endif

                half3 ambient = SampleSH(nFlat) * _AmbientStrength;
                half3 body = albedo * (direct + ambient * lerp(_ShadowColor.rgb, 1, 0.5));

                // Sky reflection: reflected view ray -> horizon/zenith colours, warmer on the side of the main light.
                float3 r = reflect(-viewDir, normalize(lerp(nFlat, n, 0.35)));
                half3 refl = lerp(_ReflHorizon.rgb, _ReflZenith.rgb, smoothstep(0.0, 0.6, r.y));
                float2 rh = normalize(r.xz + 1e-5), lh = normalize(main.direction.xz + 1e-5);
                refl = lerp(refl, _ReflSunColor.rgb, pow(saturate(dot(rh, lh) * 0.5 + 0.5), _ReflSunSpread) * (1 - smoothstep(0.0, 0.5, r.y)));
                half fres = _ReflMin + (1 - _ReflMin) * pow(1 - saturate(dot(nFlat, viewDir)), _FresnelPower);
                fres *= _ReflStrength * saturate(nFlat.y * 2);   // only on the top faces
                half3 color = lerp(body, refl, fres) + glint;
                color = MixFog(color, i.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SHIP_WATER_CUT
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); return o; }
            half frag(Varyings i) : SV_Target { SeaClip(i.positionWS); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SHIP_WATER_CUT
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };
            Varyings vert(Attributes v) { Varyings o; o.positionWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 frag(Varyings i) : SV_Target
            {
                SeaClip(i.positionWS);
                float3 n = NormalizeNormalPerPixel(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n);
                return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0);
                #else
                return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
