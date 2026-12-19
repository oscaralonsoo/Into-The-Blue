// Peces: luz, causticas, niebla y el cuerpo que ondula al nadar.
// Una luz direccional, causticas y niebla. Sin sombras en tiempo real, para mantener 72 fps en Quest 3.
Shader "IntoTheBlue/Fish"
{
    Properties
    {
        [NoScaleOffset] _CausticsTex("Textura de causticas", 2D) = "black" {}
        [MainTexture] _BaseMap("Textura (RGB) y relieve (A)", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Bump("Relieve", Range(0, 3)) = 0
        _Smoothness("Brillo", Range(0, 1)) = 0.2
        _Specular("Intensidad del brillo", Range(0, 1)) = 0.1
        _Translucency("Luz a traves (aletas)", Range(0, 1)) = 0
        _Caustics("Causticas", Range(0, 3)) = 1
        [HDR] _GlowColor("Iluminacion al tocar", Color) = (0,0,0,0)
        [Header(Nadar)]
        _Swim("Ondulacion (m)", Range(0, 0.2)) = 0
        _SwimLength("Largo del pez (m)", Float) = 0.3
        _SwimWaves("Ondas en el cuerpo", Range(0, 3)) = 0.7
        _SwimSpeed("Velocidad", Float) = 9
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        // Luz de causticas: dos copias de la misma textura que se cruzan. Barato: dos lecturas.
        TEXTURE2D(_CausticsTex); SAMPLER(sampler_CausticsTex);

        half Caustics(float2 xz, float scale)
        {
            float2 uv = xz * scale;
            half a = SAMPLE_TEXTURE2D(_CausticsTex, sampler_CausticsTex, uv + _Time.y * float2(0.021, 0.013)).r;
            half b = SAMPLE_TEXTURE2D(_CausticsTex, sampler_CausticsTex, uv * 0.83 + 0.37 - _Time.y * float2(0.017, 0.024)).r;
            return min(a, b);
        }

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _GlowColor;
            half _Bump, _Smoothness, _Specular, _Translucency, _Caustics;
            float _Swim, _SwimLength, _SwimWaves, _SwimSpeed;
        CBUFFER_END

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
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            half3 normalWS : TEXCOORD2;
            half fog : TEXCOORD3;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        float3 AnimatedPositionWS(float3 positionOS)
        {
            // Pez: la cabeza (+z) casi no se mueve y la cola hace el recorrido completo.
            float body = saturate(0.5 - positionOS.z / _SwimLength);
            positionOS.x += _Swim * (0.12 + body * body)
                * sin(body * _SwimWaves * TWO_PI - _Time.y * _SwimSpeed);

            return TransformObjectToWorld(positionOS);
        }

        Varyings Vert(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            output.positionWS = AnimatedPositionWS(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.fog = ComputeFogFactor(output.positionCS.z);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = tex.rgb * _BaseColor.rgb;
                half3 view = SafeNormalize(GetCameraPositionWS() - input.positionWS);
                half3 normal = normalize(input.normalWS);
                // Laminas finas vistas por detras.
                normal = dot(normal, view) < 0 ? -normal : normal;

                // Relieve a partir del alfa, sin tangentes ni mapa de normales.
                float3 dx = ddx(input.positionWS), dy = ddy(input.positionWS);
                float3 r1 = cross(dy, normal), r2 = cross(normal, dx);
                float det = dot(dx, r1);
                float3 gradient = sign(det) * (ddx(tex.a) * r1 + ddy(tex.a) * r2);
                normal = normalize(abs(det) * normal - _Bump * 0.02 * gradient + 1e-9 * normal);

                Light light = GetMainLight();
                half ndl = dot(normal, light.direction);
                half diffuse = saturate(ndl * 0.75 + 0.25) + _Translucency * saturate(-ndl) * 0.7;
                half up = saturate(normal.y * 0.8 + 0.2);
                half3 sun = light.color * (diffuse + _Caustics * Caustics(input.positionWS.xz + input.positionWS.y * 0.4, 0.28) * up);

                half3 halfway = SafeNormalize(light.direction + view);
                half shine = pow(saturate(dot(normal, halfway)), exp2(2 + 8 * _Smoothness)) * _Specular;

                half3 color = albedo * (sun + SampleSH(normal)) + shine * light.color + _GlowColor.rgb;
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
