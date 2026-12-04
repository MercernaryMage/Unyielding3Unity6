using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class BuildMenu
{
	[MenuItem("Build/Windows")]
	static void BuildWindowsAssets()
	{
		WipeStreamingAssetFolder();
		BuildPipeline.BuildAssetBundles("Assets/StreamingAssets", BuildAssetBundleOptions.None, BuildTarget.StandaloneWindows64);
	}

	[MenuItem("Build/Mac")]
	static void BuildMacAssets()
	{
		WipeStreamingAssetFolder();
		BuildPipeline.BuildAssetBundles("Assets/StreamingAssets", BuildAssetBundleOptions.None, BuildTarget.StandaloneOSX);
	}

	[MenuItem("Build/Linux")]
	static void BuildLinuxAssets()
	{
		WipeStreamingAssetFolder();
		BuildPipeline.BuildAssetBundles("Assets/StreamingAssets", BuildAssetBundleOptions.None, BuildTarget.StandaloneLinux64);
	}

	static void WipeStreamingAssetFolder()
	{
		string streamingAssetsPath = "Assets/StreamingAssets";
		if (Directory.Exists(streamingAssetsPath))
		{
			foreach (string file in Directory.GetFiles(streamingAssetsPath))
			{
				File.Delete(file);
			}
			foreach (string directory in Directory.GetDirectories(streamingAssetsPath))
			{
				Directory.Delete(directory, true);
			}
		}
		else
		{
			Directory.CreateDirectory(streamingAssetsPath);
		}
		AssetDatabase.Refresh();

		
	}
}
