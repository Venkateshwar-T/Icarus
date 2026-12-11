Shader "Icarus/URP/MoonRadialGlow"
{
    Properties
    {
        [HDR] _MoonColor ("Moon Color (HDR)", Color) = (0.90, 0.94, 1.00, 1.0)
        _CraterColor ("Crater Shadow Color", Color) = (0.62, 0.71, 0.85, 1.0)
        _GlowColor ("Moonlight Halo Color", Color) = (0.62, 0.80, 1.00, 1.0)
        _Intensity ("HDR Intensity", Range(0.0, 6.0)) = 1.75
        _Radius ("Disk Radius", Range(0.01, 0.45)) = 0.14
        _GlowRadius ("Glow Radius", Range(0.05, 0.5)) = 0.48
        _Falloff ("Glow Falloff", Range(0.5, 6.0)) = 2.05
        _EdgeSoftness ("Disk Edge Softness", Range(0.002, 0.08)) = 0.016
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-95"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "MoonRadialGlow"

            HLSLPROGRAM
            #pragma vertex MoonVertex
            #pragma fragment MoonFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _MoonColor;
                half4 _CraterColor;
                half4 _GlowColor;
                half _Intensity;
                half _Radius;
                half _GlowRadius;
                half _Falloff;
                half _EdgeSoftness;
            CBUFFER_END

            half EvaluateCrater(half2 diskUv, half2 center, half radius)
            {
                half d = length(diskUv - center);
                half inner = 1.0h - smoothstep(radius * 0.65h, radius, d);
                half rim = smoothstep(radius * 0.72h, radius * 0.92h, d) * (1.0h - smoothstep(radius * 0.92h, radius * 1.15h, d));
                return saturate(inner * 0.85h - rim * 0.18h);
            }

            Varyings MoonVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 MoonFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 centered = input.uv - float2(0.5, 0.5);
                half dist = (half)length(centered);

                half softness = max(_EdgeSoftness, 0.001h);
                half diskRadius = max(_Radius, 0.01h);
                half glowRadius = max(_GlowRadius, diskRadius + 0.01h);

                half diskMask = 1.0h - smoothstep(diskRadius - softness, diskRadius + softness, dist);

                half2 diskUv = (half2)(centered / diskRadius);
                half radialSq = saturate(dot(diskUv, diskUv));
                half sphereDepth = sqrt(1.0h - radialSq);
                half limbShade = lerp(0.80h, 1.04h, sphereDepth);

                half craterMask = 0.0h;
                craterMask = max(craterMask, EvaluateCrater(diskUv, half2(-0.32h, 0.22h), 0.24h));
                craterMask = max(craterMask, EvaluateCrater(diskUv, half2(0.28h, -0.16h), 0.28h));
                craterMask = max(craterMask, EvaluateCrater(diskUv, half2(-0.12h, -0.42h), 0.18h));
                craterMask = max(craterMask, EvaluateCrater(diskUv, half2(0.14h, 0.38h), 0.15h));
                craterMask = max(craterMask, EvaluateCrater(diskUv, half2(-0.46h, -0.10h), 0.13h));

                half3 surfaceRgb = lerp(_MoonColor.rgb * limbShade, _CraterColor.rgb, craterMask * 0.68h);
                half3 coreRgb = surfaceRgb * _Intensity;

                half glowT = saturate(1.0h - saturate((dist - diskRadius) / (glowRadius - diskRadius)));
                half outerMask = 1.0h - smoothstep(glowRadius * 0.68h, glowRadius, dist);
                half haloMask = pow(glowT, max(_Falloff, 0.1h)) * outerMask;
                half3 haloRgb = _GlowColor.rgb * lerp(0.48h, max(_Intensity * 0.62h, 0.72h), haloMask);

                half alpha = saturate(max(diskMask, haloMask * 0.68h * _GlowColor.a) * _MoonColor.a);
                half3 rgb = lerp(haloRgb, coreRgb, diskMask);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
