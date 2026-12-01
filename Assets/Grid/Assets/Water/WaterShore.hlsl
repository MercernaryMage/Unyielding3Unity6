#ifndef UNYIELDING_WATER_SHORE_INCLUDED
#define UNYIELDING_WATER_SHORE_INCLUDED

// The plane spans -0.75 to 0.75 in local XZ. Use its geometry axes so
// cardinal neighbors don't depend on the imported mesh's UV orientation.
float4 TileSideDistances(float2 positionOS) {
	float widthScale = length(TransformObjectToWorldDir(float3(1, 0, 0), false));
	float depthScale = length(TransformObjectToWorldDir(float3(0, 0, 1), false));
	return max(float4(0.75 - positionOS.y, 0.75 + positionOS.y,
		0.75 + positionOS.x, 0.75 - positionOS.x), 0)
		* float4(depthScale, depthScale, widthScale, widthScale);
}

float NearestEnabled(float4 distances, float4 enabled) {
	float4 active = distances + (1.0 - enabled) * 1e4;
	return min(min(active.x, active.y), min(active.z, active.w));
}

void ApproachingWaterfall(float2 position, float4 sides, float width, out half3 highlights, out float2 swellTilt) {
	float4 openSides = sides + (1.0 - _WaterOpenEdges) * 1e4;
	float2 dist = min(openSides.wy, openSides.zx); // X and Z exits.
	// Sample the actual lips at a corner. Each face takes over as we reach its waterline.
	float2 weights = (1.0 - smoothstep(0.0, width, dist)) / max(dist * dist, 1e-8);
	weights /= max(weights.x + weights.y, 1e-8);
	float2 right = TransformObjectToWorldDir(float3(1, 0, 0)).xz * (openSides.w < openSides.z ? 1.0 : -1.0);
	float2 forward = TransformObjectToWorldDir(float3(0, 0, 1)).xz * (openSides.x < openSides.y ? 1.0 : -1.0);
	highlights = 0.0;
	swellTilt = 0.0;
	float2 exits[2] = { right, forward };
	[unroll] for (int axis = 0; axis < 2; ++axis) {
		float lipDistance = dist[axis];
		[branch] if (lipDistance < width) {
			float cornerDistance = dist[1 - axis];
			float2 outward = exits[axis];
			float2 lip = position + outward * lipDistance;
			WaterfallLayers flow = WaterfallFlow(lip, -lipDistance, cornerDistance, _Time.y);
			highlights += weights[axis] * WaterfallHighlights(flow, -lipDistance);
			float2 direction = WaterfallDirection(outward, exits[1 - axis], cornerDistance);
			swellTilt += weights[axis] * WaterfallSwellTilt(flow, direction);
		}
	}
}

// Sides use N/S/W/E throughout the pass. Corners use NE/NW/SE/SW.
void LandMasks(out float4 edges, out float4 corners) {
	edges = float4(_FoamNorth, _FoamSouth, _FoamWest, _FoamEast);
	corners = float4(_FoamNorthEast, _FoamNorthWest, _FoamSouthEast, _FoamSouthWest);
}

float4 CornerDistanceSquared(float4 sides) {
	return sides.xxyy * sides.xxyy + sides.wzwz * sides.wzwz;
}

float DistanceToNearestTileCorner(float4 sides) {
	return length(float2(min(sides.x, sides.y), min(sides.z, sides.w)));
}

float DistanceToLand(float4 sides) {
	float4 edges, corners;
	LandMasks(edges, corners);
	// Diagonal-only land continues the same distance field across a water join.
	return min(NearestEnabled(sides, edges), sqrt(NearestEnabled(CornerDistanceSquared(sides), corners)));
}

void NearbyBankWeights(float4 sides, float4 cornerDistances, float landDistance, float blendWidth,
	out float4 edges, out float4 corners) {
	LandMasks(edges, corners);
	edges *= 1.0 - smoothstep(0, blendWidth, sides - landDistance);
	corners *= 1.0 - smoothstep(0, blendWidth, cornerDistances - landDistance);
}

