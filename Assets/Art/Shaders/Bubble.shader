// Burbuja: casi transparente por el centro, borde claro con reflejos de color y dos brillos. La superficie tiembla un poco.
// Una sola pasada y sin texturas, para mantener 72 fps en Quest 3.
Shader "IntoTheBlue/Bubble"
{
    Properties
    {
        _Tint ("Color del centro", Color) = (0.55, 0.85, 1, 0.12)
        _Rim ("Color del borde", Color) = (0.9, 0.98, 1, 0.95)
        _RimPower ("Finura del borde", Range(0.5, 6)) = 2.2
        _Iridescence ("Reflejos de color", Range(0, 1)) = 0.45
        _Wobble ("Temblor (parte del radio)", Range(0, 0.2)) = 0.045
        _WobbleSpeed ("Velocidad del temblor", Range(0, 10)) = 2.6
        [HDR] _GlowColor ("Iluminacion al tocar", Color) = (0, 0, 0, 0)
        _Fade ("Visible", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Rim, _GlowColor;
                half _RimPower, _Iridescence, _Wobble, _WobbleSpeed, _Fade;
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
                half fog : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // Cada burbuja tiembla a su ritmo, segun donde esta.
                float3 n = input.normalOS;
                float3 center = TransformObjectToWorld(float3(0, 0, 0));
                float t = _Time.y * _WobbleSpeed + center.x * 5;
                float wave = sin(n.y * 3 + t) * 0.6 + sin(n.x * 4 - t * 1.3) * 0.4;
                float3 position = input.positionOS.xyz * (1 + wave * _Wobble);

                output.positionWS = TransformObjectToWorld(position);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(n);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 normal = normalize(input.normalWS);
                half3 view = SafeNormalize(GetCameraPositionWS() - input.positionWS);
                half rim = pow(1 - saturate(dot(normal, view)), _RimPower);

                half3 bands = 0.5 + 0.5 * cos(6.283 * (normal.y * 0.7 + rim * 0.8 + half3(0, 0.33, 0.67)) + _Time.y * 0.5);
                half3 rimColor = lerp(_Rim.rgb, bands, _Iridescence * (1 - rim * 0.6));

                // Dos brillos: el de la superficie del mar arriba y uno pequeno, abajo, en el lado contrario.
                half3 side = normalize(cross(half3(0, 1, 0.001), view));
                half3 up = cross(view, side);
                half top = smoothstep(0.968, 0.994, dot(normal, normalize(view * 0.75 + up * 0.55 - side * 0.42)));
                half low = smoothstep(0.988, 0.996, dot(normal, normalize(view * 0.75 - up * 0.5 + side * 0.45)));
                half shine = saturate(top * 0.75 + low * 0.4);

                // Pegada a la cara se vuelve mas tenue, para no taparle la vista.
                half close = lerp(0.35, 1, smoothstep(0.25, 0.8, distance(GetCameraPositionWS(), input.positionWS)));
                half alpha = saturate(_Tint.a + rim * _Rim.a + shine);
                half3 color = lerp(_Tint.rgb, rimColor, saturate(rim * 1.4));
                color = lerp(color, half3(1, 1, 1), shine);
                color = MixFog(color, input.fog) * alpha + _GlowColor.rgb * (0.25 + rim * 0.75);
                return half4(color, alpha) * _Fade * close;
            }
            ENDHLSL
        }
    }
}
