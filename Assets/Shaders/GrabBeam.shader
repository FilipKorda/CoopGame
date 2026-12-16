// The wrench's magic grab beam (GrabBeamFx on LineRenderers, Texture Mode Stretch: uv.x runs 0..1 along the line,
// uv.y 0..1 across it). Two colours only: _ColorA (the wrench crystal's cyan: the hot core, motes, flare hearts) and
// _ColorB (violet: the soft glow, the twisting strands, flare halos). Premultiplied blend, mostly additive.
// _Mode picks what one material draws:
//   0 = Ribbon: a hair-thin core in a faint glow, with small motes flowing from the wrench to the held thing.
//   1 = Strand: a thin wisp (the script winds it round the core) with brighter sections running along it.
//   2 = Flare: a round glow with a slowly turning four-point star (the line is one short billboard segment).
// _BeamLength (metres) and _Strain (0..1, how hard the held thing is being moved) are set per renderer by the script.
Shader "CoopGame/Grab Beam"
{
    Properties
    {
        [Enum(Ribbon,0,Strand,1,Flare,2)] _Mode ("Mode", Float) = 0
        [HDR] _ColorA ("Colour A (core, motes)", Color) = (0.42, 1.55, 1.85, 1)
        [HDR] _ColorB ("Colour B (glow, strands)", Color) = (0.95, 0.45, 2.2, 1)
        _CoreWidth ("Core Width (fraction of the ribbon)", Range(0.02, 0.6)) = 0.16
        _GlowOpacity ("Glow Opacity", Range(0, 1)) = 0.35
        _GlowStrength ("Glow Strength", Range(0, 2)) = 0.7
        _MoteSpacing ("Mote Spacing (m)", Float) = 0.55
        _MoteSpeed ("Mote Speed (m/s, towards the end)", Float) = 3.2
        _MoteLength ("Mote Length (m)", Float) = 0.07
        _MoteBoost ("Mote Brightness", Float) = 2.2
        _WaveFreq ("Strand bright sections per metre", Float) = 1.3
        _WaveSpeed ("Strand flow speed (m/s)", Float) = 1.6
        _Spin ("Flare star spin (turns/s)", Float) = 0.12
        _StartFade ("Start Fade (m)", Float) = 0.06
        _EndFade ("End Fade (m)", Float) = 0.12
        _BeamLength ("Beam Length (m, set by script)", Float) = 5
        _Strain ("Strain (set by script)", Float) = 0
        _Seed ("Seed (set by script)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "GrabBeam"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float4 _ColorA;
                float4 _ColorB;
                float _CoreWidth;
                float _GlowOpacity;
                float _GlowStrength;
                float _MoteSpacing;
                float _MoteSpeed;
                float _MoteLength;
                float _MoteBoost;
                float _WaveFreq;
                float _WaveSpeed;
                float _Spin;
                float _StartFade;
                float _EndFade;
                float _BeamLength;
                float _Strain;
                float _Seed;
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

            float Hash(float n) { return frac(sin(n * 127.1 + _Seed * 311.7) * 43758.5453); }

            // Small motes riding the core towards the end; every slot gets its own brightness, some stay dark.
            float Motes(float along, float t)
            {
                float spacing = max(0.05, _MoteSpacing);
                float x = (along - t * _MoteSpeed * (1.0 + 0.8 * _Strain)) / spacing;
                float slot = floor(x);
                float h = Hash(slot);
                float within = (frac(x) - (0.25 + 0.5 * Hash(slot + 17.0))) * spacing;   // metres from the mote's middle
                float k = within / max(0.005, _MoteLength * (0.6 + 0.8 * h));
                return exp(-k * k) * smoothstep(0.25, 0.6, h);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float3 col;
                float alpha;

                if (_Mode > 1.5)
                {
                    // Flare: round heart (A) in a halo (B) with a thin turning four-point star.
                    float2 p = (i.uv - 0.5) * 2.0;
                    float r = length(p);
                    float a = t * _Spin * 6.2832 + _Seed;
                    float2 q = float2(p.x * cos(a) - p.y * sin(a), p.x * sin(a) + p.y * cos(a));
                    float heart = exp(-r * r * 40.0);
                    float halo = pow(saturate(1.0 - r), 3.0);
                    float star = (exp(-abs(q.x) * 55.0) + exp(-abs(q.y) * 55.0)) * pow(saturate(1.0 - r), 2.0);
                    float breathe = 0.85 + 0.15 * sin(t * 5.3 + _Seed * 3.0);
                    col = _ColorA.rgb * (heart * 1.4 + star * 0.55) * breathe + _ColorB.rgb * halo * 0.45 * breathe;
                    alpha = saturate(halo * _GlowOpacity * 0.6 + heart);
                }
                else
                {
                    float along = i.uv.x * _BeamLength;
                    float d = abs(i.uv.y - 0.5) * 2.0;   // 0 in the middle, 1 at the edge
                    float ends = smoothstep(0.0, max(0.001, _StartFade), along) * smoothstep(0.0, max(0.001, _EndFade), _BeamLength - along);

                    if (_Mode < 0.5)
                    {
                        // Ribbon: gaussian core, soft glow, motes flowing along.
                        float cw = _CoreWidth;
                        float core = exp(-(d * d) / (cw * cw));
                        float g = saturate(1.0 - d);
                        float glow = g * g * g;
                        float mote = Motes(along, t);
                        float shimmer = 0.82 + 0.18 * sin(along * 7.0 - t * 9.0 + _Seed);
                        float moteCore = exp(-(d * d) / (cw * cw * 4.0));   // motes are a little fatter than the core
                        col = _ColorA.rgb * (core * shimmer + moteCore * mote * _MoteBoost * (1.0 + _Strain))
                            + _ColorB.rgb * glow * _GlowStrength * (0.8 + 0.4 * _Strain) * shimmer;
                        alpha = saturate(glow * _GlowOpacity + core * 0.8 + moteCore * mote * 0.5);
                    }
                    else
                    {
                        // Strand: a thin wisp, brighter sections drifting along it.
                        float core = exp(-(d * d) * 5.0);
                        float wave = 0.5 + 0.5 * sin((along - t * _WaveSpeed) * _WaveFreq * 6.2832 + _Seed);
                        wave = 0.25 + 0.75 * wave * wave;
                        col = _ColorB.rgb * core * wave;
                        alpha = saturate(core * wave * 0.6);
                    }
                    col *= ends;
                    alpha *= ends;
                }

                float fade = i.color.a;
                col *= fade * i.color.rgb;
                alpha *= fade;
                col = MixFogColor(col, float3(0, 0, 0), i.fog);
                alpha *= ComputeFogIntensity(i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
