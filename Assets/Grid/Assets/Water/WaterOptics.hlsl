#ifndef UNYIELDING_WATER_OPTICS_INCLUDED
#define UNYIELDING_WATER_OPTICS_INCLUDED

TEXTURE2D_X(_WaterFoundationColorTexture);
SAMPLER(sampler_WaterFoundationColorTexture);
TEXTURE2D_X_FLOAT(_WaterFoundationDepthTexture);
TEXTURE2D(_BedTexture);
SAMPLER(sampler_BedTexture);

half3 EvaluateDepthPalette(float depth) {
	half3 shallows = lerp(_ShallowColor.rgb, _MidColor.rgb, smoothstep(0, 0.55, depth));
	return lerp(shallows, _BaseColor.rgb, smoothstep(0.22, 1.0, depth));
}

struct ShoreShelf {
	float bankPatch;
	float width;
	float depth;
};

ShoreShelf SampleShoreShelf(float2 waterPosition, float landDistance) {
	ShoreShelf shelf;
	shelf.bankPatch = smoothstep(0.22, 0.75,
		0.7 * ValueNoise(waterPosition * 1.16 + 37.1) + 0.3 * ValueNoise(waterPosition * 3.45));
	shelf.width = _ShoreShelfWidth * lerp(0.56, 1.28, shelf.bankPatch);
	float shallows = (1.0 - smoothstep(0, shelf.width, landDistance)) * lerp(0.48, 1.0, shelf.bankPatch);
	shelf.depth = 1.0 - shallows;
	return shelf;
}

