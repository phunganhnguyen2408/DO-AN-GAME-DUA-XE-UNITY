Shader "ApexCircuitVR/URP_RealisticWaterfall"
{
    Properties
    {
        _WaterColor ("Deep Water Color", Color) = (0.16, 0.58, 0.84, 0.82)
        _FoamColor ("Foam Color", Color) = (0.96, 0.99, 1.0, 0.96)
        _BaseMap ("Water Streaks Map", 2D) = "white" {}
        _FoamMap ("Secondary Foam Map", 2D) = "white" {}
        _BumpMap ("Turbulence Normal Map", 2D) = "bump" {}
        _ScrollSpeed ("Scroll Speed", Float) = 1.55
        _WaveAmp ("Surface Wave Amplitude", Range(0.0, 0.25)) = 0.08
        _FresnelPower ("Fresnel Rim Power", Range(0.5, 6.0)) = 2.4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+1"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_FoamMap);
            SAMPLER(sampler_FoamMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _WaterColor;
                half4 _FoamColor;
                float4 _BaseMap_ST;
                float4 _FoamMap_ST;
                float _ScrollSpeed;
                float _WaveAmp;
                half _FresnelPower;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                float t = _Time.y;
                float ripple = sin(posWS.y * 1.4 + t * 5.2 + posWS.z * 0.9) * _WaveAmp;
                posWS += normWS * ripple;

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normWS;
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float t = _Time.y;
                float2 baseUV = IN.uv * _BaseMap_ST.xy;

                // Turbulence distortion from normal map
                half3 turb = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, baseUV + float2(0.0, t * _ScrollSpeed * 0.8)));
                float2 uv1 = baseUV + float2(turb.x * 0.035, t * _ScrollSpeed);
                float2 uv2 = baseUV * 1.35 + float2(-turb.x * 0.045, t * _ScrollSpeed * 1.42);

                half4 s1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv1);
                half4 s2 = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, uv2);

                // Normalized vertical progress along UV (crest vs base splash)
                float vNorm = saturate((IN.uv.y + 1.2) / 2.2);
                float crestFoam = smoothstep(0.75, 1.0, vNorm) * 0.65;
                float baseFoam = smoothstep(0.24, 0.0, vNorm) * 0.75;

                float foamAmount = saturate(s1.r * 0.45 + s2.a * 0.85 + crestFoam + baseFoam);
                half3 col = lerp(_WaterColor.rgb, _FoamColor.rgb, foamAmount);

                // Fresnel rim & sun lighting
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                Light mainLight = GetMainLight();
                half ndotl = saturate(abs(dot(N, mainLight.direction)) * 0.55 + 0.45);
                half fresnel = pow(1.0 - saturate(abs(dot(N, V))), _FresnelPower);

                col = col * (mainLight.color * ndotl + 0.32) + _FoamColor.rgb * fresnel * 0.28;

                // Soft side feathering from texture alpha
                half alpha = saturate(max(s1.a, s2.a) * lerp(_WaterColor.a, _FoamColor.a, foamAmount));
                col = MixFog(col, IN.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
