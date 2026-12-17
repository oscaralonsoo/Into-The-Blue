Shader "IntoTheBlue/SandCaustics"
{
    Properties
    {
        _BaseColor ("Sand Color", Color) = (0.66, 0.58, 0.42, 1)

        [Header(Optional maps (for rocks and props))]
        [Toggle(_ALBEDOMAP)] _UseAlbedoMap ("Use Albedo Map", Float) = 0
        _BaseMap ("Albedo Map", 2D) = "white" {}
        [Toggle(_NORMALMAP)] _UseNormalMap ("Use Normal Map", Float) = 0
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 1

        [Header(Caustics)]
        _CausticColor ("Caustic Color", Color) = (0.55, 0.85, 0.9, 1)
        _CausticScale ("Caustic Scale", Range(0.5, 8)) = 3
        _CausticSpeed ("Caustic Speed", Range(0, 3)) = 0.7
        _CausticStrength ("Caustic Strength", Range(0, 1)) = 0.25

        [Header(Depth)]
        _Absorption ("Color Absorption", Range(0, 0.3)) = 0.07

        [Header(Sand detail (materials without maps))]
        _RippleFrequency ("Ripple Frequency", Range(5, 40)) = 22
        _RippleStrength ("Ripple Strength", Range(0, 0.8)) = 0.35
        _GrainStrength ("Grain Strength", Range(0, 0.5)) = 0.2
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
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALBEDOMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half4 _CausticColor;
                float _CausticScale;
                float _CausticSpeed;
                half _CausticStrength;
                float _RippleFrequency;
                half _RippleStrength;
                half _GrainStrength;
                half _Absorption;
            CBUFFER_END

            TEXTURE2D(_CausticTex);
            SAMPLER(sampler_CausticTex);
            float _CausticReady;

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fog : TEXCOORD2;
                float2 uv : TEXCOORD3;
            #if defined(_NORMALMAP)
                float4 tangentWS : TEXCOORD4;
            #endif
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
            #if defined(_NORMALMAP)
                output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz),
                                          input.tangentOS.w * GetOddNegativeScale());
            #endif
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half Caustic(float2 uv1, float2 uv2)
            {
                return min(SAMPLE_TEXTURE2D(_CausticTex, sampler_CausticTex, uv1).r,
                           SAMPLE_TEXTURE2D(_CausticTex, sampler_CausticTex, uv2).r);
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float DetailFade(float2 p)
            {
                return saturate(1.5 - length(fwidth(p)) * 1.5);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 normal = normalize(input.normalWS);
            #if defined(_NORMALMAP)
                float3 bitangent = cross(input.normalWS, input.tangentWS.xyz) * input.tangentWS.w;
                half3x3 tbn = half3x3(input.tangentWS.xyz, bitangent, input.normalWS);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                normal = normalize(mul(normalTS, tbn));
            #endif

                half3 albedo = _BaseColor.rgb;
            #if defined(_ALBEDOMAP)
                albedo *= SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
            #endif

            #if !defined(_ALBEDOMAP) && !defined(_NORMALMAP)
                float2 p = input.positionWS.xz;
                half flatness = smoothstep(0.6, 0.95, normal.y);
                float phase = p.x * _RippleFrequency + sin(p.y * 1.7) * 2.5 + sin((p.x + p.y) * 0.9) * 2.0;
                half rippleFade = saturate(1.5 - fwidth(phase)) * flatness
                                  * lerp(0.3, 1.0, ValueNoise(p * 0.6));
                normal = normalize(normal - float3(1, 0, 0.25) * (cos(phase) * _RippleStrength * rippleFade));
                albedo *= 1.0 + sin(phase) * 0.08 * rippleFade;

                float patches = ValueNoise(p * 0.8) - 0.5;
                float grain = (ValueNoise(p * 60.0) - 0.5) * DetailFade(p * 60.0);
                albedo *= 1.0 + (patches + grain * 1.5) * _GrainStrength;
            #endif
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light light = GetMainLight(shadowCoord);
                half NdotL = saturate(dot(normal, light.direction));
                half lit = NdotL * light.shadowAttenuation;

                half hemi = lerp(0.55, 1.0, saturate(normal.y * 0.5 + 0.5));
                half3 lighting = SampleSH(normal) * hemi + light.color * lit;
                half3 color = albedo * lighting;

                float3 L = light.direction;
                float3 refAxis = abs(L.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 T = normalize(cross(refAxis, L));
                float3 B = cross(L, T);
                float2 causticUV = float2(dot(input.positionWS, T), dot(input.positionWS, B));

                float t = _Time.y * _CausticSpeed;
                half causticMask = smoothstep(0.05, 0.5, NdotL) * light.shadowAttenuation;
                half albedoGain = lerp(0.5, 1.0, saturate(Luminance(albedo) * 2.0));
                float2 cuv = causticUV * _CausticScale / 9.0;
                cuv += sin(cuv.yx * 12.0 + t) * 0.015;
                float2 uv1 = cuv + t * float2(0.03, 0.02);
                float2 uv2 = cuv * 1.31 + t * float2(-0.025, 0.028) + 0.37;

                half3 caustic = half3(Caustic(uv1 + 0.004, uv2 + 0.004),
                                      Caustic(uv1, uv2),
                                      Caustic(uv1 - 0.004, uv2 - 0.004));
                color += _CausticColor.rgb * caustic * 2.5 * _CausticReady
                         * _CausticStrength * causticMask * albedoGain;

                float viewDistance = distance(input.positionWS, _WorldSpaceCameraPos);
                color *= exp(-viewDistance * _Absorption * half3(1.0, 0.35, 0.2));

                color = MixFog(color, input.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}