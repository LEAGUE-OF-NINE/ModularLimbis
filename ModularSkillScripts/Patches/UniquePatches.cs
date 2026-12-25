using BattleUI.Operation;
using HarmonyLib;
using Il2CppSystem.Collections.Generic;
using BepInEx.Unity.IL2CPP.UnityEngine;
using ModularSkillScripts.Consequence;
using Utils;
using UnitInformation.Tab;

namespace ModularSkillScripts.Patches;

public class UniquePatches
{	
[HarmonyPatch(typeof(UnitInformationDataManager),
    nameof(UnitInformationDataManager.SetData),
    typeof(UnitModel),
    typeof(UnitInformationOptionData))]
[HarmonyPostfix]
private static void Postfix_UnitInformationDataManager_SetData(
    UnitInformationDataManager __instance,
    UnitModel unitModel,
    UnitInformationOptionData optionData)
{
		if (__instance == null || unitModel == null)
			return;

		UnitDataModel instModel = __instance._unitDataModel;
		if (instModel == null || __instance._skillListData == null)
			return;

		if (instModel._passiveList != null &&
			__instance._skillListData._passiveDataList != null)
		{
			List<int> passiveIds = new List<int>();

			foreach (PassiveModel p in instModel._passiveList)
			{
				if (p != null)
					passiveIds.Add(p.GetID());
			}

			for (int i = __instance._skillListData._passiveDataList.Count - 1;
				i >= 0;
				i--)
			{
				var pb = __instance._skillListData._passiveDataList[i];

				if (pb == null ||
					pb.passiveData == null ||
					!passiveIds.Contains(pb.passiveData.GetID()))
				{
					__instance._skillListData._passiveDataList.RemoveAt(i);
				}
			}
		}
	}

	[HarmonyPatch(typeof(NewOperationController), nameof(NewOperationController.EquipDefense))]
	[HarmonyPrefix]
	private static bool Prefix_NewOperationController_EquipDefense(bool equiped, SinActionModel sinAction)
	{
		bool successSpecial = RunSpecialAction(sinAction);
		if (successSpecial) return false;
		bool successDefenseCycle = RunDefenseCycle(equiped, sinAction);
		if (successDefenseCycle)
		{
			RunDefenseSwitch(sinAction);
			ConsequenceRefreshAllSlotVisual.ActivateRefresh();
			return false;
		}
		return true;
	}
	
	[HarmonyPatch(typeof(NewOperationController), nameof(NewOperationController.EquipDefense))]
	[HarmonyPostfix]
	private static void Postfix_NewOperationController_EquipDefense(bool equiped, SinActionModel sinAction)
	{
		RunDefenseSwitch(sinAction);
	}
	
