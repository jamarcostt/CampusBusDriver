Shader "CampusBusDriver/StylizedFlatLit"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (0.85, 0.80, 0.72, 1)
        [HideInInspector] _Color ("Legacy Color", Color) = (1, 1, 1, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.36, 0.34, 0.38, 1)
        _FlatShading ("Flat Shading Blend", Range(0, 1)) = 0.88
        _ToonThreshold ("Toon Threshold", Range(-0.5, 0.8)) = 0.12
        _ToonSmoothness ("Toon Smoothness", Range(0.01, 0.5)) = 0.14
        _SpecularStrength ("Specular Strength", Range(0, 1)) = 0.08
        _Smoothness ("Specular Tightness", Range(4, 128)) = 24.0
        _RimStrength ("Rim Light Strength", Range(0, 1)) = 0.12
        _RimColor ("Rim Color", Color) = (1.0, 0.94, 0.82, 1)

        [Header(Height Gradient)]
        _HeightGradStrength ("Height Gradient Strength", Range(0, 1)) = 0.35
        _UseObjectSpaceHeight ("Use Object Space Height", Float) = 0.0
        _HeightMin ("Height Min", Float) = 0.0
        _HeightMax ("Height Max", Float) = 25.0
        _HeightBottomColor ("Height Bottom Tint", Color) = (0.68, 0.62, 0.54, 1)
        _HeightTopColor ("Height Top Tint", Color) = (1.08, 1.05, 1.00, 1)

        [Header(Emission)]
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _Color;
            half4 _ShadowTint;
            half _FlatShading;
            half _ToonThreshold;
            half _ToonSmoothness;
            half _SpecularStrength;
            half _Smoothness;
            half _RimStrength;
            half4 _RimColor;
            half _HeightGradStrength;
            half _UseObjectSpaceHeight;
            float _HeightMin;
            float _HeightMax;
            half4 _HeightBottomColor;
            half4 _HeightTopColor;
            half4 _EmissionColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                half3 vertexSH : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = normInputs.normalWS;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                output.vertexSH = SampleSH(normInputs.normalWS);
                return output;
            }

            half3 EvaluateToonLight(Light light, half3 normalWS, half3 viewDirWS, half3 albedo)
            {
                half ndotl = dot(normalWS, light.direction);
                half toonBand = smoothstep(
                    _ToonThreshold - _ToonSmoothness,
                    _ToonThreshold + _ToonSmoothness,
                    ndotl);
                half attenuation = light.distanceAttenuation * light.shadowAttenuation;
                half litFactor = toonBand * attenuation;

                half3 shaded = lerp(albedo * _ShadowTint.rgb, albedo, litFactor) * light.color;

                half3 halfVec = SafeNormalize(light.direction + viewDirWS);
                half ndoth = saturate(dot(normalWS, halfVec));
                half spec = pow(ndoth, _Smoothness) * _SpecularStrength * litFactor;
                return shaded + light.color * spec;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 smoothN = SafeNormalize(input.normalWS);
                float3 dpdx = ddx(input.positionWS);
                float3 dpdy = ddy(input.positionWS);
                half3 flatN = SafeNormalize(cross(dpdy, dpdx));
                if (dot(flatN, smoothN) < 0.0h)
                {
                    flatN = -flatN;
                }
                half3 normalWS = SafeNormalize(lerp(smoothN, flatN, _FlatShading));

                half3 albedo = _BaseColor.rgb;
                float hCoord = _UseObjectSpaceHeight > 0.5h ? input.positionOS.y : input.positionWS.y;
                float hSpan = max(0.001, _HeightMax - _HeightMin);
                half hFactor = saturate((half)((hCoord - _HeightMin) / hSpan));
                half3 heightTint = lerp(_HeightBottomColor.rgb, _HeightTopColor.rgb, hFactor);
                albedo = lerp(albedo, albedo * heightTint, _HeightGradStrength);

                half3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half3 litColor = EvaluateToonLight(mainLight, normalWS, viewDirWS, albedo);

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light additionalLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    half addNdotL = saturate(dot(normalWS, additionalLight.direction));
                    half addAtten = additionalLight.distanceAttenuation * additionalLight.shadowAttenuation;
                    litColor += albedo * additionalLight.color * (addNdotL * addAtten * 0.65h);
                LIGHT_LOOP_END
                #endif

                half3 ambient = input.vertexSH * albedo;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                ambient *= aoFactor.indirectAmbientOcclusion;
                litColor *= lerp(1.0h, aoFactor.directAmbientOcclusion, 0.5h);
                #endif

                half ndotv = 1.0h - saturate(dot(normalWS, viewDirWS));
                half rim = smoothstep(0.62h, 0.95h, ndotv) * _RimStrength;
                half3 finalColor = litColor + ambient + (_RimColor.rgb * rim) + _EmissionColor.rgb;

                finalColor = MixFog(finalColor, input.fogFactor);
                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
