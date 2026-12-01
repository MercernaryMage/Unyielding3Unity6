Shader "Custom/Water Tile Edges" {
	Properties {
		[PerRendererData] _SectionColor("Water Color", Color) = (0.08, 0.27, 0.37, 1)
		_FallingColor("Falling Water", Color) = (0.29, 0.63, 0.75, 1)
		[HideInInspector][Toggle(_WATERFALL_REAR)] _RearCurtain("Rear Curtain", Float) = 0
		[HideInInspector][PerRendererData] _SubmergedDepth("Submerged Depth (Board Heights)", Float) = 0
		[HideInInspector] _WaveDirection("Pond Wind Direction", Vector) = (1, -0.22, 0, 0)
		[HideInInspector] _SurfaceDetailStrength("Pond Ripple Strength", Float) = 0.112
		[HideInInspector] _MicroRippleSpeed("Pond Ripple Speed", Float) = 0.108
		[HideInInspector] _SkyHorizonColor("Pond Horizon", Color) = (0.55, 0.72, 0.78, 1)
		[HideInInspector] _SkyZenithColor("Pond Zenith", Color) = (0.17, 0.38, 0.6, 1)
		[HideInInspector] _SkyReflectionStrength("Pond Sky Reflection", Float) = 0.24
		[HideInInspector] _ReflectionTint("Pond Mirror Tint", Color) = (0.90, 0.97, 1, 1)
		[HideInInspector] _ReflectionStrength("Pond Mirror Strength", Float) = 0.5
		[HideInInspector] _ReflectionFresnelPower("Pond Fresnel Power", Float) = 2
		[HideInInspector] _ReflectionDistortion("Pond Mirror Distortion", Float) = 0.13
	}

	SubShader {
		Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+30" "RenderType" = "Transparent" }
		Pass {
			Name "Waterfall"
			Tags { "LightMode" = "UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Back

			HLSLPROGRAM
			#pragma target 3.5
			#pragma vertex vert
			#pragma fragment frag
			#pragma shader_feature_local _WATERFALL_REAR
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
			#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Hashes.hlsl"
			#include "WaterfallFlow.hlsl"

			CBUFFER_START(UnityPerMaterial)
				half4 _SectionColor;
				half4 _FallingColor;
				float _RearCurtain;
				float _SubmergedDepth;
				float4 _WaveDirection;
				float _SurfaceDetailStrength;
				float _MicroRippleSpeed;
				half4 _SkyHorizonColor;
				half4 _SkyZenithColor;
				float _SkyReflectionStrength;
				half4 _ReflectionTint;
				float _ReflectionStrength;
				float _ReflectionFresnelPower;
				float _ReflectionDistortion;
			CBUFFER_END
			#include "WaterReflections.hlsl"

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float4 flow : TEXCOORD0;
				float4 side : TEXCOORD1; // Land attachment, foundation fade, east/west face, fraction of the falling curtain's drop.
				float4 path : TEXCOORD2; // Traveled distance, distance to the corner, signed exit axes in local XZ.
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 flow : TEXCOORD0; // Lip world XZ, downstream distance, distance to the corner.
				float4 shape : TEXCOORD1; // Drop in board heights, land attachment, lip world Y, fraction of the falling curtain's drop.
				half3 normalWS : TEXCOORD2;
				float3 foundation : TEXCOORD3; // Projected noise UV and unclamped height fade.
				float4 exits : TEXCOORD4;
				float3 viewWS : TEXCOORD5;
			};

			Varyings vert(Attributes input) {
				Varyings output = (Varyings)0;
				#if defined(_WATERFALL_REAR)
					// Draw closer to the board, keeping the same lip and both offsets of each corner miter.
					input.positionOS.xz = lerp(input.flow.xy, input.positionOS.xz, 0.32);
				#endif
				float3 world = TransformObjectToWorld(input.positionOS.xyz);
				float3 lip = TransformObjectToWorld(float3(input.flow.x, input.flow.z, input.flow.y));
				output.positionCS = TransformWorldToHClip(world);
				output.flow = float4(lip.xz, input.path.xy);
				output.shape = float4(input.flow.w, input.side.x, lip.y, input.side.w);
				#if !defined(_WATERFALL_REAR)
				output.exits = WaterfallExitAxes(input.path.zw, input.side.z);
				output.normalWS = TransformObjectToWorldNormal(input.normalOS);
				output.viewWS = GetWorldSpaceViewDir(world);
				// Sample at the original flat board face, behind the outward-curving sheet.
				float3 boardWS = GetAbsolutePositionWS(TransformObjectToWorld(float3(input.flow.x, input.positionOS.y, input.flow.y)));
				output.foundation = float3(input.side.z > 0.5 ? boardWS.xy : boardWS.xz, input.side.y);
				#endif
				return output;
			}

			half3 SubmergedColor() {
				return _SectionColor.rgb * 0.74h;
			}

			half4 WaterOver(half3 front, float frontAlpha, half3 back, float backAlpha) {
				float visibleBack = (1.0 - frontAlpha) * backAlpha;
				float alpha = frontAlpha + visibleBack;
				return half4(lerp(front, back, visibleBack / max(alpha, 0.0001)), alpha);
			}

			half4 RearCurtain(Varyings input) {
				// The body picks up behind the foundation fade and thins all the way to the bottom row.
				float depth = input.shape.x;
				float bodyFade = 1.0 - smoothstep(0.0, max(_SubmergedDepth, 0.001), depth);
				float bodyAlpha = 0.72 * input.shape.y * smoothstep(0.24, 0.60, depth) * bodyFade;
				[branch] if (input.shape.w >= 1.0) return half4(SubmergedColor(), bodyAlpha);

				// Broader, slower folds show through openings in the outer curtain.
				float along = dot(input.flow.xy, float2(0.94, -1.16));
				float drop = input.flow.z;
				float travel = 2.0 * drop / (1.0 + sqrt(1.0 + 2.5 * drop)) - _Time.y * 0.46;
				float swell = FallNoise(float2(along * 1.37 + 9.1, travel * 1.31 - 13.7));
				float3 fold = FallNoiseWithSlope(float2(along * 3.24 + 1.13 * swell, travel * 1.83 - 0.29 * along));
				float thickness = smoothstep(0.20, 0.83, lerp(fold.x, swell, 0.35));
				float reach = lerp(0.62, 0.94, swell);
				float fade = 1.0 - smoothstep(reach - 0.28, reach, input.shape.w);
				float alpha = input.shape.y * smoothstep(0.24, 0.85, input.shape.x) * fade * lerp(0.16, 0.70, thickness);
				half3 tint = lerp(_SectionColor.rgb * 0.62h, _FallingColor.rgb, 0.14 + 0.37 * swell);
				tint *= 0.84 + 0.27 * saturate(0.5 + 0.65 * fold.y);
				return WaterOver(tint, alpha, SubmergedColor(), bodyAlpha);
			}

			float FoundationValueNoise(float2 uv) {
				float2 cell = floor(uv);
				float2 f = smoothstep(0.0, 1.0, frac(uv));
				float a, b, c, d;
				Hash_LegacySine_2_1_float(cell, a);
				Hash_LegacySine_2_1_float(cell + float2(1, 0), b);
				Hash_LegacySine_2_1_float(cell + float2(0, 1), c);
				Hash_LegacySine_2_1_float(cell + float2(1, 1), d);
				return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
			}

			// BrickFoundationShader uses Shader Graph's legacy Simple Noise in its height fade.
			float FoundationOpacity(float3 foundation) {
				float h = saturate(foundation.z);
				if (h == 0.0 || h == 1.0) return h;
				float noise = FoundationValueNoise(foundation.xy * 10.0) * 0.125
					+ FoundationValueNoise(foundation.xy * 5.0) * 0.25
					+ FoundationValueNoise(foundation.xy * 2.5) * 0.5;
				return saturate(h + h * (1.0 - h) * (noise - 2.0));
			}

			struct CurtainPattern {
				float lipPhase;
				float alongLip;
				float travel;
				float broadSweep;
				float folds;
				float fineRipple;
				float filaments;
			};

			CurtainPattern SampleCurtainPattern(float2 lipXZ, float downstream) {
				CurtainPattern pattern;
				pattern.alongLip = CurtainAlongLip(lipXZ, pattern.lipPhase);
				// Keep the lip's flow speed through the bend, then stretch the same folds as they accelerate.
				float freeDrop = max(0.0, downstream - 0.70);
				pattern.travel = downstream + 0.58 * freeDrop * (rsqrt(1.0 + 1.7 * freeDrop) - 1.0) - _Time.y * CurtainSpeed;
				pattern.broadSweep = CurtainBroadSweep(pattern.alongLip, pattern.travel);
				pattern.folds = FallNoise(float2(pattern.alongLip * 6.8 + pattern.broadSweep * 0.69,
					pattern.travel * 2.6 + pattern.lipPhase * 3.2));
				pattern.fineRipple = FallNoise(float2(pattern.alongLip * 17.2 + pattern.folds * 0.93,
					pattern.travel * 4.3 + pattern.lipPhase * 6.1));
				pattern.filaments = smoothstep(0.29, 0.84, pattern.fineRipple) * (0.40 + 0.60 * pattern.folds);
				return pattern;
			}

			half4 FallingCurtain(Varyings input, CurtainPattern pattern, float2 outward, Light light) {
				float depth = input.shape.w;
				// Successive swells leave the lip with different widths. The thin film between them opens in flight.
				float2 uv = float2(pattern.alongLip * 5.4 + (pattern.broadSweep - 0.5) * 1.15,
					pattern.travel * 3.4 + pattern.alongLip * 0.42 + pattern.folds * 0.36);
				float3 swell = FallNoiseWithSlope(uv);
				float thickness = 0.48 * swell.x + 0.32 * pattern.folds + 0.20 * pattern.broadSweep;
				float breakup = smoothstep(0.12, 0.73, depth);
				float coverage = lerp(1.0, 0.22 + 0.78 * smoothstep(0.19, 0.66, thickness), breakup);
				float reach = 0.88 + 0.12 * thickness;
				float fade = 1.0 - smoothstep(reach - 0.28, reach, depth);
				float attachment = input.shape.y * smoothstep(0.20, 0.55, input.shape.x);
				float alpha = attachment * coverage * fade * lerp(0.53, 0.86, thickness);

				// Stretch the pond's fine ripples down the sheet to tilt the glint on each fold.
				float2 rippleUV = float2(pattern.alongLip + 0.035 * pattern.folds, pattern.travel);
				float2 rippleSlope = WindBandSlope(rippleUV, float2(20.0, 6.0)) * _SurfaceDetailStrength;
				float2 across = CurtainLipGradient - outward * dot(CurtainLipGradient, outward);
				float2 normalXZ = outward - across * (0.35 * swell.y + 0.10 * (pattern.folds - 0.5) + rippleSlope.x);
				half3 normal = normalize(float3(normalXZ.x, 0.25 * swell.z + rippleSlope.y, normalXZ.y));
				half3 view = normalize(input.viewWS);
				half fresnel = pow(1.0h - saturate(dot(normal, view)), 3.0h);
				half3 halfVector = SafeNormalize(view + light.direction);
				half flank = dot(normal - float3(outward.x, 0.0, outward.y), halfVector);
				half litFlank = smoothstep(0.035h, 0.34h, flank);
				half sheen = litFlank * (0.35h + 0.65h * pattern.broadSweep);
				half3 tint = lerp(_SectionColor.rgb * 0.70, _FallingColor.rgb, 0.25 + 0.40 * swell.x);
				half3 color = lerp(tint, _SkyHorizonColor.rgb, 0.04h + 0.18h * fresnel);
				float streak = pattern.filaments * pattern.filaments * (0.42 + 0.58 * swell.x);
				streak *= lerp(0.55h, 1.0h, litFlank);
				color += light.color * (sheen * 0.18h + streak * half3(0.15, 0.31, 0.36));
				return half4(color, alpha);
			}

			half3 ReflectedCrown(Varyings input, float2 outward, float2 swellTilt, half3 lightColor) {
				half3 crown = WaterfallCrown(_SectionColor.rgb, lightColor);
				// Unfold the curved shoulder onto the pond plane to continue its ripple and mirror coordinates.
				float2 unfolded = input.flow.xy + outward * input.flow.z;
				float2 wind = SafeDirection(_WaveDirection.xy);
				float2 tangent = float2(-wind.y, wind.x);
				float2 alongWind = WindCoordinates(unfolded, wind, tangent);
				float2 band = PrimaryWindBand(alongWind, _Time.y * _MicroRippleSpeed);
				float2 windTilt = CrownWindTilt(WindSlopeToWorld(band, wind, tangent, _SurfaceDetailStrength));
				float shoulder = 1.0 - smoothstep(0.06, 0.42, input.flow.z);
				[branch] if (shoulder > 0) {
					float2 tilt = windTilt + swellTilt + outward * (0.16 * smoothstep(0.0, 0.20, input.flow.z));
					float3 normal = normalize(float3(tilt.x, 1.0, tilt.y));
					float3 pondPosition = float3(unfolded.x, input.shape.z, unfolded.y);
					float3 view = GetWorldSpaceNormalizeViewDir(pondPosition);
					float mirror = 1.0 - smoothstep(0.025, 0.24, input.flow.z);
					half3 reflectionColor;
					float validReflection;
					half3 reflected = WaterReflectionColor(crown, pondPosition, view, normal,
						GetNormalizedScreenSpaceUV(input.positionCS), 1.0, mirror,
						reflectionColor, validReflection);
					crown = lerp(crown, reflected, shoulder);
				}
				return crown;
			}

			half3 AttachedWaterfall(Varyings input, CurtainPattern pattern, float2 outward, Light light) {
				float drop = input.shape.x;
				WaterfallLayers flow = WaterfallFlow(input.flow.xy, input.flow.z, input.flow.w, _Time.y);
				float2 swellTilt = WaterfallSwellTilt(flow, outward);
				half3 crown = ReflectedCrown(input, outward, swellTilt, light.color);
				float turning = smoothstep(0.01, 0.18, drop);
				half facing = saturate(dot(normalize(input.normalWS), light.direction));
				float aeration = smoothstep(0.04, 0.77, drop);
				half3 sheet = lerp(_SectionColor.rgb * 0.76, _FallingColor.rgb, 0.25 + 0.72 * aeration);
				sheet *= lerp(0.91, 1.0, facing) * lerp(0.79, 1.18, pattern.folds);
				sheet *= 1.0 + 0.64 * dot(swellTilt, light.direction.xz);
				sheet += (0.53 + 0.47 * aeration) * (
					pattern.filaments * half3(0.075, 0.165, 0.19)
					+ flow.ribbon * half3(0.015, 0.052, 0.060)
					+ flow.filament * half3(0.063, 0.125, 0.14));
				float film = (0.51 + 0.14 * pattern.folds + 0.10 * pattern.filaments)
					* (1.0 - smoothstep(0.39 + pattern.lipPhase * 0.13, 0.87 + pattern.lipPhase * 0.09, drop));
				float taper = smoothstep(0.48, 0.96, drop);
				float wisps = smoothstep(0.26 + 0.27 * taper, 0.93, pattern.fineRipple)
					* (0.24 + 0.76 * pattern.folds) * (0.48 + 0.52 * flow.ribbon);
				float tips = 0.32 * wisps * (1.0 - smoothstep(0.63, 1.0, drop));
				float attachment = lerp(1.0, input.shape.y, smoothstep(0.0, 0.35, drop));
				half3 underwater = lerp(crown, SubmergedColor(), smoothstep(0.02, 0.55, drop));
				half3 color = lerp(underwater, sheet, turning * attachment * saturate(film + tips));
				color += WaterfallHighlights(flow, input.flow.z) * attachment;
				return color;
			}

			half4 frag(Varyings input) : SV_Target {
				clip(0.5 - _WaterPlanarReflectionRendering);
				#if defined(_WATERFALL_REAR)
					return RearCurtain(input);
				#else
				CurtainPattern pattern = SampleCurtainPattern(input.flow.xy, input.flow.z);
				float bodyAlpha = FoundationOpacity(input.foundation);
				float2 outward = WaterfallDirection(input.exits.xy, input.exits.zw, input.flow.w);
				Light light = GetMainLight();
				half4 curtain = 0;
				[branch] if (input.shape.x > 0.20) {
					curtain = FallingCurtain(input, pattern, outward, light);
					if (bodyAlpha == 0.0) return curtain;
				}
				half3 color = AttachedWaterfall(input, pattern, outward, light);
				// The submerged face follows the brick fade. The free-falling water shows through below it.
				return WaterOver(color, bodyAlpha, curtain.rgb, curtain.a);
				#endif
			}
			ENDHLSL
		}
	}
}
