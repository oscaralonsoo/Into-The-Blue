// Corales, algas y medusas de los mapas: textura, luz, balanceo, causticas y brillo en las puntas.
// Se ven por las dos caras y no proyectan sombra, para mantener 72 fps en Quest 3.
Shader "IntoTheBlue/Decor"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _TipColor ("Tip Color", Color) = (1, 1, 1, 1)
        _GlowColor ("Tip Glow", Color) = (0, 0, 0, 1)

        _Shade ("Shade At The Base", Range(0, 1)) = 0.5
        _Rim ("Rim Light", Range(0, 1)) = 0.25

        [Header(Sway)]
        _Height ("Mesh Height", Float) = 1
        _Amplitude ("Sway Amplitude", Range(0, 0.5)) = 0
        _Speed ("Sway Speed", Range(0, 3)) = 1

        [Header(Caustics)]
        _CausticColor ("Caustic Color", Color) = (0.8, 0.97, 1, 1)
        _CausticStrength ("Caustic Strength", Range(0, 1)) = 0.2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _TipColor;
            half4 _GlowColor;
            half4 _CausticColor;
            float _Height;
            float _Amplitude;
            float _Speed;
            half _CausticStrength;
            half _Shade;
            half _Rim;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_CausticTex);
        SAMPLER(sampler_CausticTex);
        float _CausticReady;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float3 uvHeight : TEXCOORD2;
            float2 fogGround : TEXCOORD3;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings vert(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            float h = saturate(input.positionOS.y / max(_Height, 0.001));
            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float3 origin = TransformObjectToWorld(float3(0, 0, 0));

            // La fase sale de la base: cada planta se mueve entera, sin estirarse.
            float phase = _Time.y * _Speed + origin.x * 0.7 + origin.z * 0.9 - h * 1.5;
            positionWS.x += sin(phase) * _Amplitude * h * h;
            positionWS.z += cos(phase * 0.8) * _Amplitude * 0.5 * h * h;

            output.positionWS = positionWS;
            output.positionCS = TransformWorldToHClip(positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uvHeight = float3(TRANSFORM_TEX(input.uv, _BaseMap), h);
            output.fogGround.y = positionWS.y - origin.y;
            output.fogGround.x = ComputeFogFactor(output.positionCS.z);
            return output;
        }

        half4 frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

            half3 normal = normalize(input.normalWS) * (front ? 1.0 : -1.0);
            half h = input.uvHeight.z;
            half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvHeight.xy).rgb
                           * lerp(_BaseColor.rgb, _TipColor.rgb, h);

            // Luz envolvente: deja pasar algo de luz, como una hoja o un coral fino.
            Light light = GetMainLight();
            half wrapped = saturate(dot(normal, light.direction) * 0.6 + 0.4);
            // Cerca de la arena llega menos luz: asienta cada pieza en el suelo sin sombras reales.
            albedo *= lerp(_Shade, 1.0, saturate(input.fogGround.y * 2.5));
            half3 color = albedo * (SampleSH(normal) + light.color * wrapped);

            float2 uv = input.positionWS.xz * 0.2 + input.positionWS.y * 0.1;
            half caustic = min(SAMPLE_TEXTURE2D(_CausticTex, sampler_CausticTex, uv + _Time.y * 0.04).r,
                               SAMPLE_TEXTURE2D(_CausticTex, sampler_CausticTex, uv * 1.31 - _Time.y * 0.035).r);
            color += _CausticColor.rgb * albedo * (caustic * 4.0 * _CausticReady * _CausticStrength * saturate(normal.y + 0.3));

            // Contraluz en los bordes, como si el agua los iluminara por detras.
            half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
            half edge = 1.0 - saturate(dot(normal, view));
            color += light.color * albedo * (edge * edge * edge * _Rim * 2.0);

            color += _GlowColor.rgb * (h * h);
            return half4(MixFog(color, input.fogGround.x), 1);
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            ENDHLSL
        }

        // Los rayos de luz leen la profundidad: sin este pase atravesarian la decoracion.
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing

            half4 depthFrag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }
    }
}
