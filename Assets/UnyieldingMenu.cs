using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.UI;

public class UnyieldingMenu : MonoBehaviour
{
	public GameObject content;
	public GameObject SettingsWidget;

	public void ResumeClicked()
	{
		content.SetActive(false);
	}

	public void ExitGameClicked()
	{
		Application.Quit();
	}

	public void SettingsClicked()
	{
		GameObject obj = Instantiate(SettingsWidget);
		obj.transform.SetParent(transform.parent, false);
		content.SetActive(false);
	}

	public void Update()
	{
		if (Input.GetKeyUp(KeyCode.Escape))
		{
			content.SetActive(!content.activeInHierarchy);	
		}
	}
}
