Shader "EcoElectry/UI/ItemPreview"
{
    Properties
    {
        [MainTexture] _BaseMap ("Textura", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1,1,1,1)
        _Cutoff ("Corte alfa", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Cutoff;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalVS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalVS = mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(input.normalOS));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 surface = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                clip(surface.a - _Cutoff);
                half3 normal = normalize(input.normalVS);
                half key = saturate(dot(normal, half3(-.36h, .66h, .66h)));
                half fill = saturate(dot(normal, half3(.78h, -.22h, .58h)));
                half rim = pow(1.0h - saturate(normal.z), 3.0h);
                half3 diffuse = surface.rgb * (.48h + 1.12h * key + .35h * fill);
                half3 highlight = half3(.15h, .15h, .13h) *
                    (.48h * rim + .34h * pow(key, 12.0h));
                return half4(diffuse + highlight, 1);
            }
            ENDHLSL
        }
    }
}
