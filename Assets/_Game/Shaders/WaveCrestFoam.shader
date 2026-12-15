Shader "Game/WaveCrestFoam"
{
    Properties
    {
        _FoamMap ("Foam Pattern", 2D) = "white" {}
        _FoamColor ("Foam Color", Color) = (0.93, 0.98, 1, 1)
        _FoamScale ("Pattern Scale Per Metre", Float) = 0.3
        _CrestStart ("Crest Start (Amplitude Fraction)", Range(0, 1)) = 0.45
        _CrestFull ("Full Foam (Amplitude Fraction)", Range(0, 1)) = 0.85
        _WaveAmplitude ("Current Wave Amplitude", Float) = 0.2
        _WaterLevel ("Sea Level", Float) = 5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_FoamMap);
            SAMPLER(sampler_FoamMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _FoamColor;
                float _FoamScale;
                float _CrestStart;
                float _CrestFull;
                float _WaterLevel;
                float _WaveAmplitude;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fog : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS + float3(0, 0.025, 0));
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float crest = smoothstep(_CrestStart, max(_CrestStart + 0.01, _CrestFull),
                    (input.positionWS.y - _WaterLevel) / clamp(_WaveAmplitude, 0.1, 0.6));
                float2 uv = input.positionWS.xz * _FoamScale;
                half patternA = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, uv + _Time.y * float2(0.035, 0.02)).r;
                half patternB = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, uv * 1.37 + _Time.y * float2(-0.025, 0.015)).r;
                half pattern = max(patternA, patternB * 0.75);
                half alpha = smoothstep(lerp(0.85, 0.45, crest), lerp(0.98, 0.75, crest), pattern) * crest;
                alpha *= lerp(0.55, 1.0, saturate(_WaveAmplitude));
                clip(alpha - 0.015);
                return half4(MixFog(_FoamColor.rgb, input.fog), alpha * _FoamColor.a);
            }
            ENDHLSL
        }
    }
}
