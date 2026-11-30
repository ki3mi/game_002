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
            float4 _BodyChestUp;
            float _BodyLining;
            float _CabinBody;
            float4 _CabinLeftWrist;
            float4 _CabinRightWrist;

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
                half3 navy = SRGBToLinear(half3(.087h, .124h, .188h));
                half3 clothShadow = SRGBToLinear(half3(.145h, .184h, .255h));
                float down = smoothstep(.38, .84, UNITY_MATRIX_V[2].y);
                float depth = -viewPosition.z;
                float threshold = max(.001, InterleavedGradientNoise(floor(input.positionCS.xy), 0));
                half3 shadow = lerp(navy, clothShadow, smoothstep(.21, .67, depth));
                if (_BodyLining > .5)
                {
                    float rim = smoothstep(.29, .5, length(input.uv - .5));
                    if (_BodyLining < 1.5 || _CabinBody > .5)
                        clip(smoothstep(lerp(.075, .17, _CabinBody), lerp(.15, .22, _CabinBody), depth) * (1.0 - rim * .24) - threshold);
                    color = half4(shadow * lerp(.88h, 1.h, rim), 1.h);
                    return;
                }
                float3 left = input.positionWS - _BodyLeftShoulder.xyz;
                float3 right = input.positionWS - _BodyRightShoulder.xyz;
                float3 fromShoulderCenter = (left + right) * .5;
                float3 acrossShoulders = SafeNormalize(_BodyRightShoulder.xyz - _BodyLeftShoulder.xyz);
                float outerArm = smoothstep(.123, .16, abs(dot(fromShoulderCenter, acrossShoulders)));
                float arm = max(ArmCoverage(left, _BodyLeftElbow.xyz - _BodyLeftShoulder.xyz),
                    ArmCoverage(right, _BodyRightElbow.xyz - _BodyRightShoulder.xyz)) * outerArm;
                if (_CabinBody > .5)
                {
                    float forearm = max(ArmCoverage(input.positionWS - _BodyLeftElbow.xyz, _CabinLeftWrist.xyz - _BodyLeftElbow.xyz),
                        ArmCoverage(input.positionWS - _BodyRightElbow.xyz, _CabinRightWrist.xyz - _BodyRightElbow.xyz));
                    arm = smoothstep(.18, .65, max(arm, forearm));
                }
                float across = smoothstep(.125, .255, abs(viewPosition.x));
                float belowShoulder = 1.0 - smoothstep(-.14, -.055, max(left.y, right.y));
                float cutoff = lerp(.095, .20, down * (1.0 - across * belowShoulder));
                half coverage = lerp(smoothstep(cutoff, cutoff + .045, depth), 1.0, arm);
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
                float center = 1.0 - smoothstep(.095, .23, abs(viewPosition.x));
                float upperChest = smoothstep(-.27, -.08, dot(fromShoulderCenter, _BodyChestUp.xyz));
                float neckOnDownwardView = center * down * upperChest;
                half blend = smoothstep(lerp(.23, .55, neckOnDownwardView),
                    lerp(.44, .76, neckOnDownwardView), depth);
                blend = lerp(blend, 1.0, arm);
                LitPassFragment(input, color);
                color.rgb = lerp(shadow, color.rgb, blend);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
