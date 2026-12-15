Shader "XRIT/BiRP_Fresnel"
{
    Properties
    {
        _BaseColor ("_BaseColor", Color) = (0, 0, 0, 1)
        _MainTex ("Texture", 2D) = "white" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0
        _Metallic ("Metalness", Range(0, 1)) = 0
        _RimColor ("_RimColor", Color) = (1,1,1,1)
        [PowerSlider(4)]_RimPower ("_RimPower", Range(0.25, 10)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Opaque"
        }
        LOD 200

        CGPROGRAM
        #if !defined(UNITY_USES_HDRP) && !defined(UNITY_USES_URP)

        #pragma surface surf Standard fullforwardshadows


        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _BaseColor;
        half _Smoothness;
        half _Metallic;
        float3 _RimColor;
        float _RimPower;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldNormal;
            float3 viewDir;
            INTERNAL_DATA
        };




        UNITY_INSTANCING_BUFFER_START(Props)
        UNITY_INSTANCING_BUFFER_END(Props)

        half4 LightingSimpleLambert (SurfaceOutput s, half3 lightDir, half atten) {
              half NdotL = dot (s.Normal, lightDir);
              half4 c;
              c.rgb = s.Albedo * _LightColor0.rgb * (NdotL * atten);
              c.a = s.Alpha;
              return c;
          }

        void surf(Input i, inout SurfaceOutputStandard o)
        {

            fixed4 col = tex2D(_MainTex, i.uv_MainTex);
            col *= _BaseColor;
            o.Albedo = col.rgb;

            o.Metallic = _Metallic;
            o.Smoothness = _Smoothness;

            float fresnel = dot(i.worldNormal, i.viewDir);

            fresnel = saturate(1 - fresnel);

            fresnel = pow(fresnel, _RimPower);

            float3 fresnelColor = fresnel * _RimColor;

            o.Emission = fresnelColor;
        }
        #endif
        ENDCG
    }
    FallBack "Diffuse"
    FallBack "Standard"
}
