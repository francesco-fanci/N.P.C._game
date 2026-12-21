// N.P.C. (Null Pointer Character) - "Corrupted memory" glitch surface for URP
// Used on seam walls, de-allocated blocks and the code walls of the backstage levels.
// Layers: scrolling data texture + horizontal band tearing + RGB split + flickering
// data blocks + scanlines + fresnel rim, all unlit and transparent.
Shader "Custom/Glitch"
{
    Properties
    {
        _MainTex ("Data Texture", 2D) = "white" {}
        _Color ("Primary Tint", Color) = (0.1, 0.9, 1, 1)
        _AccentColor ("Accent Tint (corrupted blocks)", Color) = (1, 0.22, 0.28, 1)
        _Speed ("Speed", Range(0,5)) = 3
        _Amount ("Distortion Amount", Range(0,1)) = 0.7
        _Opacity ("Opacity", Range(0,1)) = 0.72
        _ScrollSpeed ("Data Scroll Speed", Range(0,2)) = 0.15
        _BlockDensity ("Corrupted Block Density", Range(0,1)) = 0.12
        _ScanlineStrength ("Scanline Strength", Range(0,1)) = 0.35
        _RimPower ("Rim Power", Range(0.5,8)) = 2.5
        _Brightness ("Brightness", Range(0,4)) = 1.4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "Glitch"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float4 _AccentColor;
                float _Speed;
                float _Amount;
                float _Opacity;
                float _ScrollSpeed;
                float _BlockDensity;
                float _ScanlineStrength;
                float _RimPower;
                float _Brightness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(pos.positionWS);
                output.screenPos = ComputeScreenPos(pos.positionCS);
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            // Horizontal band tearing: every few frames some bands jump sideways
            float2 GlitchOffset(float2 uv, float time)
            {
                float band = floor(uv.y * 24.0);
                float tick = floor(time * 8.0);
                float noise = Hash21(float2(band, tick));
                float burst = step(0.82, Hash21(float2(tick, 7.0)));   // occasional strong tear
                float horizontalShift = (noise - 0.5) * (0.06 + 0.18 * burst);
                float sineShift = sin(uv.y * 42.0 + time * 7.0) * 0.012;
                return float2((horizontalShift + sineShift) * _Amount, 0.0);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float time = _Time.y * _Speed;
                float2 uv = input.uv;
                uv.y += _Time.y * _ScrollSpeed;

                float2 offset = GlitchOffset(uv, time);

                // RGB split: sample the data texture three times with diverging offsets
                float split = 0.004 + 0.012 * _Amount;
                half r = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + offset + float2(split, 0)).r;
                half4 g = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + offset);
                half b = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + offset - float2(split, 0)).b;
                half3 data = half3(r, g.g, b);
                half lum = dot(data, half3(0.3, 0.59, 0.11));

                half3 col = data * _Color.rgb;

                // Flickering corrupted blocks in the accent colour
                float2 blockId = floor(input.uv * float2(10.0, 18.0));
                float blockFlick = Hash21(blockId + floor(time * 3.0));
                float block = step(1.0 - _BlockDensity, blockFlick);
                col = lerp(col, _AccentColor.rgb * (0.6 + lum), block * 0.65);

                // Scanlines in screen space so they stay crisp at any distance
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 1e-4);
                float scan = sin(screenUV.y * _ScreenParams.y * 1.2 + _Time.y * 30.0) * 0.5 + 0.5;
                col *= 1.0 - _ScanlineStrength * scan * 0.6;

                // Fresnel rim so silhouettes read clearly against dark backgrounds
                float3 n = normalize(input.normalWS);
                float3 v = normalize(input.viewDirWS);
                float rim = pow(1.0 - saturate(abs(dot(n, v))), _RimPower);
                col += _Color.rgb * rim * 0.8;

                // Rare full-surface flash
                float flash = step(0.97, Hash21(float2(floor(time * 6.0), 3.1)));
                col += _Color.rgb * flash * 0.35;

                col *= _Brightness;
                col = MixFog(col, input.fogFactor);

                half alpha = saturate(_Opacity * (0.55 + 0.45 * lum + rim * 0.5 + block * 0.3));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
