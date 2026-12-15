Shader "Game/SeaHazardFoam"
{
    Properties
    {
        _FlowTime ("Flow Time", Float) = 0
        _Basin ("Basin", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _FlowTime;
                float _Basin;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            float Hash(float2 value)
            {
                return frac(sin(dot(value, float2(127.1, 311.7))) * 43758.5453);
            }
            float Noise(float2 value)
            {
                float2 cell = floor(value);
                float2 blend = frac(value);
                blend = blend * blend * (3 - 2 * blend);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), blend.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), blend.x), blend.y);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_Basin > 0.5)
                {
                    float radius = length(input.uv * 2 - 1);
                    float alpha = pow(saturate(1 - radius), 1.2) * 0.85;
                    return half4(0.008, 0.045, 0.06, alpha);
                }
                float edge = saturate(1 - abs(input.uv.y * 2 - 1));
                float noise = Noise(float2(input.uv.x * .8 - _FlowTime * .6, input.uv.y * 3)) * .6
                    + Noise(input.uv * float2(2.4, 9) + _FlowTime * .25) * .4;
                float bubbles = smoothstep(.15, .65, edge + noise * .8 - .3);
                return half4(0, 0, 0, 0);
            }
            ENDHLSL
        }
    }
}
