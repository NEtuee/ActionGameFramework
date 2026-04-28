Shader "GameFramework/ProjectedSpriteShadow"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _ShadowStrength ("Shadow Strength", Range(0,1)) = 0.65
        _ShadowAlphaCutoff ("Shadow Alpha Cutoff (0=off)", Range(0,1)) = 0
        _ShadowDistanceFadeParams ("Shadow Distance Fade Params (start,end)", Vector) = (0, 0, 0, 0)
        _FlattenY ("Flatten Y (0=flat)", Range(0,1)) = 0.0
        _BaseOffset ("Base Offset", Float) = 0.05
        _OffsetPerUnit ("Offset Per Unit", Float) = 0.10
        _MaxOffset ("Max Offset", Float) = 2.0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" "DisableBatching"="True" }
        ZWrite Off
        ZTest Always
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        float4 _MainTex_ST;
        float _ShadowStrength;
        float _ShadowAlphaCutoff;
        float2 _ShadowDistanceFadeParams;
        float _FlattenY;
        float _BaseOffset;
        float _OffsetPerUnit;
        float _MaxOffset;

        float4 _ProjectedShadowLightPosWS;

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
            UNITY_VERTEX_OUTPUT_STEREO
        };

        float ComputeShadowFade(float dist, float2 fadeParams)
        {
            float startDist = fadeParams.x;
            float endDist = fadeParams.y;
            float invDenom = rcp(max(endDist - startDist, 1e-5));
            float fadeEnabled = saturate((endDist - dist) * invDenom);
            float enabled = step(startDist + 1e-5, endDist);
            return lerp(1.0, fadeEnabled, enabled);
        }

        Varyings vert(Attributes input)
        {
            Varyings output;

            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            UNITY_SKINNED_VERTEX_COMPUTE(input);
            SetUpSpriteInstanceProperties();
            input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

            float3 posOS = input.positionOS;
            float originalYOS = posOS.y;

            float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
            float2 deltaXZ = pivotWS.xz - _ProjectedShadowLightPosWS.xz;
            float len2 = dot(deltaXZ, deltaXZ);
            float invLen = rsqrt(max(len2, 1e-6));
            float dist = len2 * invLen;
            output.fade = (half)ComputeShadowFade(dist, _ShadowDistanceFadeParams);
            float zSign = (deltaXZ.y < 0.0) ? -1.0 : 1.0;

            output.isNegativeZ = (zSign < 0.0) ? (half)1.0 : (half)0.0;
            
            float flatten = max(_FlattenY, 1e-3);
            posOS.y *= flatten * zSign;

            float2 dirXZ = deltaXZ * invLen;
            
            float baseOffset = min(_BaseOffset, _MaxOffset);
            
            float3 worldUp = mul((float3x3)GetObjectToWorldMatrix(), float3(0, 1, 0));
            float worldScaleY = max(length(worldUp), 1e-5);
            float heightWS = max(originalYOS * worldScaleY, 0.0);
            
            float maxTilt = max(_MaxOffset - baseOffset, 0.0);
            float tiltOffset = min(heightWS * _OffsetPerUnit, maxTilt);

            float3 posWS = TransformObjectToWorld(posOS);
            
            posWS.x += dirXZ.x * (baseOffset + tiltOffset);
            posWS.y += zSign * baseOffset;

            output.positionCS = TransformWorldToHClip(posWS);
            output.uv = input.uv;
            output.color = input.color * unity_SpriteColor;
            return output;
        }

        half4 frag(Varyings input) : SV_Target
        {
            half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
           
            half a = saturate(tex.a * input.color.a);
            half cutoffEnabled = (half)step(1e-5, _ShadowAlphaCutoff);
            half binaryAlpha = (half)step(_ShadowAlphaCutoff, a);
            a = lerp(a, binaryAlpha, cutoffEnabled);

            half strength = (half)(_ShadowStrength * input.fade);
            half mask = saturate(1.0h - a * strength);

            if (input.isNegativeZ > (half)0.5)
                return half4(1.0h, mask, 1.0h, 1.0h);
            return half4(mask, 1.0h, 1.0h, 1.0h);
        }
        ENDHLSL

        Pass
        {
            Name "ProjectedSpriteShadowMask_Universal2D"
            Tags { "LightMode"="Universal2D" }
            Blend DstColor Zero

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            ENDHLSL
        }

        Pass
        {
            Name "ProjectedSpriteShadowMask_SRPDefaultUnlit"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend DstColor Zero

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            ENDHLSL
        }
    }
}
