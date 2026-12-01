#ifndef UNYIELDING_WATER_WIND_INCLUDED
#define UNYIELDING_WATER_WIND_INCLUDED

float2 SafeDirection(float2 direction) {
	return direction * rsqrt(max(dot(direction, direction), 0.0001));
}

float2 WindCoordinates(float2 position, float2 wind, float2 tangent) {
	return float2(dot(position, wind), dot(position, tangent));
}

float2 WindSlopeToWorld(float2 slope, float2 wind, float2 tangent, float strength) {
	return strength * (wind * slope.x + tangent * slope.y);
}

float2 WindSeed(int2 node) {
	uint key = (uint)node.x * 0x8da6b343u + (uint)node.y * 0xd8163841u + 1u;
	key ^= key >> 16;
	key *= 0x7feb352du;
	key ^= key >> 15;
	key *= 0x846ca68bu;
	key ^= key >> 16;
	return float2(key & 0xffffu, key >> 16) / 65536.0;
}

// Analytic derivative of a compact simplex noise kernel, m^4 * dot(g, offset).
float2 WindCornerSlope(int2 node, float2 offset) {
	float2 gradient = SafeDirection(2.0 * WindSeed(node) - 1.0);
	float m = max(0.5 - dot(offset, offset), 0.0);
	return (m * m * m) * (m * gradient - 8.0 * dot(gradient, offset) * offset);
}

float2 WindBandSlope(float2 position, float2 density) {
	float2 uv = position * density;
	const float skew = 0.3660254;
	const float unskew = 0.2113249;
	int2 cell = (int2)floor(uv + (uv.x + uv.y) * skew);
	float2 offset = (uv - float2(cell)) + float(cell.x + cell.y) * unskew;
	int2 middle = offset.x > offset.y ? int2(1, 0) : int2(0, 1);
	float2 slope = WindCornerSlope(cell, offset)
		+ WindCornerSlope(cell + middle, offset - float2(middle) + unskew)
		+ WindCornerSlope(cell + 1, offset - 1.0 + 2.0 * unskew);
	float2 footprint = fwidth(uv);
	float resolved = 1.0 - smoothstep(0.28, 0.92, max(footprint.x, footprint.y));
	return 26.0 * resolved * slope * (density / density.x);
}

float2 PrimaryWindBand(float2 along, float travel) {
	return WindBandSlope(along - float2(1.65 * travel, 0), float2(11.5, 4.2));
}

#endif
