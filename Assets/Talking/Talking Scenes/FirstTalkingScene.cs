using UnityEngine;

namespace TalkingScenes
{
    public class FirstTalkingScene : TalkingScene
	{
		void Func0()
		{
			TalkingControl.Instance.HideCharacter("Dane");
			TalkingControl.Instance.HideCharacter("Cotton");
			TalkingControl.Instance.SetSpeaker("David");
			TalkingControl.Instance.SetText("“Len!”");
		}

		void Func1()
		{
			TalkingControl.Instance.SetSpeaker("Lenette");
			TalkingControl.Instance.SetText("“I’m here!”");
		}

		void Func2()
		{
			TalkingControl.Instance.SetSpeaker("David");
			TalkingControl.Instance.SetText("“Where are Dane and Cotton?”");
		}

		void Func3()
		{
			TalkingControl.Instance.SetSpeaker("Lenette");
			TalkingControl.Instance.SetText("“I hear them further down the road.”");
		}

		void Func4()
		{
			TalkingControl.Instance.SetSpeaker("David");
			TalkingControl.Instance.SetText("“Let’s get to it then.”");
		}
		public override void RunCodePrep()
		{
			funcs.Add(Func0);
			funcs.Add(Func1);
			funcs.Add(Func2);
			funcs.Add(Func3);
			funcs.Add(Func4);
		}

	}
}