float ShoreWindExposure(float4 sides, float landDistance) {
	float2 wind = SafeDirection(_WaveDirection.xy);
	float2 localWind = float2(
		dot(wind, TransformObjectToWorldDir(float3(1, 0, 0)).xz),
		dot(wind, TransformObjectToWorldDir(float3(0, 0, 1)).xz));
	float4 edgeFacing = float4(localWind.y, -localWind.y, -localWind.x, localWind.x);
	float4 corners = sqrt(CornerDistanceSquared(sides));
	float4 edgeWeight, cornerWeight;
	NearbyBankWeights(sides, corners, landDistance, 0.14, edgeWeight, cornerWeight);
	float4 cornerFacing = (sides.xxyy * edgeFacing.xxyy + sides.wzwz * edgeFacing.wzwz)
		/ max(corners, 0.001);
	// Blend the normals of equally close banks. At a grid corner the radial
	// direction is undefined, so all touching tiles approach a neutral value.
	float weights = dot(edgeWeight + cornerWeight, float4(1, 1, 1, 1));
	float facing = (dot(edgeFacing, edgeWeight) + dot(cornerFacing, cornerWeight))
		/ max(weights, 0.001);
	return lerp(0.64, lerp(0.36, 1.0, smoothstep(-0.65, 0.85, facing)),
		smoothstep(0, 0.13, DistanceToNearestTileCorner(sides)));
}

float2 OffsetToBank(float4 sides, float landDistance, out float2 alongBank) {
	float4 edges, corners;
	NearbyBankWeights(sides, sqrt(CornerDistanceSquared(sides)), landDistance, 0.055, edges, corners);
	float4 sideWeights = edges + float4(corners.x + corners.y, corners.z + corners.w,
		corners.y + corners.w, corners.x + corners.z);
	alongBank = float2(sideWeights.x + sideWeights.y, sideWeights.z + sideWeights.w)
		/ max(dot(sideWeights, float4(1, 1, 1, 1)), 0.001);
	float4 offsets = sideWeights * sides;
	return float2(offsets.w - offsets.z, offsets.x - offsets.y)
		/ max(dot(edges + corners, float4(1, 1, 1, 1)), 0.001);
}

float PondBubble(float2 offset, float radius, float2 pixelSize, float2 seed, float film) {
	// Integrate the outside and inside of the rim separately so a distant
	// bubble resolves to its coverage within a pixel.
	offset.y += offset.x * (seed.x - 0.5) * 0.28;
	offset.x *= lerp(0.83, 1.12, seed.y);
	float distance = length(offset);
	float2 normal = offset / max(distance, 0.0001);
	float d = distance + 0.12 * max(0, offset.y + (seed.x - 0.5) * offset.x);
	float aa = max(0.0008, 0.5 * lerp(max(pixelSize.x, pixelSize.y), dot(abs(normal), pixelSize), saturate(d / radius)));
	float outer = 1.0 - smoothstep(radius - aa, radius + aa, d);
	float innerRadius = radius * lerp(0.73, 0.85, seed.y);
	float inner = 1.0 - smoothstep(innerRadius - aa, innerRadius + aa, d);
	float rim = max(0, outer - inner);
	float2 lightSide = SafeDirection(float2(lerp(-0.78, 0.60, seed.x), -1.0));
	float facing = dot(normal, lightSide);
	float arc = smoothstep(-0.40, 0.77, facing);
	float highlight = smoothstep(0.77, 0.99, facing) * smoothstep(0.41, 0.85, seed.y);
	float attenuation = saturate(radius / aa);
	return attenuation * (inner * film * (0.79 + 0.35 * arc) + rim * (0.13 + 0.42 * arc + 0.32 * highlight));
}

