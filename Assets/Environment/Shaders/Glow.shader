// Resplandor: un disco suave que siempre mira a la camara y suma luz.
// Sustituye a luces reales, que en Quest 3 salen caras.
Shader "IntoTheBlue/Glow"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.4, 0.8, 1, 1)
        _Softness ("Softness", Range(1, 6)) = 2.5
        _Pulse ("Pulse Amount", Range(0, 1)) = 0.25
        _PulseSpeed ("Pulse Speed", Range(0, 3)) = 0.15
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Softness;
                half _Pulse;
                half _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half strength : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 center = TransformObjectToWorld(float3(0, 0, 0));
                float size = length(TransformObjectToWorld(float3(1, 0, 0)) - center);

                // Mira a la posicion de la camara, no a su giro: asi no se inclina al ladear la cabeza.
                float3 toCamera = normalize(GetCameraPositionWS() - center);
                float3 right = normalize(cross(float3(0, 1, 0.001), toCamera));
                float3 up = cross(toCamera, right);
                float2 corner = input.positionOS.xy * 2;

                output.positionCS = TransformWorldToHClip(center + (right * corner.x + up * corner.y) * size * 0.5);
                output.corner = corner;

                half wave = 0.5 + 0.5 * sin(_Time.y * _PulseSpeed * 6.283 + center.x * 3 + center.z * 2);
                half fog = ComputeFogIntensity(ComputeFogFactor(TransformWorldToHClip(center).z));
                output.strength = (1 - _Pulse * wave) * fog;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half glow = pow(saturate(1 - length(input.corner)), _Softness);
                return half4(_Color.rgb * (glow * input.strength), 1);
            }
            ENDHLSL
        }
    }
}
