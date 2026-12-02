using UnityEngine;

public class CutInController : SceneSingleton<CutInController>
{
	public GameObject cutInElementPrefab;
	public Transform target;

	public void CreateCutIn(Character c, System.Action callback)
	{
		CreateCutIn(c.characterDefinition, callback);
	}

	public void CreateCutIn(CharacterScriptableObject scriptableObject, System.Action callback)
	{
		GameObject obj =  Instantiate(cutInElementPrefab);
		CutInElement element = obj.GetComponent<CutInElement>();
		obj.transform.SetParent(target);
		element.Set(scriptableObject.cutIn, callback);
	}
}
