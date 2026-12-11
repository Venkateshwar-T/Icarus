Shader "Icarus/URP/SunRadialGlow"
{
    Properties
    {
        [HDR] _SunColor ("Sun Color (HDR)", Color) = (1.0, 0.95, 0.80, 1.0)
        _GlowColor ("Glow Color", Color) = (1.0, 0.90, 0.66, 1.0)
        _Intensity ("HDR Intensity", Range(0.5, 8.0)) = 2.3
        _Radius ("Disk Radius", Range(0.01, 0.45)) = 0.13
        _GlowRadius ("Glow Radius", Range(0.05, 0.5)) = 0.47
        _Falloff ("Glow Falloff", Range(0.5, 6.0)) = 2.4
        _EdgeSoftness ("Disk Edge Softness", Range(0.002, 0.08)) = 0.02
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-100"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "SunRadialGlow"

            HLSLPROGRAM
            #pragma vertex SunVertex
            #pragma fragment SunFragment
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
                half4 _SunColor;
                half4 _GlowColor;
                half _Intensity;
                half _Radius;
                half _GlowRadius;
                half _Falloff;
                half _EdgeSoftness;
            CBUFFER_END

            Varyings SunVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 SunFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 centered = input.uv - float2(0.5, 0.5);
                half dist = (half)length(centered);

                half softness = max(_EdgeSoftness, 0.001h);
                half diskRadius = max(_Radius, 0.01h);
                half glowRadius = max(_GlowRadius, diskRadius + 0.01h);

                half diskMask = 1.0h - smoothstep(diskRadius - softness, diskRadius + softness, dist);

                half glowT = saturate(1.0h - saturate((dist - diskRadius) / (glowRadius - diskRadius)));
                half outerMask = 1.0h - smoothstep(glowRadius * 0.72h, glowRadius, dist);
                half haloMask = pow(glowT, max(_Falloff, 0.1h)) * outerMask;

                half3 coreRgb = _SunColor.rgb * _Intensity;
                half3 haloRgb = _GlowColor.rgb * lerp(0.55h, max(_Intensity * 0.65h, 0.85h), haloMask);

                half alpha = saturate(max(diskMask, haloMask * 0.72h * _GlowColor.a) * _SunColor.a);
                half3 rgb = lerp(haloRgb, coreRgb, diskMask);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
