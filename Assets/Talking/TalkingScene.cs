using System.Collections.Generic;
using UnityEngine;

public class TalkingScene
{
    int currentIndex;

	public bool Pump()
	{
		if (currentIndex == funcs.Count)
		{
			return false;
		}
		funcs[currentIndex]();
		++currentIndex;
		return true;
	}

	public virtual void RunCodePrep() { }

	protected List<System.Action> funcs = new List<System.Action>();
}
