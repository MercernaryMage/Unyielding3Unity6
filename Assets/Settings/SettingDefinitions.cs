using System.Collections.Generic;
using UnityEngine;

public class SettingDefiniton
{
    public string settingName;
    public string baseValue;
}

public static class SettingDefinitions
{
	public static List<SettingDefiniton> settings = new List<SettingDefiniton>()
	{
		new SettingDefiniton(){settingName = "Master Volume", baseValue = "1"},
		new SettingDefiniton(){settingName = "Music Volume", baseValue = "1"},
		new SettingDefiniton(){settingName = "Sound Effect Volume", baseValue = "1"},
	};

	static string GetBaseValue(string settingName)
	{
		foreach (SettingDefiniton setting in settings)
		{
			if (setting.settingName == settingName)
			{
				return setting.baseValue;
			}
		}
		Debug.LogError($"BASE SETTING NOT FOUND: {settingName}");
		return "";
	}

	public static float GetSettingValueFloat(string settingName)
	{
		return System.Convert.ToSingle(GetSettingValue(settingName));
	}

	public static string GetSettingValue(string settingName)
	{
		if (PlayerPrefs.HasKey(settingName))
		{
			return PlayerPrefs.GetString(settingName);
		}
		return GetBaseValue(settingName);
	}

	public static void SetSettingValue(string settingName, string value)
	{
		PlayerPrefs.SetString(settingName, value);
	}
}
