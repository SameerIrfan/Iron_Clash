// IronClash/Robot: the paint-zone material for robots, weapons, shields and the arena kit (ArtBible sections 3 and 5).
// URP physically based lighting plus wear, damage and the hit flash, driven by three numbers:
//   _Wear    the model's everyday wear (set per material on import: robots light, arena kit grimier)
//   _Flash   the brightening when a robot is hit, part of the way to white
//   _Damage  0 = pristine, 1 = wrecked; the game sets it per robot from health, which starts at the robot's condition
// Wear comes from one tileable mask texture (T_Wear, set globally as _IC_WearMap) projected in object space from three
// sides, so the procedurally built models need no UVs. Chipped paint shows dark primer, thin scratches show bright steel,
// grime gathers low on the model, and scorch spreads from Heavily Damaged on. _WearStrength scales all of it per zone
// (glow strips 0, rubber low).
// _PAINTJOB (a robot's body paint with a pattern, number or stickers; PaintLayout.cs): the pattern is laid on from above
// and from the sides in the robot's own space, stickers from above, both under the wear.
// _ZONES (ZoneBaker.cs): many zones baked into one mesh, each vertex carrying its zone's colour, shine, glow and wear.
// _CHAIN: zones as above, and the mesh is a chainsaw's chain (SawChain.cs): each link knows its number and is carried round
// the bar in the vertex stage, in every pass, so its shadow and the ambient shading go with it.
// Swatches (the owner's robot models, ArtSource/blender/import_owner_robots.py): a zone with _Swatch > 0 takes its surface
// from slice _Swatch - 1 of the shared texture array _IC_Swatches through the mesh's UVs, times its colour (the paint slice
// is grey, so the paint colour still decides; the red and blue corners take the owner's own enamel slices with a white
// colour), with the shared normal map _IC_SwatchNormal. Wear and damage go on top.
// Light and view (GameBootstrap.StudioLook): the robots are lit as much from every side as in the owner's Blender studio,
// whatever the arena, and shown through his file's own view transform (AgX), a table baked by bake_robot_view.py.
Shader "IronClash/Robot"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _Chrome ("Chrome sheen (the mastery finish)", Range(0, 1)) = 0
        _Wear ("Wear", Range(0, 1)) = 0.3
        _Damage ("Damage", Range(0, 1)) = 0
        _Flash ("Hit flash", Range(0, 1)) = 0
        _WearStrength ("Wear strength", Range(0, 1)) = 1
        _WearScale ("Wear tiles per metre", Float) = 2.2
        _PrimerColor ("Primer", Color) = (0.07, 0.07, 0.075, 1)
        [NoScaleOffset] _PatternMap ("Pattern (alpha)", 2D) = "white" {}
        _PatternColor ("Pattern colour, alpha = strength", Color) = (0, 0, 0, 0)
        [NoScaleOffset] _StickerMap ("Number and stickers", 2D) = "black" {}
        _Sticker0 ("Sticker 0", Vector) = (0, 0, 0, 0)
        _Sticker1 ("Sticker 1", Vector) = (0, 0, 0, 0)
        _Sticker2 ("Sticker 2", Vector) = (0, 0, 0, 0)
        _Sticker3 ("Sticker 3", Vector) = (0, 0, 0, 0)
        _Sticker4 ("Sticker 4", Vector) = (0, 0, 0, 0)
        _Sticker5 ("Sticker 5", Vector) = (0, 0, 0, 0)
        _ToBodyX ("Mesh to robot, x", Vector) = (1, 0, 0, 0)
        _ToBodyY ("Mesh to robot, y", Vector) = (0, 1, 0, 0)
        _ToBodyZ ("Mesh to robot, z", Vector) = (0, 0, 1, 0)
        _Swatch ("Swatch slice + 1 (0 = plain colour)", Float) = 0
        _SwatchBump ("Swatch normal strength", Range(0, 1)) = 0.46
        [HideInInspector] _ChainMid ("Chain: middle, how far it has run", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ChainAlong ("Chain: along the bar, straight length", Vector) = (0, 0, 1, 1)
        [HideInInspector] _ChainOut ("Chain: out to the pins, link length", Vector) = (0, 1, 0, 1)
        [HideInInspector] _ChainAcross ("Chain: across the bar", Vector) = (1, 0, 0, 0)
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
            half _Chrome;
            half _Wear;
            half _Damage;
            half _Flash;
            half _WearStrength;
            float _WearScale;
            half4 _PrimerColor;
            half4 _PatternColor;
            float4 _Sticker0, _Sticker1, _Sticker2, _Sticker3, _Sticker4, _Sticker5;
            float4 _ToBodyX, _ToBodyY, _ToBodyZ;
            float _Swatch;
            half _SwatchBump;
            float4 _ChainMid, _ChainAlong, _ChainOut, _ChainAcross;
        CBUFFER_END

        #ifdef _CHAIN
        // The place of a pin so many metres round the ring: a straight and a half round, and the same again turned about
        // the middle (saw_chain.py has the same sums and checks them against the model)
        float3 ChainPin(float s)
        {
            float straight = _ChainAlong.w, radius = length(_ChainOut.xyz), way = straight + PI * radius;
            s = frac(s / (2.0 * way)) * 2.0 * way;
            float side = s >= way ? -1.0 : 1.0;
            s -= s >= way ? way : 0.0;
            float turn = max(s - straight, 0.0) / radius;
            return _ChainMid.xyz + side * (_ChainAlong.xyz * (min(s, straight) - straight * 0.5 + radius * sin(turn)) + _ChainOut.xyz * cos(turn));
        }

        // Carries a link from where it was modelled to where the chain has run. mark: 1 + the link's number, and half more for
        // a rivet, which keeps its size; plates and teeth reach from pin to pin
        void RunChain(float mark, inout float3 pos, inout float3 normal, inout float3 tangent)
        {
            float home = (floor(mark) - 1.0) * _ChainOut.w, now = home + _ChainMid.w;
            float3 p0 = ChainPin(home), q0 = ChainPin(now);
            float3 t0 = ChainPin(home + _ChainOut.w) - p0, t1 = ChainPin(now + _ChainOut.w) - q0;
            float c0 = length(t0), c1 = length(t1);
            t0 /= c0;
            t1 /= c1;
            float3 n = normalize(cross(_ChainAlong.xyz, _ChainOut.xyz));
            float3 w0 = cross(n, t0), w1 = cross(n, t1);
            float3 d = pos - p0;
            float3 across = _ChainAcross.xyz * (dot(d, n) / dot(_ChainAcross.xyz, n));
            d -= across;
            pos = q0 + t1 * (dot(d, t0) * (frac(mark) > 0.25 ? 1.0 : c1 / c0)) + w1 * dot(d, w0) + across;
            normal = t1 * dot(normal, t0) + w1 * dot(normal, w0) + n * dot(normal, n);
            tangent = t1 * dot(tangent, t0) + w1 * dot(tangent, w0) + n * dot(tangent, n);
        }
        #endif
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_local _ _PAINTJOB _ZONES _CHAIN
            #pragma multi_compile_instancing
            #ifdef _CHAIN
            #define _ZONES
            #endif

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_IC_WearMap);
            SAMPLER(sampler_IC_WearMap);
            TEXTURE2D(_PatternMap);
            SAMPLER(sampler_PatternMap);
            TEXTURE2D(_StickerMap);
            SAMPLER(sampler_StickerMap);
            TEXTURE2D_ARRAY(_IC_Swatches);
            SAMPLER(sampler_IC_Swatches);
            TEXTURE2D(_IC_SwatchNormal);
            SAMPLER(sampler_IC_SwatchNormal);
            TEXTURE3D(_IC_RobotView);
            SAMPLER(sampler_IC_RobotView);
            half4 _IC_StudioCam; // the camera's way across the floor (x, z), its fill light
            half _IC_StudioOn; // 0 until the game has set the look up

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                #ifdef _ZONES
                float4 zoneColour : TEXCOORD1; // linear rgb, smoothness
                float4 zoneGlow : TEXCOORD2;   // emission rgb, wear strength
                float4 zoneWear : TEXCOORD3;   // metallic, everyday wear, swatch slice + 1, chain link
                #endif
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
                #ifdef _PAINTJOB
                float3 bodyPos : TEXCOORD5;
                float3 bodyNormal : TEXCOORD6;
                #endif
                #ifdef _ZONES
                half4 zoneColour : TEXCOORD5;
                half4 zoneGlow : TEXCOORD6;
                half2 zoneWear : TEXCOORD7;
                #endif
                float3 uvSwatch : TEXCOORD8;  // uv, swatch slice + 1
                float4 tangentWS : TEXCOORD9; // xyz, sign
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 home = v.positionOS.xyz; // the wear stays on the link it was on
                #ifdef _CHAIN
                RunChain(v.zoneWear.w, v.positionOS.xyz, v.normalOS, v.tangentOS.xyz);
                #endif
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                // object space scaled by the object's size, so a tile stays about a metre on scaled pieces too
                float3 scale = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                o.positionOS = home * scale;
                o.normalOS = v.normalOS;
                #ifdef _PAINTJOB
                float4 at = float4(v.positionOS.xyz, 1.0);
                o.bodyPos = float3(dot(_ToBodyX, at), dot(_ToBodyY, at), dot(_ToBodyZ, at));
                o.bodyNormal = float3(dot(_ToBodyX.xyz, v.normalOS), dot(_ToBodyY.xyz, v.normalOS), dot(_ToBodyZ.xyz, v.normalOS));
                #endif
                #ifdef _ZONES
                o.zoneColour = v.zoneColour;
                o.zoneGlow = v.zoneGlow;
                o.zoneWear = v.zoneWear.xy;
                o.uvSwatch = float3(v.uv, v.zoneWear.z);
                #else
                o.uvSwatch = float3(v.uv, _Swatch);
                #endif
                o.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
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

            #ifdef _PAINTJOB
            // One cell of the sheet (8 x 4) around a spot seen from above; digits (cells 0-9) are narrower than their cell
            half4 Sticker(half4 paint, float4 spot, float2 p, float2 dx, float2 dy)
            {
                if (spot.z <= 0.0) return paint;
                float turned = step(64.0, spot.w), cell = spot.w - 64.0 * turned;
                float2 d = (p - spot.xy) / spot.z;
                d = lerp(d, float2(d.y, -d.x), turned);
                if (abs(d.x) > (cell < 9.5 ? 0.56 : 1.0) || abs(d.y) > 1.0) return paint;
                float2 uv = (float2(fmod(cell, 8.0), 3.0 - floor(cell / 8.0 + 0.01)) + d * 0.5 + 0.5) / float2(8.0, 4.0);
                float2 k = 0.5 / spot.z / float2(8.0, 4.0);
                half4 c = SAMPLE_TEXTURE2D_GRAD(_StickerMap, sampler_StickerMap, uv, dx * k, dy * k);
                return half4(lerp(paint.rgb, c.rgb, c.a), max(paint.a, c.a));
            }

            // rgb, and in alpha how much of it is sticker (vinyl: never metallic)
            half4 PaintJob(half3 body, float3 p, float3 n)
            {
                // tail to nose runs along the picture; the sides carry it on downwards
                float2 uv = (abs(n.x) > 0.7 ? p.zy : p.zx) / 2.4 + 0.5;
                half a = SAMPLE_TEXTURE2D(_PatternMap, sampler_PatternMap, uv).a * _PatternColor.a;
                half4 paint = half4(lerp(body, _PatternColor.rgb, a), 0.0);
                if (n.y > 0.6)
                {
                    float2 q = p.xz, dx = ddx(q), dy = ddy(q);
                    paint = Sticker(paint, _Sticker0, q, dx, dy);
                    paint = Sticker(paint, _Sticker1, q, dx, dy);
                    paint = Sticker(paint, _Sticker2, q, dx, dy);
                    paint = Sticker(paint, _Sticker3, q, dx, dy);
                    paint = Sticker(paint, _Sticker4, q, dx, dy);
                    paint = Sticker(paint, _Sticker5, q, dx, dy);
                }
                return paint;
            }
            #endif

            // The studio stands round the camera as it does round his: into its axes (z: away from the camera)
            half3 ToStudio(half3 d)
            {
                half2 ahead = _IC_StudioCam.xy;
                return half3(d.x * ahead.y - d.z * ahead.x, d.y, d.x * ahead.x + d.z * ahead.y);
            }

            // The light a white surface gets in the owner's studio by the way it faces, measured in his file and turned so that
            // his camera stands to the south
            half3 Studio(half3 n)
            {
                half3 q = n * n;
                return q.x * (n.x < 0.0 ? half3(0.530, 0.496, 0.460) : half3(0.610, 0.625, 0.655))
                     + q.y * (n.y < 0.0 ? half3(0.050, 0.050, 0.050) : half3(1.694, 1.659, 1.647))
                     + q.z * (n.z < 0.0 ? half3(0.548, 0.555, 0.580) : half3(0.715, 0.642, 0.548));
            }

            // The shine of one of his studio's three light panels
            half3 Panel(BRDFData surface, half3 n, half3 v, half3 at, half3 light)
            {
                return DirectBRDFSpecular(surface, n, at, v) * saturate(dot(n, at)) * light;
            }

            // Its strength was set by measuring against his renders (ArtSource/tools/compare_colours.py)
            half3 StudioShine(SurfaceData s, half3 n, half3 v, half smoothness)
            {
                BRDFData surface;
                InitializeBRDFData(s.albedo, s.metallic, s.specular, smoothness, s.alpha, surface);
                // where they stand round his robots, and how strong each is there (panel power / (pi x distance)^2)
                return surface.specular * (Panel(surface, n, v, half3(-0.612, 0.733, -0.294), half3(0.870, 0.809, 0.748))
                                         + Panel(surface, n, v, half3(0.523, 0.753, -0.404), half3(0.731, 0.805, 0.925))
                                         + Panel(surface, n, v, half3(0.277, 0.545, 0.791), half3(0.930, 0.828, 0.698)));
            }

            // Linear light to what his Blender view shows for it
            half3 StudioView(float3 c)
            {
                const float steps = 32.0, low = -8.0, high = 5.0; // as in bake_robot_view.py
                float3 at = saturate((log2(max(c, 1e-5)) - low) / (high - low));
                half3 shown = SAMPLE_TEXTURE3D_LOD(_IC_RobotView, sampler_IC_RobotView, at * ((steps - 1.0) / steps) + 0.5 / steps, 0).rgb;
                return SRGBToLinear(shown);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 m = Triplanar(i.positionOS, normalize(i.normalOS));
                #ifdef _ZONES
                half3 paint = i.zoneColour.rgb * _BaseColor.rgb;
                half shine = i.zoneColour.a, metal = i.zoneWear.x, worn = i.zoneWear.y, k = i.zoneGlow.a;
                half3 glow = i.zoneGlow.rgb;
                #else
                half3 paint = _BaseColor.rgb;
                half shine = _Smoothness, metal = _Metallic, worn = _Wear, k = _WearStrength;
                half3 glow = _EmissionColor.rgb;
                #endif
                half wear = saturate(worn + _Damage * 0.75);

                // The owner's surface: the swatch's colour and grain under everything else
                float slice = i.uvSwatch.z;
                half3 normalTS = half3(0, 0, 1);
                if (slice > 0.5)
                {
                    paint *= SAMPLE_TEXTURE2D_ARRAY(_IC_Swatches, sampler_IC_Swatches, i.uvSwatch.xy, slice - 1.0).rgb;
                    normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_IC_SwatchNormal, sampler_IC_SwatchNormal, i.uvSwatch.xy), _SwatchBump);
                }

                half3 albedo = paint;
                #ifdef _PAINTJOB
                half4 job = PaintJob(albedo, i.bodyPos, normalize(i.bodyNormal));
                albedo = job.rgb;
                #endif
                half metallic = metal;
                #ifdef _PAINTJOB
                metallic *= 1.0 - job.a;
                #endif
                half smoothness = shine;

                // Chipped paint: coverage grows with wear; the chips show dark primer (never silver, ArtBible 3)
                // The edge is crisp and a chip on any paint is solid: measured by luminance, red paint let the primer only half
                // through, which read as flat see-through brown patches on a worn robot (phone test, 24 Dec 2026)
                half coverage = (0.01 + worn * 0.08 + _Damage * 0.15) * k;
                half chip = smoothstep(1.0 - coverage - 0.006, 1.0 - coverage + 0.006, m.r);
                // chipping shows on paint; dark bare-steel parts barely change (primer on dark steel only reads as noise)
                half painted = saturate(max(paint.r, max(paint.g, paint.b)) * 5.0 - 0.3);
                chip *= painted;
                // the paint left standing round a chip is rubbed thin: a darker rim gives the chip a depth
                half rim = smoothstep(1.0 - coverage - 0.05, 1.0 - coverage, m.r) * (1.0 - chip) * painted * saturate(_Damage * 4.0);
                albedo *= 1.0 - rim * 0.35;
                albedo = lerp(albedo, _PrimerColor.rgb * (0.7 + 0.9 * m.b), chip);
                metallic = lerp(metallic, 0.2, chip);
                smoothness = lerp(smoothness, 0.25, chip);

                // Thin scratches through to bright steel
                // thresholded so distant mip levels (lines blurred to grey) fade out instead of hazing the surface lighter;
                // never on the tyres (swatch slice 6): rubber has no steel under it, and grey lines read as worn-out pale tyres
                half rubber = step(abs(slice - 7.0), 0.5);
                half scratch = smoothstep(0.45, 0.75, m.g) * saturate(0.15 + wear * 0.7) * k * (1.0 - chip) * (1.0 - rubber);
                albedo = lerp(albedo, half3(0.62, 0.63, 0.65), scratch * 0.75);
                metallic = lerp(metallic, 1.0, scratch);
                smoothness = lerp(smoothness, 0.7, scratch);

                // Grime: broad dark blotches, heavier near the ground
                half low = saturate(1.0 - i.positionOS.y / 1.1);
                half grime = m.b * (0.06 + wear * 0.38) * (0.35 + 0.65 * low) * k;
                albedo *= 1.0 - grime * 0.6; // darken only: rougher metal reads lighter under the ambient light

                // Scorch from Heavily Damaged on (damage past 0.25), spreading as damage rises
                half burn = saturate((_Damage - 0.25) * 1.6) * k;
                // Soot: it fades in and out and darkens the paint it lies on. As a flat brown with an edge it read as camouflage
                half scorch = smoothstep(1.0 - burn * 0.5 - 0.28, 1.0 - burn * 0.5 + 0.28, m.a) * saturate(burn * 4.0);
                albedo *= lerp(half3(1.0, 1.0, 1.0), half3(0.30, 0.26, 0.25), scorch);
                smoothness *= 1.0 - scorch * 0.3;

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.normalWS = NormalizeNormalPerPixel(i.normalWS);
                if (slice > 0.5 && dot(i.tangentWS.xyz, i.tangentWS.xyz) > 1e-6)
                {
                    float3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                    input.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(i.tangentWS.xyz, bitangent, i.normalWS)));
                }
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                input.fogCoord = i.fogAndVertexLight.x;
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                input.vertexLighting = i.fogAndVertexLight.yzw;
                #endif
                input.bakedGI = SampleSH(input.normalWS);
                if (_IC_StudioOn > 0.5)
                {
                    // Whatever the arena's own lamp leaves short of the studio's light is filled in; shadows stay
                    half3 studio = Studio(ToStudio(input.normalWS)) + _IC_StudioCam.z * saturate(dot(input.normalWS, input.viewDirectionWS));
                    Light lamp = GetMainLight();
                    input.bakedGI = max(studio - lamp.color * saturate(dot(input.normalWS, lamp.direction)), studio * 0.3);
                }
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);

                // Chrome (a mastery finish): a mirror needs something to mirror, and the arenas' own reflection (ArenaView.CaptureReflections) is a dim hall, so a
                // studio is faked from the reflected view: a dark floor, a bright band at the horizon and a softer sky. It moves
                // over the body as the robot turns. The paint's colour tints it, so the corner colour still reads.
                half chrome = _Chrome * (1.0 - chip) * (1.0 - scorch);
                #ifdef _PAINTJOB
                chrome *= 1.0 - job.a; // stripes, numbers and stickers stay painted on
                #endif
                half3 refl = reflect(-input.viewDirectionWS, input.normalWS);
                half horizon = smoothstep(-0.1, 0.15, refl.y) * (1.0 - smoothstep(0.45, 0.7, refl.y));
                half studio = 0.06 + horizon * 0.95 + smoothstep(0.4, 0.7, refl.y) * 0.45;
                glow += chrome * 1.4 * studio * lerp(half3(0.3, 0.3, 0.3), albedo * 1.7 + 0.01, 0.93); // a black stripe stays dark
                albedo = lerp(albedo, albedo * 0.6, chrome);

                half sharp = smoothness;
                if (_IC_StudioOn > 0.5)
                {
                    // The arena's lamp (a point to the shader) burnt whole slanted panels out to pink and white: it only leaves a
                    // broad soft sheen, and the shine comes from his studio's light panels, below
                    half rough = (1.0 - smoothness) * (1.0 - smoothness);
                    smoothness = 1.0 - sqrt(min(rough + 0.6 * (1.0 - chrome), 1.0));
                }

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = metallic;
                s.smoothness = smoothness;
                s.occlusion = 1.0;
                s.emission = glow;
                s.alpha = 1.0;
                s.normalTS = half3(0, 0, 1);

                half4 c = UniversalFragmentPBR(input, s);
                if (_IC_StudioOn > 0.5)
                {
                    half rough = (1.0 - sharp) * (1.0 - sharp);
                    c.rgb += 0.35 * StudioShine(s, ToStudio(input.normalWS), ToStudio(input.viewDirectionWS), 1.0 - sqrt(min(rough + 0.05, 1.0)));
                }
                if (_IC_StudioOn > 0.5)
                {
                    c.rgb = StudioView(c.rgb * (1.0 + _Flash * 8.0)); // a hit brightens the robot's own colours
                    c.rgb = lerp(c.rgb, half3(1, 1, 1), _Flash * 0.25);
                }
                else c.rgb = lerp(c.rgb, half3(1, 1, 1), _Flash);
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
            #pragma multi_compile_local_vertex _ _CHAIN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                #ifdef _CHAIN
                float4 zoneWear : TEXCOORD3;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                #ifdef _CHAIN
                float3 tangent = 0;
                RunChain(v.zoneWear.w, v.positionOS.xyz, v.normalOS, tangent);
                #endif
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
            #pragma multi_compile_local_vertex _ _CHAIN

            struct Attributes
            {
                float4 positionOS : POSITION;
                #ifdef _CHAIN
                float4 zoneWear : TEXCOORD3;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                #ifdef _CHAIN
                float3 normal = 0, tangent = 0;
                RunChain(v.zoneWear.w, v.positionOS.xyz, normal, tangent);
                #endif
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
            #pragma multi_compile_local_vertex _ _CHAIN

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                #ifdef _CHAIN
                float4 zoneWear : TEXCOORD3;
                #endif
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
                #ifdef _CHAIN
                float3 tangent = 0;
                RunChain(v.zoneWear.w, v.positionOS.xyz, v.normalOS, tangent);
                #endif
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
