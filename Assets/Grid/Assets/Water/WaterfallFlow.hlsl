#ifndef UNYIELDING_WATERFALL_FLOW_INCLUDED
#define UNYIELDING_WATERFALL_FLOW_INCLUDED
#include "WaterWind.hlsl"

float FallHash(float seed) {
	float p = frac(seed * 0.1031);
	p *= p + 33.33;
	return frac(2.0 * p * p);
}

// Value and its two derivatives in noise coordinates.
float3 FallNoiseWithSlope(float2 p) {
	float2 cell = floor(p);
	float2 t = frac(p);
	float2 f = t * t * (3.0 - 2.0 * t);
	float seed = dot(cell, float2(1.0, 113.0));
	float a = FallHash(seed), b = FallHash(seed + 1.0);
	float c = FallHash(seed + 113.0), d = FallHash(seed + 114.0);
	float2 slope = 6.0 * t * (1.0 - t) * float2(lerp(b - a, d - c, f.y), lerp(c - a, d - b, f.x));
	return float3(lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y), slope);
}

float FallNoise(float2 p) {
	return FallNoiseWithSlope(p).x;
}

// The falling curtain and airborne spray originate in the same folds at the lip.
static const float2 CurtainLipGradient = float2(1.07, -0.93);
static const float CurtainSpeed = 0.76;

float CurtainAlongLip(float2 lipXZ, out float phase) {
	phase = FallNoise(lipXZ * 1.13 + float2(3.4, -18.2));
	return dot(lipXZ, CurtainLipGradient) + phase * 0.37;
}

float CurtainBroadSweep(float alongLip, float travel) {
	return FallNoise(float2(alongLip * 2.6 + 5.3, travel * 1.8));
}

struct WaterfallLayers {
	float ribbon;
	float crest;
	float filament;
	float fineSheet;
	float2 swellSlope;
};

static const float2 WaterfallLipGradient = float2(1.46, -1.19);
static const float WaterfallCornerWidth = 0.34;

// Signed distance increases from the pond, around the lip, and down the face.
WaterfallLayers WaterfallFlow(float2 lipXZ, float downstream, float cornerDistance, float time) {
	// Compress distance down the face so a passing crest stretches and accelerates as it falls.
	float path = 2.0 * downstream / (1.0 + sqrt(1.0 + 4.0 * max(downstream, 0.0)));
	float travel = path - time * 0.52;
	float upstream = smoothstep(0.025, 0.38, -downstream);
	float drift = FallNoise(lipXZ * 0.73 + float2(7.31, -19.2));
	float alongLip = dot(lipXZ, WaterfallLipGradient) + drift * 1.12;
	WaterfallLayers flow = (WaterfallLayers)0;
	[unroll]
	for (int i = -1; i <= 1; i++) {
		float cell = floor(alongLip) + i;
		float seed = FallHash(cell + 7.4);
		float center = cell + lerp(0.10, 0.90, FallHash(cell + 32.1));
		float width = lerp(0.095, 0.41, FallHash(cell - 0.3));
		float bend = sin(travel * (2.2 + seed) + cell * 3.7) * width * (0.23 + 0.48 * upstream);
		float across = (alongLip - center - bend) / width;
		float body = 1.0 - smoothstep(0.16, 1.0, abs(across));
		float packet = FallNoise(float2(travel * (2.3 + seed), cell * 4.9 + 24.8));
		float weight = 0.37 + 0.63 * seed;
		// A broad tongue of water, with a narrower curved leading edge.
		float front = abs(frac(travel * (1.65 + 0.70 * seed) + seed * 8.3 + 0.12 * across * across + 0.5) - 0.5);
		float swell = 1.0 - smoothstep(0.07, 0.44, front);
		flow.ribbon += body * weight * (0.24 + 0.76 * swell);
		flow.crest += body * weight * (1.0 - smoothstep(0.025, 0.15, front)) * (0.50 + 0.50 * packet);

		float filament = 1.0 - smoothstep(0.09, 0.32, abs(across - (seed - 0.5) * 0.8));
		float glint = FallNoise(float2((path - time * 0.81) * 6.8, cell * 3.7 - 5.1));
		flow.filament += filament * weight * smoothstep(0.32, 0.78, glint);
	}

	// A finer sheet slides across the broad ribbons. Its streaks stay long in the flow direction.
	float slip = path - time * 0.73;
	float fold = FallNoise(float2(alongLip * 2.9 - 11.0, slip * 3.1));
	float grain = FallNoise(float2(alongLip * 10.8 + 0.70 * fold, slip * 4.6 + 2.3));

	// The sheet fans out as it turns around an exposed point. Both faces share the flow at the tip.
	float fanWidth = lerp(0.16, WaterfallCornerWidth, smoothstep(-0.10, 0.31, downstream));
	float fan = 1.0 - smoothstep(0.0, fanWidth, cornerDistance);
	float coverage = lerp(0.20, 0.94, smoothstep(0.20, 0.77, fold));
	flow.fineSheet = lerp(0.30, smoothstep(0.16, 0.90, grain), lerp(coverage, 0.94, 0.70 * fan));
	flow.ribbon = saturate(flow.ribbon + fan * (0.22 + 0.62 * fold));
	flow.crest = saturate(flow.crest) * (0.58 + 0.42 * flow.fineSheet);
	flow.filament = saturate(flow.filament + fan * smoothstep(0.46, 0.84, grain) * (0.28 + 0.54 * fold));
	// Wind breaks the long glint into short facets until the current straightens at the lip.
	float facet = 0.14 + 0.59 * smoothstep(0.30, 0.80, grain) * smoothstep(0.22, 0.76, fold);
	flow.filament *= lerp(1.0, facet, upstream);

	// A slower swell tips the reflective surface underneath the faster running water.
	float current = path - time * 0.37;
	float reach = FallNoise(float2(alongLip * 1.48 + 9.7, current * 1.23));
	float2 swellUV = float2(current + alongLip * 0.13 + 0.16 * reach, alongLip + 0.31 * drift);
	flow.swellSlope = WindBandSlope(swellUV, float2(3.1, 1.43))
		* lerp(0.042, 0.105, smoothstep(0.15, 0.80, reach));

	return flow;
}

