Shader "Course/Coastal Water"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; half fog : TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(input.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.world.xz;
                float phase = _Time.y;
                half3 surface = normalize(input.normal);
                half3 normal = normalize(lerp(half3(0, 1, 0), surface, 0.45));
                half3 view = GetWorldSpaceNormalizeViewDir(input.world);
                half fresnel = pow(1 - saturate(dot(normal, view)), 3);
                half swell = sin(p.x * 0.28 + p.y * 0.32 - phase * 0.8) * 0.5 + 0.5;
                half facets = saturate((dot(normal, half3(-0.35, 0.38, -0.28)) - 0.24) * 3);
                half crest = pow(saturate(sin(p.x * 1.37 - p.y * 0.86 - phase * 1.1 +
                    sin(p.y * 0.36 + phase * 0.28) * 1.45)), 9);
                half broken = saturate((sin(p.x * 0.47 + p.y * 0.42 + phase * 0.38) - 0.45) * 2.2);
                half3 deep = half3(0.026, 0.14, 0.23);
                half3 shallow = half3(0.079, 0.34, 0.40);
                half3 sky = half3(0.30, 0.60, 0.65);
                half3 color = lerp(deep, shallow, saturate(facets * 0.61 + swell * 0.28));
                color = lerp(color, sky, fresnel * 0.57);
                color += half3(0.13, 0.26, 0.23) * crest * broken * (0.35 + 0.65 * fresnel);
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
