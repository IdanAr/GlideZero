// A soap bubble in two tones: nearly clear in the middle, so whoever is inside stays easy to
// see, with a bright edge and one glint.
Shader "GlideZero/Bubble"
{
    Properties
    {
        [MainColor] _BaseColor("Middle", Color) = (0.5, 0.92, 1, 0.12)
        _EdgeColor("Edge", Color) = (0.8, 1, 1, 0.9)
        // How squarely it faces the eye where the edge ends: less makes the edge thinner.
        _EdgeFrom("Edge from", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                float _EdgeFrom;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float facing = saturate(dot(normal, normalize(_WorldSpaceCameraPos - input.positionWS)));
                // In view space, so the glint stays at the top left.
                float3 seen = mul((float3x3)UNITY_MATRIX_V, normal);
                float glint = step(length((seen.xy - float2(-0.5, 0.55)) * float2(1.0, 1.6)), 0.17);
                half4 color = lerp(_BaseColor, _EdgeColor, saturate(step(facing, _EdgeFrom) + glint));
                half4 soft = lerp(_BaseColor, _EdgeColor, 0.35h);
                return facing > _EdgeFrom && facing < _EdgeFrom + 0.12 && glint < 0.5 ? soft : color;
            }
            ENDHLSL
        }
    }
}
