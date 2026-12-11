Shader "Icarus/URP/SkyGradient"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.24, 0.58, 0.90, 1.0)
        _MiddleColor ("Middle Color", Color) = (0.49, 0.78, 0.96, 1.0)
        _BottomColor ("Bottom Color", Color) = (0.84, 0.94, 1.00, 1.0)
        _MiddleStop ("Middle Stop", Range(0.05, 0.95)) = 0.48
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Background"
            "RenderType" = "Opaque"
            "IgnoreProjector" = "True"
        }

        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "SkyGradient"

            HLSLPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment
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
                half4 _TopColor;
                half4 _MiddleColor;
                half4 _BottomColor;
                half _MiddleStop;
            CBUFFER_END

            Varyings SkyVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 SkyFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half y = saturate((half)input.uv.y);
                half mid = clamp(_MiddleStop, 0.05h, 0.95h);
                half lowerT = saturate(y / mid);
                half upperT = saturate((y - mid) / (1.0h - mid));

                half4 lower = lerp(_BottomColor, _MiddleColor, lowerT);
                half4 color = lerp(lower, _TopColor, step(mid, y) * upperT);
                return half4(color.rgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
