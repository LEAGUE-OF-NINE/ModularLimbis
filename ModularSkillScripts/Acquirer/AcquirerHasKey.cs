using System.Linq;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;

namespace ModularSkillScripts.Acquirer;

public class AcquirerHasKey : IModularAcquirer
{
	public int ExecuteAcquirer(ModularSA modular, string section, string circledSection, string[] circles)
	{
		List<BattleUnitModel> modelList = modular.GetTargetModelList(circles[0]);
		if (modelList.Count < 1) return -1;

		bool operator_OR = circles[1] == "OR";

		int total = 0;
		foreach (BattleUnitModel unit in modelList)
		{
			if (unit == null) continue;
			if (HasUnitKeywordOrAssociation(unit, operator_OR, [.. circles.Skip(2)])) total += 1;
		}

		return total;
	}

	public static bool HasUnitKeywordOrAssociation(BattleUnitModel targetModel, bool operator_OR, string[] keyword_s_array)
	{
		if (targetModel.IsAbnormalityOrPart)
		{
			BattleUnitModel_Abnormality_Part part = targetModel.TryCast<BattleUnitModel_Abnormality_Part>();
			if (part != null) targetModel = part.Abnormality;
		}

		List<UNIT_KEYWORD> unitKeywordList = targetModel.UnitKeywordList;
		List<UNIT_KEYWORD> associationList = targetModel.AssociationList;

		bool success = false;
		for (int i = 0; i < keyword_s_array.Length; i++)
		{
			if (Enum.TryParse(keyword_s_array[i], out UNIT_KEYWORD keyword))
			{
				success = unitKeywordList.Contains(keyword) || associationList.Contains(keyword);
				if (operator_OR == success) break;
			}
		}

		return success;
	}
}