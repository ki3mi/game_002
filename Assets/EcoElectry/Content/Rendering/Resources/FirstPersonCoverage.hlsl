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

float ClipBodyAtCamera(Varyings input)
{
    float3 viewPosition = TransformWorldToView(input.positionWS);
    float down = smoothstep(.38, .84, UNITY_MATRIX_V[2].y);
    float depth = -viewPosition.z;
    float threshold = max(.001, InterleavedGradientNoise(floor(input.positionCS.xy), 0));
    if (_BodyLining > .5)
    {
        float rim = smoothstep(.29, .5, length(input.uv - .5));
        if (_CabinBody > .5)
            clip(smoothstep(.17, .22, depth) * (1.0 - rim * .16) - threshold);
        else if (_BodyLining < 1.5)
            clip(smoothstep(.030, .055, depth) * (1.0 - rim * .12) - threshold);
        return rim;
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
    return 0;
}
