Shader "IntoTheBlue/VolumetricLightRays"
{
    Properties
    {
        _Color ("Color", Color) = (0.5, 0.85, 1, 1)
        _Intensity ("Intensity", Range(0, 1)) = 0.2

        [Header(Surface (set by script))]
        _SurfaceY ("Surface Y (world)", Float) = 8.5
        _LightDir ("Light Direction (world, downwards)", Vector) = (0.26, -0.97, 0, 0)

        [Header(Pattern  match the WaterSurface material)]
        _WaveScale ("Wave Scale", Range(0.1, 3)) = 0.8
        _WaveSpeed ("Wave Speed", Range(0, 2)) = 0.4
        _Sharpness ("Ray Sharpness", Range(1, 12)) = 4

        [Header(Volume)]
        _Absorption ("Absorption (1/m)", Range(0, 0.5)) = 0.08
        _MaxDistance ("Max Distance (m)", Float) = 30
        _Steps ("Steps (quality)", Range(8, 48)) = 24
        [Toggle] _UseSceneDepth ("Stop At Scene Geometry (needs Depth Texture)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                float _SurfaceY;
                float4 _LightDir;
                float _WaveScale;
                float _WaveSpeed;
                float _Sharpness;
                float _Absorption;
                float _MaxDistance;
                float _Steps;
                float _UseSceneDepth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = float4(input.positionOS.xy * 2.0, UNITY_NEAR_CLIP_VALUE, 1.0);
                return output;
            }

            float WavePattern(float2 xz, float t)
            {
                float2 p = xz * _WaveScale;
                p += float2(sin(p.y * 1.2 + t), cos(p.x * 0.9 + t * 0.8));
                float w = saturate(1.0 - abs(sin(p.x + t * 0.6) + sin(p.y - t * 0.5)) * 0.5);
                return pow(w, _Sharpness);
            }

            float Noise01(float2 pixel)
            {
                return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 ro = _WorldSpaceCameraPos;
                if (ro.y >= _SurfaceY) return half4(0, 0, 0, 0);

                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 nearWS = ComputeWorldSpacePosition(uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
                float3 rd = normalize(nearWS - ro);

                float tMax = _MaxDistance;
                if (rd.y > 1e-4) tMax = min(tMax, (_SurfaceY - ro.y) / rd.y);

                if (_UseSceneDepth > 0.5)
                {
                    float raw = SampleSceneDepth(uv);
                    float3 sceneWS = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                    tMax = min(tMax, distance(sceneWS, ro));
                }

                int steps = (int)_Steps;
                float dt = tMax / steps;
                float t = dt * Noise01(input.positionCS.xy);

                float3 lightDown = normalize(_LightDir.xyz);
                float3 lightUp = -lightDown;
                float tm = _Time.y * _WaveSpeed;

                float sum = 0.0;
                [loop]
                for (int i = 0; i < steps; i++)
                {
                    float3 p = ro + rd * t;
                    float depthBelow = max(_SurfaceY - p.y, 0.0);

                    float2 q = p.xz + lightUp.xz * (depthBelow / max(lightUp.y, 0.2));

                    float shaft = WavePattern(q, tm);
                    shaft *= 0.55 + 0.45 * sin(q.x * 0.23 + tm * 0.7) * sin(q.y * 0.19 - tm * 0.5);

                    float absorb = exp(-depthBelow * _Absorption);
                    float distFade = 1.0 - smoothstep(0.6 * _MaxDistance, _MaxDistance, t);

                    sum += shaft * absorb * distFade;
                    t += dt;
                }

                float phase = lerp(0.35, 1.0, pow(saturate(dot(rd, lightUp)), 2.0));

                float3 col = _Color.rgb * (sum * dt * phase * _Intensity * 0.25);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
