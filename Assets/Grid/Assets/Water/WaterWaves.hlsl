#ifndef UNYIELDING_WATER_WAVES_INCLUDED
#define UNYIELDING_WATER_WAVES_INCLUDED
#include "WaterWind.hlsl"

TEXTURE2D(_SpecularPattern);
SAMPLER(sampler_SpecularPattern);

struct WaterSurface {
	float3 displacement;
	float3 tangentX;
	float3 tangentZ;
};

struct SurfaceDetails {
	float2 slope;
	float2 primarySlopeWS;
	float tone;
	float glintResponse;
};

// Return height and analytic slope of a continuous random ripple field.
float3 RippleField(float2 uv) {
	float2 cell = floor(uv);
	float2 f = frac(uv);
	float2 blend = f * f * (3.0 - 2.0 * f);
	float2 derivative = 6.0 * f * (1.0 - f);
	float a = Hash(cell);
	float b = Hash(cell + float2(1, 0));
	float c = Hash(cell + float2(0, 1));
	float d = Hash(cell + 1);
	float mixed = a - b - c + d;
	return float3(a + (b - a) * blend.x + (c - a) * blend.y + mixed * blend.x * blend.y,
		derivative * (float2(b - a, c - a) + mixed * blend.yx));
}

struct WavePacket {
	float height;
	float lateral;
	float2 heightSlope;
	float2 lateralSlope;
};

WavePacket SampleWavePacket(float2 position, float2 direction, float wavelength, float travel, float phaseOffset) {
	// A breeze raises short patches of water. The wave fronts bend and die
	// away together as the patch drifts more slowly than the ripples.
	float inverseLength = rcp(max(wavelength, 0.001));
	float patchFrequency = 0.95 * inverseLength;
	float2 patchUV = (position - direction * (travel * 0.38)) * patchFrequency;
	float3 envelope = RippleField(patchUV + phaseOffset * float2(7.1, 3.6));
	float2 envelopeSlope = envelope.yz * patchFrequency;
	float strength = lerp(0.10, 1.0, envelope.x);
	float phase = TWO_PI * inverseLength * (dot(direction, position) - travel)
		+ phaseOffset + (envelope.x - 0.5) * 1.5;
	float2 phaseSlope = direction * (TWO_PI * inverseLength) + 1.5 * envelopeSlope;
	float sine, cosine;
	sincos(phase, sine, cosine);
	WavePacket wave;
	wave.height = strength * sine;
	wave.lateral = strength * cosine;
	wave.heightSlope = 0.90 * envelopeSlope * sine + wave.lateral * phaseSlope;
	wave.lateralSlope = 0.90 * envelopeSlope * cosine - wave.height * phaseSlope;
	return wave;
}

void AddGerstnerWave(
	inout WaterSurface surface,
	float2 position,
	float2 direction,
	float wavelength,
	float speed,
	float amplitude,
	float steepness,
	float phaseOffset) {
	if (amplitude <= 0 || dot(direction, direction) < 0.0001) return;
	direction = SafeDirection(direction);
	WavePacket wave = SampleWavePacket(position, direction, wavelength, speed * _Time.y, phaseOffset);
	float lateral = amplitude * steepness * wave.lateral;
	float2 horizontalSlope = amplitude * steepness * wave.lateralSlope;
	float2 heightSlope = amplitude * wave.heightSlope;

	surface.displacement += float3(direction.x * lateral, amplitude * wave.height, direction.y * lateral);
	surface.tangentX += float3(direction.x * horizontalSlope.x, heightSlope.x, direction.y * horizontalSlope.x);
	surface.tangentZ += float3(direction.x * horizontalSlope.y, heightSlope.y, direction.y * horizontalSlope.y);
}

void EvaluateWaterSurface(float2 position, out float3 displacement, out float3 normalWS) {
	WaterSurface surface;
	surface.displacement = 0;
	surface.tangentX = float3(1, 0, 0);
	surface.tangentZ = float3(0, 0, 1);
	AddGerstnerWave(
		surface,
		position,
		_WaveDirection.xy,
		_WaveLength,
		_WaveSpeed,
		_WaveHeight,
		_WaveSteepness,
		0);
	AddGerstnerWave(
		surface,
		position,
		_CrossWaveDirection.xy,
		_CrossWaveLength,
		_CrossWaveSpeed,
		_CrossWaveHeight,
		_CrossWaveSteepness,
		1.7);
	displacement = surface.displacement;
	normalWS = normalize(cross(surface.tangentZ, surface.tangentX));
}

// The gradients turn at different rates, so the gust changes shape even in
// a frame following the prevailing wind.
float GustCorner(int2 site, float2 offset, float evolution) {
	float2 seed = WindSeed(site);
	float spin = seed.y - 0.5;
	float rate = (spin < 0.0 ? -1.0 : 1.0) * (0.30 + 2.52 * abs(spin));
	float sine, cosine;
	sincos(TWO_PI * frac(seed.x + evolution * rate), sine, cosine);
	return dot(float2(cosine, sine), offset);
}

