#ifndef UNYIELDING_WATERFALL_DROPLETS_INCLUDED
#define UNYIELDING_WATERFALL_DROPLETS_INCLUDED

float3 WaterfallDropletPosition(float3 lipWS, float2 outward, float2 quadCorner, float member,
		float attachment, out float opacity, out float glint) {
	float2 lipXZ = GetAbsolutePositionWS(lipWS).xz;
	int2 anchor = (int2)round(lipXZ * 64.0);
	float2 clockSeed = WindSeed(anchor);
	float period = lerp(1.32, 1.92, clockSeed.x);
	float clock = _Time.y / period + clockSeed.y;
	int cycle = (int)floor(clock);
	float elapsed = frac(clock) * period;
	int2 packet = anchor + int2(73, 151) * cycle + int2(29, -67);
	float2 burst = WindSeed(packet);
	float delay = 0.08 + 0.32 * burst.x;
	float releaseTime = _Time.y - elapsed + delay;

	// All siblings break from the same passing fold. Each new splash fans out differently.
	float phase;
	float along = CurtainAlongLip(lipXZ, phase);
	float fold = CurtainBroadSweep(along, -CurtainSpeed * releaseTime);
	int2 bead = packet + (1 + (int)member) * int2(127, -179);
	float2 launch = WindSeed(bead);
	float2 size = WindSeed(bead + int2(53, 41));
	float2 scatter = WindSeed(bead + int2(-17, 89));
	bool leading = member < 0.5;
	float lifetime = lerp(0.44, 0.69, launch.y);
	float releaseLag = leading ? 0.04 * scatter.y : lerp(0.05, 0.16, scatter.y);
	float age = saturate((elapsed - delay - releaseLag) / lifetime);
	float active = smoothstep(0.18, 0.63, 0.74 * fold + 0.26 * burst.y);
	float sibling = leading ? 1.0 : smoothstep(0.18, 0.62, 0.64 * size.y + 0.36 * fold);
	opacity = active * sibling * smoothstep(0.0, leading ? 0.072 : 0.10, age) * (1.0 - smoothstep(0.66, 1.0, age));

	float2 tangent = float2(-outward.y, outward.x);
	float2 range = outward * lerp(0.13, 0.37, launch.x)
		+ tangent * (0.19 * (burst.y - 0.5) + 0.18 * (scatter.x - 0.5)) * attachment;
	float2 drift = SafeDirection(_WaveDirection.xy) * 0.034;
	float lift = lerp(0.11, 0.34, launch.y) * lerp(0.80, 1.0, fold);
	float gravity = 4.0 * lift + lerp(0.16, 0.30, scatter.y);
	float3 center = lipWS;
	center.xz += tangent * (0.08 * (burst.x - 0.5) * attachment) + age * (range + age * drift);
	center.y += age * (4.0 * lift - age * gravity);

	// The first drop pulls a thin thread off the lip. It gathers into a bead before descending.
	float apexAge = 2.0 * lift / gravity;
	float thread = leading ? 1.0 - smoothstep(0.38 * apexAge, apexAge, age) : 0.0;
	glint = lerp(size.y * (0.54 - 0.20 * age), 0.90 + 0.10 * size.y, thread);
	float2 velocityXZ = range + 2.0 * age * drift;
	float3 velocity = float3(velocityXZ.x, 4.0 * lift - 2.0 * age * gravity, velocityXZ.y) / lifetime;
	float2 projected = TransformWorldToViewDir(velocity, false).xy;
	float2 axis = dot(projected, projected) > 0.0001 ? normalize(projected) : float2(0.0, 1.0);
	float radius = leading ? lerp(0.025, 0.036, size.x) : lerp(0.011, 0.022, size.x);
	float halfLength = radius * (1.0 + 0.20 * smoothstep(0.28, 1.7, length(projected)))
		+ thread * lerp(0.056, 0.086, size.y);
	float2 billboard = radius * quadCorner.x * float2(axis.y, -axis.x) + halfLength * quadCorner.y * axis;
	return center + TransformViewToWorldDir(float3(billboard, 0.0));
}

half4 WaterfallDropletColor(float2 quadCorner, float opacity, float glint) {
	// A fresh thread is narrow at its trailing tip. Its leading bulb carries the brief glint.
	float thread = smoothstep(0.55, 0.90, glint);
	float width = lerp(1.0, 0.23 + 0.77 * smoothstep(-0.94, 0.38, quadCorner.y), thread);
	float2 shape = float2(quadCorner.x / width, quadCorner.y);
	float radius = length(shape);
	float aa = clamp(fwidth(radius), 0.10, 0.52);
	float coverage = 1.0 - smoothstep(0.92 - aa, 0.98, radius);
	// A blue transmitted edge and a short pale glint distinguish a wet bead above the mist.
	float highlight = 1.0 - smoothstep(0.10, 0.79, length(shape - float2(-0.20, 0.24)));
	half3 water = lerp(_SectionColor.rgb, _SkyHorizonColor.rgb, 0.54h);
	half3 color = lerp(water, _SprayColor.rgb, 0.18 + highlight * (0.51 + 0.30 * glint));
	return half4(color, opacity * coverage);
}

#endif
