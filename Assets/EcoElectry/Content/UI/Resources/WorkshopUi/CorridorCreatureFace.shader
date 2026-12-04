Shader "EcoElectry/CorridorCreatureFace"
{
    Properties
    {
        _FaceAmbient ("Luz residual", Range(0,1)) = 0.42
        _FaceMap ("Color del rostro", 2D) = "white" {}
        _UseFaceMap ("Usar textura facial", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Rostro"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _FaceAmbient;
                half _UseFaceMap;
            CBUFFER_END
            TEXTURE2D(_FaceMap);
            SAMPLER(sampler_FaceMap);

            struct Input
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 ink : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Output
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 ink : COLOR;
                float2 uv : TEXCOORD2;
            };

            Output Vertex(Input input)
            {
                Output o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.ink = input.ink;
                o.uv = input.uv;
                return o;
            }

            half4 Fragment(Output input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 towardCamera = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light main = GetMainLight();
                half directional = saturate(dot(normal,main.direction)) * 0.28;
                half visibleRelief = saturate(dot(normal,towardCamera)) * 0.20;
                half3 lighting = (_FaceAmbient + visibleRelief) + directional * main.color;
                half gray = SAMPLE_TEXTURE2D(_FaceMap,sampler_FaceMap,input.uv).r;
                half mapped = saturate(pow(max(0.0h,gray),.66h) * 1.36h);
                half3 albedo = lerp(input.ink.rgb,mapped.xxx,_UseFaceMap * input.ink.a);
                return half4(albedo * lighting,1);
            }
            ENDHLSL
        }
    }
}
