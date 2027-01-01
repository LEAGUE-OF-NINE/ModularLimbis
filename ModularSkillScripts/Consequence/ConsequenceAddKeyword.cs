using Il2CppSystem;
using Il2CppSystem.Collections.Generic;

namespace ModularSkillScripts.Consequence;

public class ConsequenceAddKeyword : IModularConsequence
{
	public void ExecuteConsequence(ModularSA modular, string section, string circledSection, string[] circles)
	{
		List<BattleUnitModel> targetList = modular.GetTargetModelList(circles[0]);
		if (targetList.Count < 1) return;

		if (Enum.TryParse(circles[1], out UNIT_KEYWORD keyword))
		{
			bool association = circles.Length > 2 && modular.GetBoolFromParamString(circles[2]);
			bool remove = circles.Length > 3 && modular.GetBoolFromParamString(circles[3]);
			foreach (BattleUnitModel unit in targetList)
			{
				AddOrRemove(association ? unit.AssociationList : unit.UnitKeywordList, remove, keyword);
			}
		}
	}

	private static void AddOrRemove(List<UNIT_KEYWORD> keywordList, bool remove, UNIT_KEYWORD keyword)
	{
		if(remove)
		{
			for (int i = 0; i < keywordList.Count; i++)
			{
				if (keyword == keywordList[i])
				{
					keywordList.RemoveAt(i);
					break;
				}
			}
		}
		else if (!keywordList.Contains(keyword))
		{
			keywordList.Add(keyword);
		}
	}
}