// A painted sky: bands of colour, with flat clouds by day or stars by night.
Shader "Hoverboard/Sky"
{
    Properties
    {
        _HorizonColor("Horizon", Color) = (0.8, 0.94, 1, 1)
        _TopColor("Top", Color) = (0.24, 0.62, 1, 1)
        _CloudColor("Clouds", Color) = (1, 1, 1, 1)
        _Clouds("How much cloud", Range(0, 1)) = 1
        _Stars("How many stars", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HorizonColor;
                half4 _TopColor;
                half4 _CloudColor;
                half _Clouds;
                half _Stars;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 way : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.way = positionOS.xyz;
                return output;
            }

            float Hash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            // Rows of round puffs standing on a flat base.
            half Puffs(float around, float height, float row)
            {
                float across = around * 14.0 + row * 0.37;
                float cell = floor(across);
                float chance = Hash(float2(cell, row));
                float middle = frac(across) - 0.5;
                float base = 0.10 + row * 0.13 + chance * 0.05;
                float size = 0.35 * chance;
                float top = 0.0;
                for (int puff = -1; puff <= 1; puff++)
                {
                    float away = (middle - puff * size * 0.55) / max(size * (puff == 0 ? 0.62 : 0.42), 1e-3);
                    top = max(top, sqrt(saturate(1.0 - away * away)) * size * (puff == 0 ? 0.24 : 0.15));
                }
                return step(0.45, chance) * step(base, height) * step(height, base + top);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 way = normalize(input.way);
                float height = way.y;
                float around = atan2(way.x, way.z) / TWO_PI + 0.5;
                half3 color = lerp(_HorizonColor.rgb, _TopColor.rgb, floor(saturate(height * 1.6) * 6.0) / 6.0);

                half cloud = max(Puffs(around, height, 0.0), max(Puffs(around, height, 1.0), Puffs(around, height, 2.0)));
                color = lerp(color, _CloudColor.rgb, cloud * _Clouds);

                float2 grid = float2(around * 160.0, height * 40.0);
                float2 cell = floor(grid);
                float2 within = frac(grid) - 0.5;
                half star = step(0.95, Hash(cell)) * step(abs(within.x) + abs(within.y), 0.16) * step(0.05, height);
                color += star * _Stars;
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
