using Il2CppSystem.Collections.Generic;

namespace ModularSkillScripts.Acquirer;

public class AcquirerSkillSlotCount : IModularAcquirer
{
	public int ExecuteAcquirer(ModularSA modular, string section, string circledSection, string[] circles)
	{
		int total = 0;
		bool countPermanent = circles.Length > 1;
		List<BattleUnitModel> modelList = modular.GetTargetModelList(circles[0]);
		if (modelList.Count < 1) return -1;
		foreach (BattleUnitModel unit in modelList)
		{
			if (unit == null) continue;

			if (countPermanent) total += unit.GetPermanentSinActionListCount();
			else total += unit.GetSinActionListCount();
		}
		return total;
	}
}
