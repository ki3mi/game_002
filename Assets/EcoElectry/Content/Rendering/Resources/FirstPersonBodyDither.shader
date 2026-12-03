Shader "EcoElectry/First Person Body Dither"
{
    Properties
    {
        _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Base Color", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0,1)) = 0.5
        _Metallic("Metallic", Range(0,1)) = 0
        _MetallicGlossMap("Metallic Map", 2D) = "white" {}
        _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1
        _OcclusionMap("Occlusion", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0,1)) = 1
        _EmissionMap("Emission Map", 2D) = "white" {}
        _EmissionColor("Emission Color", Color) = (0,0,0,0)
        [HideInInspector] _Surface("Surface", Float) = 0
        [HideInInspector] _BodyLining("Body Lining", Float) = 0
        [HideInInspector] _CabinBody("Cabin Body", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment FirstPersonFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local_fragment _EMISSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

            float4 _BodyLeftShoulder;
            float4 _BodyRightShoulder;
            float4 _BodyLeftElbow;
            float4 _BodyRightElbow;
            float4 _BodyForward;
            float _BodyLining;
            float _CabinBody;
            float4 _BodyLeftWrist;
            float4 _BodyRightWrist;

            float ArmCoverage(float3 fromShoulder, float3 axis)
            {
                float along = dot(fromShoulder, axis) / max(dot(axis, axis), .0001);
                float3 nearest = fromShoulder - axis * clamp(along, -.16, 1.36);
                return 1.0 - smoothstep(.083, .13, length(nearest));
            }

            void FirstPersonFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC,
                out half4 color : SV_Target0)
            {
                float3 viewPosition = TransformWorldToView(input.positionWS);
                float down = smoothstep(.38, .84, UNITY_MATRIX_V[2].y);
                float depth = -viewPosition.z;
                float threshold = max(.001, InterleavedGradientNoise(floor(input.positionCS.xy), 0));
                half3 shadow = SRGBToLinear(half3(.095h, .095h, .095h));
                if (_BodyLining > .5)
                {
                    float rim = smoothstep(.29, .5, length(input.uv - .5));
                    if (_CabinBody > .5)
                        clip(smoothstep(.17, .22, depth) * (1.0 - rim * .16) - threshold);
                    else if (_BodyLining < 1.5)
                        clip(smoothstep(.030, .055, depth) * (1.0 - rim * .12) - threshold);
                    half3 lining = SRGBToLinear(half3(.105h, .118h, .145h));
                    color = half4(lerp(lining, shadow, _CabinBody) * lerp(.90h, 1.h, rim), 1.h);
                    return;
                }
                float3 left = input.positionWS - _BodyLeftShoulder.xyz;
                float3 right = input.positionWS - _BodyRightShoulder.xyz;
                float3 fromShoulderCenter = (left + right) * .5;
                float3 acrossShoulders = SafeNormalize(_BodyRightShoulder.xyz - _BodyLeftShoulder.xyz);
                float outerArm = smoothstep(.123, .16, abs(dot(fromShoulderCenter, acrossShoulders)));
                float arm = max(ArmCoverage(left, _BodyLeftElbow.xyz - _BodyLeftShoulder.xyz),
                    ArmCoverage(right, _BodyRightElbow.xyz - _BodyRightShoulder.xyz)) * outerArm;
                float forearm = max(ArmCoverage(input.positionWS - _BodyLeftElbow.xyz, _BodyLeftWrist.xyz - _BodyLeftElbow.xyz),
                    ArmCoverage(input.positionWS - _BodyRightElbow.xyz, _BodyRightWrist.xyz - _BodyRightElbow.xyz));
                arm = smoothstep(.18, .65, max(arm, forearm));
                float central = 1.0 - smoothstep(.075, .19, abs(viewPosition.x));
                float shoulderBand = smoothstep(-.20, -.065, fromShoulderCenter.y);
                // The backward weight transfer can bring the chest forward under a steep view.
                float3 fromShouldersToEye = GetCameraPositionWS() - (input.positionWS - fromShoulderCenter);
                float eyeFront = dot(fromShouldersToEye, _BodyForward.xyz);
                float overCollar = 1.0 - smoothstep(.095, .25, eyeFront);
                float cutoff = .075 + down * central * shoulderBand * (.075 + .09 * overCollar * (1.0 - _CabinBody));
                half coverage = lerp(smoothstep(cutoff, cutoff + .04, depth), smoothstep(.035, .065, depth), arm);
                // Clear the seat-side body near the fixed camera while keeping the arms visible on the wheel.
                float cabinCoverage = lerp(smoothstep(.34, .42, depth), smoothstep(.105, .18, depth), arm);
                coverage *= lerp(1.0, cabinCoverage, _CabinBody);
                clip(coverage - threshold);
                // A crossing camera sees the inside of the garment as opaque shadow.
                if (!IS_FRONT_VFACE(face, true, false))
                {
                    color = half4(shadow, 1.h);
                    return;
                }
                LitPassFragment(input, color);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
