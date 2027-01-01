using Il2CppSystem.Collections.Generic;
using Lethe.EnumInjections;
using System;

namespace ModularSkillScripts.Consequence;

public class ConsequenceEffectAbility : IModularConsequence
{
	public void ExecuteConsequence(ModularSA modular, string section, string circledSection, string[] circles)
	{
		List<BattleUnitModel> modelList = modular.GetTargetModelList(circles[0]);
		if (modelList.Count < 1) return;
		BUFF_UNIQUE_KEYWORD keyword = CustomBuffs.ParseBuffUniqueKeyword(circles[1]);
		foreach (BattleUnitModel unitModel in modelList)
		{
			BattleUnitView unitView = SingletonBehavior<BattleObjectManager>.Instance.GetView(unitModel);
			Effect_Label effectAbility = unitView.GetEffect_Ability(keyword);
			if (effectAbility == null)
			{
				if (!Enum.TryParse(circles[3], out BUFF_UNIQUE_KEYWORD keywordToCopy))
				{
					return;
				}

				effectAbility = unitView.SetEffect_Ability(keywordToCopy, true);
				unitView.RegisterEffectAbility(keyword, effectAbility);
			}
			bool active = modular.GetBoolFromParamString(circles[2]);
			effectAbility.effectObj.SetActive(false);
			effectAbility.effectObj.SetActive(active);
		}
	}
}