half3 SampleShallowBed(float2 position, float2 positionDx, float2 positionDy,
	float landDistance, float cornerSpace, float clearPocket) {
	// The authored dirt image has a black atlas gutter. Mirror only its interior.
	float2 mirror = frac(position * 0.095 + 0.32) * 2.0 - 1.0;
	float2 uv = lerp(0.025, 0.975, abs(mirror));
	float2 uvScale = sign(mirror) * (0.95 * 2.0 * 0.095);
	float2 uvDx = positionDx * uvScale;
	float2 uvDy = positionDy * uvScale;
	float2 pixel = (abs(uvDx) + abs(uvDy)) * 0.34;
	half3 earth = (SAMPLE_TEXTURE2D_GRAD(_BedTexture, sampler_BedTexture, uv - pixel, uvDx, uvDy).rgb
		+ SAMPLE_TEXTURE2D_GRAD(_BedTexture, sampler_BedTexture, uv + pixel, uvDx, uvDy).rgb) * 0.5;
	float2 bedWarp = float2(ValueNoise(position * 1.7), ValueNoise(position * 2.1 + 61.8));
	float footprint = length(abs(positionDx) + abs(positionDy));
	const float gravelScale = 9.2;
	float2 gravel = position * gravelScale + bedWarp;
	float2 cell = floor(gravel);
	float2 seed = Hash2(cell);
	float2 delta = frac(gravel) - (0.23 + seed * 0.54);
	float2 axis = SafeDirection(seed - 0.5);
	float2 along = float2(dot(delta, axis), dot(delta, float2(-axis.y, axis.x)));
	float radius = 0.075 + seed.x * 0.10;
	float pebbleDistance = length(along * float2(0.85, 1.38)) - radius;
	float aa = max(0.5 * gravelScale * footprint, 0.015);
	float stones = (1.0 - smoothstep(-aa, aa, pebbleDistance))
		* smoothstep(0.30, 0.66, seed.y) * saturate(radius / aa);
	float stoneLight = lerp(0.79, 1.13, smoothstep(-0.10, 0.10, along.y));
	half earthLuma = dot(earth, half3(0.24, 0.66, 0.10));
	half3 gravelColor = lerp(earth, earthLuma * half3(0.95, 1.03, 1.08), 0.74);
	half3 pebble = earthLuma * half3(1.06, 1.10, 1.12) + half3(0.018, 0.022, 0.026);
	half3 bed = lerp(gravelColor, pebble * stoneLight, stones);

	// A few larger, angular cobbles give the mats surfaces they can
	// partially cover. The exposed portion keeps the stone's own shading.
	const float cobbleScale = 2.95;
	float2 cobbleGrid = position * cobbleScale + bedWarp * 0.35 + 17.3;
	float2 cobbleCell = floor(cobbleGrid);
	float2 rockSeed = Hash2(cobbleCell + 3.8);
	float2 rockCenter = frac(cobbleGrid) - (0.33 + 0.34 * rockSeed);
	float2 rockAxis = SafeDirection(Hash2(cobbleCell + 19.2) - 0.5);
	float2 rock = float2(dot(rockCenter, rockAxis), dot(rockCenter, float2(-rockAxis.y, rockAxis.x)));
	float stoneShape = max(length(rock * float2(0.82, 1.29)), abs(rock.x + rock.y) * 0.89);
	float rockRadius = 0.085 + 0.075 * rockSeed.x;
	float rockAA = max(0.015, footprint * cobbleScale);
	float cobble = (1.0 - smoothstep(rockRadius - rockAA, rockRadius + rockAA, stoneShape))
		* smoothstep(0.54, 0.82, rockSeed.y) * saturate(rockRadius / rockAA);
	float litStone = smoothstep(-0.13, 0.075, dot(rockCenter, float2(-0.45, 0.88)));
	half3 stone = pebble * lerp(0.82, 1.19, litStone)
		+ half3(0.055, 0.052, 0.045) * (litStone * clearPocket);
	bed = lerp(bed, stone, cobble);

	// Broad anchored colonies leave stretches of bare gravel. A second,
	// shorter contour makes lobes and gaps inside each colony. Growth
	// favors the upper side of cobbles and crosses onto nearby gravel.
	float2 growth = 2.05 * float2(0.86 * position.x + 0.51 * position.y,
		-0.51 * position.x + 0.86 * position.y);
	float colony = ValueNoise(growth * float2(1.27, 1.81) + bedWarp * 0.80 + 12.6);
	float lobes = ValueNoise(growth * float2(5.2, 3.6) + bedWarp * 1.36 + 6.1);
	float fronds = ValueNoise(growth * float2(8.9, 13.4) + lobes * 1.50);
	float pores = ValueNoise(growth * float2(7.1, 6.4) + bedWarp * 0.87 + 45.1);
	float growthField = 0.43 * colony + 0.34 * lobes + 0.23 * fronds
		+ cobble * (0.15 * litStone - 0.043) + 0.022 * stones;
	float edgeAA = clamp(footprint * 2.0, 0.016, 0.10);
	float mat = smoothstep(0.615 - edgeAA, 0.615 + edgeAA, growthField)
		* smoothstep(0.28, 0.53, pores);
	float toe = lerp(-0.04, 0.11, lobes);
	mat *= smoothstep(toe - 0.04, toe + 0.08, landDistance) * cornerSpace;
	float raisedLobes = smoothstep(0.26, 0.74, 0.57 * lobes + 0.43 * fronds);
	float bedGrain = saturate(earthLuma * 8.0);
	half3 algae = _AlgaeColor.rgb * lerp(0.63, 1.18, raisedLobes)
		* lerp(0.76, 1.21, bedGrain) * lerp(1.0, 0.69 + 0.46 * litStone, cobble);
	float matOpacity = lerp(0.32, 0.60, pores) * lerp(1.0, 0.80, cobble);
	bed = lerp(bed, algae, mat * matOpacity);
	// A little moving light on the submerged shelf makes the bottom
	// visible through the ripples. Its texture stays planted in the bed.
	float2 focusPhase = float2(dot(position, float2(21, -9)), dot(position, float2(12, 22)))
		+ bedWarp * 3.1 + _Time.y * _CausticSpeed * float2(-2.8, 1.9);
	float2 focus = cos(focusPhase);
	float dapple = smoothstep(0.46, 0.93, 0.61 * focus.x + 0.39 * focus.y)
		* (1.0 - smoothstep(0.035, 0.12, footprint));
	return bed + _CausticColor.rgb * (_CausticStrength * dapple) * (0.025 + bed * 0.55);
}

