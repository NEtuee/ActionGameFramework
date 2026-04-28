Shader "GameFramework/SDFLightEdgeFade"
{
    Properties
    {
        _MainTex("Light Texture", 2D) = "black" {}
        _InsideRange("Fade Inside Range (World Units)", Float) = 0.25
        _OutsideRange("Fade Outside Range (World Units)", Float) = 0.25
        _AAScale("Edge AA Scale", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "SDFLightEdgeFade"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            TEXTURE2D(_SDFTexture);
            SAMPLER(sampler_SDFTexture);

            float _InsideRange;
            float _OutsideRange;
            float _AAScale;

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

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float2 TexelSizeSdf()
            {
                uint w, h;
                _SDFTexture.GetDimensions(w, h);
                w = max(w, 1u);
                h = max(h, 1u);
                return 1.0 / float2((float)w, (float)h);
            }

            float SampleSdfTexels(float2 uv)
            {
                float sdf0 = SAMPLE_TEXTURE2D(_SDFTexture, sampler_SDFTexture, uv).r;

                float2 ts = TexelSizeSdf();
                float sdf1 = SAMPLE_TEXTURE2D(_SDFTexture, sampler_SDFTexture, uv + float2(ts.x, 0)).r;
                float sdf2 = SAMPLE_TEXTURE2D(_SDFTexture, sampler_SDFTexture, uv + float2(0, ts.y)).r;
                float sdf3 = SAMPLE_TEXTURE2D(_SDFTexture, sampler_SDFTexture, uv + ts).r;
                return 0.25 * (sdf0 + sdf1 + sdf2 + sdf3);
            }

            float WorldPerSdfTexel()
            {
                uint w, h;
                _SDFTexture.GetDimensions(w, h);
                w = max(w, 1u);
                h = max(h, 1u);

                float isOrtho = unity_OrthoParams.w;
                if (isOrtho < 0.5)
                    return 1.0;

                float orthoWidth = unity_OrthoParams.x * 2.0;
                float orthoHeight = unity_OrthoParams.y * 2.0;

                float worldPerTexelX = orthoWidth / (float)w;
                float worldPerTexelY = orthoHeight / (float)h;
                return 0.5 * (worldPerTexelX + worldPerTexelY);
            }

            half4 frag(Varyings i) : SV_Target  
            {
                half4 lightCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);

                float sdfTexels = SampleSdfTexels(i.uv);
                float sdfWorld = sdfTexels * max(WorldPerSdfTexel(), 1e-6);

                float inside = max(_InsideRange, 0.0);
                float outside = max(_OutsideRange, 0.0);

                float aa = max(fwidth(sdfWorld) * max(_AAScale, 0.0), 0.0);
                
                float keep = 1.0 - smoothstep(-inside - aa, outside + aa, sdfWorld);
                return half4(lightCol.rgb * (half)keep, lightCol.a);
            }
            ENDHLSL
        }
    }
}
