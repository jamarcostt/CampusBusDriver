Shader "CampusBusDriver/CaceresGradientSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.31, 0.47, 0.64, 1)
        _HorizonColor ("Horizon Color", Color) = (0.90, 0.82, 0.69, 1)
        _NadirColor ("Nadir Color", Color) = (0.28, 0.26, 0.23, 1)
        _HorizonSharpness ("Horizon Tightness", Range(1.0, 12.0)) = 4.2
        _SunColor ("Sun Halo Color", Color) = (1.0, 0.91, 0.72, 1)
        _SunGlowSize ("Sun Halo Size", Range(1.0, 64.0)) = 18.0
        _SunIntensity ("Sun Halo Intensity", Range(0.0, 1.5)) = 0.42
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _NadirColor;
                half _HorizonSharpness;
                half4 _SunColor;
                half _SunGlowSize;
                half _SunIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dirWS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 dir = SafeNormalize(input.dirWS);
                half y = dir.y;

                half skyT = pow(saturate(y), 1.0h / max(1.0h, _HorizonSharpness * 0.35h));
                half3 upper = lerp(_HorizonColor.rgb, _ZenithColor.rgb, skyT);

                half groundT = saturate(-y * 3.0h);
                half3 lower = lerp(_HorizonColor.rgb, _NadirColor.rgb, groundT);

                half3 col = y >= 0.0h ? upper : lower;

                half3 sunDir = SafeNormalize(_MainLightPosition.xyz);
                half sunDot = saturate(dot(dir, sunDir));
                half sunHalo = pow(sunDot, _SunGlowSize) * _SunIntensity * smoothstep(-0.1h, 0.15h, y);
                col += _SunColor.rgb * sunHalo;

                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
