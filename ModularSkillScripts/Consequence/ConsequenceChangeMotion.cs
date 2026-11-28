using Il2CppSystem.Collections.Generic;
using System;

namespace ModularSkillScripts.Consequence;

public class ConsequenceChangeMotion : IModularConsequence
{

	public class MotionDetail
	{
		public MOTION_DETAIL Detail;
		public int Index;
	}

	public void ExecuteConsequence(ModularSA modular, string section, string circledSection, string[] circles)
	{
		/*MotionDetail motionDetail = new MotionDetail();
		if (!Enum.TryParse(circles[0], out motionDetail.Detail))
		{
			MainClass.LogModular($"Invalid motion detail: {circles[0]}", true);
			return;
		}
		motionDetail.Index = modular.GetNumFromParamString(circles[1]);
		modular.modsa_motionDetail = motionDetail;*/
		bool playUnit = modular.GetBoolFromParamString(circles[0]);
		if (playUnit)
		{
			if (!Enum.TryParse(circles[1], out MOTION_DETAIL motion))
			{
				MainClass.LogModular($"Invalid motion detail: {circles[1]}", true);
				return;
			}
			var targetModel = modular.GetTargetModel(circles[2]);
			var appearance = SingletonBehavior<BattleObjectManager>.Instance.GetViewAppaearance(targetModel);
			appearance.ChangeMotion(motion);

			var view = SingletonBehavior<BattleObjectManager>.Instance.GetView(targetModel);
			var unitviews = new List<BattleUnitView>();
			unitviews.Add(view);
			var viewInfo = new ViewFocusInfo(view, unitviews);
			SingletonBehavior<BattleCamManager>.Instance.AddFocusingTarget(viewInfo);
		}
		else
		{
			if (!Enum.TryParse(circles[0], out MOTION_DETAIL motionDetail))
			{
				MainClass.LogModular($"Invalid motion detail: {circles[0]}", true);  
				return;
			}
			modular.modsa_motionDetail = motionDetail;
		}
	}
}