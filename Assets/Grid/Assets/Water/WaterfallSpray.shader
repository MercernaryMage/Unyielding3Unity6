Shader "Custom/Waterfall Spray" {
	Properties {
		_SprayColor("Spray Color", Color) = (0.84, 0.94, 0.97, 1)
		_SprayStrength("Mist Opacity", Range(0, 1)) = 0.72
		_FineSprayStrength("Rolling Spray Opacity", Range(0, 1)) = 0.85
		_DropletStrength("Droplet Opacity", Range(0, 1)) = 1
		[PerRendererData] _SectionColor("Water Color", Color) = (0.08, 0.27, 0.37, 1)
		[HideInInspector] _SkyHorizonColor("Pond Horizon", Color) = (0.55, 0.72, 0.78, 1)
		[HideInInspector] _WaveDirection("Pond Wind Direction", Vector) = (1, -0.22, 0, 0)
	}

	SubShader {
		Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+31" "RenderType" = "Transparent" }
		Pass {
			Name "WaterfallSpray"
			Tags { "LightMode" = "UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			Cull Off
			ZTest LEqual
			ZWrite Off

			HLSLPROGRAM
			#pragma target 3.5
			#pragma vertex vert
			#pragma fragment frag
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "WaterfallFlow.hlsl"

			CBUFFER_START(UnityPerMaterial)
				half4 _SprayColor;
				float _SprayStrength;
				float _FineSprayStrength;
				float _DropletStrength;
				half4 _SectionColor;
				half4 _SkyHorizonColor;
				float4 _WaveDirection;
			CBUFFER_END
			float _WaterPlanarReflectionRendering;
			#include "WaterfallDroplets.hlsl"
			#include "WaterfallRollingSpray.hlsl"

			struct Attributes {
				float3 positionOS : POSITION;
				float4 spray : TEXCOORD0; // Lip local XZ, distance across the ribbon or droplet launch Y, land attachment.
				float4 side : TEXCOORD1; // Billboard corner XY, east/west face, droplet member (zero for the ribbon).
				float4 path : TEXCOORD2;
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 lipXZ : TEXCOORD0;
				float acrossLip : TEXCOORD1;
				float visibility : TEXCOORD2;
				float3 droplet : TEXCOORD3; // Billboard UV and glint.
				nointerpolation float dropletMember : TEXCOORD4;
			};

			float3 WaterfallMistPosition(float3 world, float3 lip, float2 outward, float attachment) {
				// Keep the ribbon astride the crown. Tilt it toward the view so it also spans the near curtain.
				float across = dot(world.xz - lip.xz, outward);
				float facing = dot(GetWorldSpaceNormalizeViewDir(lip).xz, outward);
				world.y = lip.y + 0.004 * attachment - across * (0.58 * facing);
				return world;
			}

			Varyings vert(Attributes input) {
				Varyings output = (Varyings)0;
				bool isRibbon = input.side.w == 0.0;
				float lipY = isRibbon ? input.positionOS.y : input.spray.z;
				float3 lip = TransformObjectToWorld(float3(input.spray.x, lipY, input.spray.y));
				float3 world = TransformObjectToWorld(input.positionOS);
				output.lipXZ = GetAbsolutePositionWS(lip).xz;
				output.acrossLip = input.spray.z;
				float2 exitX = TransformObjectToWorldDir(float3(1, 0, 0)).xz * input.path.z;
				float2 exitZ = TransformObjectToWorldDir(float3(0, 0, 1)).xz * input.path.w;
				float2 outward = input.side.z > 0.5 ? WaterfallDirection(exitX, exitZ, input.path.y)
					: WaterfallDirection(exitZ, exitX, input.path.y);
				output.visibility = input.spray.w;
				output.dropletMember = input.side.w;
				if (isRibbon) {
					world = WaterfallMistPosition(world, lip, outward, input.spray.w);
				} else {
					world = lip;
					// Old meshes can keep negative spray-card IDs through a Play Mode reload.
					output.visibility *= input.side.w > 0.0 ? _DropletStrength : 0.0;
					if (output.visibility > 0.0) {
						float opacity, glint;
						world = WaterfallDropletPosition(lip, outward, input.side.xy, input.side.w - 1.0,
							input.spray.w, opacity, glint);
						output.visibility *= opacity;
						output.droplet = float3(input.side.xy, glint);
					}
				}
				output.positionCS = TransformWorldToHClip(world);
				return output;
			}

			half4 frag(Varyings input) : SV_Target {
				if (input.visibility <= 0.0 || _WaterPlanarReflectionRendering > 0.5) discard;
				if (input.dropletMember > 0.0)
					return WaterfallDropletColor(input.droplet.xy, input.visibility * _SprayColor.a, input.droplet.z);
				float across = input.acrossLip;
				float time = _Time.y;
				// The ribbon extends 0.04 tile widths inboard and 0.085 outboard, placing the crown at 0.32.
				float beyondLip = max(across - 0.32, 0.0);
				float2 wind = SafeDirection(_WaveDirection.xy);
				float2 origin = input.lipXZ - wind * beyondLip * (0.40 + 1.05 * beyondLip);
				float phase;
				float along = CurtainAlongLip(origin, phase);
				float release = CurtainBroadSweep(along, -CurtainSpeed * (time - 0.94 * beyondLip));
				float rimOffset = abs(across - (0.32 + 0.035 * (release - 0.5)));
				float wetLip = (1.0 - smoothstep(0.015, 0.24, rimOffset)) * (0.18 + 0.22 * release);

				float breeze = FallNoise((origin - wind * (0.19 * time)) * 1.85 + float2(26.1, -6.5));
				float2 drifting = origin - wind * (0.14 * time);
				float wisp = FallNoise(float2(dot(drifting, float2(0.76, 1.11)) * 5.5 + 0.72 * breeze,
					4.1 * across - 0.70 * time + 0.22 * along));
				float puff = smoothstep(0.24, 0.80, 0.52 * release + 0.33 * breeze + 0.15 * wisp);
				// The folds feed shallow layers of vapor with a soft falloff through the air.
				float center = 0.27 + 0.07 * breeze + 0.085 * wisp + 0.05 * release;
				float vaporOffset = (across - center) / lerp(0.18, 0.28, puff);
				float vapor = smoothstep(0.02, 0.26, across) * exp2(-1.65 * vaporOffset * vaporOffset)
					* puff * (0.22 + 0.42 * wisp);

				half3 wetColor = lerp(_SectionColor.rgb, _SkyHorizonColor.rgb, 0.48h);
				wetColor = lerp(wetColor, _SprayColor.rgb, 0.12 + 0.20 * release);
				half3 vaporColor = lerp(_SkyHorizonColor.rgb, _SprayColor.rgb, 0.62 + 0.23 * wisp);
				float density = wetLip + vapor;
				half3 mistColor = lerp(wetColor, vaporColor, vapor / max(density, 0.0001));
				half4 roll = WaterfallRollingSpray(input.lipXZ, across, time);
				float rollAlpha = roll.a * _FineSprayStrength;
				float mistBehindRoll = saturate(density * _SprayStrength) * (1.0 - rollAlpha);
				float alpha = rollAlpha + mistBehindRoll;
				half3 color = lerp(mistColor, roll.rgb, rollAlpha / max(alpha, 0.0001));
				return half4(color, alpha * input.visibility * _SprayColor.a);
			}
			ENDHLSL
		}
	}
}
