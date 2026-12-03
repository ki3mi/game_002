Shader "EcoElectry/Workshop CRT"
{
    Properties { _MainTex ("VHS", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 center = input.uv * 2 - 1;
                float2 uv = .5 + center * (.5 + .045 * dot(center,center));
                float track = saturate(1 - abs(uv.y - frac(_Time.y * .21)) * 145);
                uv.x += .003 * track;
                half3 color = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
                color.r = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv + float2(.002,0)).r;
                color.b = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv - float2(.002,0)).b;
                float scan = .92 + .08 * cos(uv.y * 1800);
                float noise = frac(sin(dot(floor(uv * 436),float2(12.9898,78.233)) + floor(_Time.y * 19)) * 43758.5453) - .5;
                float border = step(max(abs(uv.x-.5),abs(uv.y-.5)),.499);
                float edges = saturate(1 - .30 * dot(center,center));
                return half4(max(color * scan * edges + noise * .047 + track * .018, 0) * border,1);
            }
            ENDHLSL
        }
    }
}
