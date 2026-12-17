Shader "IntoTheBlue/SeaweedSway"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.05, 0.22, 0.12, 1)
        _TipColor ("Tip Color", Color) = (0.25, 0.55, 0.25, 1)
        _Height ("Mesh Height", Float) = 1
        _Amplitude ("Sway Amplitude", Range(0, 0.5)) = 0.12
        _Speed ("Sway Speed", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TipColor;
                float _Height;
                float _Amplitude;
                float _Speed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half height : TEXCOORD0;
                float fog : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // 0 en la base (pivote), 1 en la punta: la base no se mueve.
                float h = saturate(input.positionOS.y / max(_Height, 0.001));
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);

                float phase = _Time.y * _Speed + positionWS.x * 0.7 + positionWS.z * 0.9 + h * 2.0;
                positionWS.x += sin(phase) * _Amplitude * h * h;
                positionWS.z += cos(phase * 0.8) * _Amplitude * 0.5 * h * h;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.height = h;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 color = lerp(_BaseColor.rgb, _TipColor.rgb, input.height);
                color = MixFog(color, input.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
