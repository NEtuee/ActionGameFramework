Shader "GameFramework/UVThreeZoneCircle"
{
    Properties
    {
        _NearColor("Near Color", Color) = (1, 1, 1, 1)
        _MiddleColor("Middle Color", Color) = (1, 1, 1, 1)
        _FarColor("Far Color", Color) = (1, 1, 1, 1)

        _NearRadius("Near Radius (UV)", Float) = 0.15
        _MiddleRadius("Middle Radius (UV)", Float) = 0.30
        _FarRadius("Far Radius (UV)", Float) = 0.45

        _NearFeather("Near->Middle Feather (UV)", Float) = 0.01
        _MiddleFeather("Middle->Far Feather (UV)", Float) = 0.01
        _FarFeather("Far Edge Feather (UV)", Float) = 0.01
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
            Name "UVThreeZoneCircle"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _NearColor;
            float4 _MiddleColor;
            float4 _FarColor;

            float _NearRadius;
            float _MiddleRadius;
            float _FarRadius;

            float _NearFeather;
            float _MiddleFeather;
            float _FarFeather;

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

            half4 frag(Varyings i) : SV_Target
            {
                float2 center = float2(0.5, 0.5);
                float dist = distance(i.uv, center);

                float r0 = max(_NearRadius, 0.0);
                float r1 = max(_MiddleRadius, r0);
                float r2 = max(_FarRadius, r1);

                float f0 = max(_NearFeather, 0.0);
                float f1 = max(_MiddleFeather, 0.0);
                float f2 = max(_FarFeather, 0.0);

                float t0 = smoothstep(r0 - f0, r0 + f0, dist);
                float t1 = smoothstep(r1 - f1, r1 + f1, dist);
                float t2 = smoothstep(r2 - f2, r2 + f2, dist);

                float4 col = lerp(_NearColor, _MiddleColor, t0);
                col = lerp(col, _FarColor, t1);
                col.a *= (1.0 - t2);

                return half4(col.rgb, col.a);
            }
            ENDHLSL
        }
    }
}
