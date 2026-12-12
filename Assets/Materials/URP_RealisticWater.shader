Shader "ApexCircuitVR/URP_RealisticWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.12, 0.65, 0.78, 0.62)
        _DeepColor ("Deep Color", Color) = (0.02, 0.16, 0.34, 0.94)
        _SkyReflectColor ("Sky Reflection Color", Color) = (0.65, 0.85, 1.0, 1.0)
        _FoamColor ("Foam Color", Color) = (0.95, 0.99, 1.0, 0.92)
        _BaseMap ("Caustics Map", 2D) = "white" {}
        _BumpMap ("Water Normal", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Float) = 0.85
        _RippleSpeed ("Ripple Speed", Float) = 0.12
        _WaveAmp ("Wave Amplitude", Float) = 0.03
        _FoamDistance ("Shore Foam Distance", Float) = 1.2
        _FresnelPower ("Fresnel Power", Float) = 3.2
        _Smoothness ("Specular Smoothness", Float) = 128.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
            };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _SkyReflectColor;
                float4 _FoamColor;
                float4 _BaseMap_ST;
                float _BumpScale;
                float _RippleSpeed;
                float _WaveAmp;
                float _FoamDistance;
                float _FresnelPower;
                float _Smoothness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float wave = sin(posWS.x * 1.4 + _Time.y * 2.2) * cos(posWS.z * 1.3 + _Time.y * 1.8) * _WaveAmp;
                posWS.y += wave;
                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv1 = input.positionWS.xz * 0.08 + float2(_Time.y * _RippleSpeed, _Time.y * _RippleSpeed * 0.7);
                float2 uv2 = input.positionWS.xz * 0.15 - float2(_Time.y * _RippleSpeed * 0.8, _Time.y * _RippleSpeed * 1.1);

                float3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv1), _BumpScale);
                float3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv2), _BumpScale);
                float3 normalWS = normalize(float3(n1.x + n2.x, 1.0, n1.y + n2.y));

                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfaceEyeDepth = input.screenPos.w;
                float waterDepth = max(0.0, sceneEyeDepth - surfaceEyeDepth);

                float depthFactor = saturate(waterDepth / 3.2);
                half4 waterCol = lerp(_ShallowColor, _DeepColor, depthFactor);

                // Caustics đáy hồ vùng nước nông
                half3 caustics = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv1 * 1.6 + normalWS.xz * 0.05).rgb;
                waterCol.rgb += caustics * (1.0 - depthFactor) * 0.22;

                // Phản chiếu bầu trời Fresnel + Ánh nắng lấp lánh
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDir)), _FresnelPower);
                waterCol.rgb = lerp(waterCol.rgb, _SkyReflectColor.rgb, fresnel * 0.65);

                Light mainLight = GetMainLight();
                float3 halfDir = normalize(mainLight.direction + viewDir);
                float spec = pow(max(0.0, dot(normalWS, halfDir)), _Smoothness);
                waterCol.rgb += mainLight.color * spec * 1.4;

                // Viền bọt trắng tiếp xúc bờ & đá
                float shoreFoam = 1.0 - smoothstep(0.05, _FoamDistance, waterDepth);
                float noiseFoam = sin(input.positionWS.x * 4.0 + _Time.y * 3.0) * cos(input.positionWS.z * 4.0 - _Time.y * 2.5);
                shoreFoam *= saturate(0.65 + noiseFoam * 0.35);
                waterCol.rgb = lerp(waterCol.rgb, _FoamColor.rgb, shoreFoam * 0.75);
                waterCol.a = lerp(_ShallowColor.a, _DeepColor.a, depthFactor);

                return waterCol;
            }
            ENDHLSL
        }
    }
}
