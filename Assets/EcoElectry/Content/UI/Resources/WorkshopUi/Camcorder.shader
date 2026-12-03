Shader "Hidden/EcoElectry/WorkshopCamcorder"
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

            float4 _Camcorder;

            float Noise(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(.1031,.11369,.13787));
                p += dot(p,p.yzx + 19.19);
                return frac((p.x+p.y)*p.z);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float frame = floor(_Time.y * 13.0) * _Camcorder.z;
                float row = floor(uv.y * 272.0);
                float band = smoothstep(.84,.99,Noise(float2(floor(row / 6.0), frame + 10)));
                float tracking = saturate(1.0 - abs(uv.y - frac(_Time.y*.16)) * 38.0) * _Camcorder.z;
                float offset = _Camcorder.y * (band * (Noise(float2(row,frame)) - .5) * .028 + tracking * .005);
                float2 signalUv = uv + float2(offset,0);
                half3 signal = SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,signalUv).rgb;
                float spread = .0009 + abs(offset) * .31;
                signal.r = lerp(signal.r,SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,signalUv + float2(spread,0)).r,.57);
                signal.b = lerp(signal.b,SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,signalUv - float2(spread,0)).b,.60);
                half luma = dot(signal,half3(.2126,.7152,.0722));
                float2 tapePixel = floor(uv * float2(638,430));
                float snow = Noise(tapePixel + float2(frame*8.35,frame*2.77)) - .5;
                float dropout = step(.93,Noise(float2(floor(uv.x * 22),row + frame * 2)));
                float scan = smoothstep(.55,.94,frac(uv.y*285.0));
                float edge = smoothstep(.10,.70,length((uv-.5)*float2(1.0,.84)));
                signal = lerp(signal,luma.xxx,.20) * half3(1.016,1.01,.955);
                signal *= (1.0 - .072*scan - .13*edge);
                signal += _Camcorder.x * (snow * (.028 + luma * .16) + dropout * band * .055);
                signal += _Camcorder.y * tracking * .045;
                return half4(max(0.0,signal),1.0);
            }
            ENDHLSL
        }
    }
}
