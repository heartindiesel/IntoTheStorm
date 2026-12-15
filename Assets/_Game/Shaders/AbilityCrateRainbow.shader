Shader "Game/AbilityCrateRainbow"
{
    Properties
    {
        _GlowStrength ("Glow Strength", Range(0, 5)) = 1.2
        _EdgeMode ("Edge Mode", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _GlowStrength;
                float _EdgeMode;
            CBUFFER_END
            float _StormAbilityCrateTime;
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float hue = frac(dot(input.positionWS, float3(0.13, 0.21, 0.17)) + _StormAbilityCrateTime * 0.12);
                float3 rainbow = saturate(abs(frac(hue + float3(0, 0.666667, 0.333333)) * 6 - 3) - 1);
                float3 normal = normalize(input.normalWS + float3(0.00001, 0.00001, 0.00001));
                float rim = pow(1 - saturate(abs(dot(normal, GetWorldSpaceNormalizeViewDir(input.positionWS)))), 3);
                float edgeDistance = min(min(input.uv.x, 1 - input.uv.x), min(input.uv.y, 1 - input.uv.y));
                float bevel = 1 - smoothstep(0.012, 0.065, edgeDistance);
                float sweep = pow(saturate(sin((input.uv.x + input.uv.y) * 6 - _StormAbilityCrateTime * 1.4)), 28);
                float3 shell = rainbow * 0.68 + 0.12 + (bevel * 0.25 + rim * 0.3 + sweep * 0.14);
                float3 glow = rainbow * 0.85 + 0.15;
                float3 colour = lerp(shell, glow, _EdgeMode) * _GlowStrength;
                return half4(MixFog(colour, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