half3 CompositeShallowBed(half3 color, Varyings IN, ShoreShelf shelf, float landDistance, float openDistance,
	float3 viewDirectionWS, float3 surfaceNormalWS) {
	float clearPocket = smoothstep(0.64, 0.98, shelf.bankPatch);
	float bedWidth = shelf.width * (1.0 + 0.34 * clearPocket);
	float bedVisibility = (1.0 - smoothstep(0.04, bedWidth, landDistance))
		* lerp(0.24, 0.54, shelf.bankPatch) * smoothstep(0.035, 0.30, openDistance);
	float3 bottomRay = refract(-viewDirectionWS, surfaceNormalWS, 0.75);
	float2 bedPosition = IN.waterPosition + bottomRay.xz / max(-bottomRay.y, 0.35)
		* lerp(0.05, 0.30, shelf.depth);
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
		half3 bed = SampleShallowBed(bedPosition, bedDx, bedDy, landDistance, cornerSpace, clearPocket);
		half sediment = smoothstep(0.012h, 0.15h, dot(bed, half3(0.24, 0.66, 0.10)));
		half3 submergedBed = bed * half3(0.84, 0.94, 0.86) + _ShallowColor.rgb * lerp(0.31h, 0.60h, sediment);
		color = lerp(color, submergedBed, bedVisibility);
	}
	return color;
}

float CausticPattern(float2 position) {
	float2 cell = floor(position);
	float2 offset = frac(position);
	float nearestDistance = 8;
	float secondDistance = 8;

	[unroll]
	for (int y = -1; y <= 1; y++) {
		[unroll]
		for (int x = -1; x <= 1; x++) {
			float2 neighbor = float2(x, y);
			float2 cellPoint = Hash2(cell + neighbor);
			cellPoint = 0.5 + 0.38 * sin(
				_Time.y * _CausticSpeed + TWO_PI * cellPoint);
			float pointDistance = length(neighbor + cellPoint - offset);

			if (pointDistance < nearestDistance) {
				secondDistance = nearestDistance;
				nearestDistance = pointDistance;
			} else if (pointDistance < secondDistance) {
				secondDistance = pointDistance;
			}
		}
	}

	float edgeDistance = secondDistance - nearestDistance;
	return 1.0 - smoothstep(
		_CausticWidth,
		_CausticWidth * 2.2,
		edgeDistance);
}

float SceneEyeDepth(float rawDepth) {
	if (unity_OrthoParams.w > 0.5) {
		return LinearDepthToEyeDepth(rawDepth);
	}

	return LinearEyeDepth(rawDepth, _ZBufferParams);
}

half4 SampleWaterFoundationColor(float2 uv) {
	uv = UnityStereoTransformScreenSpaceTex(uv);
	return SAMPLE_TEXTURE2D_X(
		_WaterFoundationColorTexture,
		sampler_WaterFoundationColorTexture,
		uv);
}

float SampleWaterFoundationDepth(float2 uv) {
	uv = UnityStereoTransformScreenSpaceTex(uv);
	return SAMPLE_TEXTURE2D_X_LOD(
		_WaterFoundationDepthTexture,
		sampler_PointClamp,
		uv, 0).r;
}

float SampleWaterThickness(float2 screenUV, float surfaceEyeDepth, out float foundationCoverage) {
	half4 foundation = SampleWaterFoundationColor(screenUV);
	foundationCoverage = pow(saturate(foundation.a), 0.65);
	float foundationEyeDepth = SceneEyeDepth(SampleWaterFoundationDepth(screenUV));
	float capturedThickness = max(foundationEyeDepth - surfaceEyeDepth, 0);
	return lerp(_DeepDepth, capturedThickness, foundationCoverage);
}

