Shader "Fishing Game/Ground Marker"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 0.78, 0.16, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+1" "RenderType" = "Opaque" }

        Pass
        {
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            float4 Vertex(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 Fragment() : SV_Target
            {
                return _BaseColor;
            }
            ENDHLSL
        }
    }
}
