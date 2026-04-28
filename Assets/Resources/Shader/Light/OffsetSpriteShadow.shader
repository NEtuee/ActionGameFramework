Shader "GameFramework/OffsetSpriteShadow"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _ShadowStrength ("Shadow Strength", Range(0,1)) = 0.65
        _ShadowDistanceFadeParams ("Shadow Distance Fade Params (start,end)", Vector) = (0, 0, 0, 0)
        _BaseOffset ("Base Offset", Float) = 0.05
        _OffsetPerUnit ("Offset Per Unit (1/dist)", Float) = 0.10
        _MaxOffset ("Offset Max Distance Ratio (x boundsWidth)", Float) = 1.0
        _ShadowAlphaCutoff ("Shadow Alpha Cutoff (0=off)", Range(0,1)) = 0

        _OffsetShadowFadeUseXYDistance ("Fade Use XY Distance (0/1)", Float) = 0
        _OffsetShadowFadeLimitToXYRadius ("Fade Limit To XY Radius (0/1)", Float) = 0
        _OffsetShadowFadeXYRadius ("Fade XY Radius (world units)", Float) = 0

    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" "DisableBatching"="True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        float4 _MainTex_ST;
        float _ShadowStrength;
        float2 _ShadowDistanceFadeParams;
        float _BaseOffset;
        float _OffsetPerUnit;
        float _MaxOffset;
        float _ShadowAlphaCutoff;

        float _OffsetShadowFadeUseXYDistance;
        float _OffsetShadowFadeLimitToXYRadius;
        float _OffsetShadowFadeXYRadius;

        float4 _OffsetShadowLightPosWS;

        struct Attributes
        {
            float3 positionOS   : POSITION;
            float4 color        : COLOR;
            float2 uv           : TEXCOORD0;
            float3 normal       : NORMAL;
            UNITY_SKINNED_VERTEX_INPUTS
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float4 color : COLOR;
            half isNegativeZ : TEXCOORD1;
            half fade : TEXCOORD2;
            float2 shadowWorldXY : TEXCOORD3;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        float ComputeShadowFade(float dist, float2 fadeParams)
        {
            float startDist = fadeParams.x;
            float endDist = fadeParams.y;

            if (endDist <= startDist + 1e-5)
                return 1.0;

            float t = saturate((dist - startDist) / max(endDist - startDist, 1e-5));
            return smoothstep(0.0, 1.0, t);
        }

        Varyings vert(Attributes input)
        {
            Varyings output;

            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            UNITY_SKINNED_VERTEX_COMPUTE(input);
            SetUpSpriteInstanceProperties();
            input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

            float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
            float2 deltaXZ = pivotWS.xz - _OffsetShadowLightPosWS.xz;
            float len2XZ = dot(deltaXZ, deltaXZ);
            float invLenXZ = rsqrt(max(len2XZ, 1e-6));
            float distXZ = max(len2XZ * invLenXZ, 1e-3);

            float2 deltaXY = pivotWS.xy - _OffsetShadowLightPosWS.xy;
            float len2XY = dot(deltaXY, deltaXY);
            float invLenXY = rsqrt(max(len2XY, 1e-6));
            float distXY = max(len2XY * invLenXY, 1e-3);

            float fadeDist = lerp(distXZ, distXY, saturate(_OffsetShadowFadeUseXYDistance));
            

            float2 dir = deltaXZ * invLenXZ;

            dir.y = 0;

            float dz = pivotWS.z - _OffsetShadowLightPosWS.z;
            output.isNegativeZ = (dz < 0.0) ? (half)1.0 : (half)0.0;

            float boundsSizeX = max(unity_RendererBounds_Max.x - unity_RendererBounds_Min.x, 0.0);
            float maxOffset = max(boundsSizeX * 0.65, 0.0);

            float offset;
            //if (dz < 0.0)
            {
                float maxDist = max(boundsSizeX * _MaxOffset, 1e-3);
                float t = saturate(distXZ / maxDist);
                offset = lerp(0.0, maxOffset, t);
            }
            // else
            //     offset = _BaseOffset + (_OffsetPerUnit / dist);
            offset = clamp(offset, 0.0, maxOffset);

            float3 posWS = TransformObjectToWorld(input.positionOS);

            if (dz < 0.0)
            {
                output.fade = 1.0;

                posWS.y += -0.25;
            }
            else
            {
                float fade = ComputeShadowFade(fadeDist, _ShadowDistanceFadeParams);
                output.fade = (half)fade;

                posWS.y = pivotWS.y + (posWS.y - pivotWS.y) * 1.2;
            }

            posWS.xy += dir * offset;

            output.shadowWorldXY = posWS.xy;

            output.positionCS = TransformWorldToHClip(posWS);
            output.uv = input.uv;
            output.color = input.color * unity_SpriteColor;
            return output;
        }

        half4 frag(Varyings input) : SV_Target
        {
            half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);

            half shadow = saturate(tex.a * input.color.a) * (half)(_ShadowStrength);

            if (_ShadowAlphaCutoff > 1e-5)
            {
                half w = (half)max(fwidth(shadow), 1e-4);
                shadow = (half)smoothstep((half)_ShadowAlphaCutoff - w, (half)_ShadowAlphaCutoff + w, shadow);
            }

            half fade = input.fade;
            if (_OffsetShadowFadeLimitToXYRadius > 0.5 && _OffsetShadowFadeXYRadius > 1e-5)
            {
                float2 d = input.shadowWorldXY - _OffsetShadowLightPosWS.xy;
                float dist2 = dot(d, d);
                float distXY = sqrt(max(dist2, 0.0));

                float feather = max(_OffsetShadowFadeXYRadius * 0.05, 0.01);
                float inside = smoothstep(_OffsetShadowFadeXYRadius + feather, _OffsetShadowFadeXYRadius - feather, distXY);
                fade = (half)lerp(1.0, (float)fade, inside);
            }

            half factor = (half)1.0 - (shadow * fade);

            if (input.isNegativeZ > (half)0.5)
                return half4(1, factor, 1, 1);
            return half4(factor, 1, 1, 1);
        }
        ENDHLSL

        Pass
        {
            Name "OffsetSpriteShadow_Universal2D"
            Tags { "LightMode"="Universal2D" }
            ZWrite Off
            ZTest Always
            Blend DstColor Zero, One Zero

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            ENDHLSL
        }

        Pass
        {
            Name "OffsetSpriteShadow_SRPDefaultUnlit"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            ZTest Always
            Blend DstColor Zero, One Zero

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            ENDHLSL
        }

        // Depth-tested variants (used by the renderer when depth occlusion is enabled).
        Pass
        {
            Name "OffsetSpriteShadow_Universal2D_DepthTest"
            Tags { "LightMode"="Universal2D" }
            ZWrite Off
            ZTest LEqual
            Blend DstColor Zero, One Zero

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            ENDHLSL
        }

        Pass
        {
            Name "OffsetSpriteShadow_SRPDefaultUnlit_DepthTest"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            ZTest LEqual
            Blend DstColor Zero, One Zero

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            ENDHLSL
        }
    }
}
