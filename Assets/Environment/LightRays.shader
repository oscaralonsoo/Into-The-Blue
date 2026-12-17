Shader "IntoTheBlue/LightRays"
{
    Properties
    {
        _Color ("Color", Color) = (0.5, 0.85, 1, 1)
        _Intensity ("Intensity", Range(0, 1)) = 0.18
        _Speed ("Speed", Range(0, 2)) = 0.4

        [Header(Surface and depth)]
        // Lo rellena LightRays.cs en runtime con la altura real de la superficie.
        _SurfaceY ("Surface Y (world)", Float) = 8.5
        _SurfaceSoftness ("Surface Softness (m)", Range(0.05, 4)) = 1.0
        _Absorption ("Absorption (1/m)", Range(0, 0.5)) = 0.1
        _Spread ("Spread At Depth", Range(1, 3)) = 1.6

        [Header(Distance fade)]
        _FadeStart ("Fade Start (m)", Float) = 14
        _FadeEnd ("Fade End (m)", Float) = 40
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Blend One One
            ZWrite Off
            ZTest LEqual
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
                float _SurfaceY;
                float _SurfaceSoftness;
                float _Absorption;
                float _Spread;
                float _FadeStart;
                float _FadeEnd;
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
                float3 positionWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // El haz es estrecho arriba (donde nace en la superficie) y se abre con la profundidad.
                // uv.y = 1 es el extremo superior del quad.
                float3 positionOS = input.positionOS.xyz;
                positionOS.x *= lerp(1.0, _Spread, 1.0 - input.uv.y);

                float3 positionWS = TransformObjectToWorld(positionOS);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;

                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                output.phase = origin.x * 1.7 + origin.z * 2.3;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Perfil lateral suave.
                half across = sin(input.uv.x * 3.14159);
                across *= across;

                // Profundidad medida desde la superficie REAL del agua (espacio mundo),
                // no desde las UV del quad. Asi el rayo "nace" exactamente en el agua.
                float depthBelow = _SurfaceY - input.positionWS.y;

                // Entra suavemente desde la superficie: sin linea dura donde corta con el agua.
                half surfaceIn = smoothstep(0.0, _SurfaceSoftness, depthBelow);
                // El agua absorbe la luz: el rayo pierde fuerza con la profundidad pero llega al fondo.
                half absorb = exp(-max(depthBelow, 0.0) * _Absorption);
                // Cierre suave del extremo inferior por si el quad termina antes del fondo.
                half bottom = smoothstep(0.0, 0.12, input.uv.y);
                half along = surfaceIn * absorb * bottom;

                // Pulso por rayo + brillo que baja por el haz, como el oleaje filtrando la luz.
                half pulse = 0.7 + 0.3 * sin(_Time.y * _Speed + input.phase);
                half shimmer = 0.85 + 0.15 * sin(input.positionWS.y * 0.8 + _Time.y * _Speed * 1.5 + input.phase);

                // Se apaga con la distancia (como la superficie) y cerca de la camara.
                float dist = length(input.positionWS - _WorldSpaceCameraPos);
                half distFade = (1.0 - smoothstep(_FadeStart, _FadeEnd, dist)) * saturate((dist - 1.5) / 3.0);

                return half4(_Color.rgb * (across * along * pulse * shimmer * distFade * _Intensity), 1);
            }
            ENDHLSL
        }
    }
}