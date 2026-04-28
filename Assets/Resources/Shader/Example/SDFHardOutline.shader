Shader "GameFramework/SDFHardOutline"
{
    Properties
    {
        _Color("Outline Color", Color) = (1,1,1,1)
        _Inside("Inside Thickness (World Units)", Float) = 0.1
        _Outside("Outside Thickness (World Units)", Float) = 0.1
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
            Name "SDFHardOutline"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_SDFTexture);
            SAMPLER(sampler_SDFTexture);

            float4 _Color;
            float _Inside;
            float _Outside;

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
                float orthoWidth = unity_OrthoParams.x * 2.0;
                float orthoHeight = unity_OrthoParams.y * 2.0;

                if (isOrtho < 0.5)
                    return 1.0;

                float worldPerTexelX = orthoWidth / (float)w;
                float worldPerTexelY = orthoHeight / (float)h;
                return 0.5 * (worldPerTexelX + worldPerTexelY);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float sdfTexels = SAMPLE_TEXTURE2D(_SDFTexture, sampler_SDFTexture, i.uv).r;

                float worldPerTexel = max(WorldPerSdfTexel(), 1e-6);

                float insideTexels = max(_Inside, 0.0) / worldPerTexel;
                float outsideTexels = max(_Outside, 0.0) / worldPerTexel;

                float inOutside = (sdfTexels >= 0.0 && sdfTexels <= outsideTexels) ? 1.0 : 0.0;
                float inInside = (sdfTexels < 0.0 && (-sdfTexels) <= insideTexels) ? 1.0 : 0.0;
                float mask = saturate(inOutside + inInside);

                return half4(_Color.rgb, _Color.a * mask);
            }
            ENDHLSL
        }
    }
}
