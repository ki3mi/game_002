Shader "EcoElectry/Interferencia de menu"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Strength ("Intensity", Float) = 1
        _Phase ("Signal clock", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Strength, _Phase;
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings vert(float4 vertex:POSITION, float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uv = uv;
                return o;
            }
            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 345.45));
                p += dot(p, p + 34.345);
                return frac(p.x * p.y);
            }
            fixed4 frag(Varyings i):SV_Target
            {
                float grain = hash(floor(i.uv * float2(760, 432)) + floor(_Phase * 21));
                float snow = hash(floor(i.uv * float2(214, 271)) + floor(_Phase * 13));
                float row = floor(i.uv.y * 360);
                float sync = 1 - smoothstep(0., .14, abs(i.uv.y - frac(_Phase * .79)));
                float tears = step(.93, hash(float2(floor(row / 3), floor(_Phase * 11))));
                float scan = step(.60, frac(i.uv.y * 270));
                float grit = smoothstep(.72, .99, grain) * (.32 + .68 * snow);
                float vignette = saturate(length((i.uv - .5) * float2(.76, 1.10)));
                float3 color = grit * float3(.20, .087, .069);
                color += (.13 * tears + .072 * sync) * float3(1, .11, .064);
                float alpha = (.34 + .07 * scan + .12 * sync + .08 * tears + .21 * vignette) * _Strength;
                return float4(color, saturate(alpha));
            }
            ENDCG
        }
    }
}