float ShallowLap(float landDistance, float pixelDepth, float station, float2 pocket, float bankSeed,
	float nearBubbles, float2 wave, float reach) {
	// Wave height and upward motion locate the incoming face and its crest.
	// A weak packet or a trough leaves open water between laps.
	float strength = length(wave);
	float2 phase = wave / max(strength, 0.12);
	float lift = smoothstep(-0.62, 0.89, phase.x);
	float incoming = smoothstep(-0.63, 0.25, phase.y);
	float active = smoothstep(0.10, 0.48, strength) * smoothstep(-0.72, -0.06, phase.x)
		* lerp(0.28, 1.0, incoming);
	[branch] if (active <= 0.001) return 0;

	float center = lerp(0.40, 0.60, pocket.x) + (lift - 0.5) * (bankSeed - 0.5) * 0.17;
	float along = station - center;
	float span = lerp(0.20, 0.39, bankSeed) * lerp(0.79, 1.22, lift);
	span *= along < 0 ? lerp(0.78, 1.16, pocket.y) : lerp(1.16, 0.78, pocket.y);
	float q = along / span;
	float end = 1.0 - smoothstep(0.56, 1.0, abs(q));
	end *= smoothstep(0.014, 0.080, min(station, 1.0 - station));
	[branch] if (end <= 0) return 0;

	// The front creeps in from the shallows, meets the bank first on one
	// side, then flattens out there. The trailing face is a thin wet film.
	float bend = q * lerp(-0.20, 0.20, pocket.x) + q * q * (0.07 + 0.12 * bankSeed);
	float front = max(0.0, _FoamContactWidth * lerp(0.70, 0.12, lift)
		+ reach * (lerp(1.23, 0.035, lift) + bend * lerp(1.0, 0.60, lift)));
	float thickness = reach * lerp(0.25, 0.69, lift) * end * lerp(0.70, 1.16, saturate(0.5 + q * (pocket.y - 0.5)));
	float depth = landDistance - front;
	float aa = max(0.0008, 0.54 * pixelDepth);
	float backAA = aa + 0.44 * thickness;
	float film = saturate(smoothstep(-aa, aa, depth) - smoothstep(thickness - backAA, thickness + backAA, depth));

	// Water parts around a bubble pocket. Two small pieces of its lip
	// catch the light as the rest of the film drains back into the pond.
	float split = (pocket.y - 0.5) * 0.84 + (1.0 - lift) * (bankSeed - 0.5) * 0.38;
	float opening = lerp(0.04, 0.20, lift) * lerp(0.64, 1.24, nearBubbles);
	float fromSplit = abs(q - split);
	float gather = smoothstep(0.45, 0.93, lift);
	float gap = 1.0 - smoothstep(opening, opening + 0.17, fromSplit);
	float frost = 1.0 - smoothstep(0.06, q < split ? 0.33 : 0.22, abs(fromSplit - opening - 0.13));
	float tipDepth = front + reach * 0.08 * (1.0 - frost);
	float tipWidth = reach * lerp(0.042, 0.125, gather) * end;
	float tip = smoothstep(-aa, aa, landDistance - tipDepth + tipWidth)
		- smoothstep(-aa, aa, landDistance - tipDepth - tipWidth);
	float scattered = film * lerp(0.20, 0.37, lift) * (1.0 - 0.74 * gap * gather);
	float cap = tip * frost * gather * lerp(0.23, 0.54, nearBubbles);
	return active * end * (scattered + cap * (1.0 - scattered));
}

