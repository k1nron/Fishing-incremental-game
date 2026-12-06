Shader "Fishing/Cartoon Water"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.025, 0.30, 0.52, 1)
        _SurfaceColor ("Surface Color", Color) = (0.05, 0.56, 0.66, 1)
        _RippleColor ("Ripple Color", Color) = (0.26, 0.83, 0.85, 1)
        _RippleScale ("Ripple Scale", Range(0.1, 4)) = 0.7
        _WaveSpeed ("Wave Speed", Range(0, 3)) = 0.65
        _HighlightStrength ("Highlight Strength", Range(0, 1)) = 0.8
        _Opacity ("Opacity", Range(0, 1)) = 0.88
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
            Name "Water"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _SurfaceColor;
                half4 _RippleColor;
                float _RippleScale;
                float _WaveSpeed;
                half _HighlightStrength;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // World-space sampling keeps adjacent water meshes aligned at any scale.
                float2 position = input.positionWS.xz * _RippleScale;
                float time = _Time.y * _WaveSpeed;
                float alongWave = dot(position, float2(0.82, 0.57));
                float acrossWave = dot(position, float2(-0.57, 0.82));
                float phase = acrossWave * 3.8 + time * 1.65
                    + sin(alongWave * 1.7 - time) * 0.85;
                float broadWave = sin(phase * 0.56 + sin(alongWave * 1.25 + time * 0.45));
                float ripple = sin(phase + sin(alongWave * 2.3 + time * 0.6) * 0.32);

                float pixelWidth = fwidth(phase) + 2.5 * fwidth(alongWave);
                float rippleFade = 1.0 - smoothstep(0.35, 1.8, pixelWidth);
                float edgeWidth = max(0.025, fwidth(ripple) * 0.6);
                half rippleMask = smoothstep(0.45 - edgeWidth, 0.45 + edgeWidth, ripple);

                half3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = saturate(dot(normalize(input.normalWS), viewDir));
                half grazing = (1.0h - facing) * (1.0h - facing);
                half surfaceMix = saturate(0.46h + broadWave * 0.24h * rippleFade + grazing * 0.32h);
                half highlight = rippleFade * _HighlightStrength;

                half3 color = lerp(_DeepColor.rgb, _SurfaceColor.rgb, surfaceMix);
                color = lerp(color, _RippleColor.rgb, rippleMask * highlight * 0.46h);
                return half4(MixFog(color, input.fogFactor), _Opacity);
            }
            ENDHLSL
        }
    }
}
