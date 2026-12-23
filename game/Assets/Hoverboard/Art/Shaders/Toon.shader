// The one look of every model, road and prop: two flat tones, a thin rim from above and,
// where asked for, an outline of constant screen width.
Shader "Hoverboard/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Colour map", 2D) = "white" {}
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _Scroll("Repeats a second the picture moves by", Vector) = (0, 0, 0, 0)
        _ShadeColor("Shade tint", Color) = (0.5, 0.55, 0.75, 1)
        _ShadeStep("Shade step", Range(0, 1)) = 0.5
        _ShadeSoftness("Shade softness", Range(0.001, 0.5)) = 0.03
        _RimColor("Rim colour", Color) = (1, 1, 1, 1)
        _RimStrength("Rim strength", Range(0, 1)) = 0
        _EmissionMap("Emission map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        _GlowFrom("Only paint this bright glows", Range(0, 1)) = 0
        _OutlineColor("Outline colour", Color) = (0.05, 0.04, 0.1, 1)
        _OutlinePixels("Outline pixels at 1080p", Range(0, 8)) = 0
        // For the ground, whose vertex colours say where the second picture lies and how it is lit.
        [Toggle] _Ground("Is the ground", Float) = 0
        _PatchMap("Second colour map", 2D) = "white" {}
        _PatchTiling("Its repeats for each of the first", Float) = 2
        _PatchRim("Its edge", Color) = (1, 1, 1, 1)
        _ShoreColor("Shore colour", Color) = (1, 0.9, 0.7, 1)
        _ShoreLevel("Shore below this height", Float) = -1000
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // The same in every pass, or the SRP Batcher can't take the shader.
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _Scroll;
            half4 _BaseColor;
            half4 _ShadeColor;
            half4 _RimColor;
            half4 _EmissionColor;
            half4 _OutlineColor;
            half4 _PatchRim;
            half4 _ShoreColor;
            float _ShoreLevel;
            float _PatchTiling;
            half _Ground;
            half _ShadeStep;
            half _ShadeSoftness;
            half _RimStrength;
            half _GlowFrom;
            float _OutlinePixels;
            half _Cull;
        CBUFFER_END

        // Set by WorldLook for the whole scene. With an alpha of one, shadows are this colour
        // and have a hard edge; zero leaves each material its own.
        float4 _LookShade;
        // The share of every outline's width that is left out.
        float _LookThinner;
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _EMISSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Haze.hlsl"

            // How much of the sun's strength reaches the lit tone. It is what level ground
            // gets from a sun 50 degrees up, so colours look the same as on a lit road.
            #define SUN_SHARE 0.77h
            #define RIM_START 0.68h
            #define RIM_END 0.74h

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_PatchMap);
            SAMPLER(sampler_PatchMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 ground : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.ground = input.color;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                // Only the part past a whole repeat, or it turns coarse in a long session.
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap) + frac(_Scroll.xy * _Time.y);
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 normal = normalize(input.normalWS) * (front ? 1.0h : -1.0h);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half3 pool = 0.0h;
                if (_Ground > 0.5h)
                {
                    half3 patch = SAMPLE_TEXTURE2D(_PatchMap, sampler_PatchMap, input.uv * _PatchTiling).rgb;
                    albedo = lerp(albedo, _PatchRim.rgb, step(0.47h, input.ground.r));
                    albedo = lerp(albedo, patch, step(0.52h, input.ground.r));
                    albedo = lerp(albedo, _ShoreColor.rgb, step(input.positionWS.y, _ShoreLevel));
                    pool = input.ground.gba;
                }

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half facing = dot(normal, sun.direction) * 0.5h + 0.5h;
                half soft = lerp(_ShadeSoftness, 0.004h, _LookShade.w);
                half lit = smoothstep(_ShadeStep - soft, _ShadeStep + soft, facing);
                // A cast shadow is the same tone as the side turned from the sun.
                half edge = lerp(0.1h, 0.02h, _LookShade.w);
                lit *= smoothstep(0.5h - edge, 0.5h + edge, sun.shadowAttenuation);
                half3 shade = lerp(_ShadeColor.rgb, _LookShade.rgb, _LookShade.w);
                half3 light = sun.color * SUN_SHARE * lerp(shade, 1.0h, lit) + SampleSH(normal);

                half rim = smoothstep(RIM_START, RIM_END, 1.0h - saturate(dot(normal, view)));
                half3 rimLight = rim * saturate(normal.y) * _RimStrength * _RimColor.rgb * light;

                #if defined(_ADDITIONAL_LIGHTS)
                // The light loop's macros read these names.
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 extraLight = 0.0h;
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light extra = GetAdditionalLight(lightIndex, input.positionWS);
                    extraLight += extra.color * extra.distanceAttenuation * saturate(dot(normal, extra.direction));
                LIGHT_LOOP_END
                // Never past 1, so a lamp close by tints a surface and doesn't burn it white.
                light += extraLight / (1.0h + Max3(extraLight.r, extraLight.g, extraLight.b));
                #endif

                half3 color = albedo * (light + pool) + rimLight;
                #if defined(_EMISSION)
                half3 glow = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;
                glow *= _GlowFrom > 0.0h ? smoothstep(_GlowFrom, _GlowFrom + 0.1h, Max3(glow.r, glow.g, glow.b)) : 1.0h;
                color += glow * _EmissionColor.rgb;
                #endif
                return half4(Haze(color, input.positionWS), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            // The back of a slightly larger copy, seen around the edges of the model.
            Name "Outline"
            // URP draws this light mode and no made-up one. ViewMaterials.OutlineLightMode.
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                // The smoothed normal, from OutlineMesh. Skinning turns it with the bones.
                float4 tangentOS : TANGENT;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 positionCS = TransformObjectToHClip(input.positionOS.xyz);

                // Turned but not scaled, so a stretched cube keeps an even outline.
                float4x4 toWorld = GetObjectToWorldMatrix();
                float3 outWS = normalize(toWorld._m00_m10_m20) * input.tangentOS.x
                    + normalize(toWorld._m01_m11_m21) * input.tangentOS.y
                    + normalize(toWorld._m02_m12_m22) * input.tangentOS.z;
                float4 outCS = mul(UNITY_MATRIX_VP, float4(outWS, 0.0));

                // The way the vertex moves on the screen, in pixels, when pushed out.
                float2 onScreen = (outCS.xy * positionCS.w - positionCS.xy * outCS.w) * _ScreenParams.xy;
                onScreen /= max(length(onScreen), 1e-5);
                // Clip space is 2 high, so this is _OutlinePixels at 1080p at any height.
                float2 perPixel = 2.0 / 1080.0 * float2(_ScreenParams.y / _ScreenParams.x, 1.0);
                positionCS.xy += onScreen * perPixel * _OutlinePixels * (1.0 - _LookThinner) * positionCS.w;
                return positionCS;
            }

            half4 Frag() : SV_Target
            {
                return half4(_OutlineColor.rgb, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 toLight = normalize(_LightPosition - positionWS);
                #else
                float3 toLight = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, toLight)));
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            // The renderer's ambient occlusion takes its depth and normals from here.
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 normal = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                #if defined(_GBUFFER_NORMALS_OCT)
                float2 packed = saturate(PackNormalOctQuadEncode(normal) * 0.5 + 0.5);
                return half4(PackFloat2To888(packed), 0.0);
                #else
                return half4(normal, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
}
