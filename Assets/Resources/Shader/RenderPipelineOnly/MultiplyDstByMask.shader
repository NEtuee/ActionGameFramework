Shader "GameFramework/MultiplyDstByMask"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "MultiplyDstByMask"
            ZWrite Off
            ZTest Always
            Cull Off

            // Multiply destination color by mask color.
            Blend DstColor Zero

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

            TEXTURE2D(_ShadowMaskTex); SAMPLER(sampler_ShadowMaskTex);
            float4 _ShadowMaskChannel; // one-hot channel selection for packed masks (default: R)

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(i.vertexID);
                o.uv = GetFullScreenTriangleTexCoord(i.vertexID);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_ShadowMaskTex, sampler_ShadowMaskTex, i.uv);

                // Back-compat: if channel is not set, fall back to R.
                half channelSum = (half)(_ShadowMaskChannel.x + _ShadowMaskChannel.y + _ShadowMaskChannel.z + _ShadowMaskChannel.w);
                half4 ch = (channelSum > 0) ? (half4)_ShadowMaskChannel : half4(1, 0, 0, 0);
                half mask = dot(m, ch);
                return half4(mask, mask, mask, 1);
            }
            ENDHLSL
        }
    }
}
