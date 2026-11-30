Shader "EcoElectry/Rostro de señal"
{
    Properties
    {
        [MainTexture] _BaseMap ("Fotografía", 2D) = "black" {}
        _EdgeColor ("Sombra", Color) = (.022,.014,.014,1)
        _Exposure ("Exposición", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeColor;
                float _Exposure;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float weight : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                o.weight = v.color.a;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 photo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half tone = dot(photo, half3(.2126,.7152,.0722));
                half highlight = smoothstep(.42, .95, tone);
                half3 wax = (pow(saturate(tone), .82) * half3(1,.91,.84) + .13 * highlight) * _Exposure;
                return half4(lerp(_EdgeColor.rgb, wax, i.weight), 1);
            }
            ENDHLSL
        }
    }
}
