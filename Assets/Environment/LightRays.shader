Shader "IntoTheBlue/LightRays"
{
    Properties
    {
        _Color ("Color", Color) = (0.5, 0.85, 1, 1)
        _Intensity ("Intensity", Range(0, 1)) = 0.18
        _Speed ("Speed", Range(0, 2)) = 0.4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                float _Speed;
            CBUFFER_END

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
                float phase : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;

                // Cada rayo parpadea a su ritmo.
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                output.phase = origin.x * 1.7 + origin.z * 2.3;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Bordes laterales suaves, se apaga hacia abajo y en el extremo superior.
                half across = sin(input.uv.x * 3.14159);
                across *= across;
                half along = smoothstep(0.0, 0.7, input.uv.y) * smoothstep(1.0, 0.85, input.uv.y);
                half pulse = 0.7 + 0.3 * sin(_Time.y * _Speed + input.phase);

                return half4(_Color.rgb * (across * along * pulse * _Intensity), 1);
            }
            ENDHLSL
        }
    }
}
