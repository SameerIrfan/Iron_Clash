// IRON CLASH polycarbonate: the thick clear panels that wall in the combat arena (ArtBible 7c).
//
// Mostly see-through with a faint blue-grey tint; it shows itself where light catches it: a bright reflection of the
// key light, a rim that thickens at grazing angles (Fresnel), and scuffs and scratches from years of flying debris,
// heavier near the floor. The scuffs come from the same wear mask as the robots (T_Wear, global _IC_WearMap),
// projected in world space so panels side by side never repeat exactly. The importer gives every M_Glass material
// this shader.
Shader "IronClash/Glass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.72, 0.82, 0.92, 1)
        _Alpha ("Clear opacity", Range(0, 1)) = 0.07
        _Rim ("Rim opacity", Range(0, 1)) = 0.45
        _Scuff ("Scuffs", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Glass"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_IC_WearMap);
            SAMPLER(sampler_IC_WearMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Alpha, _Rim, _Scuff;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half fres = pow(1.0 - saturate(dot(n, v)), 4.0);

                Light key = GetMainLight();
                float3 h = normalize(key.direction + v);
                half3 spec = pow(saturate(dot(n, h)), 160.0) * key.color * 1.5;

                // Scuffs: scratches everywhere, cloudy wear low down where robots and debris hit
                float2 uv = (abs(n.x) > abs(n.z) ? i.positionWS.zy : i.positionWS.xy) * 0.45;
                half4 m = SAMPLE_TEXTURE2D(_IC_WearMap, sampler_IC_WearMap, uv);
                half low = 1.0 - saturate((i.positionWS.y - 0.7) / 2.2);
                half scuff = (smoothstep(0.5, 0.8, m.g) * 0.7 + m.b * 0.35 * low + smoothstep(0.6, 0.9, m.r) * 0.4 * low) * _Scuff;

                half3 sky = SampleSH(n);
                half3 col = _Tint.rgb * sky * 0.5 + _Tint.rgb * fres * 0.8 + spec + scuff * (sky * 0.6 + 0.15);
                half a = saturate(_Alpha + fres * _Rim + scuff * 0.55 + dot(spec, 0.33));
                col = MixFog(col, i.fog);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
