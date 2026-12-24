// The ghost robot raced on the dodge courses (GhostView): see-through, bright round its edges, dim where it faces the camera.
// The first pass only marks its depth, so the parts inside and behind do not show through one another. Lives in Resources so
// builds include it (loaded by name, not referenced by a material).
Shader "IronClash/Ghost"
{
    Properties
    {
        _Color ("Colour", Color) = (0.35, 0.85, 1, 1)
        _Fade ("Fade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _Fade;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; };

        Varyings vert(Attributes i)
        {
            Varyings o;
            float3 world = TransformObjectToWorld(i.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(world);
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            o.viewWS = GetWorldSpaceViewDir(world);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Depth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "Ghost"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                half facing = saturate(dot(normalize(i.normalWS), normalize(i.viewWS)));
                half rim = (1.0 - facing) * (1.0 - facing);
                return half4(_Color.rgb * (0.75 + 0.6 * rim), saturate(0.24 + 0.7 * rim) * _Fade);
            }
            ENDHLSL
        }
    }
}
