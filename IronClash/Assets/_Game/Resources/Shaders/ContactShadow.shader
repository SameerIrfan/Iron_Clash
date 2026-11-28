// Soft round contact shadow for the menu robot (Showcase): a see-through black disc, darkest in the middle, drawn on a
// quad laid on the floor. Lives in Resources so builds include it (loaded by name, not referenced by a material).
Shader "IronClash/ContactShadow"
{
    Properties
    {
        _Strength ("Strength", Range(0, 1)) = 0.75
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ContactShadow"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Strength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = saturate(1.0 - length(i.uv * 2.0 - 1.0));
                half a = r * r * (3.0 - 2.0 * r);
                return half4(0, 0, 0, a * _Strength);
            }
            ENDHLSL
        }
    }
}
