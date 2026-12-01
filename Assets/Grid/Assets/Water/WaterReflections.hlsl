#ifndef UNYIELDING_WATER_REFLECTIONS_INCLUDED
#define UNYIELDING_WATER_REFLECTIONS_INCLUDED

TEXTURE2D_X(_WaterPlanarReflectionTexture);
float4 _WaterPlanarReflectionTexture_TexelSize;
float4x4 _WaterPlanarReflectionVP;
float _WaterPlanarReflectionAvailable;
float _WaterPlanarReflectionRendering;

half4 SamplePlanarReflection(
	float3 positionWS,
	float3 flatRay,
	float3 rippleRay,
	out float validReflection) {
	// Compare the points the two reflected rays reach at the same height.
	// This keeps a level facet registered to the actual mirrored image.
	float2 rayOffset = rippleRay.xz / max(rippleRay.y, 0.36)
		- flatRay.xz / max(flatRay.y, 0.36);
	float3 samplePositionWS = positionWS;
	samplePositionWS.xz += rayOffset * _ReflectionDistortion;
	float4 reflectionPositionHCS = mul(
		_WaterPlanarReflectionVP,
		float4(samplePositionWS, 1));
#if UNITY_UV_STARTS_AT_TOP
	reflectionPositionHCS.y = -reflectionPositionHCS.y;
#endif
	float2 reflectionUV = reflectionPositionHCS.xy
		/ max(abs(reflectionPositionHCS.w), 0.001);
	reflectionUV = reflectionUV * 0.5 + 0.5;
	float2 edgeTexels = min(reflectionUV, 1.0 - reflectionUV) * _WaterPlanarReflectionTexture_TexelSize.zw;
	validReflection = step(0.0001, reflectionPositionHCS.w) * saturate(min(edgeTexels.x, edgeTexels.y) - 0.5);
	return SAMPLE_TEXTURE2D_X(
		_WaterPlanarReflectionTexture,
		sampler_LinearClamp,
		reflectionUV);
}

half3 WaterReflectionColor(half3 color, float3 positionWS, float3 viewDirectionWS, float3 surfaceNormalWS,
	float2 screenUV, float depth01, float planarWeight, out half3 reflectionColor,
	out float validReflection) {
	float fresnel = pow(1.0 - saturate(dot(surfaceNormalWS, viewDirectionWS)), _ReflectionFresnelPower);
	float3 flatRay = reflect(-viewDirectionWS, float3(0, 1, 0));
	float3 reflectedViewWS = reflect(-viewDirectionWS, surfaceNormalWS);
	float skyElevation = smoothstep(0.40, 0.90, reflectedViewWS.y);
	half3 skyTint = lerp(_SkyHorizonColor.rgb, _SkyZenithColor.rgb, skyElevation);
	half3 sceneSky = GlossyEnvironmentReflection(reflectedViewWS, positionWS, 0.22h, 1.0h, screenUV);
	half3 skyReflection = lerp(skyTint, min(sceneSky, 1.5h), 0.35h);
	// A tilted facet exposes a brighter slice of horizon. The opposite
	// face looks higher into the sky and transmits more of the pond color.
	float toHorizon = smoothstep(0.01, 0.19, flatRay.y - reflectedViewWS.y);
	float skyAmount = _SkyReflectionStrength * (0.20 + 0.56 * fresnel + 0.66 * toHorizon)
		* lerp(0.70, 1.0, depth01);
	color = lerp(color, skyReflection, saturate(skyAmount));

	half4 planarSample = SamplePlanarReflection(positionWS, flatRay, reflectedViewWS, validReflection);
	reflectionColor = planarSample.rgb;
	float reflectionAmount = _WaterPlanarReflectionAvailable * validReflection * _ReflectionStrength
		* lerp(0.52, 1.0, fresnel) * lerp(0.76, 1.0, depth01) * planarWeight;
	// The mirror clears to transparent black. Bilinear filtering has
	// already weighted the silhouette color by its coverage at the edge.
	return color * (1.0 - reflectionAmount * planarSample.a)
		+ reflectionColor * _ReflectionTint.rgb * reflectionAmount;
}

#endif
