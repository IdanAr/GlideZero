// Cartoon shards that fly out of one point, and a ring that spreads along the ground. The
// mesh is one unit across its reach and Burst scales it; _Age runs from 0 to 1.
Shader "Hoverboard/Burst"
{
    Properties
    {
        [MainColor] _BaseColor("Shard colour", Color) = (1, 0.8, 0.1, 1)
        _SecondColor("Other shards' colour", Color) = (1, 1, 1, 1)
        _InkColor("Shard edge", Color) = (0.1, 0.05, 0.15, 1)
        _RingColor("Ring colour", Color) = (1, 1, 1, 1)
        _Age("Age", Float) = 0
        _Shards("Part of the shards shown", Float) = 1
        _ShardSize("Shard size", Float) = 0.15
        _Rise("How high the shards go", Float) = 0.5
        _RingWidth("Ring width", Float) = 0.2
        // A shard's width as a part of its length, and how far out its ink begins: past 1 it has none.
        _Slim ("Slim", Float) = 0.5
        _InkFrom ("Ink from", Float) = 0.7
        _RingLift("Ring edge's height", Float) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SecondColor;
                half4 _InkColor;
                half4 _RingColor;
                float _Age;
                float _Shards;
                float _ShardSize;
                float _Rise;
                float _RingWidth;
                float _RingLift;
                float _Slim;
                float _InkFrom;
            CBUFFER_END

            struct Attributes
            {
                float4 direction : POSITION;
                // A shard's corner, or for the ring 0 inside and 1 outside.
                float2 corner : TEXCOORD0;
                // Chance from 0 to 1, and 1 for the ring.
                float2 kind : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                nointerpolation half2 kind : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                float age = saturate(_Age);
                float left = 1.0 - age;
                float spread = 1.0 - left * left * left;
                float chance = input.kind.x;
                float3 at;
                if (input.kind.y > 0.5)
                {
                    float radius = max(spread - (1.0 - input.corner.x) * _RingWidth * left, 0.0);
                    at = TransformObjectToWorld(float3(input.direction.x * radius,
                        input.corner.x * _RingLift * left, input.direction.z * radius));
                }
                else
                {
                    float far = 0.45 + 0.55 * chance;
                    float high = 4.0 * age * left * _Rise * input.direction.y;
                    at = TransformObjectToWorld(float3(input.direction.x * spread * far, high, input.direction.z * spread * far));
                    float3 going = float3(input.direction.x, input.direction.y * _Rise * (1.0 - 2.0 * age) * 2.0, input.direction.z);
                    going = normalize(TransformObjectToWorldDir(going) + float3(0.0, 1e-3, 0.0));
                    float3 side = normalize(cross(going, _WorldSpaceCameraPos - at) + float3(1e-4, 0.0, 0.0));
                    float scale = length(TransformObjectToWorldDir(float3(1.0, 0.0, 0.0), false));
                    float size = _ShardSize * scale * (1.0 - age * age) * (0.6 + 0.8 * frac(chance * 7.3)) * step(chance, _Shards);
                    at += going * input.corner.x * size + side * input.corner.y * size * _Slim;
                }

                Varyings output;
                output.positionCS = TransformWorldToHClip(at);
                output.corner = input.corner;
                output.kind = input.kind;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 shard = frac(input.kind.x * 3.7) > 0.5 ? _SecondColor.rgb : _BaseColor.rgb;
                shard = lerp(shard, _InkColor.rgb, step(_InkFrom, abs(input.corner.x) + abs(input.corner.y)));
                return half4(input.kind.y > 0.5 ? _RingColor.rgb : shard, 1.0h);
            }
            ENDHLSL
        }
    }
}