float EvaluateShoreFoam(float4 sides, float landDistance, float2 position, float exposure, out float lap) {
	lap = 0;
	float2 dx = ddx(position);
	float2 dy = ddy(position);
	float pixelDepth = max(fwidth(landDistance), 0.001);
	float maxRadius = max(_FoamCrestSoftness, 0.001);
	float reach = max(_FoamTravelDistance, 0.0);
	float bubbleLimit = _FoamContactWidth + reach + 2.0 * maxRadius + pixelDepth;
	float lapLimit = _FoamContactWidth + reach * 1.98 + pixelDepth;
	bool hasBubbles = _FoamStrength > 0 && landDistance < bubbleLimit;
	bool hasLap = _ShoreLapStrength > 0 && landDistance < lapLimit;
	[branch] if ((!hasBubbles && !hasLap) || reach <= 0) return 0;
	float primary = abs(_WaveSpeed) > 0.0001 && dot(_WaveDirection.xy, _WaveDirection.xy) > 0.0001 ? max(0, _WaveHeight) : 0;
	float crossWave = abs(_CrossWaveSpeed) > 0.0001 && dot(_CrossWaveDirection.xy, _CrossWaveDirection.xy) > 0.0001 ? max(0, _CrossWaveHeight) : 0;
	float amplitude = primary + crossWave;
	[branch] if (amplitude <= 0.00001) return 0;

	float2 right = TransformObjectToWorldDir(float3(1, 0, 0)).xz;
	float2 forward = TransformObjectToWorldDir(float3(0, 0, 1)).xz;
	float2 alongBank;
	float2 offset = OffsetToBank(sides, landDistance, alongBank);
	float2 bank = position + right * offset.x + forward * offset.y;
	float2 tangent = right * alongBank.x + forward * alongBank.y;
	float flatBank = smoothstep(0, 0.20, DistanceToNearestTileCorner(sides) - landDistance);
	float2 shorePosition = lerp(position, bank, flatBank);
	float density = max(_FoamNoiseScale, 0.2);
	float along = dot(shorePosition, right + forward) * density;
	float site = floor(along);
	float2 siteSeed = Hash2(float2(site + 7.2, 49.7));
	// Sample the actual bank in two dimensions. Opposite banks with the
	// same alongshore coordinate can have different deposits. At turns,
	// the smooth bank sample keeps their shapes continuous across tiles.
	float2 siteCenter = bank - tangent * ((frac(along) - 0.5) * flatBank / density);
	float bankSeed = ValueNoise(siteCenter * 2.14 + float2(13.4, -5.8));
	float2 pocket = 0.5 + 0.5 * sin(TWO_PI * (siteSeed + bankSeed * float2(1.47, 1.83)));
	float alongPocket = (frac(along) - lerp(0.32, 0.68, pocket.x)) / density;
	float scale = min(maxRadius * lerp(0.91, 1.30, siteSeed.y), 0.054 / density);
	float excursion = min(_FoamFrontVariation, 0.04 / density);
	hasBubbles = hasBubbles && abs(alongPocket) <= scale * 5.8 + excursion * 0.5 + pixelDepth;
	[branch] if (!hasBubbles && !hasLap) return 0;
	float2 anchor = bank - tangent * (alongPocket * flatBank);
	float shelter = ValueNoise(anchor * 0.82 + float2(8.4, 6.2));
	float catchment = smoothstep(_FoamBreakup - _FoamBreakupSoftness, _FoamBreakup + _FoamBreakupSoftness,
		0.53 * siteSeed.y + 0.44 * shelter + 0.09 * exposure);
	hasBubbles = hasBubbles && catchment > 0;
	[branch] if (!hasBubbles && !hasLap) return 0;
	float lag = min(0.9, 0.25 * reach / max(_FoamTravelSpeed, 0.01));
	float pressureTime = _Time.y - lag;
	WavePacket mainTap = SampleWavePacket(anchor, SafeDirection(_WaveDirection.xy), _WaveLength, _WaveSpeed * pressureTime, 0);
	WavePacket crossTap = SampleWavePacket(anchor, SafeDirection(_CrossWaveDirection.xy), _CrossWaveLength, _CrossWaveSpeed * pressureTime, 1.7);
	float height = (primary * mainTap.height + crossWave * crossTap.height) / amplitude;
	float energy = saturate(amplitude / 0.012) * lerp(0.76, 1.0, exposure);
	if (hasLap) {
		float rise = -(primary * sign(_WaveSpeed) * mainTap.lateral + crossWave * sign(_CrossWaveSpeed) * crossTap.lateral) / amplitude;
		float nearBubbles = catchment * (1.0 - smoothstep(2.0 * scale, 5.0 * scale, abs(alongPocket)));
		lap = saturate(ShallowLap(landDistance, pixelDepth, frac(along), pocket, bankSeed, nearBubbles,
			float2(height, rise), reach) * energy * _ShoreLapStrength);
	}
	[branch] if (!hasBubbles) return 0;
	float tap = smoothstep(-0.40, 0.47, height);
	float pixelAlong = max(0.001, abs(dot(dx, tangent)) + abs(dot(dy, tangent)));
	float2 pixelSize = float2(lerp(length(abs(dx) + abs(dy)), pixelAlong, flatBank), pixelDepth);
	float mirror = siteSeed.x < 0.5 ? -1.0 : 1.0;
	float capacity = lerp(1.45, 7.0, smoothstep(0.12, 0.81, pocket.y));
	float crowd = lerp(min(2.35, capacity * 0.84), capacity, smoothstep(0.05, 0.83, tap));
	float elongation = smoothstep(0.18, 0.83, 0.61 * pocket.x + 0.39 * siteSeed.x);
	float foam = 0;

	// A singleton or pair stays trapped at one end of the pocket. Other
	// bubbles pack alongside it in uneven rows, then separate and collapse.
	[unroll] for (int i = 0; i < 7; ++i) {
		if (i < crowd + 0.32) {
			float2 hash = Hash2(float2(site + 3.8, i * 7.21 + 2.6));
			float2 seed = lerp(hash, float2(hash.y, 1.0 - hash.x), bankSeed);
			float fullness = smoothstep(-0.12, 0.90, crowd - i + (seed.y - 0.5) * 0.35);
			float radius = scale * lerp(0.42, 1.13, smoothstep(0.16, 0.78, seed.x))
				* lerp(0.71, 1.0, smoothstep(1.4, 4.0, capacity)) * lerp(0.53, 1.0, fullness);
			float row = i & 1;
			float lane = (i - (capacity - 1.0) * 0.5) * lerp(0.72, 1.17, elongation);
			lane += (seed.y - 0.5) * 0.88 + row * 0.34;
			float depth = row * lerp(1.48, 0.22, elongation) + seed.x * 0.83;
			float2 center = float2(lane * scale * mirror * lerp(1.08, 0.89, tap)
				+ (seed.y - 0.5) * excursion * (1.0 - tap),
				min(reach, _FoamContactWidth + radius * 0.56 + depth * scale
				+ excursion * (1.0 - tap) * lerp(0.35, 1.53, seed.y)));
			float2 delta = float2(alongPocket, landDistance) - center;
			if (all(abs(delta) <= radius * 1.26 + pixelSize)) {
				float film = _FoamBaseStrength * lerp(0.63, 1.00, seed.x);
				foam = max(foam, PondBubble(delta, radius, pixelSize, seed, film) * fullness);
			}
		}
	}
	return saturate(foam * catchment * energy * _FoamStrength);
}

#endif
