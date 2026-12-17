Shader "IntoTheBlue/WaterSurface"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.06, 0.34, 0.45, 1)
        _LightColor ("Light Color", Color) = (0.6, 0.9, 1, 1)
        _WaveScale ("Wave Scale", Range(0.1, 3)) = 0.8
        _WaveSpeed ("Wave Speed", Range(0, 2)) = 0.4
        _WaveStrength ("Wave Strength", Range(0, 1)) = 0.35
        _Glow ("Glow", Range(0, 1)) = 0.45
        _FadeStart ("Fade Start (m)", Float) = 6
        _FadeEnd ("Fade End (m)", Float) = 25
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CausticTex);
            SAMPLER(sampler_CausticTex);
            float _CausticReady;

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _LightColor;
                float _WaveScale;
                float _WaveSpeed;
                half _WaveStrength;
                half _Glow;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half Caustic(float2 uv1, float2 uv2)
            {
                return min(SAMPLE_TEXTURE2D(_CausticTex, sampler_CausticTex, uv1).r,
                           SAMPLE_TEXTURE2D(_CausticTex, sampler_CausticTex, uv2).r);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float t = _Time.y * _WaveSpeed;
                float2 cuv = input.positionWS.xz * _WaveScale / 9.0;
                cuv += sin(cuv.yx * 12.0 + t) * 0.015;
                float2 uv1 = cuv + t * float2(0.03, 0.02);
                float2 uv2 = cuv * 1.31 + t * float2(-0.025, 0.028) + 0.37;
                half wave = saturate(Caustic(uv1, uv2) * 2.5) * _CausticReady;

                float3 toPoint = input.positionWS - _WorldSpaceCameraPos;
                float dist = length(toPoint);
                half up = saturate(toPoint.y / max(dist, 0.001));
                half glow = up * up * up * _Glow;

                half3 color = lerp(_DeepColor.rgb, _LightColor.rgb, saturate(glow + wave * _WaveStrength));

                half fade = smoothstep(_FadeStart, _FadeEnd, dist);
                color = lerp(color, unity_FogColor.rgb, fade);

                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}