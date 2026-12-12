Shader "ApexCircuitVR/URP_RealisticWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.08, 0.45, 0.56, 0.78)
        _DeepColor ("Deep Color", Color) = (0.02, 0.12, 0.28, 0.96)
        _SkyReflectColor ("Sky Reflection Color", Color) = (0.62, 0.84, 0.98, 1.0)
        _FoamColor ("Shore Foam Color", Color) = (0.94, 0.98, 1.0, 0.92)
        _BaseMap ("Caustics / Surface Map", 2D) = "white" {}
        _BumpMap ("Water Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0.0, 2.0)) = 0.65
        _RippleSpeed ("Ripple Speed", Float) = 0.14
        _WaveAmp ("Vertex Wave Amplitude", Range(0.0, 0.2)) = 0.025
        _FoamDistance ("Depth Foam Distance", Range(0.05, 4.0)) = 1.15
        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 3.5
        _Smoothness ("Specular Shininess", Range(8.0, 256.0)) = 110.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float4 screenPos   : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _SkyReflectColor;
                half4 _FoamColor;
                float4 _BaseMap_ST;
                float4 _BumpMap_ST;
                half _BumpScale;
                float _RippleSpeed;
                float _WaveAmp;
                float _FoamDistance;
                half _FresnelPower;
                half _Smoothness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y;
                float wave = sin(posWS.x * 0.75 + t * 1.9) * cos(posWS.z * 0.65 + t * 1.4) * _WaveAmp;
                posWS.y += wave;

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float t = _Time.y;
                float2 worldUV = IN.positionWS.xz * 0.085;

                // Dual counter-scrolling normal maps for rich organic ripples
                float2 uv1 = worldUV * _BumpMap_ST.xy + float2(t * _RippleSpeed, t * _RippleSpeed * 0.72);
                float2 uv2 = worldUV * _BumpMap_ST.xy * 1.45 + float2(-t * _RippleSpeed * 0.85, t * _RippleSpeed * 1.15);

                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv1), _BumpScale);
                half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv2), _BumpScale * 0.8);
                half3 rippleN = normalize(half3(n1.x + n2.x, 1.0, n1.y + n2.y));
                half3 N = normalize(IN.normalWS + half3(rippleN.x, 0.0, rippleN.z));

                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                Light mainLight = GetMainLight();
                half3 L = normalize(mainLight.direction);
                half3 H = normalize(L + V);

                // Depth-based water clarity & shoreline foam
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 0.0001);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float waterEyeDepth = IN.screenPos.w;
                float depthDiff = max(0.0, sceneEyeDepth - waterEyeDepth);

                float depthFactor = saturate(depthDiff / max(_FoamDistance * 4.5, 0.5));
                half4 waterBase = lerp(_ShallowColor, _DeepColor, depthFactor);

                // Caustics shimmer
                half3 caustics = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, worldUV * 1.6 + float2(t * 0.05, -t * 0.04)).rgb;
                waterBase.rgb += caustics * (1.0 - depthFactor * 0.6) * 0.14;

                // Fresnel sky reflection
                half fresnel = pow(1.0 - saturate(dot(N, V)), _FresnelPower);
                half3 col = lerp(waterBase.rgb, _SkyReflectColor.rgb, fresnel * 0.65);

                // Sun specular glints
                half spec = pow(saturate(dot(N, H)), _Smoothness);
                col += mainLight.color * spec * 1.35;

                // Diffuse wrap lighting
                half ndotl = saturate(dot(N, L) * 0.5 + 0.5);
                col *= lerp(0.75, 1.08, ndotl);

                // Shoreline / rock intersection foam
                float foamNoise = caustics.r;
                float shoreMask = 1.0 - saturate(depthDiff / max(_FoamDistance, 0.05));
                float foamLine = smoothstep(0.35, 0.75, shoreMask + (foamNoise - 0.5) * 0.45);
                col = lerp(col, _FoamColor.rgb, foamLine * _FoamColor.a * 0.85);

                half alpha = saturate(lerp(waterBase.a, 0.96, max(fresnel * 0.5, foamLine)));
                col = MixFog(col, IN.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
