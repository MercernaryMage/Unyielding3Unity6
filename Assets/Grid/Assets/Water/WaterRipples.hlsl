#ifndef UNYIELDING_WATER_RIPPLES_INCLUDED
#define UNYIELDING_WATER_RIPPLES_INCLUDED
#include "WaterWind.hlsl"

static const float RippleCellSize = 2.0;
static const float RippleCenterJitter = 0.84;
static const float RippleMaxLifetime = 2.28;
static const float RippleMaxSpreadSpeed = 0.58;
static const float RippleInitialRadius = 0.028;
static const float RippleInitialHalfWidth = 0.060;
static const float RippleWidening = 0.013;
static const float RippleMaxFootprint = 0.10;

float RingCrestSlope(float offset, float halfWidth) {
	float t = offset / halfWidth;
	float profile = saturate(1.0 - t * t);
	return -3.5 * t * profile * profile;
}

float2 SampleRingRippleSlope(int2 site, float2 grid, float footprint, float baseInterval) {
	const float playbackSpeed = 0.75;
	float2 siteSeed = WindSeed(site + int2(73, 191));
	float interval = baseInterval * lerp(0.82, 1.18, siteSeed.x);
	float clock = _Time.y / interval + siteSeed.y;
	int cycle = (int)floor(clock);
	int2 eventSite = site + int2(109, 137) * cycle;
	float2 eventSeed = WindSeed(eventSite);
	float age = (frac(clock) - 0.28 * eventSeed.x) * interval * playbackSpeed;
	float lifetime = lerp(1.96, RippleMaxLifetime, eventSeed.y);
	[branch] if (age <= 0.0 || age >= lifetime) return 0.0;

	float size = lerp(0.45, 1.0, WindSeed(eventSite + int2(401, 173)).x);
	float2 offset = (grid - float2(site) - (eventSeed - 0.5) * RippleCenterJitter) * RippleCellSize;
	float distance = length(offset);
	float radius = size * (RippleInitialRadius + age * lerp(0.43, RippleMaxSpreadSpeed, siteSeed.y));
	float halfWidth = max(size * (RippleInitialHalfWidth + age * RippleWidening), footprint);
	float primary = RingCrestSlope(distance - radius, halfWidth);
	float trailing = RingCrestSlope(distance - radius + 0.115 * size, halfWidth * 0.92);
	float fade = smoothstep(0.0, 0.17, age) * (1.0 - smoothstep(0.52, lifetime, age));
	float trailFade = 0.47 * smoothstep(0.19, 0.40, age);
	float2 radial = offset / max(distance, 0.05 * size);
	float strength = size * lerp(0.74, 1.0, siteSeed.x);
	return radial * (primary + trailFade * trailing) * fade * strength;
}

float2 EvaluateRingRippleSlope(float2 position) {
	float footprint = max(length(ddx(position)), length(ddy(position)));
	float resolved = 1.0 - smoothstep(0.045, RippleMaxFootprint, footprint);
	[branch] if (_DisturbanceStrength <= 0.0 || resolved <= 0.0) return 0.0;

	const float maxHalfWidth = max(RippleMaxFootprint, RippleInitialHalfWidth + RippleMaxLifetime * RippleWidening);
	const float maxExtent = RippleInitialRadius + RippleMaxLifetime * RippleMaxSpreadSpeed + maxHalfWidth;
	const float cellReach = maxExtent / RippleCellSize + RippleCenterJitter * 0.5;
	float2 grid = position / RippleCellSize - 0.5;
	int2 first = (int2)ceil(grid - cellReach);
	int2 last = (int2)floor(grid + cellReach);
	float baseInterval = max(_DisturbanceInterval, 5.5);
	float2 slope = 0.0;
	[loop] for (int y = first.y; y <= last.y; y++) {
		[loop] for (int x = first.x; x <= last.x; x++) {
			slope += SampleRingRippleSlope(int2(x, y), grid, footprint, baseInterval);
		}
	}
	return slope * (_DisturbanceStrength * resolved);
}

#endif
