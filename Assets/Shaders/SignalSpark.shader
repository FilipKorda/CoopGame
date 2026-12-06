// Additive soft dot for the signal beam's sparks and arrival flash (particles: uv 0..1 over the quad, colour from
// the particle). A bright centre with a soft halo, no texture.
Shader "CoopGame/Signal Spark"
{
    Properties
    {
        [HDR] _Color ("Tint", Color) = (1.6, 2.6, 3.0, 1)
        _Core ("Core Size", Range(0.01, 1)) = 0.22
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SignalSpark"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Core;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2.0;
                float halo = saturate(1.0 - r);
                halo *= halo;
                float core = saturate(1.0 - r / _Core);
                float3 col = _Color.rgb * i.color.rgb * (halo * 0.55 + core * 2.0) * i.color.a;
                col = MixFogColor(col, float3(0, 0, 0), i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
