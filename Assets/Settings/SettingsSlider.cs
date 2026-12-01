using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SettingsSlider : MonoBehaviour
{
    public string settingName;
    public Slider slider;
	public TextMeshProUGUI nameField;

	private void Awake()
	{
		slider.value = SettingDefinitions.GetSettingValueFloat(settingName);
		nameField.text = settingName;
	}

	public void valueChanged()
	{
		SettingDefinitions.SetSettingValue(settingName, slider.value.ToString());
	}
}
