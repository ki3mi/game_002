Shader "EcoElectry/Lluvia de carretera"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float depth : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.uv = input.uv.xy;
                output.color = input.color;
                output.depth = -TransformWorldToView(world).z;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 edge = abs(input.uv - .5) * 2.0;
                half shape = (1.0 - smoothstep(.10, 1.0, edge.x)) * (1.0 - smoothstep(.48, 1.0, edge.y));
                half distanceFade = smoothstep(.6, 2.2, input.depth) * (1.0 - smoothstep(25.0, 58.0, input.depth));
                return half4(input.color.rgb, input.color.a * shape * distanceFade);
            }
            ENDHLSL
        }
    }
}
