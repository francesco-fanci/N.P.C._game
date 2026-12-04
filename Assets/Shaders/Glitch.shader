Shader "Custom/Glitch"
{
    Properties
    {
        _MainTex ("Glitch Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,0,1,1)
        _Speed ("Speed", Range(0,5)) = 3
        _Amount ("Distortion Amount", Range(0,1)) = 0.7
        _Opacity ("Opacity", Range(0,1)) = 0.72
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
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _Speed;
                float _Amount;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            float2 GlitchOffset(float2 uv, float time)
            {
                float band = floor(uv.y * 24.0);
                float noise = frac(sin(band * 91.73 + floor(time * 8.0) * 17.13) * 43758.5453);
                float horizontalShift = (noise - 0.5) * 0.12;
                float sineShift = sin(uv.y * 42.0 + time * 7.0) * 0.018;
                return float2((horizontalShift + sineShift) * _Amount, 0.0);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float time = _Time.y * _Speed;
                float2 offset = GlitchOffset(input.uv, time);

                half4 baseColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + offset);
                half4 shiftedColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - offset * 0.65);

                baseColor.rgb = lerp(baseColor.rgb, shiftedColor.rba, _Amount * 0.35);
                baseColor *= _Color;
                baseColor.a = _Opacity;
                return baseColor;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
