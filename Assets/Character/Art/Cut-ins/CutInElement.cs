using System.ComponentModel.Design;
using UnityEngine;
using UnityEngine.UI;

public class CutInElement : MonoBehaviour
{
	public Image image;
	int stage = 0;
	System.Action callback;


	public void Set(Sprite s, System.Action callback)
	{
		this.callback = callback;
		image.sprite = s;
		transform.localPosition = new Vector3(-1140, 0, 0);
	}

	public void Update()
	{
		if (stage == 0)
		{
			transform.localPosition += new Vector3(2000, 0, 0) * Time.deltaTime;
			if (transform.localPosition.x >= -300)
			{
				++stage;
			}
		}
		else if (stage == 1)
		{
			transform.localPosition += new Vector3(400, 0, 0) * Time.deltaTime;
			if (transform.localPosition.x >= 300)
			{
				++stage;
			}
		}
		else if (stage == 2)
		{
			transform.localPosition += new Vector3(2000, 0, 0) * Time.deltaTime;
			if (transform.localPosition.x >= 1140)
			{
				callback();
				Destroy(gameObject);
			}
		}
	}
}