// Both the falling sheet and its spray use the same signed axes at a corner.
float4 WaterfallExitAxes(float2 signs, float xFace) {
	float2 exitX = TransformObjectToWorldDir(float3(1, 0, 0)).xz * signs.x;
	float2 exitZ = TransformObjectToWorldDir(float3(0, 0, 1)).xz * signs.y;
	return xFace > 0.5 ? float4(exitX, exitZ) : float4(exitZ, exitX);
}

float2 WaterfallDirection(float2 outward, float2 nextOutward, float cornerDistance) {
	return normalize(outward + nextOutward * (1.0 - smoothstep(0.0, WaterfallCornerWidth, cornerDistance)));
}

float2 WaterfallSwellTilt(WaterfallLayers flow, float2 outward) {
	float2 alongLip = WaterfallLipGradient - outward * dot(outward, WaterfallLipGradient);
	return outward * flow.swellSlope.x + alongLip * flow.swellSlope.y;
}

float2 CrownWindTilt(float2 primarySlopeWS) {
	return -0.48 * primarySlopeWS;
}

half3 WaterfallCrown(half3 deep, half3 lightColor) {
	return deep + lightColor * half3(0.016, 0.020, 0.024);
}

half3 WaterfallHighlights(WaterfallLayers flow, float downstream) {
	float bend = 1.0 - smoothstep(0.025, 0.24, abs(downstream - 0.035));
	float tail = 1.0 - smoothstep(0.12, 0.72, downstream);
	return (flow.fineSheet - 0.30) * (0.32 + 0.68 * bend) * tail * half3(0.078, 0.14, 0.15)
		+ bend * half3(0.008, 0.020, 0.021)
		+ flow.ribbon * (0.22 + 0.78 * bend) * half3(0.044, 0.105, 0.110)
		+ flow.crest * (0.18 * tail + 0.82 * bend) * half3(0.20, 0.32, 0.33)
		+ flow.filament * tail * half3(0.085, 0.148, 0.16);
}

#endif
