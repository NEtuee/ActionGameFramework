Shader "GameFramework/SDFShadowSpectralEdge"
{
    Properties
    {
        _MainTex("Light Texture", 2D) = "black" {}
        _BandWidth("Edge Band Width (World Units)", Float) = 0.25
        _FadeDistance("Fade Out Distance (World Units)", Float) = 1.0

        _Strength("Spectral Strength", Range(0, 1)) = 0.15
        _Frequency("Spectral Frequency", Float) = 6.0
        _ShadowOnly("Shadow Only (0/1)", Float) = 1.0
        _ShadowMaskPower("Shadow Mask Power", Float) = 1.5

        _Animate("Animate (0/1)", Float) = 0.0
        _Speed("Animation Speed", Float) = 0.5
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
            Name "SDFShadowSpectralEdge"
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

            float _BandWidth;
            float _FadeDistance;

            float _Strength;
            float _Frequency;
            float _ShadowOnly;
            float _ShadowMaskPower;

            float _Animate;
            float _Speed;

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

            float3 Spectral(float x)
            {
                const float TAU = 6.28318530718;
                float3 phase = float3(0.0, 0.3333333, 0.6666666);
                return 0.5 + 0.5 * cos(TAU * (x + phase));
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 lightCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);

                float sdfTexels = SAMPLE_TEXTURE2D(_SDFTexture, sampler_SDFTexture, i.uv).r;
                float sdfWorld = sdfTexels * max(WorldPerSdfTexel(), 1e-6);

                float outsideMask = (sdfWorld > 0.0) ? 1.0 : 0.0;

                float band = max(_BandWidth, 1e-5);
                float edgeFactor = saturate(1.0 - (sdfWorld / band));

                float fadeDist = max(_FadeDistance, band);
                float distFade = 1.0 - saturate((sdfWorld - 0.0) / fadeDist);

                float effectMask = outsideMask * edgeFactor * distFade;

                float luminance = dot(lightCol.rgb, float3(0.2126, 0.7152, 0.0722));
                float shadowMask = saturate(1.0 - luminance);
                shadowMask = pow(shadowMask, max(_ShadowMaskPower, 0.0));

                if (_ShadowOnly > 0.5)
                    effectMask *= shadowMask;

                float timePhase = (_Animate > 0.5) ? (_Time.y * _Speed) : 0.0;
                float phase = (sdfWorld * _Frequency) + timePhase;
                float3 rainbow = Spectral(phase);

                float strength = saturate(_Strength);
                float3 outRgb = lightCol.rgb + lightCol.rgb * rainbow * (strength * effectMask);

                return half4(outRgb, lightCol.a);
            }
            ENDHLSL
        }
    }
}
