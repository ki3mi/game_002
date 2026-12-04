Shader "Hidden/EcoElectry/CorridorSignal"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _Signal;
            float _GrainInterference;
            float _ScareInterference;
            float _DarkSpecks;
            float _TelevisionSnow;
            float _TelevisionSnowBlend;
            float _TelevisionPowerOff;

            float Noise(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(0.1031, 0.11369, 0.13787));
                p += dot(p, p.yzx + 19.19);
                return frac((p.x + p.y) * p.z);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                if (_TelevisionSnow > 0.0)
                {
                    float frame = _TelevisionSnow < .75 ? 0.0 : floor(_Time.y * 30.0);
                    float2 pixel = input.positionCS.xy;
                    float lineOffset = Noise(float2(floor(pixel.y * .5), frame + 12.0));
                    float noise = Noise(floor(float2(pixel.x * .64 + lineOffset * 11.0, pixel.y * .74)) +
                        float2(frame * 13.79, frame * 7.31));
                    float snow = lerp(.045, .83, smoothstep(.28, .72, noise)) *
                        (.83 + .17 * step(.5, frac(pixel.y * .5)));
                    snow = lerp(.19, snow, _TelevisionSnow);
                    if (_TelevisionPowerOff > 0.0)
                    {
                        float2 center = abs(uv - .5);
                        float collapse = saturate(_TelevisionPowerOff / .62);
                        float linePhase = saturate((_TelevisionPowerOff - .56) / .44);
                        float height = lerp(.515, .0014, collapse * collapse);
                        float width = lerp(.515, .0015, linePhase);
                        float aperture = (1.0 - smoothstep(height, height + .001, center.y)) *
                            (1.0 - smoothstep(width, width + .001, center.x));
                        float phosphor = smoothstep(.53, .69, _TelevisionPowerOff) * (1.0 - linePhase);
                        snow = aperture * lerp(snow * (1.0 - linePhase), .72, phosphor) *
                            (1.0 - smoothstep(.87, 1.0, _TelevisionPowerOff));
                    }
                    if (_TelevisionSnowBlend >= 1.0)
                        return half4(snow, snow, snow, 1.0);
                    half4 picture = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                    return lerp(picture, half4(snow, snow, snow, 1.0), _TelevisionSnowBlend);
                }

                float phase = _Signal.z;
                float center = _Signal.x + floor(phase * 3.0) * 0.009;
                float ribbon = 1.0 - smoothstep(0.009, 0.022, abs(uv.y - center));
                float echo = (1.0 - smoothstep(0.001, 0.004, abs(uv.y - center + 0.047))) * step(0.00001, abs(_Signal.y));
                float strength = (1.0 - phase * phase) * (phase < 0.57 ? 1.0 : -0.55);
                float shift = _Signal.y * strength * (ribbon - 0.65 * echo);
                float noiseFrame = floor(_Time.y * 24.0);
                if (_GrainInterference > 0.0)
                {
                    float rowNoise = Noise(float2(floor(uv.y * 92.0), noiseFrame));
                    shift += _GrainInterference * 0.012 * step(0.83, rowNoise) * (rowNoise - 0.9);
                }
                float2 shifted = uv + float2(shift, 0.0);
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, shifted);
                color.r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, shifted + float2(shift * 0.39, 0)).r;
                color.b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, shifted - float2(shift * 0.25, 0)).b;
                if (_GrainInterference > 0.0)
                {
                    float2 pixel = input.positionCS.xy;
                    float fine = Noise(floor(pixel / 2.0) + float2(noiseFrame * 3.71, noiseFrame * 5.13)) - 0.5;
                    float rough = Noise(floor(pixel / 5.0) - float2(noiseFrame * 6.17, noiseFrame * 2.71)) - 0.5;
                    half luminance = dot(max(color.rgb, 0.0), half3(0.2126, 0.7152, 0.0722));
                    half amplitude = 0.028 + sqrt(luminance) * 0.7;
                    color.rgb = max(0.0, color.rgb + _GrainInterference * amplitude * (0.68 * fine + 0.32 * rough));
                }
                if (_ScareInterference > 0.0)
                {
                    float frame = _ScareInterference < .2 ? 0.0 : noiseFrame;
                    float2 tile = floor(input.positionCS.xy / float2(3.0, 2.0));
                    float row = Noise(float2(tile.y, frame));
                    float snow = Noise(tile + float2(frame * 7.13, frame * 2.57)) - .5;
                    float scanline = step(.69, frac(uv.y * 230.0));
                    half3 tint = lerp(half3(1.0, 1.0, 1.0), half3(1.0, .63, .66), _ScareInterference);
                    color.rgb *= tint * (1.0 - _ScareInterference * (.05 + .075 * scanline));
                    float fine = Noise(input.positionCS.xy + float2(frame * 2.37, frame * 9.17)) - .5;
                    half luminance = dot(max(color.rgb, 0.0), half3(.2126, .7152, .0722));
                    float textureGain = .068 + min(.17, sqrt(luminance) * .28);
                    color.rgb = max(0.0, color.rgb + _ScareInterference *
                        (textureGain * fine + .061 * snow + .019 * step(.93, row)) * half3(1.0, .80, .82));
                    float specks = Noise(floor(input.positionCS.xy / 2.0) + float2(frame * 5.1, frame * 2.9));
                    half3 speckColor = lerp(half3(.038, .003, .006), half3(.002, .001, .002), step(.965, specks));
                    color.rgb = lerp(color.rgb, speckColor, _DarkSpecks * step(.85, specks));
                }
                color.rgb *= (1.0 - 0.09 * abs(strength) * echo) * (1.0 - _Signal.w);
                return color;
            }
            ENDHLSL
        }
    }
}
