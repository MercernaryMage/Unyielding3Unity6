Shader "Custom/Water" {
	Properties {
		[Header(Water Color)]
		[MainColor] _BaseColor("Deep Color", Color) = (0.055, 0.477, 0.628, 1)
		_MidColor("Mid Color", Color) = (0.095, 0.55, 0.62, 1)
		_ShallowColor("Shallow Color", Color) = (0.34, 0.70, 0.66, 1)

		[Header(Waves)]
		_WaveLength("Wave Length (World Space)", Range(0.25, 10)) = 1.2
		_WaveSpeed("Wave Travel Speed (World Space)", Float) = 0.108
		_WaveHeight("Wave Height (World Space)", Range(0, 0.2)) = 0.014
		_WaveSteepness("Wave Steepness", Range(0, 1)) = 0.25
		_WaveDirection("Wave Direction (World XZ)", Vector) = (1, -0.22, 0, 0)
		_CrossWaveLength("Cross Wave Length (World Space)", Range(0.25, 10)) = 0.91
		_CrossWaveSpeed("Cross Wave Travel Speed (World Space)", Float) = 0.076
		_CrossWaveHeight("Cross Wave Height (World Space)", Range(0, 0.2)) = 0.006
		_CrossWaveSteepness("Cross Wave Steepness", Range(0, 1)) = 0.18
		_CrossWaveDirection("Cross Wave Direction (World XZ)", Vector) = (-0.45, 1, 0, 0)
		_ShoreWaveDamping("Shore Wave Damping Distance", Range(0.01, 1)) = 0.35

		[Header(Wind and Ripples)]
		_SurfaceVariationScale("Surface Variation Scale (World Space)", Range(0.05, 3)) = 0.72
		_SurfaceVariationSpeed("Wind Gust Speed (World Space)", Range(0, 0.5)) = 0.23
		_SurfaceVariationStrength("Surface Variation Strength", Range(0, 0.5)) = 0.045
		_SurfaceDetailStrength("Micro Ripple Strength", Range(0, 0.3)) = 0.112
		_MicroRippleSpeed("Micro Ripple Speed (World Space)", Range(0, 0.5)) = 0.108

		[Header(Surface Lighting)]
		_SurfaceLightStrength("Surface Light Strength", Range(0, 1)) = 0.12
		_WaveFaceColor("Lit Ripple Color", Color) = (0.31, 0.70, 0.78, 1)
		_WaveFaceStrength("Ripple Face Strength", Range(0, 0.4)) = 0.26
		_SunGlintColor("Sun Glint Color", Color) = (0.94, 0.95, 0.91, 1)
		_SunGlintStrength("Sun Glint Strength", Range(0, 0.5)) = 0.34
		_SunGlintThreshold("Wave Face Slope Threshold", Range(0, 0.08)) = 0.009
		_SunGlintSoftness("Wave Face Softness", Range(0.005, 0.1)) = 0.045
		[NoScaleOffset] _SpecularPattern("Specular Ripple Pattern", 2D) = "gray" {}
		_SpecularPatternScale("Sparkle Pattern Scale (World Space)", Range(0.5, 8)) = 2.0
		_SpecularPatternSpeed("Specular Pattern Speed", Range(0, 0.25)) = 0.035
		_SpecularSparkleThreshold("Sparkle Threshold", Range(0.35, 0.9)) = 0.58

		[Header(Reflections)]
		_SkyHorizonColor("Sky Horizon Color", Color) = (0.55, 0.72, 0.78, 1)
		_SkyZenithColor("Sky Zenith Color", Color) = (0.17, 0.38, 0.60, 1)
		_SkyReflectionStrength("Sky Reflection Strength", Range(0, 1)) = 0.24
		_ReflectionTint("Planar Reflection Tint", Color) = (0.90, 0.97, 1, 1)
		_ReflectionStrength("Planar Reflection Strength", Range(0, 1)) = 0.50
		_ReflectionFresnelPower("Reflection Fresnel Power", Range(0.25, 8)) = 2
		_ReflectionDistortion("Reflection Distortion (World Space)", Range(0, 0.4)) = 0.13

		[Header(Shallows and Refraction)]
		[NoScaleOffset] _BedTexture("Shallow Bed Albedo", 2D) = "gray" {}
		_AlgaeColor("Submerged Algae", Color) = (0.32, 0.415, 0.27, 1)
		_ShoreShelfWidth("Shallow Shelf Width (World Space)", Range(0.05, 1)) = 0.78
		_ShallowDepth("Shallow Depth (World Space)", Range(0, 2)) = 0.08
		_DeepDepth("Deep Depth (World Space)", Range(0.1, 8)) = 1.6
		_ShallowOpacity("Shallow Opacity", Range(0, 1)) = 0.82
		_DeepOpacity("Deep Opacity", Range(0, 1)) = 0.96
		_RefractionStrength("Refraction Strength", Range(0, 0.05)) = 0.007
		_RefractionDepth("Refraction Depth (World Space)", Range(0.01, 4)) = 0.8
		_FoundationVisibility("Foundation Refraction Visibility", Range(0, 1)) = 0.49

		[Header(Caustics)]
		_CausticColor("Caustic Color", Color) = (0.3, 0.95, 1, 1)
		_CausticScale("Caustic Scale (World Space)", Range(0.1, 5)) = 2.2
		_CausticSpeed("Caustic Speed", Range(0, 2)) = 0.22
		_CausticStrength("Wall Caustic Light Gain", Range(0, 1)) = 0.55
		_CausticDepth("Caustic Fade Depth (World Space)", Range(0.1, 4)) = 1.1
		_CausticWidth("Caustic Line Width", Range(0.005, 0.25)) = 0.025

		[Header(Shoreline)]
		_FoamColor("Foam Color", Color) = (0.78, 0.87, 0.88, 1)
		_ShoreLapColor("Shore Wash Color", Color) = (0.64, 0.83, 0.83, 1)
		_ShoreLapStrength("Shore Wash Strength", Range(0, 1)) = 0.68
		_FoamContactWidth("Bubble Inset from Bank (World Space)", Range(0.001, 0.2)) = 0.012
		_FoamTravelDistance("Foam Pocket Depth (World Space)", Range(0.03, 0.4)) = 0.10
		_FoamCrestSoftness("Bubble Radius (World Space)", Range(0.001, 0.15)) = 0.032
		_FoamTravelSpeed("Foam Response Speed", Range(0.01, 0.5)) = 0.10
		_FoamBaseStrength("Bubble Film Strength", Range(0, 1)) = 0.22
		_FoamStrength("Foam Strength", Range(0, 1)) = 0.77
		_FoamNoiseScale("Foam Pockets per World Unit", Range(0.1, 5)) = 1.48
		_FoamFrontVariation("Bubble Drift (World Space)", Range(0, 0.15)) = 0.017
		_FoamBreakup("Foam Breakup", Range(0, 1)) = 0.45
		_FoamBreakupSoftness("Foam Breakup Softness", Range(0.01, 0.5)) = 0.14

		[Header(Debug)]
		[Enum(None,0,Thickness,1,FoundationAlpha,2,FoamDistance,3,Reflection,4,SpecularMask,5)] _DebugView("Debug View", Float) = 0
		[HideInInspector] _DebugWaterDepth("Legacy Debug Water Thickness", Float) = 0
		[HideInInspector] _WaterOpenEdges("Open Edges (N S W E)", Vector) = (0, 0, 0, 0)
		[HideInInspector] _FoamNorth("Foam North", Float) = 1
		[HideInInspector] _FoamSouth("Foam South", Float) = 1
		[HideInInspector] _FoamEast("Foam East", Float) = 1
		[HideInInspector] _FoamWest("Foam West", Float) = 1
		[HideInInspector] _FoamNorthEast("Foam North East", Float) = 0
		[HideInInspector] _FoamNorthWest("Foam North West", Float) = 0
		[HideInInspector] _FoamSouthEast("Foam South East", Float) = 0
		[HideInInspector] _FoamSouthWest("Foam South West", Float) = 0
	}

	SubShader {
		Tags {
			"Queue" = "Transparent"
			"RenderType" = "Transparent"
			"RenderPipeline" = "UniversalPipeline"
		}

		Pass {
			Name "WaterForward"
			Tags { "LightMode" = "UniversalForward" }

			Blend One Zero
			Cull Back
			ZWrite Off

			HLSLPROGRAM

			#pragma target 3.5
			#pragma vertex vert
			#pragma fragment frag

			#define _SURFACE_TYPE_TRANSPARENT 1
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
			#include "WaterfallFlow.hlsl"

			TEXTURE2D_X(_WaterFoundationColorTexture);
			SAMPLER(sampler_WaterFoundationColorTexture);
			TEXTURE2D_X_FLOAT(_WaterFoundationDepthTexture);
			TEXTURE2D(_BedTexture);
			SAMPLER(sampler_BedTexture);
			TEXTURE2D(_SpecularPattern);
			SAMPLER(sampler_SpecularPattern);

			struct Attributes {
				float4 positionOS : POSITION;
			};

			struct Varyings {
				float4 positionHCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float2 waterPosition : TEXCOORD2;
				float4 sideDistances : TEXCOORD3;
				float shoreExposure : TEXCOORD4;
			};

			CBUFFER_START(UnityPerMaterial)
				half4 _BaseColor;
				half4 _MidColor;
				half4 _ShallowColor;
				half4 _AlgaeColor;
				half4 _WaveFaceColor;
				half4 _SunGlintColor;
				half4 _SkyHorizonColor;
				half4 _SkyZenithColor;
				half4 _FoamColor;
				half4 _ShoreLapColor;
				float _ShoreLapStrength;
				half4 _CausticColor;
				half4 _ReflectionTint;
				float _WaveLength;
				float _WaveSpeed;
				float _WaveHeight;
				float _WaveSteepness;
				float4 _WaveDirection;
				float _CrossWaveLength;
				float _CrossWaveSpeed;
				float _CrossWaveHeight;
				float _CrossWaveSteepness;
				float4 _CrossWaveDirection;
				float _ShoreWaveDamping;
				float _SurfaceLightStrength;
				float _SurfaceVariationScale;
				float _SurfaceVariationSpeed;
				float _SurfaceVariationStrength;
				float _SurfaceDetailStrength;
				float _MicroRippleSpeed;
				float _WaveFaceStrength;
				float _SunGlintStrength;
				float _SunGlintThreshold;
				float _SunGlintSoftness;
				float _SpecularPatternScale;
				float _SpecularPatternSpeed;
				float _SpecularSparkleThreshold;
				float _SkyReflectionStrength;
				float _ReflectionStrength;
				float _ReflectionFresnelPower;
				float _ReflectionDistortion;
				float _ShoreShelfWidth;
				float _ShallowDepth;
				float _DeepDepth;
				float _ShallowOpacity;
				float _DeepOpacity;
				float _RefractionStrength;
				float _RefractionDepth;
				float _FoundationVisibility;
				float _CausticScale;
				float _CausticSpeed;
				float _CausticStrength;
				float _CausticDepth;
				float _CausticWidth;
				float _DebugWaterDepth;
				float _DebugView;
				float _FoamContactWidth;
				float _FoamTravelDistance;
				float _FoamCrestSoftness;
				float _FoamTravelSpeed;
				float _FoamBaseStrength;
				float _FoamStrength;
				float _FoamNoiseScale;
				float _FoamFrontVariation;
				float _FoamBreakup;
				float _FoamBreakupSoftness;
				float4 _WaterOpenEdges;
				float _FoamNorth;
				float _FoamSouth;
				float _FoamEast;
				float _FoamWest;
				float _FoamNorthEast;
				float _FoamNorthWest;
				float _FoamSouthEast;
				float _FoamSouthWest;
			CBUFFER_END

			#include "WaterReflections.hlsl"

			float Hash(float2 position) {
				position = frac(position * float2(123.34, 456.21));
				position += dot(position, position + 45.32);
				return frac(position.x * position.y);
			}

			float2 Hash2(float2 position) {
				float2 hash = float2(
					dot(position, float2(127.1, 311.7)),
					dot(position, float2(269.5, 183.3)));
				return frac(sin(hash) * 43758.5453);
			}

			float ValueNoise(float2 position) {
				float2 cell = floor(position);
				float2 offset = frac(position);
				float2 blend = offset * offset * (3.0 - 2.0 * offset);
				float bottom = lerp(Hash(cell), Hash(cell + float2(1, 0)), blend.x);
				float top = lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), blend.x);
				return lerp(bottom, top, blend.y);
			}

			#include "WaterWaves.hlsl"
			#include "WaterShore.hlsl"
			#include "WaterOptics.hlsl"

			Varyings vert(Attributes IN) {
				Varyings OUT;
				float3 basePositionWS = TransformObjectToWorld(IN.positionOS.xyz);
				float3 displacement;
				float3 normalWS;
				EvaluateWaterSurface(basePositionWS.xz, displacement, normalWS);
				float4 sides = TileSideDistances(IN.positionOS.xz);
				float landDistance = DistanceToLand(sides);
				float shoreDistance = min(landDistance, NearestEnabled(sides, _WaterOpenEdges));
				float shoreDamping = smoothstep(0, _ShoreWaveDamping, shoreDistance)
					* lerp(0.37, 1.0, WindExposure(landDistance));
				displacement *= shoreDamping;
				normalWS = normalize(lerp(float3(0, 1, 0), normalWS, shoreDamping));
				float3 positionWS = basePositionWS + displacement;
				OUT.positionHCS = TransformWorldToHClip(positionWS);
				OUT.positionWS = positionWS;
				OUT.normalWS = normalWS;
				OUT.waterPosition = basePositionWS.xz;
				OUT.sideDistances = sides;
				OUT.shoreExposure = ShoreWindExposure(sides, landDistance);
				return OUT;
			}

			half4 frag(Varyings IN) : SV_Target {
				clip(0.5 - _WaterPlanarReflectionRendering);
				float2 waterPosition = IN.waterPosition;
				float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionHCS);
				float edgeDistance = DistanceToLand(IN.sideDistances);
				float openDistance = NearestEnabled(IN.sideDistances, _WaterOpenEdges);
				float shoreSurfaceBlend = smoothstep(
					0,
					_ShoreWaveDamping * 0.65,
					edgeDistance);
				float surfaceEyeDepth = LinearEyeDepth(IN.positionWS, GetWorldToViewMatrix());
				float foundationCoverage;
				float waterThickness = SampleWaterThickness(screenUV, surfaceEyeDepth, foundationCoverage);
				float depthRange = max(_DeepDepth - _ShallowDepth, 0.001);
				float capturedDepth01 = saturate((waterThickness - _ShallowDepth) / depthRange);
				float bankPatch = smoothstep(0.22, 0.75,
					0.7 * ValueNoise(waterPosition * 1.16 + 37.1) + 0.3 * ValueNoise(waterPosition * 3.45));
				float shelfWidth = _ShoreShelfWidth * lerp(0.56, 1.28, bankPatch);
				float shallows = (1.0 - smoothstep(0, shelfWidth, edgeDistance))
					* lerp(0.48, 1.0, bankPatch);
				float shelfDepth = 1.0 - shallows;
				// Captured wall depth still governs optical effects; the color shelf
				// tracks real land equally on the near and far sides of the pond.
				float basinDepth = 1.0 - 0.28 * bankPatch;
				float depth01 = shelfDepth * basinDepth * lerp(0.82, 1.0, capturedDepth01);

				float3 normalWS = normalize(IN.normalWS);
				SurfaceDetails surfaceDetails = EvaluateSurfaceDetails(waterPosition, edgeDistance);
				surfaceDetails.slope *= lerp(0.3, 1.0, shoreSurfaceBlend);
				float3 surfaceNormalWS = normalize(float3(
					normalWS.x - surfaceDetails.slope.x,
					max(normalWS.y, 0.2),
					normalWS.z - surfaceDetails.slope.y));
				const float approachWidth = 0.76;
				float approach = 1.0 - smoothstep(0.045, approachWidth, openDistance);
				float atLip = 1.0 - smoothstep(0.0, 0.23, openDistance);
				half3 spillHighlights = 0;
				float3 glintBaseNormal = normalWS;
				[branch] if (openDistance < approachWidth) {
					float2 swellTilt;
					ApproachingWaterfall(waterPosition, IN.sideDistances, approachWidth, spillHighlights, swellTilt);
					float2 tilt = lerp(surfaceNormalWS.xz / max(surfaceNormalWS.y, 0.01),
						CrownWindTilt(surfaceDetails.primarySlopeWS), atLip) + approach * swellTilt;
					surfaceNormalWS = normalize(float3(tilt.x, 1.0, tilt.y));
					// Only the small wind facets sparkle on top of the slower, rolling surface.
					glintBaseNormal = normalize(normalWS + float3(swellTilt.x, 0, swellTilt.y) * approach);
				}
				float opaqueEyeDepth;
				float2 refractedUV = RefractedSceneUV(screenUV, surfaceNormalWS, surfaceEyeDepth, waterThickness, opaqueEyeDepth);

				// Color the faces that turn toward the light, even on a small ripple.
				Light mainLight = GetMainLight();
				float2 horizontalLight = SafeDirection(mainLight.direction.xz);
				float2 faceNormal = lerp(normalWS.xz, surfaceNormalWS.xz, 0.88);
				float shoulder = dot(faceNormal, horizontalLight);
				float faceAA = max(fwidth(shoulder), 0.004);
				float litFace = smoothstep(0.004 - faceAA, 0.086 + faceAA, shoulder);
				float leeFace = smoothstep(0.004, 0.10, -shoulder);
				float bodyStrength = _WaveFaceStrength * lerp(0.36, 1.0, shelfDepth);
				half3 waterTint = EvaluateDepthPalette(depth01);
				waterTint *= 1.0 - half3(0.63, 0.47, 0.23) * (leeFace * bodyStrength);
				float lightPatch = lerp(0.70, 1.0, surfaceDetails.tone * 0.5 + 0.5);
				waterTint = lerp(waterTint, _WaveFaceColor.rgb * mainLight.color,
					litFace * bodyStrength * lightPatch);
				float waterOpacity = lerp(_ShallowOpacity, _DeepOpacity, depth01);
				half3 color = lerp(SampleSceneColor(refractedUV), waterTint, waterOpacity);

				float3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
				float clearPocket = smoothstep(0.64, 0.98, bankPatch);
				float bedWidth = shelfWidth * (1.0 + 0.34 * clearPocket);
				float bedVisibility = (1.0 - smoothstep(0.04, bedWidth, edgeDistance))
					* lerp(0.24, 0.54, bankPatch) * smoothstep(0.035, 0.30, openDistance);
				float3 bottomRay = refract(-viewDirectionWS, surfaceNormalWS, 0.75);
				float2 bedPosition = waterPosition + bottomRay.xz / max(-bottomRay.y, 0.35)
					* lerp(0.05, 0.30, shelfDepth);
				// Derivatives remain valid across the boundary of the shallow-only work.
				float2 bedDx = ddx(bedPosition);
				float2 bedDy = ddy(bedPosition);
				[branch] if (bedVisibility > 0) {
					// The tip between two banks exposes gravel. A moss colony there
					// would be cut into a sharp triangle by the tile geometry.
					float2 toCorner = min(
						IN.sideDistances.xz + 2.0 * (1.0 - float2(_FoamNorth, _FoamWest)),
						IN.sideDistances.yw + 2.0 * (1.0 - float2(_FoamSouth, _FoamEast)));
					float cornerSpace = smoothstep(0.006, 0.12, dot(toCorner, toCorner));
					half3 bed = SampleShallowBed(bedPosition, bedDx, bedDy, edgeDistance, cornerSpace, clearPocket);
					half sediment = smoothstep(0.012h, 0.15h, dot(bed, half3(0.24, 0.66, 0.10)));
					half3 submergedBed = bed * half3(0.84, 0.94, 0.86) + _ShallowColor.rgb * lerp(0.31h, 0.60h, sediment);
					color = lerp(color, submergedBed, bedVisibility);
				}

				color = CompositeFoundation(color, refractedUV, surfaceEyeDepth, opaqueEyeDepth);

				float shoreDetailBlend = lerp(0.45, 1.0, shoreSurfaceBlend);
				color *= 1.0
					+ surfaceDetails.tone
					* _SurfaceVariationStrength
					* shoreDetailBlend;
				float diffuse = saturate(dot(surfaceNormalWS, mainLight.direction));
				float diffuseBand = smoothstep(0.2, 0.9, diffuse);
				float surfaceLight = lerp(
					1.0 - _SurfaceLightStrength * 0.35,
					1.0 + _SurfaceLightStrength * 0.12,
					diffuseBand);
				color *= surfaceLight;
				// Settle only the transmitted color at the rim. Wind, sky and the mirror continue over it.
				color = lerp(color, WaterfallCrown(_BaseColor.rgb, mainLight.color), atLip);
				float validReflection;
				half3 reflectionColor;
				color = WaterReflectionColor(color, IN.positionWS, viewDirectionWS, surfaceNormalWS, screenUV,
					lerp(depth01, 1.0, atLip), 1.0, reflectionColor, validReflection);

				float sparkleMask = SunGlintMask(surfaceNormalWS, glintBaseNormal, mainLight.direction, viewDirectionWS, surfaceDetails.glintResponse);
				float sunGlint = sparkleMask
					* lerp(0.22, 1.0, shelfDepth)
					* _SunGlintStrength
					* shoreDetailBlend;
				color += _SunGlintColor.rgb * mainLight.color * (sunGlint * (1.0 - atLip));

				float lap;
				float foam = EvaluateShoreFoam(IN.sideDistances, edgeDistance, waterPosition, IN.shoreExposure, lap);
				color = lerp(color, _ShoreLapColor.rgb, lap * (1.0 - atLip));
				color = lerp(color, _FoamColor.rgb, foam * (1.0 - atLip));
				color += approach * spillHighlights;

				float debugView = max(_DebugView, step(0.5, _DebugWaterDepth));
				if (debugView > 0.5 && debugView < 1.5) {
					return half4(capturedDepth01.xxx, 1);
				}
				if (debugView > 1.5 && debugView < 2.5) {
					return half4(foundationCoverage.xxx, 1);
				}
				if (debugView > 2.5 && debugView < 3.5) {
					float foamDistance = 1.0 - saturate(
						edgeDistance / max(_FoamTravelDistance, 0.001));
					return half4(foamDistance.xxx, 1);
				}
				if (debugView > 3.5 && debugView < 4.5) {
					float reflectionDebugValid = _WaterPlanarReflectionAvailable
						* validReflection;
					half3 reflectionDebug = lerp(
						half3(1, 0, 1),
						reflectionColor,
						reflectionDebugValid);
					return half4(reflectionDebug, 1);
				}
				if (debugView > 4.5 && debugView < 5.5) {
					return half4(sparkleMask.xxx, 1);
				}

				return half4(color, 1);
			}
			ENDHLSL
		}
	}

	Fallback Off
}
