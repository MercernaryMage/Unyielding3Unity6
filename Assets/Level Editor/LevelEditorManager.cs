using UnityEngine;
using TMPro;
using System.Collections.Generic;
using UnityEngine.UIElements;

public class LevelEditorManager : SceneSingleton<LevelEditorManager>
{
	public LevelEditorConfigurationManager configurationManager;
	public LevelEditorInspector inspector;
	public GameObject emptyTilePrefab;
	public TMP_InputField XDimension;
	public TMP_InputField YDimension;

	public GameObject combatWorld;

	public SwatchScriptableObject currentSwatch;

	public Transform swatchTarget;
	public GameObject swatchPrefab;
	public GameObject swatchesObject;

	public float cameraSpeed = 15;
	public float zoomSpeed = 4;
	public float minOrthographicSize = 3;
	public float maxOrthographicSize = 30;

	public List<GameObject> tiles = new List<GameObject>();
	float tileScale = 1.5f;
	float cameraHeight;
	public int mapWidth;
	public int mapHeight;

	public GameObject propsParent;

	public float doubleClickTime = .5f;

	public GameObject placementTilePrefab;

	bool placementMode;
	bool paintAllowed;
	float lastGenerateClick = -100;
	EmptyTile lastPaintedTile;

	private void Start()
	{
		cameraHeight = Camera.main.transform.position.y;

		foreach (SwatchScriptableObject swatch in SwatchRepository.Instance.GetSwatches())
		{
			GameObject obj = Instantiate(swatchPrefab);
			obj.GetComponent<SwatchDisplay>().Set(swatch);
			obj.transform.SetParent(swatchTarget);
		}
	}

	private void Update()
	{
		if (Input.GetMouseButtonDown(0))
		{
			paintAllowed = !Util.IsPointerOverUI();
			lastPaintedTile = null;
		}
		if (Input.GetMouseButtonDown(1))
		{
			EmptyTile tile = GetTile();
			if (tile != null)
			{
				inspector.Set(tile);
			}
		}

		if (Input.GetMouseButton(0) && paintAllowed && !Util.IsPointerOverUI())
		{
			Paint();
		}

		Vector3 move = Vector3.zero;

		if (Input.GetKey(KeyCode.W))
		{
			move += Camera.main.transform.up;
		}
		if (Input.GetKey(KeyCode.S))
		{
			move -= Camera.main.transform.up;
		}
		if (Input.GetKey(KeyCode.D))
		{
			move += Camera.main.transform.right;
		}
		if (Input.GetKey(KeyCode.A))
		{
			move -= Camera.main.transform.right;
		}

		if (move != Vector3.zero)
		{
			Camera.main.transform.position += move * Time.deltaTime * cameraSpeed;
			Camera.main.transform.position = new Vector3(Camera.main.transform.position.x,
														 cameraHeight,
														 Camera.main.transform.position.z);
		}

		float scroll = Input.GetAxis("Mouse ScrollWheel");
		if (scroll != 0)
		{
			Camera.main.orthographicSize = Mathf.Clamp(Camera.main.orthographicSize - scroll * zoomSpeed,
													   minOrthographicSize,
													   maxOrthographicSize);
		}
	}

	public void ClickGenerate()
	{
		if (tiles.Count > 0 && Time.time - lastGenerateClick > doubleClickTime)
		{
			lastGenerateClick = Time.time;
			Debug.Log("Double click to replace the current map");
			return;
		}

		lastGenerateClick = -100;
		Generate(System.Convert.ToInt32(XDimension.text), System.Convert.ToInt32(YDimension.text));
	}

	public void Generate(int xDim, int yDim)
	{
		foreach (GameObject tile in tiles)
		{
			Destroy(tile);
		}
		tiles.Clear();

		mapWidth = xDim;
		mapHeight = yDim;
		XDimension.text = xDim.ToString();
		YDimension.text = yDim.ToString();

		for (int y = 0; y < yDim; ++y)
		{
			for (int x = 0; x < xDim; ++x)
			{
				GameObject obj =  Instantiate(emptyTilePrefab);
				obj.transform.SetParent(combatWorld.transform);
				obj.name = $"{x}, {y}";


				obj.transform.localPosition = new Vector3(x * (tileScale + .75f), 0, y * (tileScale + .75f));
				obj.transform.localScale = Vector3.one * tileScale;

				EmptyTile emptyTile = obj.GetComponent<EmptyTile>();
				emptyTile.x = x;
				emptyTile.y = y;

				tiles.Add(obj);
			}
		}
		combatWorld.transform.localPosition = new Vector3(-2.5f, 0, -12.5f);
	}

	EmptyTile GetTile()
	{
		RaycastHit hit;
		if (!Physics.Raycast(Camera.main.ScreenPointToRay(Input.mousePosition), out hit))
		{
			return null;
		}

		EmptyTile emptyTile = hit.collider.GetComponentInParent<EmptyTile>();
		return emptyTile;
	}

	void Paint()
	{
		EmptyTile emptyTile = GetTile();
		if (emptyTile == null || emptyTile == lastPaintedTile)
		{
			return;
		}

		if (configurationManager.ClickTile(emptyTile))
		{
			paintAllowed = false;
			return;
		}

		lastPaintedTile = emptyTile;

		if (placementMode)
		{
			configurationManager.AddPlacementTile(emptyTile);
			return;
		}

		if (currentSwatch == null)
		{
			return;
		}

		emptyTile.ChangeToTile(currentSwatch, true);
		RefreshWaterAround(emptyTile);
	}

	internal void RefreshWaterAround(EmptyTile tile)
	{
		for (int y = tile.y - 1; y <= tile.y + 1; y++)
		{
			for (int x = tile.x - 1; x <= tile.x + 1; x++)
			{
				RefreshWaterAt(GetTile(x, y));
			}
		}
	}

	internal void RefreshWater()
	{
		foreach (GameObject tile in tiles)
		{
			RefreshWaterAt(tile.GetComponent<EmptyTile>());
		}
	}

	void RefreshWaterAt(EmptyTile tile)
	{
		if (tile != null && tile.waterPreviewTile != null)
		{
			tile.waterPreviewTile.SetWaterFoam(tile.x, tile.y, IsLand);
		}
	}

	bool IsLand(int x, int y)
	{
		EmptyTile tile = GetTile(x, y);
		return tile != null && tile.swatch != null && tile.swatch.prefab0 != null && tile.waterPreviewTile == null;
	}

	EmptyTile GetTile(int x, int y)
	{
		if (x < 0 || x >= mapWidth || y < 0 || y >= mapHeight)
		{
			return null;
		}

		return tiles[x + y * mapWidth].GetComponent<EmptyTile>();
	}

	public void SwatchesClicked()
	{
		swatchesObject.SetActive(!swatchesObject.activeInHierarchy);
	}

	public void EnterPlacementMode()
	{
		placementMode = true;
	}

	public void ExitPlacementMode()
	{
		placementMode = false;
	}
}
