Shader "Hidden/EcoElectry/School Atmosphere"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        TEXTURE2D(_EcoNoise);
        TEXTURE2D(_EcoVolume);
        TEXTURE2D_X(_EcoOpaque);
        float4 _EcoOrigin, _EcoAxis, _EcoLight, _EcoSettings, _EcoSampling;
        float4 _EcoFogColor, _EcoTexel, _EcoFlare, _EcoFlareColor;

        struct Vertex { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
        Vertex Full(uint id : SV_VertexID)
        {
            Vertex o;
            o.positionCS = GetFullScreenTriangleVertexPosition(id);
            o.uv = GetFullScreenTriangleTexCoord(id);
            return o;
        }
        float EyeDepth(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }
        float3 CameraRay(float2 uv)
        {
            // A mid-frustum point stays well-conditioned even with very large far planes.
            return normalize(ComputeWorldSpacePosition(uv, .5, UNITY_MATRIX_I_VP) - GetCameraPositionWS());
        }
        float LitAir(float3 world)
        {
            float3 delta = world - _EcoOrigin.xyz;
            float r2 = max(dot(delta,delta),.0001);
            float3 dir = delta * rsqrt(r2);
            float angular = smoothstep(_EcoAxis.w,max(_EcoSampling.y,_EcoAxis.w+.0001),dot(dir,_EcoAxis.xyz));
            float falloff = saturate(1-r2/(_EcoOrigin.w*_EcoOrigin.w));
            if (angular*falloff <= 0) return 0;
            int index = (int)_EcoSampling.x;
            half4 params = GetAdditionalLightShadowParams(index);
            if (params.w < 0 || params.x <= 0) return 0;
            half shadow = AdditionalLightRealtimeShadow(index,world,-dir,params,GetAdditionalLightShadowSamplingData(index));
            return angular*falloff*falloff*shadow/(1+.32*r2);
        }
        half4 Integrate(Vertex i) : SV_Target
        {
            float z = EyeDepth(i.uv);
            float3 origin = GetCameraPositionWS();
            float3 dir = CameraRay(i.uv);
            float3 rel = origin-_EcoOrigin.xyz;
            float b = dot(rel,dir);
            float discriminant = b*b-dot(rel,rel)+_EcoOrigin.w*_EcoOrigin.w;
            if (discriminant <= 0) return half4(0,0,0,min(z,60000));
            float root = sqrt(discriminant);
            float start = max(.12,-b-root);
            float end = min(z/max(.001,-mul((float3x3)UNITY_MATRIX_V,dir).z),-b+root);
            // Reject the half-space behind the emitter before spending any shadow samples.
            float plane = dot(rel,_EcoAxis.xyz), slope = dot(dir,_EcoAxis.xyz);
            if (slope > .0001) start = max(start,-plane/slope);
            if (slope < -.0001) end = min(end,-plane/slope);
            if (end <= start) return half4(0,0,0,min(z,60000));
            float noise = LOAD_TEXTURE2D(_EcoNoise,(uint2)i.positionCS.xy & 63u).r;
            float integral = 0;
            // Bias toward the near end of the ray where the cone and occluders change fastest.
            float previous = start;
            [loop] for (int s=0; s<(int)_EcoSampling.z; ++s)
            {
                float t = (s+1)/_EcoSampling.z;
                float next = lerp(start,end,t*t);
                float sampleDistance = lerp(previous,next,lerp(.32,.68,noise));
                integral += LitAir(origin+dir*sampleDistance)*(next-previous);
                previous = next;
            }
            float phase = lerp(1.15,.48,saturate(dot(dir,_EcoAxis.xyz)*.5+.5));
            return half4(_EcoLight.rgb*(integral*_EcoSettings.x*phase),min(z,60000));
        }
        half4 Composite(Vertex i) : SV_Target
        {
            float z = EyeDepth(i.uv);
            half3 scatter = 0;
            if (_EcoTexel.x > 0)
            {
                float2 p = i.uv * _EcoTexel.zw - .5;
                float2 f = frac(p);
                int2 basePixel = (int2)floor(p);
                float sum = 0;
                [unroll] for (int y=0;y<2;y++) [unroll] for (int x=0;x<2;x++)
                {
                    half4 v = LOAD_TEXTURE2D(_EcoVolume,clamp(basePixel+int2(x,y),0,(int2)_EcoTexel.zw-1));
                    float w = (x ? f.x : 1-f.x)*(y ? f.y : 1-f.y);
                    float discontinuity = abs(v.a-z)/max(1,z);
                    w *= 1-smoothstep(.025,.12,discontinuity);
                    scatter += v.rgb*w;
                    sum += w;
                }
                scatter /= max(.0001,sum);
            }
            // Existing scene fog sets the colour. Keep nearby details, the sky and absolute black intact.
            float haze = smoothstep(3,28,z) * (1-smoothstep(_ProjectionParams.z*.95,_ProjectionParams.z,z)) * _EcoSettings.w;
            return half4(scatter+_EcoFogColor.rgb*haze,haze);
        }
        float2 Quad(uint v)
        {
            static const float2 points[6] = {float2(-1,-1),float2(1,-1),float2(1,1),float2(-1,-1),float2(1,1),float2(-1,1)};
            return points[v%6];
        }
        float3 HashCell(float3 p)
        {
            p = frac(p*float3(.1031,.1030,.0973));
            p += dot(p,p.yxz+33.33);
            return frac((p.xxy+p.yxx)*p.zyx);
        }
        struct Dust { float4 positionCS:SV_POSITION; float2 disc:TEXCOORD0; float2 brightnessDepth:TEXCOORD1; };
        Dust DustVertex(uint v:SV_VertexID)
        {
            uint id=(v/6*17u)%48u;
            float3 eye = GetCameraPositionWS();
            // The grid selects world cells in front of the camera. Their seeds never follow the lens.
            float3 center = eye - UNITY_MATRIX_V[2].xyz*1.48;
            float3 grid = float3(4,3,4);
            float3 slot = float3(id%4,(id/4)%3,id/12);
            float3 cell = slot + grid*ceil((center/.76 - grid*.5 - slot - .5)/grid);
            float3 seed = HashCell(cell);
            float3 world = (cell+.12+.76*seed)*.76 + .055*sin(seed*6.28+_Time.y*float3(.31,.45,.28));
            float3 box = abs(((cell+.5)*.76-center)/(.38*grid));
            float edge = 1-smoothstep(.76,1,Max3(box.x,box.y,box.z));
            Dust o;
            o.disc=Quad(v);
            o.positionCS=TransformWorldToHClip(world);
            o.brightnessDepth=float2(0,o.positionCS.w);
            if (edge<=0 || o.positionCS.w<.20) {o.positionCS=float4(-2,-2,0,1); return o;}
            o.brightnessDepth.x = LitAir(world)*edge*smoothstep(.2,.44,o.positionCS.w)*(.45+seed.x);
            float2 radius = max(float2(1.7,1.7)/_ScaledScreenParams.xy,
                float2(UNITY_MATRIX_P._m00,abs(UNITY_MATRIX_P._m11))*(.0011+.0008*seed.z)/o.positionCS.w);
            o.positionCS.xy+=o.disc*radius*o.positionCS.w;
            return o;
        }
        half4 DustFragment(Dust i):SV_Target
        {
            float surface=EyeDepth(i.positionCS.xy/_ScaledScreenParams.xy);
            float alpha=saturate((surface-i.brightnessDepth.y)*15)*saturate(1-dot(i.disc,i.disc));
            return half4(_EcoLight.rgb*(alpha*i.brightnessDepth.x*_EcoSettings.y*.092),0);
        }
        struct Flare {float4 positionCS:SV_POSITION; float2 disc:TEXCOORD0; float energy:TEXCOORD1;};
        Flare FlareVertex(uint v:SV_VertexID)
        {
            Flare o;
            o.disc=Quad(v);
            float2 p=_EcoFlare.xy;
            float2 clip = p*2-1;
            clip.y *= _ProjectionParams.x;
            o.positionCS=float4(clip+o.disc*float2(.19*_ScaledScreenParams.y/_ScaledScreenParams.x,.13),0,1);
            #if UNITY_UV_STARTS_AT_TOP
                if (_ProjectionParams.x < 0) p.y=1-p.y;
            #endif
            float energy=0;
            [unroll] for(int k=0;k<5;k++)
            {
                static const float2 offsets[5] = {float2(0,0),float2(1,0),float2(-1,0),float2(0,1),float2(0,-1)};
                float2 uv=p+offsets[k]*.006;
                float depth=LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,uv,0).r,_ZBufferParams);
                float3 hdr=SAMPLE_TEXTURE2D_X_LOD(_EcoOpaque,sampler_LinearClamp,uv,0).rgb;
                if (depth+.20>=_EcoFlare.z) energy=max(energy,smoothstep(.85,2.8,Max3(hdr.r,hdr.g,hdr.b)));
            }
            o.energy=energy*_EcoSettings.z*_EcoFlare.w;
            return o;
        }
        half4 FlareFragment(Flare i):SV_Target
        {
            float r=dot(i.disc,i.disc);
            float halo=saturate(1-r)*exp2(-9*r);
            float streak=exp2(-10*abs(i.disc.x)-85*abs(i.disc.y));
            return half4(_EcoFlareColor.rgb*((halo+.45*streak)*i.energy),0);
        }
        ENDHLSL
        Pass
        {
            Name "Inscatter"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Full
            #pragma fragment Integrate
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            ENDHLSL
        }
        Pass
        {
            Name "Depth aware composite"
            Blend One OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Full
            #pragma fragment Composite
            ENDHLSL
        }
        Pass
        {
            Name "Suspended dust"
            Blend One One, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DustVertex
            #pragma fragment DustFragment
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            ENDHLSL
        }
        Pass
        {
            Name "Source glare"
            Blend One One, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FlareVertex
            #pragma fragment FlareFragment
            ENDHLSL
        }
    }
}