float2 RefractedSceneUV(float2 screenUV, float3 surfaceNormalWS, float surfaceEyeDepth,
	float waterThickness, out float opaqueEyeDepth) {
	// Only the deviation from a flat surface bends the copied scene.
	// A flat bank viewed at 45 degrees must not sample a row of dark ground.
	float3 refractingNormalVS = TransformWorldToViewDir(surfaceNormalWS - float3(0, 1, 0), false);
	float refractionDepth = saturate(waterThickness / max(_RefractionDepth, 0.001));
	float2 refractedUV = screenUV + refractingNormalVS.xy * _RefractionStrength * refractionDepth;
	opaqueEyeDepth = SceneEyeDepth(SampleSceneDepth(refractedUV));
	if (opaqueEyeDepth < surfaceEyeDepth + 0.01) {
		refractedUV = screenUV;
		opaqueEyeDepth = SceneEyeDepth(SampleSceneDepth(screenUV));
	}
	return refractedUV;
}

// The captured brick material has already blended each wall over transparent black.
half3 CompositeFoundation(half3 color, float2 refractedUV, float surfaceEyeDepth, float opaqueEyeDepth) {
	half4 wall = SampleWaterFoundationColor(refractedUV);
	[branch] if (wall.a <= 0 || _FoundationVisibility <= 0) return color;

	float wallRawDepth = SampleWaterFoundationDepth(refractedUV);
	float wallEyeDepth = SceneEyeDepth(wallRawDepth);
	float wallDepth = wallEyeDepth - surfaceEyeDepth;
	if (wallDepth < 0 || wallEyeDepth > opaqueEyeDepth + 0.001) return color;

	float causticAmount = _CausticStrength * (1.0 - smoothstep(
		_CausticDepth * 0.35, _CausticDepth, wallDepth));
	[branch] if (causticAmount > 0) {
		#if !UNITY_REVERSED_Z
			wallRawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, wallRawDepth);
		#endif
		float3 hit = ComputeWorldSpacePosition(refractedUV, wallRawDepth, UNITY_MATRIX_I_VP);
		// The captured faces are upright. World height is the vertical texture
		// coordinate, and one continuous horizontal phase runs across both face directions.
		float3 alongBank = TransformObjectToWorldDir(float3(1, 0, 0))
			- 0.86 * TransformObjectToWorldDir(float3(0, 0, 1));
		float2 onWall = float2(dot(hit, alongBank), hit.y) * _CausticScale;
		float caustic = CausticPattern(onWall);
		float breakup = ValueNoise(onWall * 0.43
			+ float2(_Time.y * 0.04, -_Time.y * 0.03));
		caustic *= smoothstep(0.36, 0.68, breakup);
		wall.rgb *= 1.0 + _CausticColor.rgb * (causticAmount * caustic);
	}
	float transmission = _FoundationVisibility * exp2(-wallDepth / max(_DeepDepth, 0.001));
	return color * (1.0 - wall.a * transmission) + wall.rgb * transmission;
}

float SunGlintMask(float3 surfaceNormalWS, float3 normalWS, float3 lightDirectionWS,
	float3 viewDirectionWS, float glintResponse) {
	float3 halfDirectionWS = SafeNormalize(
		lightDirectionWS + viewDirectionWS);
	float normalHalf = saturate(dot(surfaceNormalWS, halfDirectionWS));
	float flatNormalHalf = saturate(halfDirectionWS.y);
	float lightFacingSlope = normalHalf - flatNormalHalf;
	float specularFacing = smoothstep(
		_SunGlintThreshold,
		_SunGlintThreshold + max(_SunGlintSoftness, 0.005),
		lightFacingSlope);
	// Only facets tilted into the reflected sunlight catch it. The moving
	// rough patch controls how many flashes are visible across the pond.
	float microFacing = dot(surfaceNormalWS.xz - normalWS.xz, halfDirectionWS.xz);
	float microAA = max(fwidth(microFacing) * 0.5, 0.001);
	float sunFacet = smoothstep(0.008 - microAA, 0.069 + microAA, microFacing);
	return specularFacing * sunFacet * glintResponse;
}

#endif
