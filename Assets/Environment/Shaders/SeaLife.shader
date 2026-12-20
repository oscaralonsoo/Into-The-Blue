// Animales del fondo: nadan por vertices, sin huesos. Cada malla puede llevar un banco entero en un solo dibujo.
// uv.x = 0 en la cabeza y 1 en la cola; uv.y = fase de cada pez.
Shader "IntoTheBlue/SeaLife"
{
    Properties
    {
        _TopColor ("Back Color", Color) = (0.3, 0.45, 0.55, 1)
        _BellyColor ("Belly Color", Color) = (0.85, 0.92, 0.95, 1)
        _Pattern ("Back Pattern", 2D) = "white" {}
        _PatternScale ("Pattern Scale", Float) = 1
        _GlowColor ("Glow", Color) = (0, 0, 0, 1)
        _Shine ("Shine", Range(0, 1)) = 0.3

        [Header(Swim)]
        _Speed ("Speed", Range(0, 12)) = 5
        _SideSwim ("Tail Side To Side (m)", Range(0, 0.3)) = 0.03
        _TailBeat ("Tail Up And Down (m)", Range(0, 1)) = 0
        _WingBeat ("Wings Or Flippers (m)", Range(0, 1)) = 0
        _WingStart ("Where Wings Start (m)", Float) = 0.3
        _Wander ("Wander Inside The Shoal (m)", Range(0, 0.5)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _TopColor;
            half4 _BellyColor;
            half4 _GlowColor;
            float _PatternScale;
            half _Shine;
            float _Speed;
            float _SideSwim;
            float _TailBeat;
            float _WingBeat;
            float _WingStart;
            float _Wander;
        CBUFFER_END

        TEXTURE2D(_Pattern);
        SAMPLER(sampler_Pattern);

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
            float3 patternFog : TEXCOORD2;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings vert(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            float3 p = input.positionOS.xyz;
            output.patternFog.xy = p.xz * _PatternScale;

            float turn = input.uv.y * 6.283;
            float tail = saturate(input.uv.x);
            float time = _Time.y;

            p.y += sin(time * _Speed + p.z * 1.5) * _WingBeat * max(0, abs(p.x) - _WingStart);
            p.y += sin(time * _Speed - tail * 3.0) * _TailBeat * tail * tail;
            p.x += sin(time * _Speed + turn - tail * 3.5) * _SideSwim * (0.15 + tail * tail);
            p += float3(sin(time * 0.6 + turn), sin(time * 0.8 + turn * 3), sin(time * 0.5 + turn * 5)) * _Wander;

            output.positionWS = TransformObjectToWorld(p);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.patternFog.z = ComputeFogFactor(output.positionCS.z);
            return output;
        }

        half4 frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

            half3 normal = normalize(input.normalWS) * (front ? 1.0 : -1.0);
            half back = smoothstep(-0.25, 0.35, normal.y);
            half3 pattern = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, input.patternFog.xy).rgb;
            half3 albedo = lerp(_BellyColor.rgb, _TopColor.rgb * pattern, back);

            Light light = GetMainLight();
            half wrapped = saturate(dot(normal, light.direction) * 0.6 + 0.4);
            half3 color = albedo * (SampleSH(normal) + light.color * wrapped);

            half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
            color += light.color * (_Shine * pow(saturate(dot(normal, normalize(light.direction + view))), 24.0));
            color += _GlowColor.rgb;
            return half4(MixFog(color, input.patternFog.z), 1);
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

        // Los rayos de luz leen la profundidad.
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