float GustField(float2 uv, float evolution) {
	int2 cell = (int2)floor(uv);
	float2 f = frac(uv);
	float2 blend = f * f * (3.0 - 2.0 * f);
	float lower = lerp(GustCorner(cell, f, evolution),
		GustCorner(cell + int2(1, 0), f - float2(1, 0), evolution), blend.x);
	float upper = lerp(GustCorner(cell + int2(0, 1), f - float2(0, 1), evolution),
		GustCorner(cell + int2(1, 1), f - 1.0, evolution), blend.x);
	return lerp(lower, upper, blend.y);
}

float2 PondGust(float2 along) {
	float speed = _SurfaceVariationSpeed;
	float2 uv = (along - float2(_Time.y * speed, 0)) * _SurfaceVariationScale;
	// Patch size affects spacing. Even a slow drift lets the breeze regroup in seconds.
	float evolution = _Time.y * (0.22 * speed / (0.014 + abs(speed)));
	float broad = GustField(float2(0.86 * uv.x + 0.25 * uv.y, 1.19 * uv.y - 0.15 * uv.x), evolution);
	float2 fineUV = float2(1.63 * uv.x - 0.72 * uv.y, 0.58 * uv.x + 2.44 * uv.y);
	float fine = GustField(fineUV + float2(12.7, -9.5) + broad * float2(0.30, -0.38), evolution * 1.31);
	// Long fronts follow the broad pressure field. Ripples pick up smaller eddies at its margins.
	float fronts = smoothstep(-0.08, 0.43, lerp(broad, fine, 0.23));
	float ripples = smoothstep(-0.13, 0.48, lerp(broad, fine, 0.50));
	return float2(fronts, ripples);
}

float WindExposure(float landDistance) {
	// The nearest bank, including a diagonal corner, is shared across
	// tile joins throughout this sub-tile shelter distance.
	return smoothstep(0.12, 1.65, landDistance);
}

SurfaceDetails EvaluateSurfaceDetails(float2 position, float landDistance) {
	float2 wind = SafeDirection(_WaveDirection.xy);
	float2 tangent = float2(-wind.y, wind.x);
	float2 along = WindCoordinates(position, wind, tangent);
	float exposure = WindExposure(landDistance);
	float2 gust = PondGust(along) * lerp(0.38, 1.0, exposure);

	// Short wind ripples travel through a broader moving patch of rough water.
	// Both bands advect bodily downwind, even where their crests are oblique.
	float travel = _Time.y * _MicroRippleSpeed;
	float2 primary = PrimaryWindBand(along, travel);
	const float2 fineDirection = float2(0.978148, 0.207912);
	float2 fineTangent = float2(-fineDirection.y, fineDirection.x);
	float2 finePosition = along - float2(2.1 * travel, 0);
	float2 fine = WindBandSlope(WindCoordinates(finePosition, fineDirection, fineTangent)
		+ float2(4.7, 13.2), float2(22.0, 10.5));

	// Two nearby wavelengths give a gust a few broad, sloping faces.
	// Their small difference in bearing breaks each front into groups.
	const float2 firstFront = float2(4.8, -0.66);
	const float2 secondFront = float2(6.35, 0.92);
	float2 phase = float2(dot(along, firstFront) - firstFront.x * 1.93 * travel,
		dot(along, secondFront) - secondFront.x * 1.72 * travel + 0.38);
	float2 frontFilter = 1.0 - smoothstep(0.22, 0.48, fwidth(phase));
	float2 fronts = cos(TWO_PI * phase) * frontFilter;
	float2 capillary = 0.62 * primary + 0.24 * (fine.x * fineDirection + fine.y * fineTangent);
	float2 frontSlope = 0.40 * fronts.x * (firstFront / firstFront.x)
		+ 0.26 * fronts.y * (secondFront / secondFront.x);
	float2 slope = capillary * (lerp(0.16, 0.32, exposure) + 0.83 * gust.y) + frontSlope * gust.x;

	float2 flow = along - float2(1.65 * travel + _SpecularPatternSpeed * _Time.y, 0);
	float2 roughnessUV = abs(frac(flow * _SpecularPatternScale * 0.5) * 2.0 - 1.0);
	float roughness = SAMPLE_TEXTURE2D(_SpecularPattern, sampler_SpecularPattern, roughnessUV).r;
	SurfaceDetails details;
	details.slope = WindSlopeToWorld(slope, wind, tangent, _SurfaceDetailStrength);
	details.primarySlopeWS = WindSlopeToWorld(primary, wind, tangent, _SurfaceDetailStrength);
	details.glintResponse = lerp(0.18, 0.57, smoothstep(_SpecularSparkleThreshold - 0.16,
		_SpecularSparkleThreshold + 0.16, roughness)) * gust.y;
	details.tone = 0.65 * gust.x;
	return details;
}

#endif
