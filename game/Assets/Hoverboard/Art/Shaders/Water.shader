// Flat cartoon water: two tones, short glints that drift, and foam along the shore.
// The mesh's red says how deep it is: a half where it meets the land.
Shader "Hoverboard/Water"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (0.1, 0.7, 0.9, 1)
        _DeepColor("Deep colour", Color) = (0.05, 0.55, 0.85, 1)
        _GlintColor("Glint colour", Color) = (0.8, 0.97, 1, 1)
        _GlintColorB("Second glint colour", Color) = (0.8, 0.97, 1, 1)
        _FoamColor("Foam colour", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Haze.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _DeepColor;
                half4 _GlintColor;
                half4 _GlintColorB;
                half4 _FoamColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half depth : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.depth = input.color.r;
                return output;
            }

            float Hash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            // One slanted dash in some of the cells of a grid, that comes and goes.
            half Glints(float2 at, float time)
            {
                float2 grid = at / float2(3.2, 1.7);
                float2 cell = floor(grid);
                float chance = Hash(cell);
                float2 within = (frac(grid) - 0.5) * float2(3.2, 1.7);
                within.y += 0.25 * within.x + 0.15 * sin(time + chance * 6.28);
                float open = saturate(sin(time * 0.7 + chance * 40.0) * 2.0);
                float2 size = float2(0.95, 0.11) * open;
                return step(0.55, chance) * step(abs(within.x) / max(size.x, 1e-3) + abs(within.y) / max(size.y, 1e-3), 1.0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 at = input.positionWS.xz;
                float time = _Time.y;
                float wave = sin(at.x * 0.35 + time * 0.5) + sin(at.y * 0.45 - time * 0.4 + at.x * 0.2);
                half3 color = lerp(_DeepColor.rgb, _BaseColor.rgb, step(0.2, wave));
                half glint = Glints(at + float2(time * 0.25, 0.0), time);
                color = lerp(color, step(0.78, Hash(floor(at / 7.0))) > 0.5 ? _GlintColorB.rgb : _GlintColor.rgb, glint);
                float shore = input.depth + 0.03 * sin(time * 1.3 + (at.x + at.y) * 0.8);
                color = lerp(color, _FoamColor.rgb, step(shore, 0.74));
                return half4(Haze(color, input.positionWS), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 Frag() : SV_Target
            {
                return half4(0.0h, 1.0h, 0.0h, 0.0h);
            }
            ENDHLSL
        }
    }
}