	public static bool RunSpecialAction(SinActionModel sinAction)
	{
		BattleUnitModel unit = sinAction.actionSlot.Owner;
		if (!unit.IsActionable()) return true;
		int actevent = MainClass.timingDict["SpecialAction"];
		bool success = false;
		bool refreshVisual = false;
		
		UnitSinModel sinModel = sinAction.currentSelectSin;
		BattleActionModel action = null;
		SkillModel skill = null;

		if (sinModel?.GetSkill() != null) {
			action = sinModel.GetBattleActionModel();
			skill = sinModel.GetSkill();
		}

		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				if (!Input.GetKeyInt(modsa.SpecialKey)) continue;
				modsa.modsa_buffModel = buf;
				if (modsa.modsa_luaState != null) {
					success = true;
					modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				} else {
					success = true;
					refreshVisual = true;
					modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				}
			}
		}
		
		if (skill != null) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModsaFromSkillModel(skill)) {
				if (modsa.activationTiming != actevent) continue;
				if (!Input.GetKeyInt(modsa.SpecialKey)) continue;
				if (modsa.modsa_luaState != null) {
					success = true;
					modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				} else {
					success = true;
					refreshVisual = true;
					modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				}
			}
		}
		
		foreach (PassiveModel pasmodel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				if (!Input.GetKeyInt(modsa.SpecialKey)) continue;
				modsa.modsa_passiveModel = pasmodel;
				if (modsa.modsa_luaState != null) {
					success = true;
					modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				} else {
					success = true;
					refreshVisual = true;
					modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				}
			}
		}
		foreach (EgoPassiveModel pasmodel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				if (!Input.GetKeyInt(modsa.SpecialKey)) continue;
				modsa.modsa_passiveModel = pasmodel;
				if (modsa.modsa_luaState != null) {
					success = true;
					modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				} else {
					success = true;
					refreshVisual = true;
					modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				}
			}
		}

		if (refreshVisual) VisualUpdateForSpecial();
		return success;
	}

	public static void VisualUpdateForSpecial()
	{
		BattleObjectManager objManager = SingletonBehavior<BattleObjectManager>.Instance;
		//objManager.UpdatePassiveState();
		//objManager.OnRoundStart_View_AfterChoice();
		objManager.UpdateViewState(false, false);

		//foreach (BattleUnitView unitView in objManager.GetAliveViewList()) {
		//	unitView.RefreshAppearanceRenderer(true);
		//}
	}
	
	public static bool RunDefenseCycle(bool equiped, SinActionModel sinAction)
	{
		BattleUnitModel unit = sinAction.UnitModel;
		if (unit == null || !unit.IsActionable()) return false;
		
		UnitDataModel unitData = unit.UnitDataModel;
		UnitStaticData unitStaticData = unitData?._classInfo;
		if (unitStaticData == null) return false;
		
		List<int> defID_list = unitData._defenseSkillIDList;
		int defID_count = defID_list.Count;
		if (defID_count < 2) return false; // Not enough defense skills to cycle
		
		List<UnitSinModel> currentSinList = sinAction.currentSinList;
		if (currentSinList.Count < 1) return false;
		UnitSinModel sin = currentSinList[0];
		SkillModel skill = sin.GetSkill();
		BattleActionModel action = sin.GetBattleActionModel();
		if (action == null) return false; // Please have Action
		int skillID = skill.GetID();
		if (!defID_list.Contains(skillID)) return false; // Skill is not in Defense List
		
		if (equiped) {
			if (sinAction.IsPrevSlotEgoBySwapDefense()) return false;
		}
		
		int actevent = MainClass.timingDict["DefenseCycle"];
		int overrideCycleWithPassive_skillID = 0;
		foreach (PassiveModel pasmodel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel_Fast(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = skillID;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				int checkID = modsa.valueList[9];
				if (checkID != skillID) {
					overrideCycleWithPassive_skillID = checkID;
					break;
				}
			}
		}

		if (overrideCycleWithPassive_skillID > 0) {
			ConsequenceChangeSkill.ChangeSkillOfAction(action, overrideCycleWithPassive_skillID);
			return true;
		}
		if (overrideCycleWithPassive_skillID < 0) {
			ConsequenceChangeSkill.ChangeSkillOfAction(action, defID_list[0]);
			return false;
		}
		
		List<int> ID_whitelist = new();
		foreach (string keywordName in unitStaticData.unitKeywordList) {
			if (keywordName.StartsWith("DEFENSECYCLE_")) {
				string ID_whitelist_String = keywordName.Remove(0, 13);
				foreach (string allowedIDString in ID_whitelist_String.Split('_')) {
					int ID = int.Parse(allowedIDString);
					ID_whitelist.Add(ID);
				}
				break;
			}
		}
		if (ID_whitelist.Count <= 0) return false; // No whitelist found
		
		int defenseNextCycle = 0;
		bool cycling = false;
		bool end_of_cycle = false;
		for (int i = 1; i < defID_count; i++)
		{
			int previousSkillID = defID_list[i - 1];
			if (previousSkillID == skillID) cycling = true;
			if (cycling) {
				int checkID = defID_list[i];
				if (ID_whitelist.Contains(checkID)) {
					defenseNextCycle = checkID;
					break;
				}
			}
		}

		if (defenseNextCycle < 1) // Not Found or Reached End of List
		{
			ConsequenceChangeSkill.ChangeSkillOfAction(action, defID_list[0]); // Assumes there IS a whitelist in unit.keywordlist, but failed to cycle
			return false;
		}

		ConsequenceChangeSkill.ChangeSkillOfAction(action, defenseNextCycle);
		return true;
	}
	
	public static void RunDefenseSwitch(SinActionModel sinAction)
	{
		BattleUnitModel unit = sinAction.UnitModel;
		if (unit == null || !unit.IsActionable()) return;
		
		List<UnitSinModel> currentSinList = sinAction.currentSinList;
		if (currentSinList.Count < 1) return; // No Skills? no_bitches.png
		
		UnitSinModel sin = currentSinList[0];
		SkillModel skill = sin.GetSkill();
		BattleActionModel action = sin.GetBattleActionModel();
		if (action == null) return; // Please have Action
		
		int actevent = MainClass.timingDict["DefenseSwitch"];

		foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		foreach (PassiveModel pasmodel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel_Fast(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}
}
