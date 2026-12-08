Shader "Project96/Retro90sSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.08, 0.34, 0.88, 1.0)
        _MidSkyColor ("Mid Sky Color", Color) = (0.24, 0.62, 0.98, 1.0)
        _HorizonColor ("Horizon Color", Color) = (0.78, 0.91, 1.0, 1.0)
        _GroundColor ("Ground Color", Color) = (0.20, 0.44, 0.18, 1.0)
        _SunColor ("Sun Color", Color) = (1.0, 0.96, 0.80, 1.0)
        _SunSize ("Sun Size", Range(0.005, 0.15)) = 0.032
        _SunGlow ("Sun Glow", Range(0.0, 2.0)) = 0.45
        _CloudTint ("Cloud Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _CloudAmount ("Cloud Band Amount", Range(0.0, 1.0)) = 0.35
        _PosterizeSteps ("Retro Color Steps (0 = Smooth)", Range(0, 32)) = 18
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
            Name "Retro90sSkyboxPass"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                half _SunSize;
                half _SunGlow;
                half4 _CloudTint;
                half _CloudAmount;
                half _PosterizeSteps;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDirWS  : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.viewDirWS = input.positionOS.xyz;
                return output;
            }

            // Simple deterministic 2D wave pattern for stylized 90s horizon clouds
            half cloudBand(float3 dir)
            {
                float angle = atan2(dir.z, dir.x);
                float elev = saturate(dir.y);
                float wave1 = sin(angle * 5.0 + 0.4) * 0.5 + 0.5;
                float wave2 = sin(angle * 11.0 - 1.3) * 0.5 + 0.5;
                float wave3 = sin(angle * 23.0 + 2.1) * 0.5 + 0.5;
                float heightProfile = 0.045 + (wave1 * 0.06 + wave2 * 0.03 + wave3 * 0.015);
                float mask = smoothstep(0.01, 0.035, elev) * (1.0 - smoothstep(heightProfile, heightProfile + 0.035, elev));
                return half(mask);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDirWS);
                half y = half(dir.y);

                half3 col;
                if (y >= 0.0h)
                {
                    half tMid = smoothstep(0.0h, 0.32h, y);
                    half tTop = smoothstep(0.24h, 0.85h, y);
                    col = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, tMid);
                    col = lerp(col, _ZenithColor.rgb, tTop);

                    // Stylized crisp 90s horizon cloud silhouettes
                    half clouds = cloudBand(dir) * _CloudAmount;
                    col = lerp(col, _CloudTint.rgb, clouds);
                }
                else
                {
                    half tGround = smoothstep(0.0h, 0.25h, -y);
                    col = lerp(_HorizonColor.rgb * 0.85h, _GroundColor.rgb, tGround);
                }

                // Subtle retro banding if enabled
                if (_PosterizeSteps > 1.0h)
                {
                    col = floor(col * _PosterizeSteps + 0.5h) / _PosterizeSteps;
                }

                // Crisp 90s sun disc + warm glow aligned with main directional light
                Light mainLight = GetMainLight();
                float3 sunDir = normalize(mainLight.direction);
                half sunDot = half(dot(dir, sunDir));
                half sunDisc = smoothstep(1.0h - _SunSize * 0.04h, 1.0h - _SunSize * 0.015h, sunDot);
                half sunHalo = pow(saturate(sunDot), 32.0h) * _SunGlow;

                col += _SunColor.rgb * sunHalo;
                col = lerp(col, _SunColor.rgb * 1.15h, sunDisc);

                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
