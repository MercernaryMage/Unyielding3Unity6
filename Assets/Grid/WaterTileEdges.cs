using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class WaterTileEdges : MonoBehaviour
{
	static readonly Vector3[] outward = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
	static readonly Vector2[] sprayCorners = { new(-1f, -1f), new(1f, -1f), new(1f, 1f), new(-1f, 1f) };
	const float waterfallDepth = 4f;
	const float submergedDepth = waterfallDepth + 0.5f;
	// Depth in board-face heights (including the lip overhang), outward offset in tile widths.
	// The lip bends outward, then the curtain settles into a nearly vertical drop.
	static readonly Vector2[] waterfallProfile =
	{
		new(0f, 0f), new(0.008f, 0.009f), new(0.030f, 0.017f), new(0.085f, 0.023f),
		new(0.24f, 0.026f), new(0.68f, 0.030f), new(1f, 0.032f),
		new(2f, 0.035f), new(3f, 0.037f), new(waterfallDepth, 0.038f), new(submergedDepth, 0.038f)
	};
	static readonly int sectionColor = Shader.PropertyToID("_SectionColor");
	static readonly int submergedDepthId = Shader.PropertyToID("_SubmergedDepth");
	static readonly int waterBaseColor = Shader.PropertyToID("_BaseColor");
	static readonly int waveDirection = Shader.PropertyToID("_WaveDirection");
	static readonly int[] pondColors =
	{
		Shader.PropertyToID("_SkyHorizonColor"), Shader.PropertyToID("_SkyZenithColor"), Shader.PropertyToID("_ReflectionTint")
	};
	static readonly int[] pondFloats =
	{
		Shader.PropertyToID("_MicroRippleSpeed"), Shader.PropertyToID("_SurfaceDetailStrength"),
		Shader.PropertyToID("_SkyReflectionStrength"), Shader.PropertyToID("_ReflectionFresnelPower"),
		Shader.PropertyToID("_ReflectionDistortion"), Shader.PropertyToID("_ReflectionStrength")
	};
	static readonly int dropOffRate = Shader.PropertyToID("_DropOffRate");
	static readonly int dropOffHeight = Shader.PropertyToID("_DropOffHeight");

	Mesh edgeMesh;
	Mesh foundationMesh;
	MeshRenderer waterfallRenderer;
#if UNITY_EDITOR
	Material pondSource;
#endif

	struct PaintedRim
	{
		public Bounds turf;
		public Vector3 width;
		public Vector2 uv;
		public Material material;
		public Vector3 origin;
		public Vector2 originUV, uvX, uvZ;

		public Vector2 Project(Vector3 p) => originUV + (p.x - origin.x) * uvX + (p.z - origin.z) * uvZ;
	}

	struct WaterfallColumn
	{
		public float attachment;
		public Vector3 lip, spreadDirection;
		public Vector4 path; // Distance down the sheet starts at zero. The corner and exit axes stay fixed.
	}

	public static void Apply(Tile tile, bool north, bool south, bool west, bool east)
	{
		Apply(tile, Tile.FaceMask(north, south, west, east));
	}

	internal static void Apply(Tile tile, Vector4 faces)
	{
		if (faces == Vector4.zero) return;

		bool waterfall = Tile.IsWater(tile);
		// Shader masks use N/S/W/E. Mesh winding and TileGrid.directions run clockwise from north.
		bool[] sides = { faces.x != 0, faces.w != 0, faces.y != 0, faces.z != 0 };
		MeshRenderer water = waterfall ? tile.GetWaterRenderer() : NeighborWater(tile, sides);
		if (water == null) return;

		Material material = waterfall ? Resources.Load<Material>("WaterTileEdges")
			: tile.GetComponent<MeshRenderer>().sharedMaterial;
		Material rearMaterial = waterfall ? Resources.Load<Material>("WaterfallRear") : null;
		Material sprayMaterial = waterfall ? Resources.Load<Material>("WaterfallSpray") : null;
		if (material == null || (waterfall && (rearMaterial == null || sprayMaterial == null)))
		{
			Debug.LogError("Missing water edge material.", tile);
			return;
		}

		GameObject visual = new GameObject(waterfall ? "Waterfall" : "Shore lip");
		visual.transform.SetParent(tile.transform, false);
		WaterTileEdges edges = visual.AddComponent<WaterTileEdges>();
		Transform foundation = tile.foundation.transform;
		MeshFilter foundationFilter = foundation.GetComponent<MeshFilter>();
		Bounds cube = foundationFilter.sharedMesh.bounds;
		Bounds board = new Bounds(foundation.localPosition + Vector3.Scale(cube.center, foundation.localScale),
			Vector3.Scale(cube.size, foundation.localScale));
		float waterY = tile.transform.InverseTransformPoint(water.bounds.center).y;
		MeshFilter meshFilter = visual.AddComponent<MeshFilter>();
		MeshRenderer renderer = visual.AddComponent<MeshRenderer>();
		renderer.shadowCastingMode = ShadowCastingMode.Off;
		if (waterfall)
		{
			MeshRenderer brick = foundation.GetComponent<MeshRenderer>();
			edges.BuildWaterfall(tile, board, sides, waterY, brick.sharedMaterial);
			brick.enabled = false;
			renderer.sharedMaterials = new[] { material, rearMaterial, sprayMaterial };
			renderer.receiveShadows = false;
			visual.layer = water.gameObject.layer;
			edges.waterfallRenderer = renderer;
			if (visual.activeInHierarchy) WaterRenderVisibility.RegisterWaterfall(renderer);
			edges.BindPondSettings(renderer, water.sharedMaterial);
		}
		else
		{
			Material rimMaterial = edges.BuildBank(tile, board, sides, waterY, ref material);
			edges.ShortenBank(foundationFilter, sides, cube.center.y, waterY);
			if (rimMaterial == null) renderer.sharedMaterial = material;
			else renderer.sharedMaterials = new[] { material, rimMaterial };
		}
		meshFilter.sharedMesh = edges.edgeMesh;
	}

	void BindPondSettings(MeshRenderer renderer, Material pond)
	{
		CopyPondSettings(renderer, pond);
#if UNITY_EDITOR
		pondSource = pond;
		if (isActiveAndEnabled) ObjectChangeEvents.changesPublished += PondMaterialChanged;
#endif
	}

	static void CopyPondSettings(MeshRenderer renderer, Material pond)
	{
		MaterialPropertyBlock block = new MaterialPropertyBlock();
		renderer.GetPropertyBlock(block);
		block.SetColor(sectionColor, pond.GetColor(waterBaseColor));
		block.SetFloat(submergedDepthId, submergedDepth);
		block.SetVector(waveDirection, pond.GetVector(waveDirection));
		foreach (int property in pondColors) block.SetColor(property, pond.GetColor(property));
		foreach (int property in pondFloats) block.SetFloat(property, pond.GetFloat(property));
		renderer.SetPropertyBlock(block);
	}

	void OnEnable()
	{
		if (waterfallRenderer != null) WaterRenderVisibility.RegisterWaterfall(waterfallRenderer);
#if UNITY_EDITOR
		if (pondSource != null) BindPondSettings(GetComponent<MeshRenderer>(), pondSource);
#endif
	}

#if UNITY_EDITOR
	void OnDisable()
	{
		ObjectChangeEvents.changesPublished -= PondMaterialChanged;
	}

	void PondMaterialChanged(ref ObjectChangeEventStream changes)
	{
		if (pondSource == null) return;
		for (int i = 0; i < changes.length; i++)
		{
			if (changes.GetEventType(i) != ObjectChangeKind.ChangeAssetObjectProperties) continue;
			changes.GetChangeAssetObjectPropertiesEvent(i, out var change);
			if (change.instanceId != pondSource.GetInstanceID()) continue;
			CopyPondSettings(GetComponent<MeshRenderer>(), pondSource);
			return;
		}
	}
#endif

	void ShortenBank(MeshFilter filter, bool[] sides, float centerY, float waterY)
	{
		// Move the land face's upper vertices to the shoreline. Its collider stays full size.
		foundationMesh = filter.mesh;
		foundationMesh.name = "Foundation with water edge";
		Vector3[] points = foundationMesh.vertices;
		Vector3[] normals = foundationMesh.normals;
		float join = (waterY - filter.transform.localPosition.y) / filter.transform.localScale.y;
		for (int i = 0; i < points.Length; i++)
		{
			if (points[i].y <= centerY) continue;
			for (int side = 0; side < sides.Length; side++)
			{
				if (sides[side] && Vector3.Dot(normals[i], outward[side]) > 0.9f)
					points[i].y = join;
			}
		}
		foundationMesh.vertices = points;
		foundationMesh.RecalculateBounds();
	}

	static Tile Neighbor(Tile tile, int side)
	{
		var offset = TileGrid.directions[side];
		return TileGrid.Instance.GetTile(tile.x + offset.Item1, tile.y + offset.Item2);
	}

	static MeshRenderer NeighborWater(Tile tile, bool[] sides)
	{
		for (int side = 0; side < sides.Length; side++)
		{
			if (!sides[side]) continue;
			MeshRenderer water = Neighbor(tile, side)?.GetWaterRenderer();
			if (water != null) return water;
		}
		return null;
	}

	static void GetEdgeSpan(Bounds bounds, Vector3 normal, Vector3 tangent, out Vector3 center, out Vector3 halfLength)
	{
		center = bounds.center + Vector3.Scale(normal, bounds.extents);
		halfLength = Vector3.Scale(tangent, bounds.extents);
	}

	static void AddQuadTriangles(List<int> indices, int lowerLeft, int lowerRight, int upperRight, int upperLeft)
	{
		indices.Add(lowerLeft);
		indices.Add(lowerRight);
		indices.Add(upperRight);
		indices.Add(lowerLeft);
		indices.Add(upperRight);
		indices.Add(upperLeft);
	}

	Material BuildBank(Tile tile, Bounds board, bool[] sides, float waterY, ref Material material)
	{
		Mesh terrainMesh = tile.GetComponent<MeshFilter>().sharedMesh;
		Bounds terrain = terrainMesh.bounds;
		bool painted = TryGetPaintedRim(tile, terrainMesh, ref material, out PaintedRim rim);
		List<Vector2> uvs = new List<Vector2>();
		List<Vector3> positions = new List<Vector3>();
		List<int> indices = new List<int>();
		bool separateRim = rim.material != null && rim.material != material;
		List<int> rimIndices = separateRim ? new List<int>() : indices;

		void AddQuad(List<int> triangles, Vector3 lowerLeft, Vector3 lowerRight, Vector3 upperRight, Vector3 upperLeft)
		{
			int first = positions.Count;
			positions.Add(lowerLeft);
			positions.Add(lowerRight);
			positions.Add(upperRight);
			positions.Add(upperLeft);
			AddQuadTriangles(triangles, first, first + 1, first + 2, first + 3);
		}

		for (int side = 0; side < sides.Length; side++)
		{
			if (!sides[side]) continue;
			Vector3 normal = outward[side];
			Vector3 tangent = Vector3.Cross(Vector3.up, normal);
			GetEdgeSpan(board, normal, tangent, out Vector3 toe, out Vector3 footSpan);
			GetEdgeSpan(terrain, normal, tangent, out Vector3 top, out Vector3 topSpan);
			toe.y = waterY;
			top.y = terrain.max.y;
			Vector3 footLeft = toe - footSpan;
			Vector3 footRight = toe + footSpan;
			Vector3 topLeft = top - topSpan;
			Vector3 topRight = top + topSpan;
			if (!painted)
			{
				AddQuad(indices, footLeft, footRight, topRight, topLeft);
				uvs.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
				continue;
			}

			// At Combat's 45-degree pitch and diagonal heading, a vertical strip
			// projects to the missing tile's half-line when its depth is sqrt(2) widths.
			float width = tile.transform.TransformVector(Vector3.Scale(normal, rim.width)).magnitude;
			float height = tile.transform.TransformVector(Vector3.up * (top.y - toe.y)).magnitude;
			float wrap = Mathf.Clamp01(Mathf.Sqrt(2f) * width / Mathf.Max(height, 0.00001f));
			Vector3 joinLeft = Vector3.Lerp(footLeft, topLeft, 1f - wrap);
			Vector3 joinRight = Vector3.Lerp(footRight, topRight, 1f - wrap);
			AddQuad(rimIndices, joinLeft, joinRight, topRight, topLeft);
			for (int i = 0; i < 4; i++) uvs.Add(rim.uv);

			if (wrap < 1f)
			{
				AddQuad(indices, footLeft, footRight, joinRight, joinLeft);
				GetEdgeSpan(rim.turf, normal, tangent, out Vector3 edge, out Vector3 along);
				Vector3 inward = Vector3.Scale(normal, rim.width);
				Vector2 lowerLeft = rim.Project(edge - along - inward);
				Vector2 lowerRight = rim.Project(edge + along - inward);
				uvs.Add(lowerLeft);
				uvs.Add(lowerRight);
				uvs.Add(Vector2.Lerp(rim.Project(edge + along), lowerRight, wrap));
				uvs.Add(Vector2.Lerp(rim.Project(edge - along), lowerLeft, wrap));
			}
		}

		if (separateRim && indices.Count == 0)
		{
			material = rim.material;
			indices = rimIndices;
			separateRim = false;
		}
		edgeMesh = new Mesh { name = "Tile bank" };
		edgeMesh.SetVertices(positions);
		edgeMesh.SetUVs(0, uvs);
		edgeMesh.subMeshCount = separateRim ? 2 : 1;
		edgeMesh.SetTriangles(indices, 0);
		if (separateRim) edgeMesh.SetTriangles(rimIndices, 1);
		edgeMesh.RecalculateNormals();
		edgeMesh.RecalculateTangents();
		return separateRim ? rim.material : null;
	}

	static bool TryGetPaintedRim(Tile tile, Mesh source, ref Material material, out PaintedRim rim)
	{
		rim = default;
		if (source.subMeshCount != 2 || !source.isReadable) return false;
		Bounds first = source.GetSubMesh(0).bounds;
		Bounds second = source.GetSubMesh(1).bounds;
		int turfSlot = first.size.x < second.size.x ? 0 : 1;
		Bounds turf = turfSlot == 0 ? first : second;
		Bounds outer = source.bounds;
		if (turf.size.y > 0.001f || outer.size.x <= turf.size.x || outer.size.z <= turf.size.z) return false;

		int[] interior = source.GetTriangles(turfSlot);
		int rimSlot = 1 - turfSlot;
		int[] border = source.GetTriangles(rimSlot);
		Vector3[] vertices = source.vertices;
		Vector2[] uv = source.uv;
		if (interior.Length < 3 || border.Length < 3 || uv.Length != vertices.Length) return false;
		int a = interior[0], b = interior[1], c = interior[2];
		Vector3 ab = vertices[b] - vertices[a], ac = vertices[c] - vertices[a];
		float det = ab.x * ac.z - ab.z * ac.x;
		if (Mathf.Abs(det) < 0.000001f) return false;
		rim.origin = vertices[a];
		rim.originUV = uv[a];
		rim.uvX = ((uv[b] - uv[a]) * ac.z - (uv[c] - uv[a]) * ab.z) / det;
		rim.uvZ = ((uv[c] - uv[a]) * ab.x - (uv[b] - uv[a]) * ac.x) / det;

		Material[] materials = tile.GetComponent<MeshRenderer>().sharedMaterials;
		if (turfSlot < materials.Length && materials[turfSlot] != null) material = materials[turfSlot];
		rim.turf = turf;
		rim.width = outer.extents - turf.extents;
		rim.uv = (uv[border[0]] + uv[border[1]] + uv[border[2]]) / 3f;
		rim.material = rimSlot < materials.Length ? materials[rimSlot] : material;
		return true;
	}

	void BuildWaterfall(Tile tile, Bounds board, bool[] sides, float top, Material foundationMaterial)
	{
		const int spans = 16; // Matches the horizontal water mesh along its pinned rim.
		float faceHeight = (top - board.min.y) * 1.12f;
		Transform foundation = tile.foundation.transform;
		float rate = foundationMaterial != null && foundationMaterial.HasFloat(dropOffRate) ? foundationMaterial.GetFloat(dropOffRate) : 1f;
		float offset = foundationMaterial != null && foundationMaterial.HasFloat(dropOffHeight) ? foundationMaterial.GetFloat(dropOffHeight) : 0.5f;
		float lipFade = (top - foundation.localPosition.y) / foundation.localScale.y * rate + offset;
		List<Vector3> positions = new List<Vector3>();
		List<Vector4> flowCoords = new List<Vector4>();
		List<Vector4> sideCoords = new List<Vector4>();
		List<Vector4> pathCoords = new List<Vector4>();
		List<int> indices = new List<int>();
		List<int> rearIndices = new List<int>();
		List<int> sprayIndices = new List<int>();
		List<int> dropletIndices = new List<int>();
		WaterfallColumn[] columns = new WaterfallColumn[spans + 1];

		void AddVertex(Vector3 position, WaterfallColumn column, float flowZ, float flowW, Vector4 side, Vector4 path)
		{
			positions.Add(position);
			flowCoords.Add(new Vector4(column.lip.x, column.lip.z, flowZ, flowW));
			sideCoords.Add(side);
			pathCoords.Add(path);
		}

		void AddLipSpray(float width, float xFace)
		{
			// Mist and rolling spray share a continuous strip that straddles the lip.
			for (int row = 0; row < 2; row++)
			{
				float spread = width * (row == 0 ? -0.04f : 0.085f);
				for (int i = 0; i < columns.Length; i++)
				{
					WaterfallColumn column = columns[i];
					int vertex = positions.Count;
					AddVertex(column.lip + column.spreadDirection * (spread * column.attachment), column,
						row, column.attachment, new Vector4(0f, 0f, xFace, 0f), column.path);
					if (row == 1 && i > 0)
						AddQuadTriangles(sprayIndices, vertex - columns.Length - 1, vertex - columns.Length, vertex, vertex - 1);
				}
			}
		}

		void AddDroplets(Vector3 normal, Vector3 tangent, float xFace)
		{
			// The shader moves each quad around its launch point. These rest positions bound the entire flight.
			const float horizontalReach = 0.68f, verticalReach = 0.50f;
			Vector3 across = tangent * (horizontalReach / tile.transform.TransformVector(tangent).magnitude);
			Vector3 rise = normal * (horizontalReach / tile.transform.TransformVector(normal).magnitude)
				+ Vector3.up * (verticalReach / tile.transform.TransformVector(Vector3.up).magnitude);
			const int spacing = spans / 4; // Four launch sites per edge, clear of the end points.
			for (int i = spacing / 2; i < spans; i += spacing)
			{
				WaterfallColumn source = columns[i];
				for (int member = 1; member <= 4; member++)
				{
					int first = positions.Count;
					foreach (Vector2 corner in sprayCorners)
					{
						AddVertex(source.lip + across * corner.x + rise * corner.y, source,
							source.lip.y, source.attachment, new Vector4(corner.x, corner.y, xFace, member), source.path);
					}
					AddQuadTriangles(dropletIndices, first, first + 1, first + 2, first + 3);
				}
			}
		}

		float SetColumns(int side, Vector3 normal, Vector3 tangent)
		{
			int previous = (side + 3) % 4, next = (side + 1) % 4;
			bool startAtLand = Tile.IsLand(Neighbor(tile, previous)), endAtLand = Tile.IsLand(Neighbor(tile, next));
			GetEdgeSpan(board, normal, tangent, out Vector3 midpoint, out Vector3 halfLength);
			midpoint.y = top;
			float worldWidth = tile.transform.TransformVector(halfLength).magnitude * 2f;
			for (int column = 0; column < columns.Length; column++)
			{
				float u = column / (float)spans;
				float toPrevious = sides[previous] ? u * worldWidth : 1e4f;
				float toNext = sides[next] ? (1f - u) * worldWidth : 1e4f;
				Vector3 exits = normal + outward[toPrevious < toNext ? previous : next];
				columns[column] = new WaterfallColumn
				{
					spreadDirection = normal + tangent * Mathf.Lerp(sides[previous] ? -1f : 0f, sides[next] ? 1f : 0f, u),
					attachment = Mathf.Min(startAtLand ? Mathf.SmoothStep(0f, 1f, u * 12f) : 1f,
						endAtLand ? Mathf.SmoothStep(0f, 1f, (1f - u) * 12f) : 1f),
					lip = midpoint + halfLength * (u * 2f - 1f),
					path = new Vector4(0f, Mathf.Min(toPrevious, toNext), exits.x, exits.z)
				};
			}
			return halfLength.magnitude * 2f;
		}

		void AddSheets(float width, float xFace)
		{
			for (int row = 0; row < waterfallProfile.Length; row++)
			{
				Vector2 profile = waterfallProfile[row];
				float height = top - faceHeight * profile.x;
				float foundationY = (height - foundation.localPosition.y) / foundation.localScale.y;
				float foundationFade = foundationY * rate + offset;
				for (int i = 0; i < columns.Length; i++)
				{
					WaterfallColumn column = columns[i];
					float spread = width * profile.y * column.attachment;
					Vector3 vertex = column.lip + column.spreadDirection * spread;
					vertex.y = height;
					int lowerRight = positions.Count;
					int upperRight = lowerRight - columns.Length;
					Vector4 path = column.path;
					if (row > 0) path.x = pathCoords[upperRight].x + tile.transform.TransformVector(vertex - positions[upperRight]).magnitude;
					// Stretch the dark band down from the lip, tapering back to the brick height at land.
					float bandFade = Mathf.Lerp(foundationFade, lipFade, 0.20f * column.attachment);
					AddVertex(vertex, column, top, profile.x,
						new Vector4(column.attachment, bandFade, xFace, profile.x / waterfallDepth), path);
					if (row == 0 || i == 0) continue;
					if (profile.x <= waterfallDepth)
						AddQuadTriangles(indices, lowerRight - 1, lowerRight, upperRight, upperRight - 1);
					// The inner sheet starts below the crown and reuses the outer sheet's mitered spans.
					// Its last span carries only the fading underwater color below the falling strands.
					if (waterfallProfile[row - 1].x >= 0.24f)
						AddQuadTriangles(rearIndices, lowerRight - 1, lowerRight, upperRight, upperRight - 1);
				}
			}
		}

		for (int side = 0; side < sides.Length; side++)
		{
			if (!sides[side]) continue;
			Vector3 normal = outward[side];
			Vector3 tangent = Vector3.Cross(Vector3.up, normal);
			float xFace = Mathf.Abs(normal.x);
			float width = SetColumns(side, normal, tangent);
			AddSheets(width, xFace);
			AddLipSpray(width, xFace);
			AddDroplets(normal, tangent, xFace);
		}

		edgeMesh = new Mesh { name = "Waterfall sheet" };
		edgeMesh.SetVertices(positions);
		edgeMesh.SetUVs(0, flowCoords);
		edgeMesh.SetUVs(1, sideCoords);
		edgeMesh.SetUVs(2, pathCoords);
		edgeMesh.subMeshCount = 3;
		edgeMesh.SetTriangles(indices, 0);
		edgeMesh.SetTriangles(rearIndices, 1);
		// Optional droplets draw over the lip ribbon in the same pass.
		sprayIndices.AddRange(dropletIndices);
		edgeMesh.SetTriangles(sprayIndices, 2);
		edgeMesh.RecalculateNormals();
	}

	void OnDestroy()
	{
		WaterRenderVisibility.UnregisterWaterfall(waterfallRenderer);
		if (edgeMesh != null) Destroy(edgeMesh);
		if (foundationMesh != null) Destroy(foundationMesh);
	}
}
