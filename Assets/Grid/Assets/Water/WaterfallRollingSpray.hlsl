#ifndef UNYIELDING_WATERFALL_ROLLING_SPRAY_INCLUDED
#define UNYIELDING_WATERFALL_ROLLING_SPRAY_INCLUDED

half4 WaterfallRollingSpray(float2 lipXZ, float acrossLip, float time) {
	float phase;
	float along = CurtainAlongLip(lipXZ, phase);
	float across = acrossLip - SprayLip;
	float release = CurtainBroadSweep(along, across * 0.28 - CurtainSpeed * time);

	// Broad folds slide along the lip while their surface turns outward into the fall.
	float2 travel = float2(along - 0.22 * time, across - 0.44 * time);
	float3 fold = FallNoiseWithSlope(float2(2.3 * travel.x + 0.65 * release,
		2.6 * travel.y + 0.53 * travel.x + phase));
	float3 crease = FallNoiseWithSlope(float2(6.4 * along - 1.75 * time + 0.72 * fold.x,
		4.8 * across - 2.37 * time - 0.86 * travel.x + 0.84 * fold.x));

	// Short oblique folds peel over the outer shoulder while the core stays attached.
	float streak = FallNoise(float2(8.2 * travel.x - 5.4 * across + 0.72 * fold.x,
		1.7 * across - 0.63 * time + 0.48 * along));
	float feather = smoothstep(0.32, 0.76, 0.66 * streak + 0.34 * fold.x);
	float center = 0.015 + 0.09 * release + 0.105 * (fold.x - 0.5);
	float outer = smoothstep(0.015, 0.18, across - center);
	float width = lerp(0.16, 0.24, release) + outer * lerp(-0.06, 0.24, feather);
	float offset = (across - center) / width;
	float profile = exp2(-1.65 * offset * offset) * smoothstep(0.0, 0.13, acrossLip)
		* (1.0 - smoothstep(0.76, 1.0, acrossLip));

	// A soft highlight follows the turning face of a fold and gives way to its shaded flank.
	float tilt = 0.68 * fold.z + 0.36 * crease.z + 0.15 * fold.y;
	float light = smoothstep(-0.51, 0.78, tilt - 0.20 * offset);
	float scatter = 0.18 + 0.50 * light + 0.10 * release;
	half3 wet = lerp(_SectionColor.rgb, _SkyHorizonColor.rgb, 0.57h);
	half3 color = lerp(wet, _SprayColor.rgb, scatter);
	float opacity = profile * (0.12 + 0.13 * release + 0.18 * light)
		* lerp(1.0, 0.66 + 0.55 * feather, outer);
	return half4(color, opacity);
}

#endif
