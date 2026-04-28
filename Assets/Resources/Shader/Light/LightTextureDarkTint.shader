Shader "GameFramework/LightTextureDarkTint"
{
    Properties
    {
        _MainTex ("Light Texture", 2D) = "black" {}
        _AmbientColor ("Ambient (Dark) Color", Color) = (0,0,0,1)
        _LightScale ("Light Scale", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Transparent" }

        Pass
        {
            Name "LightTextureDarkTint"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            float4 _MainTex_ST;
            float4 _AmbientColor;
            float _LightScale;
            
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);

                float3 lightRgb = col.rgb * _LightScale;
                float3 rgb = _AmbientColor.rgb + lightRgb;

                return float4(rgb, col.a);
            }
            ENDHLSL
        }
    }
}
