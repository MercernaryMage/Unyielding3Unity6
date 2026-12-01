Shader "Unyielding/Meadow Grass"
{
	Properties
	{
		_RootColor("Root Color (Dark)", Color) = (0.18, 0.30, 0.11, 1)
		_RootColorLight("Root Color (Light)", Color) = (0.235, 0.37, 0.15, 1)
		_TipColor("Tip Color (Dark)", Color) = (0.44, 0.60, 0.235, 1)
		_TipColorLight("Tip Color (Light)", Color) = (0.50, 0.66, 0.265, 1)
		_RootAOStrength("Root Ambient Occlusion", Range(0, 1)) = 0.66
		_GridDarkening("Gridline Grass Darkening", Range(0, 1)) = 0.62
		_SpecularStrength("Specular Strength", Range(0, 0.2)) = 0.052
		_NormalRoundness("Normal Roundness", Range(0, 1)) = 0.55
		_ViewThickening("View Thickening", Range(0, 1)) = 0.42
		_WindDirection("Wind Direction (XZ)", Vector) = (1, -0.22, 0, 0)
		_WindSpeed("Wind Speed", Range(0, 3)) = 1.15
		_WindBend("Wind Bend", Range(0, 0.12)) = 0.085
	}

	SubShader
	{
		Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
		Cull Off
		ZWrite On

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

		CBUFFER_START(UnityPerMaterial)
			half4 _RootColor;
			half4 _RootColorLight;
			half4 _TipColor;
			half4 _TipColorLight;
			float4 _WindDirection;
			half _RootAOStrength;
			half _GridDarkening;
			half _SpecularStrength;
			half _NormalRoundness;
			float _ViewThickening;
			float _WindSpeed;
			float _WindBend;
		CBUFFER_END

		#define GRASS_DISTURBER_CAPACITY 16
		int _GrassDisturberCount;
		float4 _GrassDisturberPositionRadius[GRASS_DISTURBER_CAPACITY];
		float4 _GrassDisturberTrailStrength[GRASS_DISTURBER_CAPACITY];

		struct GrassVertex
		{
			float3 positionOS : POSITION;
			float3 normalOS : NORMAL;
			float4 rootAndHeightOS : TEXCOORD0;
			float4 acrossWidthAndSideOS : TEXCOORD1;
			float2 patchField : TEXCOORD2;
			half4 colorAndExposure : COLOR; // Root tint, tip tint, root exposure, grid exposure.
		};

		float GrassNoiseCorner(float2 cell)
		{
			float3 hash = frac(cell.xyx * 0.1031);
			hash += dot(hash, hash.yzx + 33.33);
			return frac((hash.x + hash.y) * hash.z);
		}

		float GrassNoise(float2 position)
		{
			float2 cell = floor(position);
			float2 blend = frac(position);
			blend = blend * blend * (3.0 - 2.0 * blend);
			float lower = lerp(GrassNoiseCorner(cell), GrassNoiseCorner(cell + float2(1, 0)), blend.x);
			float upper = lerp(GrassNoiseCorner(cell + float2(0, 1)), GrassNoiseCorner(cell + 1), blend.x);
			return lerp(lower, upper, blend.y);
		}

		float2 GetGrassWind(float2 rootXZ, half tint, out float gust)
		{
			float2 direction = _WindDirection.xy;
			direction *= rsqrt(max(dot(direction, direction), 1e-6));
			float2 side = float2(-direction.y, direction.x);
			float2 along = float2(dot(direction, rootXZ), dot(side, rootXZ));
			float travel = _Time.y * _WindSpeed;
			gust = smoothstep(0.15, 0.85, GrassNoise((along - float2(travel, 0)) * float2(0.53, 0.35)));
			float flutter = GrassNoise((along - float2(travel * 1.4, 0)) * 1.35 + 17.3) - 0.5;
			float2 bend = direction * (0.12 + 0.78 * gust + 0.18 * flutter) + side * (0.28 * flutter);
			return bend * _WindBend * lerp(0.82, 1.16, tint);
		}

		void GetGrassContact(float3 rootWS, out float2 push, out float press)
		{
			push = 0;
			press = 0;
			UNITY_LOOP
			for (int i = 0; i < _GrassDisturberCount; i++)
			{
				float4 contact = _GrassDisturberPositionRadius[i];
				float4 trail = _GrassDisturberTrailStrength[i];
				float2 segmentMin = min(contact.xz, trail.xz) - contact.w;
				float2 segmentMax = max(contact.xz, trail.xz) + contact.w;
				if (any(rootWS.xz < segmentMin) || any(rootWS.xz > segmentMax)) continue;

				float2 stepXZ = contact.xz - trail.xz;
				float stepSquared = dot(stepXZ, stepXZ);
				// A collapsed trail uses the live contact point and its full strength.
				float segmentFraction = stepSquared > 1e-6
					? saturate(dot(rootWS.xz - trail.xz, stepXZ) / stepSquared)
					: 1.0;
				float3 closest = lerp(trail.xyz, contact.xyz, segmentFraction);
				float2 away = rootWS.xz - closest.xz;
				float distanceSquared = dot(away, away);
				float radiusSquared = contact.w * contact.w;
				if (distanceSquared >= radiusSquared) continue;

				float falloff = 1.0 - smoothstep(0.0, radiusSquared, distanceSquared);
				float groundContact = 1.0 - smoothstep(0.5, 1.1, abs(rootWS.y - closest.y));
				float wakeStrength = lerp(trail.w, 1.0, segmentFraction);
				float strength = falloff * groundContact * wakeStrength;
				push += away * rsqrt(max(distanceSquared, 0.004)) * strength;
				press = max(press, strength);
			}
		}

		float3 BendGrass(GrassVertex input, out float gust, out float3 acrossWS)
		{
			float3 positionWS = TransformObjectToWorld(input.positionOS);
			float3 rootWS = TransformObjectToWorld(input.rootAndHeightOS.xyz);
			float height = input.rootAndHeightOS.w;
			float2 wind = GetGrassWind(rootWS.xz, input.colorAndExposure.r, gust);
			float2 push;
			float press;
			GetGrassContact(rootWS, push, press);

			float2 bend = wind * (1.0 - 0.65 * press) + 0.12 * push;
			// Mesh bounds reserve this maximum offset for wind and contact combined.
			const float maxBend = 0.12;
			bend *= maxBend * rsqrt(max(dot(bend, bend), maxBend * maxBend));
			positionWS.xz += bend * height * height;
			positionWS.y -= max(0.0, positionWS.y - rootWS.y) * (0.66 * press * height);

			float2 acrossOS = input.acrossWidthAndSideOS.xy;
			acrossWS = TransformObjectToWorldDir(float3(acrossOS.x, 0, acrossOS.y));
			// This is the horizontal lateral direction in the active camera's view plane.
			float3 viewDir = GetWorldSpaceViewDir(rootWS);
			float3 viewSide = SafeNormalize(cross(float3(0, 1, 0), viewDir));
			// Equivalent to the blade's neutral face normal dotted with the horizontal view direction.
			float signedFacing = dot(acrossWS, viewSide);
			float facing = saturate(abs(signedFacing));
			float facingSquared = facing * facing;
			float easeOut = 1.0 - facingSquared * facingSquared;
			float edgeFade = smoothstep(0.0, 0.2, facing);
			float addedWidth = input.acrossWidthAndSideOS.z * saturate(_ViewThickening) * easeOut * edgeFade;
			positionWS += viewSide * (sign(signedFacing) * addedWidth);
			return positionWS;
		}

		half3 RoundedGrassNormal(half3 normalWS, half4 acrossAndSideWS, half faceSign)
		{
			// Flip the face direction on the back while both outer edges continue to round outward.
			return normalize(normalWS * faceSign + acrossAndSideWS.xyz * (acrossAndSideWS.w * _NormalRoundness));
		}
		ENDHLSL

		Pass
		{
			Name "Meadow Grass Forward"
			Tags { "LightMode" = "UniversalForwardOnly" }

			HLSLPROGRAM
			#pragma target 3.5
			#pragma vertex GrassForwardVertex
			#pragma fragment GrassForwardFragment
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			#pragma multi_compile_fog

			struct GrassVaryings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				half3 normalWS : TEXCOORD1;
				half4 bladeShading : TEXCOORD2; // Height, root tint, tip tint, root exposure.
				half4 acrossAndSideWS : TEXCOORD3;
				half4 environment : TEXCOORD4; // Gust, fog, grid exposure, patch hue.
			};

			GrassVaryings GrassForwardVertex(GrassVertex input)
			{
				GrassVaryings output;
				float gust;
				float3 acrossWS;
				output.positionWS = BendGrass(input, gust, acrossWS);
				output.positionCS = TransformWorldToHClip(output.positionWS);
				output.normalWS = TransformObjectToWorldNormal(input.normalOS);
				output.bladeShading = half4(input.rootAndHeightOS.w, input.colorAndExposure.rgb);
				output.acrossAndSideWS = half4(acrossWS, input.acrossWidthAndSideOS.w);
				output.environment = half4(gust, ComputeFogFactor(output.positionCS.z), input.colorAndExposure.a, input.patchField.x);
				return output;
			}

			half4 GrassForwardFragment(GrassVaryings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
			{
				half height = input.bladeShading.x;
				half tone = smoothstep(0.02, 1.0, height);
				half colorTone = tone + 0.24 * tone * (1.0 - tone);
				half3 rootColor = lerp(_RootColor.rgb, _RootColorLight.rgb, input.bladeShading.y);
				half3 tipColor = lerp(_TipColor.rgb, _TipColorLight.rgb, input.bladeShading.z);
				half3 color = lerp(rootColor, tipColor, colorTone) * (1.0 + 0.09 * input.environment.x * tone);
				half patchHue = (2.0 * input.environment.w - 1.0) * smoothstep(0.08, 0.45, height);
				color *= 1.0 + patchHue * half3(0.19, 0.065, -0.16);

				half rootOcclusion = (1.0 - input.bladeShading.w) * _RootAOStrength;
				half ambientExposure = 1.0 - rootOcclusion * (1.0 - smoothstep(0.02, 0.82, height));

				half3 normal = RoundedGrassNormal(input.normalWS, input.acrossAndSideWS, IS_FRONT_VFACE(frontFace, 1.0, -1.0));
				half3 up = half3(0, 1, 0);
				Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
				half facingLight = dot(normal, mainLight.direction);
				half sideLight = abs(facingLight);
				half overheadLight = saturate(mainLight.direction.y);
				half diffuse = lerp(overheadLight, sideLight, 0.23);
				half backLight = 0.14 * sideLight * tone;
				half3 direct = mainLight.color * mainLight.distanceAttenuation * mainLight.shadowAttenuation;
				half3 ambient = (0.27 + SampleSH(up) * 0.55) * ambientExposure;

				half3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
				half3 halfDirection = SafeNormalize(mainLight.direction + viewDirection);
				half sheen = PositivePow(saturate(dot(normal, halfDirection)), 12.0);
				sheen *= _SpecularStrength * smoothstep(0.04, 0.45, facingLight) * lerp(0.18, 1.0, tone);
				half3 litColor = color * (ambient + direct * (0.72 * diffuse + backLight)) + direct * sheen;
				litColor *= 1.0 - _GridDarkening * (1.0 - input.environment.z);
				return half4(MixFog(litColor, input.environment.y), 1);
			}
			ENDHLSL
		}

		Pass
		{
			Name "Meadow Grass Depth"
			Tags { "LightMode" = "DepthOnly" }
			ColorMask R

			HLSLPROGRAM
			#pragma target 3.5
			#pragma vertex GrassDepthVertex
			#pragma fragment GrassDepthFragment

			float4 GrassDepthVertex(GrassVertex input) : SV_POSITION
			{
				float gust;
				float3 acrossWS;
				return TransformWorldToHClip(BendGrass(input, gust, acrossWS));
			}

			half GrassDepthFragment(float4 positionCS : SV_POSITION) : SV_Target
			{
				return positionCS.z;
			}
			ENDHLSL
		}

		Pass
		{
			Name "Meadow Grass Depth Normals"
			Tags { "LightMode" = "DepthNormalsOnly" }

			HLSLPROGRAM
			#pragma target 3.5
			#pragma vertex GrassDepthNormalsVertex
			#pragma fragment GrassDepthNormalsFragment
			#pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

			struct GrassNormalsVaryings
			{
				float4 positionCS : SV_POSITION;
				half3 normalWS : TEXCOORD0;
				half4 acrossAndSideWS : TEXCOORD1;
			};

			GrassNormalsVaryings GrassDepthNormalsVertex(GrassVertex input)
			{
				GrassNormalsVaryings output;
				float gust;
				float3 acrossWS;
				output.positionCS = TransformWorldToHClip(BendGrass(input, gust, acrossWS));
				output.normalWS = TransformObjectToWorldNormal(input.normalOS);
				output.acrossAndSideWS = half4(acrossWS, input.acrossWidthAndSideOS.w);
				return output;
			}

			half4 GrassDepthNormalsFragment(GrassNormalsVaryings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
			{
				float3 normal = RoundedGrassNormal(input.normalWS, input.acrossAndSideWS, IS_FRONT_VFACE(frontFace, 1.0, -1.0));
				#if defined(_GBUFFER_NORMALS_OCT)
					float2 octNormal = PackNormalOctQuadEncode(normal);
					return half4(PackFloat2To888(saturate(octNormal * 0.5 + 0.5)), 0.0);
				#else
					return half4(normal, 0.0);
				#endif
			}
			ENDHLSL
		}
	}
}
