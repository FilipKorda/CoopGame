// The antenna signal beam (SignalBeamFx on a LineRenderer, Texture Mode Stretch: uv.x runs 0..1 along the beam,
// uv.y 0..1 across it). Additive: a thin white-hot core inside a soft coloured glow, faint energy streaks flowing
// along it, up to four travelling pulses (_Pulses, metres from the start; < -100 = none) that brighten and fatten
// the beam where they are, and a whole-beam flash (_Flash). _BeamLength (metres) comes from the script per beam.
Shader "CoopGame/Signal Beam"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (1.9, 3.2, 3.6, 1)
        [HDR] _GlowColor ("Glow Color", Color) = (0.08, 0.8, 1.55, 1)
        _CoreWidth ("Core Width (fraction of the ribbon)", Range(0.01, 0.5)) = 0.085
        _GlowWidth ("Glow Width at rest (fraction)", Range(0.05, 1)) = 0.5
        _StreakFreq ("Streaks per metre", Float) = 0.9
        _StreakSpeed ("Streak Speed (m/s, + = towards the start)", Float) = 14
        _PulseWidth ("Pulse Length (m)", Float) = 3
        _PulseBoost ("Pulse Brightness", Float) = 3
        _EndFade ("End Fade (m)", Float) = 0.6
        _GlowOpacity ("Glow Opacity (how much it covers the background)", Range(0, 1)) = 0.7
        _BeamLength ("Beam Length (m, set by script)", Float) = 50
        _Pulses ("Pulse Positions (m, set by script)", Vector) = (-1000, -1000, -1000, -1000)
        _Flash ("Flash (set by script)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha   // premultiplied: the glow also dims what is behind it, so the beam reads on a bright sky
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SignalBeam"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _GlowColor;
                float _CoreWidth;
                float _GlowWidth;
                float _StreakFreq;
                float _StreakSpeed;
                float _PulseWidth;
                float _PulseBoost;
                float _EndFade;
                float _GlowOpacity;
                float _BeamLength;
                float4 _Pulses;
                float _Flash;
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

            float Pulse(float along, float at)
            {
                float k = (along - at) / max(0.05, _PulseWidth);
                return exp(-k * k);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float along = i.uv.x * _BeamLength;
                float d = abs(i.uv.y - 0.5) * 2.0;           // 0 in the middle, 1 at the ribbon's edge

                float pulse = Pulse(along, _Pulses.x) + Pulse(along, _Pulses.y) + Pulse(along, _Pulses.z) + Pulse(along, _Pulses.w);
                pulse = saturate(pulse);

                // Pulses fatten the glow out to the whole ribbon and the core a little.
                float glowW = lerp(_GlowWidth, 1.0, pulse);
                float g = saturate(1.0 - d / glowW);
                float glow = g * g * (3.0 - 2.0 * g);
                glow *= glow;
                float coreW = _CoreWidth * (1.0 + 0.8 * pulse);
                float core = saturate(1.0 - d / coreW);
                core = core * core;

                // Energy streaks flowing along the beam (two sines so they don't look regular).
                float t = _Time.y * _StreakSpeed;
                float s1 = sin((along + t) * _StreakFreq * 6.2832);
                float s2 = sin((along + t * 1.37) * _StreakFreq * 2.71 + 1.3);
                float streak = saturate(0.5 + 0.35 * s1 + 0.25 * s2);
                float flicker = 0.92 + 0.08 * sin(_Time.y * 23.0 + along * 0.4);

                float ends = saturate(along / max(0.01, _EndFade)) * saturate((_BeamLength - along) / max(0.01, _EndFade));
                float boost = 1.0 + _PulseBoost * pulse + _Flash;

                float3 col = _CoreColor.rgb * core * (0.85 + 0.3 * streak) * boost
                           + _GlowColor.rgb * glow * (0.35 + 0.65 * streak) * flicker * boost;
                float alpha = saturate(glow * _GlowOpacity * (0.7 + 0.3 * streak) * (1.0 + 0.6 * pulse) + core);
                float fade = ends * i.color.a;
                col *= fade * i.color.rgb;
                alpha *= fade;
                col = MixFogColor(col, float3(0, 0, 0), i.fog);   // fades out in fog
                alpha *= ComputeFogIntensity(i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
