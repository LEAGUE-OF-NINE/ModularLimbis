using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ModularSkillScripts.Consequence;

public class ConsequencePlayVFX : IModularConsequence
{
	public void ExecuteConsequence(ModularSA modular, string section, string circledSection, string[] circles)
	{
		var targetModel = modular.GetTargetModel(circles[0]);
		var view = SingletonBehavior<BattleObjectManager>.Instance.GetViewByUnitID(targetModel.GetUnitID());
		var vfxName = circles[1];
		vfxName = Regex.Replace(vfxName ?? "", @"^\[[^\]]*\]", "").Trim();

		var appearance = view._curAppearance;
		Transform transform = appearance.transform;
		foreach (var t in transform.GetComponentsInChildren<Transform>(true))
		{
			var transformName = Regex.Replace(t.name ?? "", @"^\[[^\]]*\]", "").Trim();
			if (transformName == vfxName)
			{
				t.gameObject.SetActive(false);
				t.gameObject.SetActive(true);
				return;
			}
		}
		

	}
}