// IronClash/Robot: the paint-zone material for robots, weapons, shields and the arena kit (ArtBible sections 3 and 5).
// URP physically based lighting plus wear and damage driven by two numbers:
//   _Wear    the model's everyday wear (set per material on import: robots light, arena kit grimier)
//   _Damage  0 = pristine, 1 = wrecked; the game sets it per robot from health, which starts at the robot's condition
// Wear comes from one tileable mask texture (T_Wear, set globally as _IC_WearMap) projected in object space from three
// sides, so the procedurally built models need no UVs. Chipped paint shows dark primer, thin scratches show bright steel,
// grime gathers low on the model, and scorch spreads from Heavily Damaged on. _WearStrength scales all of it per zone
// (glow strips 0, rubber low).
Shader "IronClash/Robot"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _Wear ("Wear", Range(0, 1)) = 0.3
        _Damage ("Damage", Range(0, 1)) = 0
        _WearStrength ("Wear strength", Range(0, 1)) = 1
        _WearScale ("Wear tiles per metre", Float) = 2.2
        _PrimerColor ("Primer", Color) = (0.07, 0.07, 0.075, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Metallic;
            half _Smoothness;
            half4 _EmissionColor;
            half _Wear;
            half _Damage;
            half _WearStrength;
            float _WearScale;
            half4 _PrimerColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_IC_WearMap);
            SAMPLER(sampler_IC_WearMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                half4 fogAndVertexLight : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                // object space scaled by the object's size, so a tile stays about a metre on scaled pieces too
                float3 scale = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                o.positionOS = v.positionOS.xyz * scale;
                o.normalOS = v.normalOS;
                o.fogAndVertexLight.x = ComputeFogFactor(p.positionCS.z);
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                o.fogAndVertexLight.yzw = VertexLighting(p.positionWS, n.normalWS);
                #endif
                return o;
            }

            // Three planar samples blended by the surface's facing (object space, so the wear sticks to the robot)
            half4 Triplanar(float3 pos, float3 normal)
            {
                float3 w = pow(abs(normal), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                float3 p = pos * _WearScale;
                half4 x = SAMPLE_TEXTURE2D(_IC_WearMap, sampler_IC_WearMap, p.zy);
                half4 y = SAMPLE_TEXTURE2D(_IC_WearMap, sampler_IC_WearMap, p.xz + 0.37);
                half4 z = SAMPLE_TEXTURE2D(_IC_WearMap, sampler_IC_WearMap, p.xy + 0.71);
                return x * w.x + y * w.y + z * w.z;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 m = Triplanar(i.positionOS, normalize(i.normalOS));
                half k = _WearStrength;
                half wear = saturate(_Wear + _Damage * 0.75);

                half3 albedo = _BaseColor.rgb;
                half metallic = _Metallic;
                half smoothness = _Smoothness;

                // Chipped paint: coverage grows with wear; the chips show dark primer (never silver, ArtBible 3)
                half coverage = (0.01 + _Wear * 0.08 + _Damage * 0.3) * k;
                half chip = smoothstep(1.0 - coverage - 0.025, 1.0 - coverage + 0.025, m.r);
                // chipping shows on paint; dark bare-steel parts barely change (primer on dark steel only reads as noise)
                chip *= saturate(dot(_BaseColor.rgb, half3(0.3, 0.59, 0.11)) * 3.0);
                albedo = lerp(albedo, _PrimerColor.rgb, chip);
                metallic = lerp(metallic, 0.2, chip);
                smoothness = lerp(smoothness, 0.25, chip);

                // Thin scratches through to bright steel
                // thresholded so distant mip levels (lines blurred to grey) fade out instead of hazing the surface lighter
                half scratch = smoothstep(0.45, 0.75, m.g) * saturate(0.15 + wear * 0.7) * k * (1.0 - chip);
                albedo = lerp(albedo, half3(0.62, 0.63, 0.65), scratch * 0.75);
                metallic = lerp(metallic, 1.0, scratch);
                smoothness = lerp(smoothness, 0.7, scratch);

                // Grime: broad dark blotches, heavier near the ground
                half low = saturate(1.0 - i.positionOS.y / 1.1);
                half grime = m.b * (0.06 + wear * 0.38) * (0.35 + 0.65 * low) * k;
                albedo *= 1.0 - grime * 0.6; // darken only: rougher metal reads lighter under the ambient light

                // Scorch from Heavily Damaged on (damage past 0.25), spreading as damage rises
                half burn = saturate((_Damage - 0.25) * 1.6) * k;
                half scorch = smoothstep(1.0 - burn * 0.55 - 0.06, 1.0 - burn * 0.55 + 0.06, m.a) * step(0.001, burn);
                albedo = lerp(albedo, half3(0.035, 0.03, 0.028), scorch * 0.85);
                smoothness *= 1.0 - scorch * 0.3;

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.normalWS = NormalizeNormalPerPixel(i.normalWS);
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                input.fogCoord = i.fogAndVertexLight.x;
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                input.vertexLighting = i.fogAndVertexLight.yzw;
                #endif
                input.bakedGI = SampleSH(input.normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = metallic;
                s.smoothness = smoothness;
                s.occlusion = 1.0;
                s.emission = _EmissionColor.rgb;
                s.alpha = 1.0;
                s.normalTS = half3(0, 0, 1);

                half4 c = UniversalFragmentPBR(input, s);
                c.rgb = MixFog(c.rgb, input.fogCoord);
                c.a = 1.0;
                return c;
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

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformObjectToHClip(v.positionOS.xyz);
            }

            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0.0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
