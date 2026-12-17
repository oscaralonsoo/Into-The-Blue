Shader "IntoTheBlue/SandCaustics"
{
    Properties
    {
        _BaseColor ("Sand Color", Color) = (0.66, 0.58, 0.42, 1)
        _CausticColor ("Caustic Color", Color) = (0.55, 0.85, 0.9, 1)
        _CausticScale ("Caustic Scale", Range(0.5, 8)) = 3
        _CausticSpeed ("Caustic Speed", Range(0, 3)) = 0.7
        _CausticStrength ("Caustic Strength", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _CausticColor;
                float _CausticScale;
                float _CausticSpeed;
                half _CausticStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float fog : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half Caustic(float2 p, float t)
            {
                float2 q = p + float2(sin(p.y * 1.3 + t), cos(p.x * 1.1 + t * 0.8));
                half v = 1.0 - abs(sin(q.x + t * 0.5) + sin(q.y - t * 0.7)) * 0.5;
                v = saturate(v);
                v *= v;
                return v * v;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 normal = normalize(input.normalWS);
                Light light = GetMainLight();

                half3 lighting = SampleSH(normal) + light.color * saturate(dot(normal, light.direction));
                half3 color = _BaseColor.rgb * lighting;

                float t = _Time.y * _CausticSpeed;
                color += _CausticColor.rgb * Caustic(input.positionWS.xz * _CausticScale, t) * _CausticStrength;

                color = MixFog(color, input.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
