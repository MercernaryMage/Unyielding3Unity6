using System.Collections.Generic;
using UnityEngine;
using static MapParser;

public class EmptyTile : MonoBehaviour
{
	public List<GameObject> currentTileObjects ;
	public SwatchScriptableObject swatch;
	public int x;
	public int y;
	public int seed;
	public int playerIndex = -1;
	public string mosnterName;
	public Direction direction;
	internal Tile waterPreviewTile;

	public void ChangeToTile(SwatchScriptableObject newSwatch, bool newTile)
	{
		foreach (GameObject obj in currentTileObjects)
		{
			if (obj.TryGetComponent(out GrassTileFoliage grass))
			{
				grass.SetVisible(false);
			}
			obj.transform.SetParent(null);
			Destroy(obj);
		}
		currentTileObjects.Clear();
		swatch = newSwatch;
		GameObject surface = AddObject(swatch.prefab0);
		AlignWaterPreview(surface);
		AddObject(swatch.prefab1);
		AddObject(swatch.prefab2);

		if (newTile)
		{
			seed = Random.Range(0, int.MaxValue);
		}

		if (surface != null && surface.TryGetComponent(out Tile tile))
		{
			tile.InitializeGrass(seed, new Vector2Int(x, y));
		}

		System.Random rand = new System.Random(seed);
		AutoDecorator[] autoDecs = transform.GetComponentsInChildren<AutoDecorator>();
		foreach (AutoDecorator autoDec in autoDecs)
		{
			autoDec.Set(rand);
		}
	}

	void AlignWaterPreview(GameObject surface)
	{
		waterPreviewTile = null;
		if (surface == null || !surface.TryGetComponent(out Tile tile))
		{
			return;
		}

		MeshRenderer water = tile.GetWaterRenderer();
		if (water == null)
		{
			return;
		}

		waterPreviewTile = tile;
		Vector3 position = water.transform.position;
		float tileHeight = transform.position.y;
		position.y = tileHeight + (position.y - tileHeight) * Tile.HeightScale / transform.lossyScale.y;
		water.transform.position = position;
	}

	GameObject AddObject(GameObject obj)
	{
		if (obj == null)
		{
			return null;
		}
		GameObject newObj = Instantiate(obj);
		newObj.transform.SetParent(transform);
		newObj.transform.localPosition = Vector3.zero;
		newObj.transform.localScale = new Vector3(1, 1, 1);
		foreach (Tile tile in newObj.GetComponentsInChildren<Tile>())
		{
			tile.enabled = false;
		}
		currentTileObjects.Add(newObj);
		return newObj;
	}
}
