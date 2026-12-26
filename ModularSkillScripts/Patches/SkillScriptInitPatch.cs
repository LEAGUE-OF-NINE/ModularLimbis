using System;
using System.Linq;
using System.Runtime.InteropServices;
using BattleUI.BattleUnit;
using BepInEx.Unity.IL2CPP.UnityEngine;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem.Collections.Generic;
using Lua;
using ModularSkillScripts.Consequence;
using ModularSkillScripts.LuaIntegration;
using SD;
using Utils;
using static BattleUI.Abnormality.AbnormalityPartSkills;
using static MirrorDungeonSelectThemeUIPanel.UIResources;
using BattleUI;
using BattleUI.Operation;

namespace ModularSkillScripts.Patches;

public class SkillScriptInitPatch
{
	private static void CopyTemplateFromHere(BattleUnitModel unit, SkillModel skill, CoinModel coin, BATTLE_EVENT_TIMING timing) // DO NOT CALL THIS, COPY AS TEMPLATE
	{
		int actevent = MainClass.timingDict["YIPPEE"];
		
		// modsa.modsa_coinModel = coin; on ALL accounts if applicable. Please.
		
		// Bufs
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.Enact(unit, skill, null, null, actevent, timing);
			}
		}
		
		// Skill, then Coin
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_coinModel = coin;
			modsa.Enact(unit, skill, null, null, actevent, timing);
		}
		foreach (ModularSA modsa in GetAllModcaFromCoinModel(coin)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_coinModel = coin;
			modsa.Enact(unit, skill, null, null, actevent, timing);
		}
		
		// Passives, then EGO passives
		foreach (PassiveModel pasmodel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(unit, skill, null, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel pasmodel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(unit, skill, null, null, actevent, timing);
			}
		}
		
	}
	
	public static void SimpleEnactPassive(BattleUnitModel unitModel, SkillModel skillModel_inst, BattleActionModel selfAction, BattleActionModel oppoAction, string actevent_s, BATTLE_EVENT_TIMING timing, PassiveDetail __instance, bool resetWhenUse = false)
	{
		int actevent = MainClass.timingDict[actevent_s];
		
		foreach (PassiveModel pasmodel in __instance._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (resetWhenUse && modsa.resetWhenUse) modsa.ResetAdders(); // on-demand power adder reset (used for passives)
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(unitModel, skillModel_inst, selfAction, oppoAction, actevent, timing);
			}
		}
		foreach (EgoPassiveModel pasmodel in __instance._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (resetWhenUse && modsa.resetWhenUse) modsa.ResetAdders(); // on-demand power adder reset (used for passives)
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(unitModel, skillModel_inst, selfAction, oppoAction, actevent, timing);
			}
		}
		
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList)
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				if (resetWhenUse && modsa.resetWhenUse) modsa.ResetAdders();
				if (modsa.activationTiming != actevent) continue;
				supportPassive._script._owner = unitModel;
				modsa.Enact(unitModel, skillModel_inst, selfAction, oppoAction, actevent, timing);
			}
		}
	}
	
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.Init), new Type[] { })]
	[HarmonyPostfix]
	private static void Postfix_SkillModelInit_AddSkillScript(SkillModel __instance)
	{
		long ptr = __instance.Pointer.ToInt64();

		List<AbilityData> abilityData_list = __instance.GetSkillAbilityScript();
		for (int i = 0; i < abilityData_list.Count; i++)
		{
			AbilityData abilityData = abilityData_list[i];
			string abilityScriptname = abilityData.ScriptName;
			if (!abilityScriptname.StartsWith("Modular/")) continue;
			if (!MainClass.fakepowerEnabled && abilityScriptname.Contains("FakePower")) continue;

			bool existsAlready = false;
			if (modsaDict.ContainsKey(ptr)) {
				foreach (ModularSA existingModsa in modsaDict[ptr]) {
					if (existingModsa.originalString != abilityScriptname) continue;
					existsAlready = true;
					MainClass.LogModular(ptr + ": exists already " + abilityScriptname);
					existingModsa.ResetValueList();
					existingModsa.ResetAdders();
					existingModsa.modsa_skillModel = __instance;
					break;
				}
			}
			if (existsAlready) continue;

			var modsa = new ModularSA();
			modsa.originalString = abilityScriptname;
			modsa.modsa_skillModel = __instance;
			modsa.ptr_intlong = ptr;

			modsa.SetupModular(abilityScriptname.Remove(0, 8));
			if (!modsaDict.ContainsKey(ptr)) modsaDict.Add(ptr, new List<ModularSA>());
			modsaDict[ptr].Add(modsa);
		}
	}


	[HarmonyPatch(typeof(PassiveModel), nameof(PassiveModel.Init))]
	[HarmonyPrefix]
	private static void Prefix_PassiveModel_Init(BattleUnitModel owner, PassiveModel __instance)
	{
		if (__instance._script != null) return;

		bool isModular = false;
		List<string> requireIDList = __instance.ClassInfo.requireIDList;
		for (int i = 0; i < requireIDList.Count; i++) {
			string param = requireIDList.ToArray()[i];
			if (param.StartsWith("Modular/")) { isModular = true; break; }
		}

		if (isModular)
		{
			PassiveAbility pa = new();
			__instance._script = pa;
			pa.Init(owner, __instance.ClassInfo.attributeResonanceCondition, __instance.ClassInfo.attributeStockCondition, __instance.ClassInfo.controlValueList);
		}
	}

	[HarmonyPatch(typeof(PassiveModel), nameof(PassiveModel.Init))]
	[HarmonyPostfix]
	private static void Postfix_PassiveModel_Init(BattleUnitModel owner, PassiveModel __instance)
	{
		List<string> requireIDList = __instance.ClassInfo.requireIDList;
		for (int i = 0; i < requireIDList.Count; i++)
		{
			string param = requireIDList[i];
			if (!param.StartsWith("Modular/")) continue;

			long ptr = __instance.Pointer.ToInt64();

			var modpa = new ModularSA();
			modpa.originalString = param;
			modpa.ptr_intlong = ptr;
			modpa.passiveID = __instance.ClassInfo.ID;
			modpa.abilityMode = 2; // 2 means passive
			modpa.modsa_unitModel = owner;
			modpa.modsa_passiveModel = __instance;
			MainClass.LogModular("modPassiveAbility init: " + param);

			modpa.SetupModular(param.Remove(0, 8));
			if (!modpaDict.ContainsKey(ptr)) modpaDict.Add(ptr, new List<ModularSA>());
			modpaDict[ptr].Add(modpa);

			int actevent = MainClass.timingDict["OnInit"];
			if (modpa.activationTiming != actevent) continue;
			modpa.Enact(owner, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
	}

	[HarmonyPatch(typeof(EgoPassiveModel), nameof(EgoPassiveModel.Init))]
	[HarmonyPrefix]
	private static void Prefix_EgoPassiveModel_Init(BattleUnitModel owner, PassiveModel __instance)
	{
		if (__instance._script != null) return;

		bool isModular = false;
		List<string> requireIDList = __instance.ClassInfo.requireIDList;
		for (int i = 0; i < requireIDList.Count; i++)
		{
			string param = requireIDList.ToArray()[i];
			if (param.StartsWith("Modular/")) { isModular = true; break; }
		}

		if (isModular)
		{
			EgoPassiveAbility pa = new();
			__instance._script = pa;
			pa.Init(owner, __instance.ClassInfo.attributeResonanceCondition, __instance.ClassInfo.attributeStockCondition, __instance.ClassInfo.controlValueList);
		}
	}

	[HarmonyPatch(typeof(EgoPassiveModel), nameof(EgoPassiveModel.Init))]
	[HarmonyPostfix]
	private static void Postfix_EgoPassiveModel_Init(BattleUnitModel owner, PassiveModel __instance)
	{
		List<string> requireIDList = __instance.ClassInfo.requireIDList;
		for (int i = 0; i < requireIDList.Count; i++)
		{
			string param = requireIDList.ToArray()[i];
			if (!param.StartsWith("Modular/")) continue;

			long ptr = __instance.Pointer.ToInt64();

			var modpa = new ModularSA();
			modpa.originalString = param;
			modpa.ptr_intlong = ptr;
			modpa.passiveID = __instance.ClassInfo.ID;
			modpa.abilityMode = 2; // 2 means passive
			modpa.modsa_unitModel = owner;
			MainClass.LogModular("EgoPassiveModel init: " + param);

			modpa.SetupModular(param.Remove(0, 8));
			if (!modpaDict.ContainsKey(ptr)) modpaDict.Add(ptr, new List<ModularSA>());
			modpaDict[ptr].Add(modpa);
		}
	}

	/*
	[HarmonyPatch(typeof(EgoPassiveModel), nameof(EgoPassiveModel.Init))]
	[HarmonyPrefix]
	private static void Prefix_EgoPassiveModel_Init(BattleUnitModel owner, EgoPassiveModel __instance)
	{
		Prefix_PassiveModel_Init(owner, __instance);
	}
	[HarmonyPatch(typeof(EgoPassiveModel), nameof(EgoPassiveModel.Init))]
	[HarmonyPostfix]
	private static void Postfix_EgoPassiveModel_Init(BattleUnitModel owner, EgoPassiveModel __instance)
	{
		Postfix_PassiveModel_Init(owner, __instance);
	}
	*/
	[HarmonyPatch(typeof(CoinModel), nameof(CoinModel.Init))]
	[HarmonyPostfix]
	private static void Postfix_CoinModel_Init(CoinModel __instance)
	{
		long ptr = __instance.Pointer.ToInt64();

		List<AbilityData> abilityData_list = __instance.ClassInfo.abilityScriptList;
		foreach (AbilityData abilityData in abilityData_list)
		{
			string abilityScriptname = abilityData.ScriptName;
			if (!abilityScriptname.StartsWith("Modular/")) continue;
			
			bool dictContainsKey = modcaDict.ContainsKey(ptr);
			bool existsAlready = false;
			
			if (dictContainsKey) {
				foreach (ModularSA existingModca in modcaDict[ptr])
				{
					if (existingModca.originalString != abilityScriptname) continue;
					existsAlready = true;
					MainClass.LogModular(ptr + ": coin modca exists already " + abilityScriptname);
					existingModca.ResetValueList();
					existingModca.ResetAdders();
					break;
				}
			}
			if (existsAlready) continue;

			var modca = new ModularSA();
			modca.originalString = abilityScriptname;
			modca.ptr_intlong = ptr;
			modca.abilityMode = 1; // 1 means coin
			MainClass.LogModular("modCoinAbility init: " + abilityScriptname);
			modca.SetupModular(abilityScriptname.Remove(0, 8));
			if (!dictContainsKey) modcaDict.Add(ptr, new List<ModularSA>());
			modcaDict[ptr].Add(modca);
		}
	}


	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.Init))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_Init(BattleUnitModel owner, BuffModel __instance)
	{
		long ptr = __instance.Pointer.ToInt64();

		List<BuffAbilityStaticData> abilityData_list = __instance._buffData.list;
		for (int i = 0; i < abilityData_list.Count; i++)
		{
			BuffAbilityStaticData abilityData = abilityData_list[i];
			string abilityScriptname = abilityData.ability;
			if (!abilityScriptname.StartsWith("Modular/")) continue;
			if (!MainClass.fakepowerEnabled && abilityScriptname.Contains("FakePower")) continue;

			bool dictContainsKey = modbaDict.ContainsKey(ptr);
			bool existsAlready = false;
			if (dictContainsKey) {
				foreach (ModularSA existingModsa in modbaDict[ptr]) {
					if (existingModsa.originalString != abilityScriptname) continue;
					existsAlready = true;
					existingModsa.ResetValueList();
					existingModsa.ResetAdders();
					existingModsa.modsa_buffModel = __instance;
					break;
				}
			}
			if (existsAlready) continue;

			var modsa = new ModularSA();
			modsa.originalString = abilityScriptname;
			modsa.modsa_buffModel = __instance;
			modsa.abilityMode = 2; // 2 means passive
			modsa.ptr_intlong = ptr;

			modsa.SetupModular(abilityScriptname.Remove(0, 8));
			if (!dictContainsKey) modbaDict.Add(ptr, new List<ModularSA>());
			modbaDict[ptr].Add(modsa);
		}
	}


	private static bool capturingCopySource = false;
	private static BuffStaticData capturedCopySource = null;

	[HarmonyPatch(typeof(CollapsableSinBuff), "CopyBuffAbilityFrom")]
	[HarmonyPrefix]
	private static void Prefix_CollapsableSinBuff_CopyBuffAbilityFrom()
	{
		capturingCopySource = true;
		capturedCopySource = null;
	}

	[HarmonyPatch(typeof(BuffStaticDataList), nameof(BuffStaticDataList.GetData), new Type[] { typeof(string) })]
	[HarmonyPostfix]
	private static void Postfix_BuffStaticDataList_GetData(string __0, BuffStaticData __result)
	{
		if (!capturingCopySource || capturedCopySource != null) return;
		capturedCopySource = __result;
	}

	[HarmonyPatch(typeof(CollapsableSinBuff), "CopyBuffAbilityFrom")]
	[HarmonyPostfix]
	private static void Postfix_CollapsableSinBuff_CopyBuffAbilityFrom(CollapsableSinBuff __instance, BUFF_UNIQUE_KEYWORD keyword, ref bool __result)
	{
		BuffStaticData sourceData = capturedCopySource;
		capturingCopySource = false;
		capturedCopySource = null;
		if (sourceData == null) return;

		long ptr = __instance.Pointer.ToInt64();
		bool hasModular = false;
		bool addedNew = false;

		List<BuffAbilityStaticData> abilityData_list = sourceData.list;
		for (int i = 0; i < abilityData_list.Count; i++)
		{
			BuffAbilityStaticData abilityData = abilityData_list[i];
			string abilityScriptname = abilityData.ability;
			if (!abilityScriptname.StartsWith("Modular/")) continue;
			if (!MainClass.fakepowerEnabled && abilityScriptname.Contains("FakePower")) continue;
			hasModular = true;

			bool dictContainsKey = modbaDict.ContainsKey(ptr);
			bool existsAlready = false;
			if (dictContainsKey)
			{
				foreach (ModularSA existingModsa in modbaDict[ptr])
				{
					if (existingModsa.originalString != abilityScriptname) continue;
					existsAlready = true;
					existingModsa.ResetValueList();
					existingModsa.ResetAdders();
					existingModsa.modsa_buffModel = __instance;
					break;
				}
			}
			if (existsAlready) continue;

			var modsa = new ModularSA();
			modsa.originalString = abilityScriptname;
			modsa.modsa_buffModel = __instance;
			modsa.abilityMode = 2; // 2 means passive
			modsa.ptr_intlong = ptr;

			modsa.SetupModular(abilityScriptname.Remove(0, 8));
			if (!dictContainsKey) modbaDict.Add(ptr, new List<ModularSA>());
			modbaDict[ptr].Add(modsa);
			addedNew = true;
		}

		if (hasModular && !__result)
		{
			__result = true;
			if (addedNew) // increment copy counter (used for some other random inlined methods to consider the copy "successful")
			{
				var p = __instance.Pointer + 0xF8;
				Marshal.WriteInt32(p, Marshal.ReadInt32(p) + 1);
			}
		}
	}

	private static void ClearModularScriptDict(Dictionary<long, List<ModularSA>> dict)
	{
		foreach (long key in dict.Keys) {
			List<ModularSA> value = dict[key];
			foreach (ModularSA modular in value) modular.EraseAllData();
			value.Clear();
		}
		dict.Clear();
	}
	
	public static void ResetAllModsa()
	{
		actevent_OSA = MainClass.timingDict["OSA"];
		actevent_WH = MainClass.timingDict["WH"];
		actevent_BSA = MainClass.timingDict["BSA"];
		actevent_BWH = MainClass.timingDict["BWH"];
		ClearModularScriptDict(modsaDict);
		ClearModularScriptDict(modcaDict);
		ClearModularScriptDict(modpaDict);
		ClearModularScriptDict(modbaDict);

		MainClass.supporterPassiveList.Clear();
		MainClass.activeSupporterPassiveList.Clear();
		MainClass.SupportPasInit = false;
		unitMod_list.Clear();
		complex_lua_encounter_data.Clear();
		skillPtrsRoundStart.Clear();
		//speed_dict.Clear();
	}

	public static Dictionary<long, List<ModularSA>> modsaDict = new();
	public static Dictionary<long, List<ModularSA>> modpaDict = new();
	public static Dictionary<long, List<ModularSA>> modcaDict = new();
	public static Dictionary<long, List<ModularSA>> modbaDict = new();
	public static System.Collections.Generic.Dictionary<int, (int Min, int Max)> gateSPDict = new();
	public static Dictionary<long, ModUnitData> unitMod_list = new();
	public static LuaTable complex_lua_encounter_data = new();
	public static List<long> skillPtrsRoundStart = new();


	public static int GetModUnitData(long targetPtr_intlong, int dataID)
	{
		if (unitMod_list.ContainsKey(targetPtr_intlong)) {
			foreach (DataMod dataMod in unitMod_list[targetPtr_intlong].data_list) {
				if (dataMod.dataID != dataID) continue;
				return dataMod.dataValue;
			}
		}
		return 0;
	}
	public static void SetModUnitData(long targetPtr_intlong, int dataID, int dataValue)
	{
		bool found = false;
		if (unitMod_list.ContainsKey(targetPtr_intlong)) {
			foreach (DataMod dataMod in unitMod_list[targetPtr_intlong].data_list) {
				if (dataMod.dataID != dataID) continue;
				found = true;
				dataMod.dataValue = dataValue;
				break;
			}
			if (!found) {
				var dataMod = new DataMod();
				dataMod.dataID = dataID;
				dataMod.dataValue = dataValue;
				unitMod_list[targetPtr_intlong].data_list.Add(dataMod);
			}

			found = true;
		}

		if (!found) {
			var unitMod = new ModUnitData();
			unitMod.unitPtr_intlong = targetPtr_intlong;
			unitMod_list.Add(targetPtr_intlong, unitMod);

			var dataMod = new DataMod();
			dataMod.dataID = dataID;
			dataMod.dataValue = dataValue;
			unitMod.data_list.Add(dataMod);
		}
	}

	public static List<ModularSA> empty_modsa_list = new(); // Return this instead of initializing a new list
	
	public static List<ModularSA> GetAllModsaFromSkillModel(SkillModel skill)
	{
		long ptr_intlong = skill.Pointer.ToInt64();
		return modsaDict.TryGetValue(ptr_intlong, out List<ModularSA> value) ? value.CopyList() : empty_modsa_list;
	}
	public static List<ModularSA> GetAllModsaFromSkillModel_Fast(SkillModel skill) // Does not CopyList()
	{
		long ptr_intlong = skill.Pointer.ToInt64();
		return modsaDict.TryGetValue(ptr_intlong, out List<ModularSA> value) ? value : empty_modsa_list;
	}
	public static List<ModularSA> GetAllModcaFromCoinModel(CoinModel coinModel)
	{
		long ptr_intlong = coinModel.Pointer.ToInt64();
		return modcaDict.TryGetValue(ptr_intlong, out List<ModularSA> value) ? value.CopyList() : empty_modsa_list;
	}
	public static List<ModularSA> GetAllModpaFromPasmodel(PassiveModel passiveModel, bool checkActive = true)
	{
		if (!checkActive || passiveModel.CheckActiveCondition()) {
			long ptr_intlong = passiveModel.Pointer.ToInt64();
			if (modpaDict.TryGetValue(ptr_intlong, out List<ModularSA> value)) return value.CopyList();
		}
		return empty_modsa_list;
	}
	public static List<ModularSA> GetAllModpaFromPasmodel_Fast(PassiveModel passiveModel, bool checkActive = true) // Does not CopyList()
	{
		if (!checkActive || passiveModel.CheckActiveCondition()) {
			long ptr_intlong = passiveModel.Pointer.ToInt64();
			if (modpaDict.TryGetValue(ptr_intlong, out List<ModularSA> value)) return value;
		}
		return empty_modsa_list;
	}
	public static List<ModularSA> GetAllModpaFromPasmodelSupport(SupporterPassiveModel supporterPassiveModel)
	{
		long ptr_intlong = supporterPassiveModel.Pointer.ToInt64();
		return modpaDict.TryGetValue(ptr_intlong, out List<ModularSA> value) ? value.CopyList() : empty_modsa_list;
	}
	public static List<ModularSA> GetAllModbaFromBuffModel(BuffModel buffModel)
	{
		long ptr_intlong = buffModel.Pointer.ToInt64();
		return modbaDict.TryGetValue(ptr_intlong, out List<ModularSA> value) ? value.CopyList() : empty_modsa_list;
	}
	public static List<ModularSA> GetAllModbaFromBuffModel_Fast(BuffModel buffModel) // Does not CopyList()
	{
		long ptr_intlong = buffModel.Pointer.ToInt64();
		return modbaDict.TryGetValue(ptr_intlong, out List<ModularSA> value) ? value : empty_modsa_list;
	}

	// REAL PATCHES START HERE
	// REAL PATCHES START HERE
	// REAL PATCHES START HERE

	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnRoundStart_After_Event))]
	[HarmonyPrefix]
	private static void Prefix_PassiveDetail_OnRoundStart_After_Event(BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		BattleUnitModel unit = __instance._owner;
		if (unit == null) return;
		
		List<BattleEgoModel> egomodel_list = unit.GetEgoModelList();
		foreach (BattleEgoModel egoModel in egomodel_list)
		{
			EgoStaticData egodata = egoModel._data;
			foreach (string keyword_s in egodata.egoKeywordList)
			{
				if (!keyword_s.StartsWith("ALWAYS_")) continue;
				string passiveID_s = keyword_s.Remove(0, 7);
				if (!int.TryParse(passiveID_s, out int passiveID)) continue;
				if (passiveID <= 0) continue;
				if (unit.HasPassive(passiveID)) continue;
				unit.AddPassive(passiveID);
			}
		}
	}
	
	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnRoundStart_After_Event))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnRoundStart_After_Event(BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		foreach (long key in modpaDict.Keys) {
			List<ModularSA> value = modpaDict[key];
			foreach (ModularSA modular in value) modular.ResetAdders();
		}
		
		//Il2CppSystem.Collections.Generic.List<SupportUnitModel> supportUnitList = BattleObjectManager.Instance.GetSupportUnitModels(UNIT_FACTION.PLAYER);

		//foreach (SupportUnitModel supportUnitModel in supportUnitList) {
		//	var passiveModel = supportUnitModel.PassiveDetail;
		//	foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel)) {
		//		modpa.modsa_passiveModel = passiveModel;S
		//		modpa.Enact(__instance._owner, null, null, null, actevent, timing);
		//	}
		//}
		
		BattleUnitModel unit = __instance._owner;
		SimpleEnactPassive(unit, null, null, null, "RoundStart", timing, __instance);
		int actevent = MainClass.timingDict["RoundStart"];
		foreach (SinActionModel sinAction in unit.GetSinActionList().CopyList()) {
			foreach (UnitSinModel sinModel in sinAction.currentSinList)
			{
				SkillModel skillModel = sinModel.GetSkill();
				if (skillModel == null) continue;
				foreach (ModularSA modsa in GetAllModsaFromSkillModel(skillModel)) {
					if (modsa.activationTiming != actevent) continue;
					modsa.Enact(unit, skillModel, sinModel.GetBattleActionModel(), null, actevent, timing);
				}
			}
		}
	}
	//Context: hidden timing, won't be in the edocs, someone needed an even more delayed afterslots once so i did some serious bum activity and coroutined that shit
	// Froggo this is cinema.
	private static System.Collections.IEnumerator IAmABum()
	{
		yield return new UnityEngine.WaitForEndOfFrame();
		yield return null;
		foreach (KeyValuePair<int, BattleObjectManager.BattleUnit> allUnit in SingletonBehavior<BattleObjectManager>.Instance._allUnitDictionary)
		{
			PassiveDetail passiveDetail = allUnit.Value?.Model._passiveDetail;
			if (passiveDetail == null) continue;
			BattleUnitModel unit = passiveDetail._owner;
			if (unit == null) continue;
			
			SimpleEnactPassive(unit, null, null, null, "DelayedStart", BATTLE_EVENT_TIMING.ALL_TIMING, passiveDetail);
			int actevent = MainClass.timingDict["DelayedStart"];
			
			foreach (SinActionModel sinAction in unit.GetSinActionList())
			{
				foreach (UnitSinModel sinModel in sinAction.currentSinList)
				{
					SkillModel skillModel = sinModel.GetSkill();
					if (skillModel == null) continue;

					foreach (ModularSA modsa in GetAllModsaFromSkillModel(skillModel)) {
						if (modsa.activationTiming != actevent) continue;
						modsa.Enact(unit, skillModel, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
					}
				}
			}
		}
	}

public class CoroutineRunner : UnityEngine.MonoBehaviour
{
	public CoroutineRunner(IntPtr ptr) : base(ptr) { }

	private static CoroutineRunner _instance;

	public static CoroutineRunner Instance
	{
		get
		{
			if (_instance == null)
			{
				var go = new UnityEngine.GameObject("ImABumLowkirkenuinely");
				UnityEngine.Object.DontDestroyOnLoad(go);
				_instance = go.AddComponent<CoroutineRunner>();
			}
			return _instance;
		}
	}
}


	[HarmonyPatch(typeof(StageController), nameof(StageController.StartRoundAfterAbnormalityChoice_Init))]
	[HarmonyPostfix]
	private static void Postfix_StageController_StartRoundAfterAbnormalityChoice_Init()
	{
		CoroutineRunner.Instance.StartCoroutine(IAmABum().WrapToIl2Cpp());
		
		foreach (KeyValuePair<int, BattleObjectManager.BattleUnit> allUnit in SingletonBehavior<BattleObjectManager>.Instance._allUnitDictionary)
		{
			PassiveDetail passiveDetail = allUnit.Value?.Model._passiveDetail;
			if (passiveDetail == null) continue;
			BattleUnitModel unit = passiveDetail._owner;
			if (unit == null) continue;
			
			int actevent = MainClass.timingDict["AfterSlots"];
			int actevent_ready = MainClass.timingDict["AfterSlotsReady"];
			
			foreach (BuffModel buf in unit._buffDetail.GetActivatedBuffModelAll())
			{
				foreach (ModularSA modba in GetAllModbaFromBuffModel(buf))
				{
					if (modba.activationTiming != actevent) continue;
					modba.modsa_buffModel = buf;
					modba.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				}
			}
			
			SimpleEnactPassive(unit, null, null, null, "AfterSlots", BATTLE_EVENT_TIMING.ALL_TIMING, passiveDetail);
			
			foreach (SinActionModel sinAction in unit.GetSinActionList())
			{
				UnitSinModel readySin = sinAction.readySin;
				if (readySin != null)
				{
					SkillModel skillModel = readySin.GetSkill();
					if (skillModel != null)
					{
						foreach (ModularSA modsa in GetAllModsaFromSkillModel(skillModel))
						{
							modsa.interactionTimer = 0;
							if (modsa.activationTiming != actevent_ready) continue;
							modsa.Enact(unit, skillModel, readySin.GetBattleActionModel(), null, actevent_ready, BATTLE_EVENT_TIMING.ALL_TIMING);
						}
					}
				}
					
				foreach (UnitSinModel sinModel in sinAction.currentSinList)
				{
					SkillModel skillModel = sinModel.GetSkill();
					if (skillModel == null) continue;

					foreach (ModularSA modsa in GetAllModsaFromSkillModel(skillModel)) {
						modsa.interactionTimer = 0;
						if (modsa.activationTiming != actevent) continue;
						modsa.Enact(unit, skillModel, sinModel.GetBattleActionModel(), null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
					}
				}
			}
			
		}
	}

	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnBattleStart))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnBattleStart(BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, null, null, null, "StartBattle", timing, __instance);
	}
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnBattleStart))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnBattleStart(BATTLE_EVENT_TIMING timing, BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["StartBattleOnDashboard"];
		BattleUnitModel unit = __instance;
		
		// UnitModel.GetSinActionList gets the action list by reference from
		// what I assume to be unit._actionSlotDetail._sinActionList
		// Therefore, we must copy it.
		foreach (SinActionModel sinAction in unit.GetSinActionList().CopyList()) {
			foreach (UnitSinModel sinModel in sinAction.currentSinList) {
				if (sinModel == null) continue;
				SkillModel skill = sinModel.GetSkill();
				if (skill == null) continue;
				BattleActionModel action = sinModel._currentAction;
				
				foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
					foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
						if (modsa.activationTiming != actevent) continue;
						modsa.modsa_buffModel = buf;
						modsa.Enact(unit, skill, action, null, actevent, timing);
					}
				}
				
				foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
					if (modsa.activationTiming != actevent) continue;
					modsa.Enact(unit, skill, action, null, actevent, timing);
				}
				
				foreach (PassiveModel pasmodel in unit._passiveDetail._passivelist.CopyList()) {
					foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
						if (modsa.activationTiming != actevent) continue;
						modsa.modsa_passiveModel = pasmodel;
						modsa.Enact(unit, skill, action, null, actevent, timing);
					}
				}
				foreach (EgoPassiveModel pasmodel in unit._passiveDetail._egoPassiveList.CopyList()) {
					foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
						if (modsa.activationTiming != actevent) continue;
						modsa.modsa_passiveModel = pasmodel;
						modsa.Enact(unit, skill, action, null, actevent, timing);
					}
				}
			}
		}
	}
	
	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnStageStart))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnStageStart(BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, null, null, null, "EncounterStart", timing, __instance);
	}


	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnBattleEnd))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnBattleEnd(BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, null, null, null, "EndBattle", timing, __instance);
	}


	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnStartTurn_BeforeLog))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnStartTurnBeforeLog(BattleActionModel action, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, action.Skill, action, null, "WhenUse", timing, __instance, true);
	}


	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnStartDuel))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnStartDuel(BattleActionModel ownerAction, BattleActionModel opponentAction, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, ownerAction.Skill, ownerAction, opponentAction, "StartDuel", BATTLE_EVENT_TIMING.ON_START_DUEL, __instance);
	}
	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnWinDuel))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnWinDuel(BattleActionModel selfAction, BattleActionModel oppoAction, int parryingCount, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, selfAction.Skill, selfAction, oppoAction, "WinDuel", timing, __instance);
	}
	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnLoseDuel))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnLoseDuel(BattleActionModel selfAction, BattleActionModel oppoAction, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, selfAction.Skill, selfAction, oppoAction, "DefeatDuel", timing, __instance); ;
	}
	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnWinParrying))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnWinParrying(BattleActionModel selfAction, BattleActionModel oppoAction, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, selfAction.Skill, selfAction, oppoAction, "WinParrying", timing, __instance);
	}
	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnLoseParrying))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnLoseParryingl(BattleActionModel selfAction, BattleActionModel oppoAction, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, selfAction.Skill, selfAction, oppoAction, "DefeatParrying", timing, __instance); ;
	}


	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.BeforeAttack))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_BeforeAttack(BattleActionModel action, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, action.Skill, action, null, "BeforeAttack", timing, __instance);
	}


	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnEndTurn))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnEndTurn(BattleActionModel action, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, action.Skill, action, null, "EndSkill", timing, __instance);
	}


	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnStartBehaviour))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnStartBehaviour(BattleActionModel action, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, action.Skill, action, null, "OnStartBehaviour", timing, __instance);
	}

	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnEndBehaviour))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnEndBehaviour(BattleActionModel action, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, action.Skill, action, null, "OnEndBehaviour", timing, __instance);
	}


	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnBeforeDefense))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnBeforeDefense(BattleActionModel action, PassiveDetail __instance)
	{
		int actevent = MainClass.timingDict["BeforeDefense"];
		BattleUnitModel unit = action.Model;
		SkillModel skill = action.Skill;
		
		foreach (PassiveModel pasmodel in __instance._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		foreach (EgoPassiveModel pasmodel in __instance._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				if (modsa.activationTiming != actevent) continue;
				supportPassive._script._owner = action.Model;
				modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}

	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnDie))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnDie(BattleUnitModel killer, BattleActionModel actionOrNull, DAMAGE_SOURCE_TYPE dmgSrcType, BUFF_UNIQUE_KEYWORD keyword, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		BattleUnitModel deadUnit = __instance._owner;
		if (deadUnit.TryCast<BattleUnitModel_Abnormality_Part>() != null) return; // no parts please
		
		int actevent_OnDie = MainClass.timingDict["OnDie"];
		int actevent_OnOtherDie = MainClass.timingDict["OnOtherDie"];
		
		foreach (BuffModel buf in deadUnit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent_OnDie) continue;
				modsa.modsa_buffModel = buf;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(killer);
				modsa.modsa_killerModel = killer;
				modsa.modsa_victimModel = deadUnit;
				modsa.Enact(deadUnit, null, actionOrNull, null, actevent_OnDie, timing);
			}
		}
		
		foreach (PassiveModel pasmodel in __instance._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent_OnDie) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(killer);
				modsa.modsa_killerModel = killer;
				modsa.modsa_victimModel = deadUnit;
				modsa.Enact(deadUnit, null, actionOrNull, null, actevent_OnDie, timing);
			}
		}
		foreach (EgoPassiveModel pasmodel in __instance._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent_OnDie) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(killer);
				modsa.modsa_killerModel = killer;
				modsa.modsa_victimModel = deadUnit;
				modsa.Enact(deadUnit, null, actionOrNull, null, actevent_OnDie, timing);
			}
		}

		// onotherdie
		BattleObjectManager battleObjManager_inst = SingletonBehavior<BattleObjectManager>.Instance;
		foreach (BattleUnitModel unit in battleObjManager_inst.GetAliveListExceptSelf(deadUnit, false, false))
		{
			foreach (PassiveModel pasmodel in unit._passiveDetail._passivelist.CopyList()) {
				foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
					if (modsa.activationTiming != actevent_OnOtherDie) continue;
					modsa.modsa_passiveModel = pasmodel;
					modsa.modsa_target_list.Clear();
					modsa.modsa_target_list.Add(deadUnit);
					modsa.modsa_killerModel = killer;
					modsa.modsa_victimModel = deadUnit;
					modsa.Enact(unit, null, actionOrNull, null, actevent_OnOtherDie, timing);
				}
			}
			foreach (EgoPassiveModel pasmodel in unit._passiveDetail._egoPassiveList.CopyList()) {
				foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
					if (modsa.activationTiming != actevent_OnOtherDie) continue;
					modsa.modsa_passiveModel = pasmodel;
					modsa.modsa_target_list.Clear();
					modsa.modsa_target_list.Add(deadUnit);
					modsa.modsa_killerModel = killer;
					modsa.modsa_victimModel = deadUnit;
					modsa.Enact(unit, null, actionOrNull, null, actevent_OnOtherDie, timing);
				}
			}
		}
	}

	public static BUFF_UNIQUE_KEYWORD keyword_BufMaxStackAdder = BUFF_UNIQUE_KEYWORD.None;
	public static BUFF_UNIQUE_KEYWORD keyword_BufMaxTurnAdder = BUFF_UNIQUE_KEYWORD.None;
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.GetMaxBuffStackAdder))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_GetMaxBuffStackAdder(BUFF_UNIQUE_KEYWORD keyword, ref int __result, BattleUnitModel __instance) {
		BattleUnitModel unit = __instance;
		if (unit == null) return;
		int actevent = MainClass.timingDict["BufMaxStackAdder"];
		keyword_BufMaxStackAdder = keyword;
		
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel_Fast(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.valueList[9] = 0;
				modsa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] != 0) __result += modsa.valueList[9];
			}
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.valueList[9] = 0;
				modsa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] != 0) __result += modsa.valueList[9];
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(egoPassiveModel,false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.valueList[9] = 0;
				modsa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] != 0) __result += modsa.valueList[9];
			}
		}
	}
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.GetMaxBuffTurnAdder))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_GetMaxBuffTurnAdder(BUFF_UNIQUE_KEYWORD keyword, ref int __result, BattleUnitModel __instance) {
		BattleUnitModel unit = __instance;
		if (unit == null) return;
		int actevent = MainClass.timingDict["BufMaxTurnAdder"];
		keyword_BufMaxTurnAdder = keyword;
		
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel_Fast(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.valueList[9] = 0;
				modsa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] != 0) __result += modsa.valueList[9];
			}
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.valueList[9] = 0;
				modsa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] != 0) __result += modsa.valueList[9];
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(egoPassiveModel,false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.valueList[9] = 0;
				modsa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] != 0) __result += modsa.valueList[9];
			}
		}
	}

	[HarmonyPatch(typeof(SupporterPassiveModel), nameof(SupporterPassiveModel.OnDieOtherUnit))]
	[HarmonyPostfix]
	public static void Postfix_OnDieOtherUnit(BattleUnitModel killer, BattleUnitModel dead, BATTLE_EVENT_TIMING timing, DAMAGE_SOURCE_TYPE dmgSrcType, BUFF_UNIQUE_KEYWORD keyword)
	{
		if (dead.TryCast<BattleUnitModel_Abnormality_Part>() != null) return; // no parts please
		int actevent_OnDie = MainClass.timingDict["OnDie"];
		int actevent_OnOtherDie = MainClass.timingDict["OnOtherDie"];
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList)
		{
			List<ModularSA> modpaList = GetAllModpaFromPasmodelSupport(supportPassive);
			for (int i = 0; i < modpaList.Count; i++)
			{
				modpaList[i].modsa_target_list.Clear();
				modpaList[i].modsa_target_list.Add(dead);
				supportPassive._script._owner = killer;
				modpaList[i].Enact(killer, null, null, null, actevent_OnDie, timing);
			}
		}
		// onotherdie
		BattleObjectManager battleObjManager_inst = SingletonBehavior<BattleObjectManager>.Instance;
		foreach (BattleUnitModel unit in battleObjManager_inst.GetAliveListExceptSelf(dead, false, false))
		{

			foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList)
			{
				List<ModularSA> modpaList = GetAllModpaFromPasmodelSupport(supportPassive);
				for (int i = 0; i < modpaList.Count; i++)
				{
					modpaList[i].modsa_target_list.Clear();
					modpaList[i].modsa_target_list.Add(dead);
					supportPassive._script._owner = killer;
					modpaList[i].Enact(unit, null, null, null, actevent_OnOtherDie, timing);
				}
			}
		}
	}
	[HarmonyPatch(typeof(BattleUnitModel_Abnormality), nameof(BattleUnitModel_Abnormality.GetActionSlotAdder))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_Abnormality_GetActionSlotAdder(ref int __result, BattleUnitModel_Abnormality __instance)
	{
		foreach (PassiveModel passiveModel in __instance._passiveDetail.PassiveList.CopyList())
		{
			if (!passiveModel.CheckActiveCondition()) continue;
			long passiveModel_intlong = passiveModel.Pointer.ToInt64();
			if (!modpaDict.ContainsKey(passiveModel_intlong)) continue;
			foreach (ModularSA modpa in modpaDict[passiveModel_intlong]) __result += modpa.slotAdder;
		}
		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail.EgoPassiveList.CopyList())
		{
			if (!egoPassiveModel.CheckActiveCondition()) continue;
			long passiveModel_intlong = egoPassiveModel.Pointer.ToInt64();
			if (!modpaDict.ContainsKey(passiveModel_intlong)) continue;
			foreach (ModularSA modpa in modpaDict[passiveModel_intlong]) __result += modpa.slotAdder;
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnBreakTarget))]
	[HarmonyPostfix]
	public static void Postfix_SkillModel_OnBreakTarget(BattleActionModel action,
		CoinModel coinOrNull,
		BattleUnitModel target,
		DAMAGE_SOURCE_TYPE dmgSrcType,
		BATTLE_EVENT_TIMING timing,
		SkillModel __instance)
	{
		int actevent = MainClass.timingDict["SkillStaggerVictim"];

		BattleUnitModel attacker = action._model;
		
		foreach (BuffModel buf in attacker.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.modsa_coinModel = coinOrNull;
				modsa.modsa_victimModel = target;
				modsa.Enact(attacker, __instance, action, null, actevent, timing);
			}
		}
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(__instance)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_coinModel = coinOrNull;
			modsa.modsa_victimModel = target;
			modsa.Enact(attacker, __instance, action, null, actevent, timing);
		}

		if (coinOrNull != null)
		{
			foreach (ModularSA modsa in GetAllModcaFromCoinModel(coinOrNull)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coinOrNull;
				modsa.modsa_victimModel = target;
				modsa.Enact(attacker, __instance, action, null, actevent, timing);
			}
		}
		
		
		// Passives, then EGO passives
		foreach (PassiveModel pasmodel in attacker._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_coinModel = coinOrNull;
				modsa.modsa_victimModel = target;
				modsa.Enact(attacker, __instance, action, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel pasmodel in attacker._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_coinModel = coinOrNull;
				modsa.modsa_victimModel = target;
				modsa.Enact(attacker, __instance, action, null, actevent, timing);
			}
		}
		
	}

	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnBreak))]
	[HarmonyPostfix]
	public static void Postfix_BattleUnitModel_OnBreak(BATTLE_EVENT_TIMING timing,
		BattleUnitModel attackerOrNull,
		BattleActionModel actionOrNull,
		DAMAGE_SOURCE_TYPE dmgSrcType,
		bool isBreakForcely,
		BattleUnitModel __instance)
	{
		int actevent_OnBreak = MainClass.timingDict["OnBreak"];
		int actevent_OnOtherBreak = MainClass.timingDict["OnOtherBreak"];
		BattleUnitModel brokeUnit = __instance;
		foreach (PassiveModel passiveModel in __instance._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modpa.activationTiming != actevent_OnBreak) continue;
				modpa.modsa_passiveModel = passiveModel;
				modpa.modsa_killerModel = attackerOrNull;
				modpa.Enact(brokeUnit, null, null, null, actevent_OnBreak, timing);
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail.EgoPassiveList.CopyList())
		{
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modpa.activationTiming != actevent_OnBreak) continue;
				modpa.modsa_passiveModel = egoPassiveModel;
				modpa.modsa_killerModel = attackerOrNull;
				modpa.Enact(brokeUnit, null, null, null, actevent_OnBreak, timing);
			}
		}

		// onotherbreak
		BattleObjectManager battleObjManager_inst = SingletonBehavior<BattleObjectManager>.Instance;
		foreach (BattleUnitModel unit in battleObjManager_inst.GetAliveListExceptSelf(brokeUnit, false, true))
		{
			foreach (PassiveModel passiveModel in unit._passiveDetail.PassiveList.CopyList())
			{
				foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel))
				{
					if (modpa.activationTiming != actevent_OnOtherBreak) continue;
					modpa.modsa_passiveModel = passiveModel;
					modpa.modsa_killerModel = attackerOrNull;
					modpa.modsa_victimModel = brokeUnit;
					modpa.modsa_target_list.Clear();
					modpa.modsa_target_list.Add(brokeUnit);
					modpa.Enact(unit, null, null, null, actevent_OnOtherBreak, timing);
				}
			}
			foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail.EgoPassiveList.CopyList())
			{
				foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false))
				{
					if (modpa.activationTiming != actevent_OnOtherBreak) continue;
					modpa.modsa_passiveModel = egoPassiveModel;
					modpa.modsa_killerModel = attackerOrNull;
					modpa.modsa_victimModel = brokeUnit;
					modpa.modsa_target_list.Clear();
					modpa.modsa_target_list.Add(brokeUnit);
					modpa.Enact(unit, null, null, null, actevent_OnOtherBreak, timing);
				}
			}
		}
		
		// Support Passive
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList)
		{
			List<ModularSA> modpaList = GetAllModpaFromPasmodelSupport(supportPassive);
			for (int i = 0; i < modpaList.Count; i++)
			{
				supportPassive._script._owner = brokeUnit;
				modpaList[i].Enact(brokeUnit, null, null, null, actevent_OnBreak, timing);
			}
		}
		// onotherbreak
		foreach (BattleUnitModel unit in battleObjManager_inst.GetAliveListExceptSelf(brokeUnit, false, false))
		{

			foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList)
			{
				List<ModularSA> modpaList = GetAllModpaFromPasmodelSupport(supportPassive);
				for (int i = 0; i < modpaList.Count; i++)
				{
					ModularSA modsa = modpaList[i];
					if (modsa.activationTiming != actevent_OnOtherBreak) continue;
					modsa.modsa_target_list.Clear();
					modsa.modsa_target_list.Add(brokeUnit);
					supportPassive._script._owner = unit;
					modsa.modsa_killerModel = attackerOrNull;
					modsa.modsa_victimModel = brokeUnit;
					modsa.Enact(unit, null, null, null, actevent_OnOtherBreak, timing);
				}
			}
		}
	}


	public static BUFF_UNIQUE_KEYWORD onusebuf_keyword = BUFF_UNIQUE_KEYWORD.None;
	public static int onusebuf_stack = 0;
	public static int onusebuf_turn = 0;
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnUseBuff))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_RightAfterGetAnyBuffMT(BUFF_UNIQUE_KEYWORD keyword, int stack, int turn, BATTLE_EVENT_TIMING timing, BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["OnUseBuff"];

		onusebuf_keyword = keyword;
		onusebuf_stack = stack;
		onusebuf_turn = turn;

		foreach (BuffModel buf in __instance._buffDetail.GetActivatedBuffModelAll())
		{
			foreach (ModularSA modba in GetAllModbaFromBuffModel(buf))
			{
				if (modba.activationTiming != actevent) continue;
				modba.modsa_buffModel = buf;
				modba.Enact(__instance, null, null, null, actevent, timing);
			}
		}
		
		foreach (PassiveModel passiveModel in __instance._passiveDetail.PassiveList.CopyList())
		{
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modpa.activationTiming != actevent) continue;
				modpa.modsa_passiveModel = passiveModel;
				modpa.Enact(__instance, null, null, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail.EgoPassiveList.CopyList())
		{
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modpa.activationTiming != actevent) continue;
				modpa.modsa_passiveModel = egoPassiveModel;
				modpa.Enact(__instance, null, null, null, actevent, timing);
			}
		}
	}

	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnVibrationExplosionOtherUnit))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnVibrationExplosionOtherUnit(BattleUnitModel explodedUnit, BattleUnitModel giverOrNull, BattleActionModel actionOrNull, ABILITY_SOURCE_TYPE abilitySrc, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		BattleUnitModel unit = __instance._owner;
		if (unit == null) return;
		int actevent = MainClass.timingDict["OnOtherBurst"];
		
		foreach (PassiveModel passiveModel in __instance.PassiveList.CopyList())
		{
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modpa.activationTiming != actevent) continue;
				modpa.modsa_passiveModel = passiveModel;
				modpa.modsa_target_list.Clear();
				modpa.modsa_target_list.Add(explodedUnit);
				modpa.modsa_killerModel = giverOrNull;
				modpa.Enact(unit, null, actionOrNull, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in __instance.EgoPassiveList.CopyList())
		{
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modpa.activationTiming != actevent) continue;
				modpa.modsa_passiveModel = egoPassiveModel;
				modpa.modsa_target_list.Clear();
				modpa.modsa_target_list.Add(explodedUnit);
				modpa.modsa_killerModel = giverOrNull;
				modpa.Enact(unit, null, actionOrNull, null, actevent, timing);
			}
		}
		
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList)
		{
			List<ModularSA> modpaList = GetAllModpaFromPasmodelSupport(supportPassive);
			for (int i = 0; i < modpaList.Count; i++)
			{
				ModularSA modpa = modpaList[i];
				if (modpa.activationTiming != actevent) continue;
				modpa.modsa_target_list.Clear();
				modpa.modsa_target_list.Add(explodedUnit);
				modpa.modsa_killerModel = giverOrNull;
				supportPassive._script._owner = unit;
				modpa.Enact(unit, null, actionOrNull, null, actevent, timing);
			}
		}
	}

	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnDiscardSin))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnDiscardSin(UnitSinModel sin, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, sin.GetSkill(), sin._currentAction, null, "OnDiscard", timing, __instance);
	}

	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.ChangeTakeDamage))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_ChangeTakeDamage(
		BattleActionModel attackActionOrNull,
		CoinModel coinOrNull,
		int resultDmg,
		DAMAGE_SOURCE_TYPE dmgSrcType,
		BUFF_UNIQUE_KEYWORD keyword,
		BATTLE_EVENT_TIMING timing,
		int preCalculatedDmg,
		BattleUnitModel __instance,
		ref int __result)
	{
		int actevent_ChangeTakeDamage = MainClass.timingDict["ChangeTakeDamage"];

		foreach (BuffModel buf in __instance.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent_ChangeTakeDamage) continue;
				modsa.modsa_buffModel = buf;
				modsa.modsa_coinModel = coinOrNull;
				
				if (modsa.modsa_luaState != null) {
					bool has = modsa.modsa_luaState.Environment.TryGetValue("PacketChangeTakeDamage", out LuaValue packet_lua);
					PacketChangeTakeDamage packet = null;
					if (has) {
						packet = packet_lua.Read<PacketChangeTakeDamage>();
					} else {
						packet = new();
						modsa.modsa_luaState.Environment["PacketChangeTakeDamage"] = packet;
					}
					packet.action = attackActionOrNull;
					packet.coin = coinOrNull;
					packet.resultDmg = resultDmg;
					packet.preCalculatedDmg = preCalculatedDmg;
					packet.dmgSrcType = dmgSrcType;
					packet.keyword = keyword;
					packet.postfix_dmg = __result;
					modsa.Enact(__instance, null, null, null, actevent_ChangeTakeDamage, timing);
					__result = packet.postfix_dmg;
				} else {
					modsa.ischangedamagetaken = false;
					modsa.changedamagetaken = 0;
					modsa.lastFinalDmg = __result;
					modsa.changedamage_source = dmgSrcType;
					modsa.Enact(__instance, null, null, attackActionOrNull, actevent_ChangeTakeDamage, timing);
					if (modsa.ischangedamagetaken) __result = modsa.changedamagetaken;
				}
			}
		}
		
		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent_ChangeTakeDamage) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.modsa_coinModel = coinOrNull;
				
				if (modsa.modsa_luaState != null) {
					bool has = modsa.modsa_luaState.Environment.TryGetValue("PacketChangeTakeDamage", out LuaValue packet_lua);
					PacketChangeTakeDamage packet = null;
					if (has) packet = packet_lua.Read<PacketChangeTakeDamage>();
					else {
						packet = new();
						modsa.modsa_luaState.Environment["PacketChangeTakeDamage"] = packet;
					}
					packet.action = attackActionOrNull;
					packet.coin = coinOrNull;
					packet.resultDmg = resultDmg;
					packet.preCalculatedDmg = preCalculatedDmg;
					packet.dmgSrcType = dmgSrcType;
					packet.keyword = keyword;
					packet.postfix_dmg = __result;
					modsa.Enact(__instance, null, null, null, actevent_ChangeTakeDamage, timing);
					__result = packet.postfix_dmg;
				} else {
					modsa.ischangedamagetaken = false;
					modsa.changedamagetaken = 0;
					modsa.lastFinalDmg = __result;
					modsa.changedamage_source = dmgSrcType;
					modsa.Enact(__instance, null, null, attackActionOrNull, actevent_ChangeTakeDamage, timing);
					if (modsa.ischangedamagetaken) __result = modsa.changedamagetaken;
				}
				
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent_ChangeTakeDamage) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.modsa_coinModel = coinOrNull;
				
				if (modsa.modsa_luaState != null) {
					bool has = modsa.modsa_luaState.Environment.TryGetValue("PacketChangeTakeDamage", out LuaValue packet_lua);
					PacketChangeTakeDamage packet = null;
					if (has) packet = packet_lua.Read<PacketChangeTakeDamage>();
					else {
						packet = new();
						modsa.modsa_luaState.Environment["PacketChangeTakeDamage"] = packet;
					}
					packet.action = attackActionOrNull;
					packet.coin = coinOrNull;
					packet.resultDmg = resultDmg;
					packet.preCalculatedDmg = preCalculatedDmg;
					packet.dmgSrcType = dmgSrcType;
					packet.keyword = keyword;
					packet.postfix_dmg = __result;
					modsa.Enact(__instance, null, null, null, actevent_ChangeTakeDamage, timing);
					__result = packet.postfix_dmg;
				} else {
					modsa.ischangedamagetaken = false;
					modsa.changedamagetaken = 0;
					modsa.lastFinalDmg = __result;
					modsa.changedamage_source = dmgSrcType;
					modsa.Enact(__instance, null, null, attackActionOrNull, actevent_ChangeTakeDamage, timing);
					if (modsa.ischangedamagetaken) __result = modsa.changedamagetaken;
				}
			}
		}

	}
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.ChangeAttackDamage))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_ChangeAttackDamage(
		BattleActionModel action,
		BattleUnitModel target,
		CoinModel coin,
		int resultDmg,
		ref bool isCritical,
		BATTLE_EVENT_TIMING timing,
		BattleUnitModel __instance,
		ref int __result)
	{
		int finalDmgChange = __result;
		int actevent = MainClass.timingDict["ChangeAttackDamage"];
		SkillModel skill = action._skill;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill))
		{
			if (modsa.activationTiming != actevent) continue;
			modsa.valueList[9] = finalDmgChange;
			modsa.modsa_coinModel = coin;
			modsa.wasCrit = isCritical;
			modsa.modsa_target_list.Clear();
			modsa.modsa_target_list.Add(target);
			modsa.modsa_victimModel = target;
			modsa.Enact(__instance, skill, action, null, actevent, timing);
			finalDmgChange = modsa.valueList[9];
		}
		
		foreach (ModularSA modsa in GetAllModcaFromCoinModel(coin))
		{
			if (modsa.activationTiming != actevent) continue;
			modsa.valueList[9] = finalDmgChange;
			modsa.modsa_coinModel = coin;
			modsa.wasCrit = isCritical;
			modsa.modsa_target_list.Clear();
			modsa.modsa_target_list.Add(target);
			modsa.modsa_victimModel = target;
			modsa.Enact(__instance, skill, action, null, actevent, timing);
			finalDmgChange = modsa.valueList[9];
		}
		
		foreach (BuffModel buf in __instance.GetActivatedBuffModels())
		{
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = finalDmgChange;
				modsa.modsa_buffModel = buf;
				modsa.modsa_coinModel = coin;
				modsa.wasCrit = isCritical;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(target);
				modsa.modsa_victimModel = target;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
				finalDmgChange = modsa.valueList[9];
			}
		}
		
		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = finalDmgChange;
				modsa.modsa_passiveModel = passiveModel;
				modsa.modsa_coinModel = coin;
				modsa.wasCrit = isCritical;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(target);
				modsa.modsa_victimModel = target;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
				finalDmgChange = modsa.valueList[9];
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = finalDmgChange;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.modsa_coinModel = coin;
				modsa.wasCrit = isCritical;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(target);
				modsa.modsa_victimModel = target;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
				finalDmgChange = modsa.valueList[9];
			}
		}

		__result = finalDmgChange;
	}


	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnAddShield))]
	[HarmonyPostfix]
	public static void Postfix_BattleUnitModel_OnAddShield(
		BATTLE_EVENT_TIMING timing, int value,
		BattleUnitModel __instance)
	{
		BattleUnitModel_OnChangeShield(__instance, value, timing);
	}
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnReduceShield))]
	[HarmonyPostfix]
	public static void Postfix_BattleUnitModel_OnReduceShield(
		BATTLE_EVENT_TIMING timing,
		int old,
		int value,
		BattleUnitModel attackerOrNull,
		BattleUnitModel __instance)
	{
		int shield_diff = value - old;
		BattleUnitModel_OnChangeShield(__instance, shield_diff, timing);
	}
	
	public static void BattleUnitModel_OnChangeShield(
		BattleUnitModel unit, int shield_diff, BATTLE_EVENT_TIMING timing)
	{
		int actevent = MainClass.timingDict["AfterChangeShield"];
		
		foreach (BuffModel buf in unit.GetActivatedBuffModels())
		{
			foreach (ModularSA modba in GetAllModbaFromBuffModel(buf))
			{
				if (modba.activationTiming != actevent) continue;
				modba.valueList[9] = shield_diff;
				modba.modsa_buffModel = buf;
				modba.Enact(unit, null, null, null, actevent, timing);
			}
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail.PassiveList.CopyList())
		{
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modpa.activationTiming != actevent) continue;
				modpa.valueList[9] = shield_diff;
				modpa.modsa_passiveModel = passiveModel;
				modpa.Enact(unit, null, null, null, actevent, timing);
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail.EgoPassiveList.CopyList())
		{
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modpa.activationTiming != actevent) continue;
				modpa.valueList[9] = shield_diff;
				modpa.modsa_passiveModel = egoPassiveModel;
				modpa.Enact(unit, null, null, null, actevent, timing);
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnChangeHp))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnChangeHP(
		int oldHp,
		int newHp,
		DAMAGE_SOURCE_TYPE dmgSrcType,
		BATTLE_EVENT_TIMING timing,
		BattleUnitModel attackerOrNull,
		BattleActionModel actionOrNull,
		BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["AfterChangeHP"];
		int hpdiff = newHp - oldHp;
		
		foreach (BuffModel buf in __instance.GetActivatedBuffModels())
		{
			foreach (ModularSA modba in GetAllModbaFromBuffModel(buf))
			{
				if (modba.activationTiming != actevent) continue;
				modba.valueList[9] = hpdiff;
				modba.modsa_buffModel = buf;
				modba.Enact(__instance, null, null, actionOrNull, actevent, timing);
			}
		}
		
		foreach (PassiveModel passiveModel in __instance._passiveDetail.PassiveList.CopyList())
		{
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modpa.activationTiming != actevent) continue;
				modpa.valueList[9] = hpdiff;
				modpa.modsa_passiveModel = passiveModel;
				modpa.Enact(__instance, null, null, actionOrNull, actevent, timing);
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail.EgoPassiveList.CopyList())
		{
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modpa.activationTiming != actevent) continue;
				modpa.valueList[9] = hpdiff;
				modpa.modsa_passiveModel = egoPassiveModel;
				modpa.Enact(__instance, null, null, actionOrNull, actevent, timing);
			}
		}
	}
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.ChangeMpDamage))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_ChangeMpDamage(
		int resultDmg,
		BattleActionModel actionOrNull,
		BASE_MENTAL_CONDITION mentalConditionOrNone,
		BUFF_UNIQUE_KEYWORD keywordOrNone,
		AbilityBase abilityOrNull,
		BATTLE_EVENT_TIMING timing,
		ref int __result,
		BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["OverwriteMPDMG"];
		
		int mental_int = (int)mentalConditionOrNone;
		int keyword_int = (int)keywordOrNone;
		int ability_int = abilityOrNull == null ? 0 : 1;
		foreach (BuffModel buf in __instance.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.valueList[9] = __result;
				modsa.valueList[8] = mental_int;
				modsa.valueList[7] = keyword_int;
				modsa.valueList[6] = ability_int;
				modsa.Enact(__instance, null, actionOrNull, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.valueList[9];
			}
		}
		
		foreach (PassiveModel passiveModel in __instance._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.valueList[9] = __result;
				modsa.valueList[8] = mental_int;
				modsa.valueList[7] = keyword_int;
				modsa.valueList[6] = ability_int;
				modsa.Enact(__instance, null, actionOrNull, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.valueList[9];
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail.EgoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.valueList[9] = __result;
				modsa.valueList[8] = mental_int;
				modsa.valueList[7] = keyword_int;
				modsa.valueList[6] = ability_int;
				modsa.Enact(__instance, null, actionOrNull, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.valueList[9];
			}
		}
	}
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.ChangeMp))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_ChangeMp(
		ref int __result,
		BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["OverwriteChangeMP"];
		
		foreach (BuffModel buf in __instance.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel_Fast(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.valueList[9] = __result;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.valueList[9];
			}
		}
		
		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.valueList[9] = __result;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.valueList[9];
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.valueList[9] = __result;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.valueList[9];
			}
		}
	}


	public static void PatchGateSPChangeStat(Harmony harmony)
	{
		var prefix = new HarmonyMethod(typeof(SkillScriptInitPatch), nameof(Prefix_ChangeStat_ChangeMp));
		var postfix = new HarmonyMethod(typeof(SkillScriptInitPatch), nameof(Postfix_ChangeStat_ChangeMp));
		var hooked = new System.Collections.Generic.Dictionary<IntPtr, System.Type>();
		System.Type[] types = { typeof(ChangeStatIncludeMp), typeof(ChangeStatExceptMp), typeof(ChangeStatPart), typeof(ChangeStatPlayer) };

		foreach (var t in types)
		{
			var method = AccessTools.DeclaredMethod(t, nameof(ChangeStat.ChangeMp));
			if (method == null) { MainClass.Logg.LogWarning($"[GateSP] {t.Name}.ChangeMp not found, skipping"); continue; }

			IntPtr native = GetNativeMethodPointer(method);
			if (native == IntPtr.Zero) { MainClass.Logg.LogWarning($"[GateSP] {t.Name}.ChangeMp has no native pointer, skipping"); continue; }

			if (hooked.TryGetValue(native, out var sharedWith))
			{
				MainClass.Logg.LogInfo($"[GateSP] {t.Name}.ChangeMp shares native code 0x{native.ToInt64():X} with {sharedWith.Name}.ChangeMp, not hooking it twice");
				continue;
			}

			hooked[native] = t;
			harmony.Patch(method, prefix: prefix, postfix: postfix);
		}
	}

	static unsafe IntPtr GetNativeMethodPointer(System.Reflection.MethodBase method)
	{
		var field = Il2CppInterop.Common.Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(method);
		if (field == null) return IntPtr.Zero;
		var info = (IntPtr)field.GetValue(null);
		if (info == IntPtr.Zero) return IntPtr.Zero;
		return Il2CppInterop.Runtime.Runtime.UnityVersionHandler
			.Wrap((Il2CppInterop.Runtime.Runtime.Il2CppMethodInfo*)info).MethodPointer;
	}

	const int MaxChangeMpDepth = 32;
	[ThreadStatic] static int changeMpDepth;
	static bool loggedChangeMpLoop;

	static bool Prefix_ChangeStat_ChangeMp(ChangeStat __instance, ref int newMp)
	{
		changeMpDepth++;
		if (changeMpDepth > MaxChangeMpDepth)
		{
			if (!loggedChangeMpLoop)
			{
				loggedChangeMpLoop = true;
				MainClass.Logg.LogError($"[GateSP] ChangeMp recursed past {MaxChangeMpDepth} levels on {__instance.GetType().Name} (newMp={newMp}); skipping to avoid a stack overflow");
			}
			return false;
		}
		ClampChangeStat(__instance, ref newMp);
		return true;
	}

	static void Postfix_ChangeStat_ChangeMp() => changeMpDepth--;

	static void ClampChangeStat(ChangeStat cs, ref int newMp)
	{
		var u = cs._targetModel;
		if (u == null) return;

		int id = u.InstanceID;
		if (!gateSPDict.TryGetValue(id, out var g))
		{
			return;
		}
		if (g.Min > g.Max)
		{
			//GateSPDebugPatches.Log($"yo nigga {u.GetUnitID()}#{id} ClampChangeStat got skipped bcuz of invalid gate=[{g.Min},{g.Max}]");
			return;
		}
		int before = newMp;
		if (newMp > g.Max) newMp = g.Max;
		if (newMp < g.Min) newMp = g.Min;
		//GateSPDebugPatches.Log($"{u.GetUnitID()}#{id} ClampChangeStat[{cs.GetType().Name}] curMp={u.Mp} newMp {before} -> {newMp} gate=[{g.Min},{g.Max}]{(before != newMp ? " CLAMPED" : "")}");
	}

	//[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.ModifyMpChangeValue))]
	//[HarmonyPostfix]
	//static void Postfix_GateSP(BattleUnitModel __instance, int oldMp, int newMp, ref int changedNewMp)
	//{
	//	if (!gateSPDict.TryGetValue(__instance.InstanceID, out var g)) return;
	//	if (changedNewMp < oldMp && changedNewMp < g.Min) changedNewMp = Math.Min(oldMp, g.Min); 
	//	if (changedNewMp > oldMp && changedNewMp > g.Max) changedNewMp = Math.Max(oldMp, g.Max);
	//}



	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnChangeMp))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnChangeMp(
		int oldMp, int newMp, BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["AfterChangeSanity"];
		int mpdiff = newMp - oldMp;
		
		foreach (BuffModel buf in __instance.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = mpdiff;
				modsa.modsa_buffModel = buf;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (PassiveModel passiveModel in __instance._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = mpdiff;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail.EgoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = mpdiff;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.GetCoinProb), new Type[] { typeof(BattleUnitModel), typeof(CoinModel), typeof(float), typeof(BattleActionModel) })]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_GetProb(
		BattleUnitModel unit,
		CoinModel coinOrNull,
		float defaultProb,
		BattleActionModel actionOrNull,
		ref float __result, SkillModel __instance)
	{
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel_Fast(buf)) {
				int check = modsa.headsChanceAdder;
				if (check != 0) __result += (float)check * 0.01f;
			}
		}

		if (coinOrNull != null)
		{
			foreach (ModularSA modsa in GetAllModcaFromCoinModel(coinOrNull)) {
				int check = modsa.headsChanceAdder;
				if (check != 0) __result += (float)check * 0.01f;
			}
		}
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel_Fast(__instance)) {
			int check = modsa.headsChanceAdder;
			if (check != 0) __result += (float)check * 0.01f;
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				int check = modsa.headsChanceAdder;
				if (check != 0) __result += (float)check * 0.01f;
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(egoPassiveModel, false)) {
				int check = modsa.headsChanceAdder;
				if (check != 0) __result += (float)check * 0.01f;
			}
		}
	}
	
	/*
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.GetForcedCoinResultOnAction))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_GetForcedCoinResultOnAction(
		BattleActionModel action, ref COIN_RESULT __result, BattleUnitModel __instance)
	{
		if (__result != COIN_RESULT.NONE) return;
		BattleUnitModel unit = __instance;
		if (unit == null) return;
		if (unit.TryCast<BattleUnitModel_Abnormality>() != null) return; //no cores please
		SkillModel skill = action._skill;
		if (skill == null) return;
		
		int actevent = MainClass.timingDict["TryForcedCoinResult"];
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel_Fast(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.valueList[9] = -1;
			modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			int check = modsa.valueList[9];
			if (check > -1) {
				__result = check == 0 ? COIN_RESULT.TAIL : COIN_RESULT.HEAD;
				return;
			}
		}

		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = -1;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				int check = modsa.valueList[9];
				if (check > -1) {
					__result = check == 0 ? COIN_RESULT.TAIL : COIN_RESULT.HEAD;
					return;
				}
			}
		}
		
		if (unit.IsAbnormalityOrPart)
		{
			BattleUnitModel_Abnormality_Part part = __instance.TryCast<BattleUnitModel_Abnormality_Part>();
			if (part != null) {
				unit = part._abnormality;
				foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
					foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
						if (modsa.activationTiming != actevent) continue;
						modsa.valueList[9] = -1;
						modsa.modsa_passiveModel = passiveModel;
						modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
						int check = modsa.valueList[9];
						if (check > -1) {
							__result = check == 0 ? COIN_RESULT.TAIL : COIN_RESULT.HEAD;
							return;
						}
					}
				}
			}
		}
	}*/
	
	//[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.GetSinBuffDamageMultiplier))]
	//[HarmonyPostfix]
	//private static void Postfix_BattleUnitModel_GetSinBuffDamageMultiplier(
	//	BUFF_UNIQUE_KEYWORD keyword,
	//	BattleUnitModel __instance,
	//	ref float __result)
	//{
	//	int actevent_ChangeSinBuffDamage = MainClass.timingDict["ChangeSinBuffDamage"];

	//	foreach (PassiveModel passiveModel in __instance._passiveDetail.PassiveList.CopyList())
	//	{
	//		foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel, false))
	//		{
	//			//if (modpa.activationTiming != actevent_ChangeTakeDamage) continue;
	//			//BUFF_UNIQUE_KEYWORD trigger = modpa.keywordTrigger;
	//			//if ((trigger != BUFF_UNIQUE_KEYWORD.None) && (trigger != keyword))
	//			//	continue;
	//			modpa.modsa_passiveModel = passiveModel;
	//			modpa.Enact(__instance, null, null, null, actevent_ChangeSinBuffDamage, BATTLE_EVENT_TIMING.ALL_TIMING);
	//			__result *= modpa.sinbuffmult / 100;
	//		}
	//	}

	//	foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail.EgoPassiveList.CopyList())
	//	{
	//		foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel, false))
	//		{
	//			//if (modpa.activationTiming != actevent_ChangeTakeDamage) continue;
	//			//BUFF_UNIQUE_KEYWORD trigger = modpa.keywordTrigger;
	//			//if ((trigger != BUFF_UNIQUE_KEYWORD.None) && (trigger != keyword))
	//			//	continue;
	//			modpa.modsa_passiveModel = passiveModel;
	//			modpa.Enact(__instance, null, null, null, actevent_ChangeSinBuffDamage, BATTLE_EVENT_TIMING.ALL_TIMING);
	//			__result *= modpa.sinbuffmult / 100;
	//		}
	//	}
	//}


	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.CheckImmortal))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_CheckImmortal(BATTLE_EVENT_TIMING timing, int newHp, bool isInstantDeath, ref bool __result, BattleUnitModel __instance)
	{
		if (isInstantDeath) return;
		int actevent = MainClass.timingDict["Immortal"];
		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.immortality = __result;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(__instance, null, null, null, actevent, timing);
				__result = modsa.immortality;
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.immortality = __result;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(__instance, null, null, null, actevent, timing);
				__result = modsa.immortality;
			}
		}
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			List<ModularSA> modpaList = GetAllModpaFromPasmodelSupport(supportPassive);
			foreach (ModularSA modsa in modpaList) {
				if (modsa.activationTiming != actevent) continue;
				modsa.immortality = __result;
				supportPassive._script._owner = __instance;
				modsa.Enact(__instance, null, null, null, actevent, timing);
				__result = modsa.immortality;
			}
		}
	}
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.CheckImmortalOtherUnit), new Type[] { typeof(BattleUnitModel), typeof(int), typeof(bool), typeof(BUFF_UNIQUE_KEYWORD) })]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_CheckImmortalOtherUnit(BattleUnitModel checkTarget, int newHp, bool isInstantDeath, ref bool __result, BattleUnitModel __instance)
	{
		if (isInstantDeath) return;
		int actevent = MainClass.timingDict["ImmortalOther"];
		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.immortality = __result;
				modsa.modsa_passiveModel = passiveModel;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(checkTarget);
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.immortality;
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.immortality = __result;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(checkTarget);
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.immortality;
			}
		}
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			foreach(ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				modsa.immortality = __result;
				supportPassive._script._owner = __instance;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(checkTarget);
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.immortality;
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.IgnorePanic))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_IgnorePanic(ref bool __result, BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["IgnorePanic"];
		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.ignorepanic = __result;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.ignorepanic) __result = true;
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.ignorepanic = __result;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.ignorepanic) __result = true;
			}
		}
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.ignorepanic = __result;
				supportPassive._script._owner = __instance;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.ignorepanic) __result = true;
			}
		}
	}


	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.IgnoreBreak))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_IgnoreBreak(ref bool __result, BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["IgnoreBreak"];
		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.ignorebreak = __result;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.ignorebreak) __result = true;
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.ignorebreak = __result;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.ignorebreak) __result = true;
			}
		}
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.ignorebreak = __result;
				supportPassive._script._owner = __instance;
				modsa.Enact(__instance, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.ignorebreak) __result = true;
			}
		}
	}


	[HarmonyPatch(typeof(PassiveDetail), nameof(PassiveDetail.OnRetreat))]
	[HarmonyPostfix]
	private static void Postfix_PassiveDetail_OnRetreat(BattleUnitModel triggerUnit, BUFF_UNIQUE_KEYWORD retreatKeyword, BATTLE_EVENT_TIMING timing, PassiveDetail __instance)
	{
		SimpleEnactPassive(__instance._owner, null, null, null, "OnRetreat", timing, __instance);
	}

	// PASSIVES END
	// PASSIVES END
	// PASSIVES END


	[HarmonyPatch(typeof(CoinModel), nameof(CoinModel.GetCoinScaleAdder))]
	[HarmonyPostfix]
	private static void Postfix_CoinModel_GetCoinScaleAdder(BattleActionModel action, ref int __result, CoinModel __instance)
	{
		foreach (ModularSA modsa in GetAllModcaFromCoinModel(__instance)) {
			__result += modsa.coinScaleAdder;
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.GetCoinScaleAdder))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_GetCoinScaleAdder(BattleActionModel action, ref int __result, SkillModel __instance)
	{
		BattleUnitModel unit = action.Model;
		if (unit == null) return;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel_Fast(__instance)) {
			if (modsa.EXPECTED) continue;
			int power = modsa.coinScaleAdder;
			__result += power;
		}

		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.EXPECTED) continue;
				int power = modsa.coinScaleAdder;
				if (power != 0) __result += power;
			}
		}
		foreach (EgoPassiveModel passiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel, false)) {
				if (modsa.EXPECTED) continue;
				int power = modsa.coinScaleAdder;
				if (power != 0) __result += power;
			}
		}
	}
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.GetSkillPowerAdder))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_GetSkillPowerAdder(BattleActionModel action, ref int __result, SkillModel __instance)
	{
		BattleUnitModel unit = action.Model;
		if (unit == null) return;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel_Fast(__instance)) {
			if (modsa.EXPECTED) continue;
			__result += modsa.skillPowerAdder;
		}

		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.EXPECTED) continue;
				__result += modsa.skillPowerAdder;
			}
		}
		foreach (EgoPassiveModel passiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel, false)) {
				if (modsa.EXPECTED) continue;
				__result += modsa.skillPowerAdder;
			}
		}
	}
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.GetSkillPowerResultAdder))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_GetSkillPowerResultAdder(BattleActionModel action, BATTLE_EVENT_TIMING timing, CoinModel coinOrNull, ref int __result, SkillModel __instance)
	{
		BattleUnitModel unit = action.Model;
		if (unit == null) return;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel_Fast(__instance)) {
			if (modsa.EXPECTED) continue;
			__result += modsa.skillPowerResultAdder;
		}

		if (coinOrNull != null)
		{
			foreach (ModularSA modsa in GetAllModcaFromCoinModel(coinOrNull)) {
				if (modsa.EXPECTED) continue;
				__result += modsa.skillPowerResultAdder;
			}
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.EXPECTED) continue;
				__result += modsa.skillPowerResultAdder;
			}
		}
		foreach (EgoPassiveModel passiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel, false)) {
				if (modsa.EXPECTED) continue;
				__result += modsa.skillPowerResultAdder;
			}
		}
	}
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.GetParryingResultAdder))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_GetParryingResultAdder(BattleActionModel actorAction, ref int __result, SkillModel __instance)
	{
		BattleUnitModel unit = actorAction.Model;
		if (unit == null) return;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel_Fast(__instance)) {
			if (modsa.EXPECTED) continue;
			__result += modsa.parryingResultAdder;
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.EXPECTED) continue;
				__result += modsa.parryingResultAdder;
			}
		}
		foreach (EgoPassiveModel passiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel, false)) {
				if (modsa.EXPECTED) continue;
				__result += modsa.parryingResultAdder;
			}
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.GetCriticalChanceAdder))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitMode_GetCriticalChance(BattleActionModel action, CoinModel coin, SkillModel __instance, ref float __result) {
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(__instance)) __result += modsa.critAdder / 100f;
		foreach (ModularSA modca in GetAllModcaFromCoinModel(coin)) __result += modca.critAdder / 100f;

		BattleUnitModel unit = action.Model;
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) __result += modsa.critAdder / 100f;
		}
		foreach (PassiveModel passiveModel in action.Model._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel)) __result += modpa.critAdder / 100f;
		}
		foreach (EgoPassiveModel egoPassiveModel in action.Model._passiveDetail.EgoPassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false)) __result += modpa.critAdder / 100f;
		}
	}


	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.GetAttackDmgAdder))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_GetAttackDmgAdder(BattleActionModel action, CoinModel coin, ref int __result, SkillModel __instance)
	{
		BattleUnitModel unit = action.Model;
		if (unit == null) return;
		
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel_Fast(buf)) {
				if (modsa.EXPECTED) continue;
				__result += modsa.atkDmgAdder;
			}
		}
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel_Fast(__instance)) {
			if (modsa.EXPECTED) continue;
			__result += modsa.atkDmgAdder;
		}
		foreach (ModularSA modsa in GetAllModcaFromCoinModel(coin)) {
			if (modsa.EXPECTED) continue;
			__result += modsa.atkDmgAdder;
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.EXPECTED) continue;
				__result += modsa.atkDmgAdder;
			}
		}
		foreach (EgoPassiveModel passiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel, false)) {
				if (modsa.EXPECTED) continue;
				__result += modsa.atkDmgAdder;
			}
		}
	}
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.GetAttackDmgMultiplier))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_GetAttackDmgMultiplier(BattleActionModel action, CoinModel coin, ref float __result, SkillModel __instance)
	{
		BattleUnitModel unit = action.Model;
		if (unit == null) return;
		
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel_Fast(buf)) {
				if (modsa.EXPECTED) continue;
				int power = modsa.atkMultAdder;
				if (power != 0) __result += power * 0.01f;
			}
		}
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel_Fast(__instance)) {
			if (modsa.EXPECTED) continue;
			int power = modsa.atkMultAdder;
			if (power != 0) __result += power * 0.01f;
		}
		foreach (ModularSA modsa in GetAllModcaFromCoinModel(coin)) {
			if (modsa.EXPECTED) continue;
			int power = modsa.atkMultAdder;
			if (power != 0) __result += power * 0.01f;
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.EXPECTED) continue;
				int power = modsa.atkMultAdder;
				if (power != 0) __result += power * 0.01f;
			}
		}
		foreach (EgoPassiveModel passiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel, false)) {
				if (modsa.EXPECTED) continue;
				int power = modsa.atkMultAdder;
				if (power != 0) __result += power * 0.01f;
			}
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnBattleStart))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnBattleStart(BattleActionModel action, BATTLE_EVENT_TIMING timing, SkillModel __instance)
	{
		BattleUnitModel unit = action.Model;
		int actevent = MainClass.timingDict["StartBattle"];
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(__instance)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, __instance, action, null, actevent, timing);
		}
		
		actevent = MainClass.timingDict["SBS"];

		foreach (BuffModel buf in action.Model.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.Enact(unit, __instance, action, null, actevent, timing);
			}
		}

		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, __instance, action, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, __instance, action, null, actevent, timing);
			}
		}
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				if (modsa.activationTiming != actevent) continue;
				supportPassive._script._owner = unit;
				modsa.Enact(unit, __instance, action, null, actevent, timing);
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.GetAttackWeightAdder))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_GetAttackWeightAdder(BattleActionModel action, ref int __result, BattleUnitModel __instance)
	{
		long skillmodel_intlong = action.Skill.Pointer.ToInt64();
		if (modsaDict.ContainsKey(skillmodel_intlong))
		{
			foreach (ModularSA modsa in modsaDict[skillmodel_intlong])
			{
				__result += modsa.atkWeightAdder;
			}
		}

		foreach (PassiveModel passiveModel in __instance._passiveDetail.PassiveList.CopyList())
		{
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel))
			{
				__result += modpa.atkWeightAdder;
			}
		}

		foreach (BuffModel buffModel in __instance._buffDetail.GetActivatedBuffModelAll())
		{
			foreach (ModularSA modba in GetAllModbaFromBuffModel(buffModel))
			{
				__result += modba.atkWeightAdder;
			}
		}

		foreach (PassiveModel passiveModel in __instance._passiveDetail.EgoPassiveList.CopyList())
		{
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel, false))
			{
				__result += modpa.atkWeightAdder;
			}
		}

		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList)
		{
			List<ModularSA> modpaList = GetAllModpaFromPasmodelSupport(supportPassive);
			for (int i = 0; i < modpaList.Count; i++)
			{
				__result += modpaList[i].atkWeightAdder;
			}
		}
	}
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.GetCriticalDamageRatio))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_GetCriticalDamageRatio(BattleActionModel action, ref float __result, BattleUnitModel __instance)
	{
		foreach (BuffModel buf in __instance.GetActivatedBuffModels())
		{
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf))
			{
				int adder = modsa.critRatioAdder;
				if (adder != 0) __result += adder * 0.01f;
			}
		}
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(action.Skill)) {
			int adder = modsa.critRatioAdder;
			if (adder != 0) __result += adder * 0.01f;
		}
		
		foreach (PassiveModel passiveModel in __instance._passiveDetail.PassiveList.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel))
			{
				int adder = modsa.critRatioAdder;
				if (adder != 0) __result += adder * 0.01f;
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail.EgoPassiveList.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				int adder = modsa.critRatioAdder;
				if (adder != 0) __result += adder * 0.01f;
			}
		}
	}

	//[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.GetAttackWeight))]
	//[HarmonyPostfix]
	//private static void Postfix_SkillModel_GetAttackWeight(BattleActionModel action, int __result, SkillModel __instance)
	//{
	//	__result += 5;
	//}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnBeforeTurn))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnBeforeTurn(BattleActionModel action, BATTLE_EVENT_TIMING timing, SkillModel __instance)
	{
		BattleUnitModel unit = action._model;
		if (unit == null) return;
		int actevent = MainClass.timingDict["BeforeUse"];

		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.Enact(action.Model, __instance, action, null, actevent, timing);
			}
		}
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(__instance)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(action.Model, __instance, action, null, actevent, timing);
		}
		
		foreach (PassiveModel pasmodel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(action.Model, __instance, action, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel pasmodel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(action.Model, __instance, action, null, actevent, timing);
			}
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnStartTurn_BeforeLog))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnStartTurnBeforeLog(BattleActionModel action, List<BattleUnitModel> targets, BATTLE_EVENT_TIMING timing, SkillModel __instance)
	{
		int actevent = MainClass.timingDict["WhenUse"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong]) {
			if (modsa.resetWhenUse) modsa.ResetAdders(); // Reset Adders if for some reason this skill is used again
			modsa.Enact(action.Model, __instance, action, null, actevent, timing); // normal code
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.BeforeAttack))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_BeforeAttack(BattleActionModel action, BATTLE_EVENT_TIMING timing, SkillModel __instance)
	{
		int actevent = MainClass.timingDict["BeforeAttack"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong]) {
			modsa.Enact(action.Model, __instance, action, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnBeforeParryingOnce))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnBeforeParryingOnce(BattleActionModel ownerAction, BattleActionModel oppoAction, SkillModel __instance)
	{
		int actevent = MainClass.timingDict["DuelClash"];
		BattleUnitModel unit = ownerAction._model;
		
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.Enact(unit, __instance, ownerAction, oppoAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(__instance)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, __instance, ownerAction, oppoAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, __instance, ownerAction, oppoAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		foreach (EgoPassiveModel passiveModel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, __instance, ownerAction, oppoAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				if (modsa.activationTiming != actevent) continue;
				supportPassive._script._owner = unit;
				modsa.Enact(unit, __instance, ownerAction, oppoAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		BeforeAnyFlip(unit, ownerAction, oppoAction, null, BATTLE_EVENT_TIMING.ALL_TIMING);
	}
	
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnAfterParryingOnce_BeforeLog))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnAfterParryingOnceBeforeLog(PARRYING_RESULT reuslt,
		BattleActionModel ownerAction,
		BattleActionModel oppoAction,
		BATTLE_EVENT_TIMING timing, SkillModel __instance)
	{
		int actevent = MainClass.timingDict["AfterDuelClash"];
		BattleUnitModel unit = ownerAction._model;

		int parry_result = reuslt switch
		{
			PARRYING_RESULT.NONE => 0,
			PARRYING_RESULT.DRAW => 0,
			PARRYING_RESULT.LOSE => -1,
			PARRYING_RESULT.WIN => 1,
			_ => 0
		};
		
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.valueList[9] = parry_result;
				modsa.Enact(unit, __instance, ownerAction, oppoAction, actevent, timing);
			}
		}

		foreach (ModularSA modsa in GetAllModsaFromSkillModel(__instance)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.valueList[9] = parry_result;
			modsa.Enact(unit, __instance, ownerAction, oppoAction, actevent, timing);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = parry_result;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, __instance, ownerAction, oppoAction, actevent, timing);
			}
		}
		foreach (EgoPassiveModel passiveModel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = parry_result;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, __instance, ownerAction, oppoAction, actevent, timing);
			}
		}
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = parry_result;
				supportPassive._script._owner = unit;
				modsa.Enact(unit, __instance, ownerAction, oppoAction, actevent, timing);
			}
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnStartDuel))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnStartDuel(BattleActionModel selfAction, BattleActionModel oppoAction, BATTLE_EVENT_TIMING timing, SkillModel __instance)
	{
		int actevent = MainClass.timingDict["StartDuel"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong]) {
			modsa.Enact(selfAction.Model, __instance, selfAction, oppoAction, actevent, timing);
		}
	}
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnWinDuel))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnWinDuel(BattleActionModel selfAction, BattleActionModel oppoAction, BATTLE_EVENT_TIMING timing, int parryingCount, SkillModel __instance)
	{
		int actevent = MainClass.timingDict["WinDuel"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong]) {
			modsa.Enact(selfAction.Model, __instance, selfAction, oppoAction, actevent, timing);
		}
	}
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnLoseDuel))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnLoseDuel(BattleActionModel selfAction, BattleActionModel oppoAction, BATTLE_EVENT_TIMING timing, SkillModel __instance)
	{
		int actevent = MainClass.timingDict["DefeatDuel"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong])
		{
			modsa.Enact(selfAction.Model, __instance, selfAction, oppoAction, actevent, timing);
		}
	}
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnWinParrying))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnWinParrying(BattleActionModel selfAction, BattleActionModel oppoAction, SkillModel __instance)
	{
		int actevent = MainClass.timingDict["WinParrying"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong])
		{
			modsa.Enact(selfAction.Model, __instance, selfAction, oppoAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
	}
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnLoseParrying))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnLoseParrying(BattleActionModel selfAction, BattleActionModel oppoAction, SkillModel __instance)
	{
		int actevent = MainClass.timingDict["DefeatParrying"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong])
		{
			modsa.Enact(selfAction.Model, __instance, selfAction, oppoAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnRoundEnd))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnRoundEnd(BattleActionModel action, BATTLE_EVENT_TIMING timing, SkillModel __instance) {
		int actevent = MainClass.timingDict["EndBattle"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong]) {
			modsa.Enact(action.Model, __instance, action, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnEndTurn))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnEndTurn(BattleActionModel action, BATTLE_EVENT_TIMING timing, SkillModel __instance) {
		int actevent = MainClass.timingDict["EndSkill"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong]) {
			modsa.Enact(action.Model, __instance, action, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnStartBehaviour))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnStartBehaviour(BattleActionModel action, BATTLE_EVENT_TIMING timing, SkillModel __instance) {
		int actevent = MainClass.timingDict["OnStartBehaviour"];
		BattleUnitModel unit = action.Model;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(__instance))
		{
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, __instance, action, null, actevent, timing);
		}
		
		actevent = MainClass.timingDict["EnemyStartBehaviour"];
		BattleUnitModel attacker = action.Model;
		List<BattleUnitModel> targetList = action.GetAliveTargetUnitModelList();
		foreach (BattleUnitModel victim in targetList)
		{
			foreach (BuffModel buffModel in victim._buffDetail.GetActivatedBuffModelAll())
			{
				foreach (ModularSA modba in GetAllModbaFromBuffModel(buffModel))
				{
					if (modba.activationTiming != actevent) continue;
					modba.modsa_buffModel = buffModel;
					modba.modsa_victimModel = victim;
					modba.Enact(attacker, __instance, action, null, actevent, timing);
				}
			}
			foreach (PassiveModel passiveModel in victim._passiveDetail.PassiveList.CopyList()) {
				foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel))
				{
					if (modpa.activationTiming != actevent) continue;
					modpa.modsa_passiveModel = passiveModel;
					modpa.modsa_victimModel = victim;
					modpa.Enact(attacker, __instance, action, null, actevent, timing);
				}
			}
			foreach (EgoPassiveModel egoPassiveModel in victim._passiveDetail.EgoPassiveList.CopyList()) {
				foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false))
				{
					if (modpa.activationTiming != actevent) continue;
					modpa.modsa_passiveModel = egoPassiveModel;
					modpa.modsa_victimModel = victim;
					modpa.Enact(attacker, __instance, action, null, actevent, timing);
				}
			}
		}
	}
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.CanDealTarget))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_CanDealTarget(BattleActionModel action, BattleUnitModel target, CoinModel coin, ref bool __result, BattleUnitModel __instance)
	{
		if (!__result) return;
		
		int actevent = MainClass.timingDict["CanDealTarget"];
		SkillModel skill = action.Skill;
		if (__instance == null || skill == null) return;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.valueList[9] = 1;
			modsa.modsa_victimModel = target;
			modsa.Enact(__instance, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			if (modsa.valueList[9] < 1)
			{
				__result = false;
				return;
			}
		}
		
		foreach (ModularSA modsa in GetAllModcaFromCoinModel(coin)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.valueList[9] = 1;
			modsa.modsa_victimModel = target;
			modsa.modsa_coinModel = coin;
			modsa.Enact(__instance, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			if (modsa.valueList[9] < 1)
			{
				__result = false;
				return;
			}
		}
		
		foreach (PassiveModel passiveModel in target._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modpa.activationTiming != actevent) continue;
				modpa.valueList[9] = 1;
				modpa.modsa_victimModel = target;
				modpa.modsa_passiveModel = passiveModel;
				modpa.Enact(__instance, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modpa.valueList[9] < 1)
				{
					__result = false;
					return;
				}
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in target._passiveDetail.EgoPassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modpa.activationTiming != actevent) continue;
				modpa.valueList[9] = 1;
				modpa.modsa_victimModel = target;
				modpa.modsa_passiveModel = egoPassiveModel;
				modpa.Enact(__instance, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modpa.valueList[9] < 1)
				{
					__result = false;
					return;
				}
			}
		}
	}
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.GetSupportiveDefenseSkillID))]
	[HarmonyPrefix]
	public static bool GetSupportiveDefenseSkillID(
		BattleUnitModel __instance,
		BattleUnitModel originTarget,
		BattleActionModel attackerAction,
		DEFENSE_TYPE defenseType,
		BATTLE_EVENT_TIMING timing,
		ref int __result)
	{
		if (originTarget == null)
			return true;
		int skillId = ConsequenceAssistDefense.GetAssistDefenseSkillId(__instance.InstanceID, originTarget.InstanceID);
		var defenderName = __instance.GetName()?.Replace("\n", " ");
		var originTargetName = originTarget.GetName()?.Replace("\n", " ");
		var attackerName = attackerAction?.Model?.GetName()?.Replace("\n", " ");
		if (skillId < 0)
		{
			MainClass.LogModular($"No assist defense found for {defenderName} to defend {originTargetName} from {attackerName}, defenseType: {defenseType}, timing: {timing}");
			return true;
		}
		MainClass.LogModular($"Assist defense called for {defenderName} to defend {originTargetName} from {attackerName}, defenseType: {defenseType}, timing: {timing}");
		__result = skillId;
		return false;
	}
	
	[HarmonyPatch(typeof(BattleObjectManager), nameof(BattleObjectManager.OnRoundEnd))]
	[HarmonyPostfix]
	public static void BattleObjectManager_OnRoundEnd_Postfix()
	{
		//speed_dict.Clear();
		ConsequenceAssistDefense.ClearAssistDefenseEntries();
	}
	
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.BeforeBehaviour))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_BeforeBehaviour(BattleActionModel action, BATTLE_EVENT_TIMING timing, SkillModel __instance) {
		int actevent = MainClass.timingDict["BeforeBehaviour"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong]) {
			modsa.Enact(action.Model, __instance, action, null, actevent, timing);
		}
	}
	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnEndBehaviour))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnEndBehaviour(BattleActionModel action, BATTLE_EVENT_TIMING timing, SkillModel __instance) {
		int actevent = MainClass.timingDict["OnEndBehaviour"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong]) {
			modsa.Enact(action.Model, __instance, action, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.OnDiscarded))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_OnDiscarded(BattleActionModel action, BATTLE_EVENT_TIMING timing, SkillModel __instance) {
		int actevent = MainClass.timingDict["OnDiscard"];
		long skillmodel_intlong = __instance.Pointer.ToInt64();
		if (!modsaDict.ContainsKey(skillmodel_intlong)) return;
		foreach (ModularSA modsa in modsaDict[skillmodel_intlong]) modsa.Enact(action.Model, __instance, action, null, actevent, timing);
	}

	// SKILLMODEL UP TO HERE
	// SKILLMODEL UP TO HERE
	// SKILLMODEL UP TO HERE



	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnRoundStart_After_Event))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnRoundStart_After_Event(BattleUnitModel unit, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["RoundStart"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance)) {
			modba.modsa_buffModel = __instance;
			modba.Enact(unit, null, null, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnBattleStart))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnBattleStart(BattleUnitModel unit, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["StartBattle"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance))
		{
			modba.modsa_buffModel = __instance;
			modba.Enact(unit, null, null, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnStageStart))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnStageStart(BattleUnitModel unit, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["EncounterStart"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance))
		{
			modba.modsa_buffModel = __instance;
			modba.Enact(unit, null, null, null, actevent, timing);
		}
	}


	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnRoundEnd))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnRoundEnd(BattleUnitModel unit, BATTLE_EVENT_TIMING timing, BuffModel __instance) {
		int actevent = MainClass.timingDict["EndBattle"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance)) {
			modba.modsa_buffModel = __instance;
			modba.Enact(unit, null, null, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnStartTurn_BeforeLog))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnStartTurnBeforeLog(BattleUnitModel unit, BattleActionModel action, BATTLE_EVENT_TIMING timing, BuffModel __instance) {
		int actevent = MainClass.timingDict["WhenUse"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance)) {
			if (modba.resetWhenUse) modba.ResetAdders(); // Reset Adders if for some reason this skill is used again
			modba.modsa_buffModel = __instance;
			modba.Enact(unit, action.Skill, action, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnEndTurn))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnEndTurn(BattleActionModel action, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["EndSkill"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance))
		{
			modba.modsa_buffModel = __instance;
			modba.Enact(action.Model, action.Skill, action, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnStartDuel))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnStartDuel(BattleActionModel ownerAction, BattleActionModel opponentAction, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["StartDuel"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance)) {
			modba.modsa_buffModel = __instance;
			modba.Enact(ownerAction.Model, ownerAction.Skill, ownerAction, opponentAction, actevent, timing);
		}
	}
	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnWinDuel))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnWinDuel(BattleActionModel ownerAction, BattleActionModel opponentAction, int parryingCount, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["WinDuel"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance)) {
			modba.modsa_buffModel = __instance;
			modba.Enact(ownerAction.Model, ownerAction.Skill, ownerAction, opponentAction, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnLoseDuel))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnLoseDuel(BattleActionModel ownerAction, BattleActionModel opponentAction, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["DefeatDuel"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance))
		{
			modba.modsa_buffModel = __instance;
			modba.Enact(ownerAction.Model, ownerAction.Skill, ownerAction, opponentAction, actevent, timing);
		}
	}
	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnWinParrying))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnWinParrying(BattleActionModel ownerAction, BattleActionModel opponentAction, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["WinParrying"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance))
		{
			modba.modsa_buffModel = __instance;
			modba.Enact(ownerAction.Model, ownerAction.Skill, ownerAction, opponentAction, actevent, timing);
		}
	}
	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnLoseParrying))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnLoseParrying(BattleActionModel ownerAction, BattleActionModel opponentAction, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["DefeatParrying"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance))
		{
			modba.modsa_buffModel = __instance;
			modba.Enact(ownerAction.Model, ownerAction.Skill, ownerAction, opponentAction, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnStartBehaviour))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnStartBehaviour(BattleActionModel action, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["OnStartBehaviour"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance)) {
			modba.modsa_buffModel = __instance;
			modba.Enact(action.Model, action.Skill, action, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnEndBehaviour))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnEndBehaviour(BattleActionModel action, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["OnEndBehaviour"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance))
		{
			modba.modsa_buffModel = __instance;
			modba.Enact(action.Model, action.Skill, action, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnDiscardSin))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnDiscardSint(BattleUnitModel unit, UnitSinModel sin, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["OnDiscard"];
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance))
		{
			modba.modsa_buffModel = __instance;
			modba.Enact(unit, sin.GetSkill(), null, null, actevent, timing);
		}
	}

	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.OnVibrationExplosion))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_OnVibrationExplosion(BattleUnitModel unit, BattleUnitModel giverOrNull, BattleActionModel actionOrNull, ABILITY_SOURCE_TYPE abilitySrc, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["OnBurst"];
		SkillModel skillOrNull = null;
		if (actionOrNull != null) skillOrNull = actionOrNull.Skill;
		foreach (ModularSA modba in GetAllModbaFromBuffModel(__instance))
		{
			modba.modsa_target_list.Clear();
			modba.modsa_target_list.Add(giverOrNull);
			modba.modsa_buffModel = __instance;
			modba.Enact(unit, skillOrNull, actionOrNull, null, actevent, timing);
		}
	}
	
	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.GetSkillPowerAdder))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_GetSkillPowerAdder(ref int __result, BuffModel __instance) {
		foreach (ModularSA modsa in GetAllModbaFromBuffModel_Fast(__instance)) {
			if (modsa.EXPECTED) continue;
			__result += modsa.skillPowerAdder;
		}
	}
	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.GetSkillPowerResultAdder))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_GetSkillPowerResultAdder(ref int __result, BuffModel __instance) {
		foreach (ModularSA modsa in GetAllModbaFromBuffModel_Fast(__instance)) {
			if (modsa.EXPECTED) continue;
			__result += modsa.skillPowerResultAdder;
		}
	}
	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.GetParryingResultAdder))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_GetParryingResultAdder(ref int __result, BuffModel __instance) {
		foreach (ModularSA modsa in GetAllModbaFromBuffModel_Fast(__instance)) {
			if (modsa.EXPECTED) continue;
			__result += modsa.parryingResultAdder;
		}
	}
	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.GetCoinScaleAdder))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_GetCoinScaleAdder(ref int __result, BuffModel __instance) {
		foreach (ModularSA modsa in GetAllModbaFromBuffModel_Fast(__instance)) {
			if (modsa.EXPECTED) continue;
			__result += modsa.coinScaleAdder;
		}
	}
	[HarmonyPatch(typeof(BuffModel), nameof(BuffModel.RightAfterGettingBuff))]
	[HarmonyPostfix]
	private static void Postfix_BuffModel_RightAfterGettingBuff(BattleUnitModel unit, int gettingNewStack, ABILITY_SOURCE_TYPE abilitySrcType, BATTLE_EVENT_TIMING timing, BuffModel __instance)
	{
		int actevent = MainClass.timingDict["WhenGained"];
		foreach (ModularSA modsa in GetAllModbaFromBuffModel(__instance))
		{
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_buffModel = __instance;
			modsa.Enact(unit, null, null, null, actevent, timing);
		}
	}


	// BUFFMODEL UP TO HERE
	// BUFFMODEL UP TO HERE
	// BUFFMODEL UP TO HERE

	/*[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnGiveHpDamage))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnGiveHpDamage(BattleUnitModel target, BATTLE_EVENT_TIMING timing, BattleUnitModel __instance)
	{
		MainClass.LogModular(" OnGiveHpDamage ");
	}*/

	
	public static int actevent_OSA = 0;
	public static int actevent_WH = 0;
	public static int actevent_BSA = 0;
	public static int actevent_BWH = 0;
		
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnTakeAttackDamage))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnTakeAttackDamage(BattleActionModel action, CoinModel coin, int realDmg, int hpDamage, BATTLE_EVENT_TIMING timing, bool isCritical, BattleUnitModel __instance)
	{
		bool victim_is_core = __instance.TryCast<BattleUnitModel_Abnormality>() != null;
		if (victim_is_core) return;
		SkillModel skill = action.Skill;
		BattleUnitModel attacker = action.Model;
		
		foreach (BuffModel buffModel in __instance._buffDetail.GetActivatedBuffModelAll()) {
			foreach (ModularSA modba in GetAllModbaFromBuffModel(buffModel)) {
				if (modba.activationTiming != actevent_WH) continue;
				modba.lastFinalDmg = realDmg;
				modba.lastHpDmg = hpDamage;
				modba.wasCrit = isCritical;
				modba.modsa_coinModel = coin;
				modba.modsa_buffModel = buffModel;
				modba.modsa_target_list.Clear();
				modba.modsa_target_list.Add(__instance);
				modba.Enact(attacker, skill, action, null, actevent_WH, timing);
			}
		}

		foreach (PassiveModel passiveModel in __instance._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modpa.activationTiming != actevent_WH) continue;
				modpa.lastFinalDmg = realDmg;
				modpa.lastHpDmg = hpDamage;
				modpa.wasCrit = isCritical;
				modpa.modsa_coinModel = coin;
				modpa.modsa_passiveModel = passiveModel;
				modpa.modsa_target_list.Clear();
				modpa.modsa_target_list.Add(__instance);
				modpa.Enact(attacker, skill, action, null, actevent_WH, timing);
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail.EgoPassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modpa.activationTiming != actevent_WH) continue;
				modpa.lastFinalDmg = realDmg;
				modpa.lastHpDmg = hpDamage;
				modpa.wasCrit = isCritical;
				modpa.modsa_coinModel = coin;
				modpa.modsa_passiveModel = egoPassiveModel;
				modpa.modsa_target_list.Clear();
				modpa.modsa_target_list.Add(__instance);
				modpa.Enact(attacker, skill, action, null, actevent_WH, timing);
			}
		}
			
		
		BattleUnitModel_Abnormality_Part victim_part = __instance.TryCast<BattleUnitModel_Abnormality_Part>();
		BattleUnitModel victim_core = victim_part?._abnormality;
		if (victim_core != null)
		{
			foreach (BuffModel buffModel in victim_core._buffDetail.GetActivatedBuffModelAll()) {
				foreach (ModularSA modba in GetAllModbaFromBuffModel(buffModel)) {
					if (modba.activationTiming != actevent_WH) continue;
					modba.lastFinalDmg = realDmg;
					modba.lastHpDmg = hpDamage;
					modba.wasCrit = isCritical;
					modba.modsa_coinModel = coin;
					modba.modsa_buffModel = buffModel;
					modba.modsa_target_list.Clear();
					modba.modsa_target_list.Add(__instance);
					modba.Enact(attacker, skill, action, null, actevent_WH, timing);
				}
			}

			foreach (PassiveModel passiveModel in victim_core._passiveDetail.PassiveList.CopyList()) {
				foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel)) {
					if (modpa.activationTiming != actevent_WH) continue;
					modpa.lastFinalDmg = realDmg;
					modpa.lastHpDmg = hpDamage;
					modpa.wasCrit = isCritical;
					modpa.modsa_coinModel = coin;
					modpa.modsa_passiveModel = passiveModel;
					modpa.modsa_target_list.Clear();
					modpa.modsa_target_list.Add(__instance);
					modpa.Enact(attacker, skill, action, null, actevent_WH, timing);
				}
			}

			foreach (EgoPassiveModel egoPassiveModel in victim_core._passiveDetail.EgoPassiveList.CopyList()) {
				foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
					if (modpa.activationTiming != actevent_WH) continue;
					modpa.lastFinalDmg = realDmg;
					modpa.lastHpDmg = hpDamage;
					modpa.wasCrit = isCritical;
					modpa.modsa_coinModel = coin;
					modpa.modsa_passiveModel = egoPassiveModel;
					modpa.modsa_target_list.Clear();
					modpa.modsa_target_list.Add(__instance);
					modpa.Enact(attacker, skill, action, null, actevent_WH, timing);
				}
			}
		}
		
		
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				if (modsa.activationTiming != actevent_WH) continue;
				modsa.lastFinalDmg = realDmg;
				modsa.lastHpDmg = hpDamage;
				modsa.wasCrit = isCritical;
				modsa.modsa_coinModel = coin;
				supportPassive._script._owner = attacker; 
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(__instance);
				modsa.Enact(attacker, skill, action, null, actevent_WH, timing);
			}
		}
		
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent_OSA) continue;
			modsa.lastFinalDmg = realDmg;
			modsa.lastHpDmg = hpDamage;
			modsa.wasCrit = isCritical;
			modsa.modsa_coinModel = coin;
			modsa.modsa_target_list.Clear();
			modsa.modsa_target_list.Add(__instance);
			modsa.Enact(attacker, skill, action, null, actevent_OSA, timing);
		}

		foreach (ModularSA modca in GetAllModcaFromCoinModel(coin)) {
			if (modca.activationTiming != actevent_OSA) continue;
			modca.lastFinalDmg = realDmg;
			modca.lastHpDmg = hpDamage;
			modca.wasCrit = isCritical;
			//modca.wasClash = isWinDuel.HasValue;
			//if (modca.wasClash) modca.wasWin = isWinDuel.Value;
			modca.modsa_coinModel = coin;
			modca.modsa_target_list.Clear();
			modca.modsa_target_list.Add(__instance);
			modca.Enact(attacker, skill, action, null, actevent_OSA, timing);
		}
		
		foreach (BuffModel buffModel in attacker._buffDetail.GetActivatedBuffModelAll()) {
			foreach (ModularSA modba in GetAllModbaFromBuffModel(buffModel)) {
				if (modba.activationTiming != actevent_OSA) continue;
				modba.lastFinalDmg = realDmg;
				modba.lastHpDmg = hpDamage;
				modba.wasCrit = isCritical;
				modba.modsa_coinModel = coin;
				modba.modsa_buffModel = buffModel;
				modba.modsa_target_list.Clear();
				modba.modsa_target_list.Add(__instance);
				modba.Enact(attacker, skill, action, null, actevent_OSA, timing);
			}
		}

		foreach (PassiveModel passiveModel in attacker._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modpa.activationTiming != actevent_OSA) continue;
				modpa.lastFinalDmg = realDmg;
				modpa.lastHpDmg = hpDamage;
				modpa.wasCrit = isCritical;
				modpa.modsa_coinModel = coin;
				modpa.modsa_passiveModel = passiveModel;
				modpa.modsa_target_list.Clear();
				modpa.modsa_target_list.Add(__instance);
				modpa.Enact(attacker, skill, action, null, actevent_OSA, timing);
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in attacker._passiveDetail.EgoPassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modpa.activationTiming != actevent_OSA) continue;
				modpa.lastFinalDmg = realDmg;
				modpa.lastHpDmg = hpDamage;
				modpa.wasCrit = isCritical;
				modpa.modsa_coinModel = coin;
				modpa.modsa_passiveModel = egoPassiveModel;
				modpa.modsa_target_list.Clear();
				modpa.modsa_target_list.Add(__instance);
				modpa.Enact(attacker, skill, action, null, actevent_OSA, timing);
			}
		}
		
		BattleUnitModel_Abnormality_Part attacker_part = attacker.TryCast<BattleUnitModel_Abnormality_Part>();
		BattleUnitModel attacker_core = attacker_part?._abnormality;
		if (attacker_core != null)
		{
			foreach (BuffModel buffModel in attacker_core._buffDetail.GetActivatedBuffModelAll()) {
				foreach (ModularSA modba in GetAllModbaFromBuffModel(buffModel)) {
					if (modba.activationTiming != actevent_OSA) continue;
					modba.lastFinalDmg = realDmg;
					modba.lastHpDmg = hpDamage;
					modba.wasCrit = isCritical;
					modba.modsa_coinModel = coin;
					modba.modsa_buffModel = buffModel;
					modba.modsa_target_list.Clear();
					modba.modsa_target_list.Add(__instance);
					modba.Enact(attacker, skill, action, null, actevent_OSA, timing);
				}
			}
			
			foreach (PassiveModel passiveModel in attacker_core._passiveDetail._passivelist.CopyList()) {
				foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel)) {
					if (modpa.activationTiming != actevent_OSA) continue;
					modpa.lastFinalDmg = realDmg;
					modpa.lastHpDmg = hpDamage;
					modpa.wasCrit = isCritical;
					modpa.modsa_coinModel = coin;
					modpa.modsa_passiveModel = passiveModel;
					modpa.modsa_target_list.Clear();
					modpa.modsa_target_list.Add(__instance);
					modpa.Enact(attacker, skill, action, null, actevent_OSA, timing);
				}
			}
			foreach (EgoPassiveModel egoPassiveModel in attacker_core._passiveDetail._egoPassiveList.CopyList()) {
				foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
					if (modpa.activationTiming != actevent_OSA) continue;
					modpa.lastFinalDmg = realDmg;
					modpa.lastHpDmg = hpDamage;
					modpa.wasCrit = isCritical;
					modpa.modsa_coinModel = coin;
					modpa.modsa_passiveModel = egoPassiveModel;
					modpa.modsa_target_list.Clear();
					modpa.modsa_target_list.Add(__instance);
					modpa.Enact(attacker, skill, action, null, actevent_OSA, timing);
				}
			}
		}
		
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				if (modsa.activationTiming != actevent_OSA) continue;
				modsa.lastFinalDmg = realDmg;
				modsa.lastHpDmg = hpDamage;
				modsa.wasCrit = isCritical;
				modsa.modsa_coinModel = coin;
				supportPassive._script._owner = attacker;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(__instance);
				modsa.Enact(attacker, skill, action, null, actevent_OSA, timing);
			}
		}
		
	}

	
	[HarmonyPatch(typeof(BattleActionModel), nameof(BattleActionModel.IgnoreDefenseSkill))]
	[HarmonyPostfix]
	private static void Postfix_BattleActionModel_IgnoreDefense(BattleUnitModel target, ref bool __result, BattleActionModel __instance)
	{
		int actevent = MainClass.timingDict["IsIgnoreDefense"];
		
		BattleUnitModel attacker = __instance._model;
		SkillModel skill = __instance.Skill;

		int result_v = __result ? 1 : 0;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_victimModel = target;
			modsa.valueList[9] = result_v;
			modsa.Enact(attacker, skill, __instance, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			result_v = modsa.valueList[9];
		}
		
		foreach (BuffModel buffModel in attacker._buffDetail.GetActivatedBuffModelAll()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buffModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buffModel;
				modsa.modsa_victimModel = target;
				modsa.valueList[9] = result_v;
				modsa.Enact(attacker, skill, __instance, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				result_v = modsa.valueList[9];
			}
		}
		
		foreach (PassiveModel passiveModel in attacker._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.modsa_victimModel = target;
				modsa.valueList[9] = result_v;
				modsa.Enact(attacker, skill, __instance, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				result_v = modsa.valueList[9];
			}
		}
		
		__result = result_v > 0;
	}
	
	[HarmonyPatch(typeof(BattleActionModel), nameof(BattleActionModel.IgnoreSupportiveDefense))]
	[HarmonyPostfix]
	private static void Postfix_BattleActionModel_IgnoreSupportiveDefense(
		BattleUnitModel originTarget,
		BattleUnitModel supportiveDefender,
		ref bool __result, BattleActionModel __instance)
	{
		int actevent = MainClass.timingDict["IsIgnoreSupportiveDefense"];
		
		BattleUnitModel attacker = __instance._model;
		SkillModel skill = __instance.Skill;
		
		int result_v = __result ? 1 : 0;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_victimModel = originTarget;
			modsa.modsa_killerModel = supportiveDefender;
			modsa.valueList[9] = result_v;
			modsa.Enact(attacker, skill, __instance, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			result_v = modsa.valueList[9];
		}
		
		foreach (BuffModel buffModel in attacker._buffDetail.GetActivatedBuffModelAll()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buffModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buffModel;
				modsa.modsa_victimModel = originTarget;
				modsa.modsa_killerModel = supportiveDefender;
				modsa.valueList[9] = result_v;
				modsa.Enact(attacker, skill, __instance, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				result_v = modsa.valueList[9];
			}
		}
		
		foreach (PassiveModel passiveModel in attacker._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.modsa_victimModel = originTarget;
				modsa.modsa_killerModel = supportiveDefender;
				modsa.valueList[9] = result_v;
				modsa.Enact(attacker, skill, __instance, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				result_v = modsa.valueList[9];
			}
		}
		
		__result = result_v > 0;
	}
	
	[HarmonyPatch(typeof(BattleActionModel), nameof(BattleActionModel.CanDuel))]
	[HarmonyPostfix]
	private static void Postfix_BattleActionModel_CanDuel(
		BattleActionModel opponentAction,
		ref bool __result, BattleActionModel __instance)
	{
		if (opponentAction == null) return;
		BattleUnitModel opp_unit = opponentAction._model;
		if (opp_unit == null) return;
		
		int actevent = MainClass.timingDict["CanDuel"];
		
		BattleUnitModel attacker = __instance._model;
		SkillModel skill = __instance.Skill;
		
		int result_v = __result ? 1 : 0;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_victimModel = opp_unit;
			modsa.modsa_target_list.Clear();
			modsa.modsa_target_list.Add(opp_unit);
			modsa.valueList[9] = result_v;
			modsa.Enact(attacker, skill, __instance, opponentAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			result_v = modsa.valueList[9];
		}
		
		foreach (BuffModel buffModel in attacker._buffDetail.GetActivatedBuffModelAll()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buffModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buffModel;
				modsa.modsa_victimModel = opp_unit;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(opp_unit);
				modsa.valueList[9] = result_v;
				modsa.Enact(attacker, skill, __instance, opponentAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				result_v = modsa.valueList[9];
			}
		}
		
		foreach (PassiveModel passiveModel in attacker._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.modsa_victimModel = opp_unit;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(opp_unit);
				modsa.valueList[9] = result_v;
				modsa.Enact(attacker, skill, __instance, opponentAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				result_v = modsa.valueList[9];
			}
		}
		__result = result_v > 0;
	}

	[HarmonyPatch(typeof(BattleActionModel), nameof(BattleActionModel.CanBeChangedTargetIgnoreSpeed))]
	[HarmonyPostfix]
	private static void Postfix_BattleActionModel_CanBeChangedTargetIgnoreSpeed(
		BattleActionModel otherAction, ref bool __result, BattleActionModel __instance)
	{
		if (__result) return;
		int actevent = MainClass.timingDict["IsFreeRedirect"];
		
		BattleUnitModel unit = __instance._model;
		BattleActionModel action = __instance;
		SkillModel skill = __instance._skill;
		
		BattleUnitModel otherUnit = otherAction._model;
		SkillModel otherSkill = otherAction._skill;
		
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(otherUnit);
				modsa.valueList[9] = 0;
				modsa.Enact(unit, skill, action, otherAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] == 1) {
					__result = true;
					return;
				}
			}
		}
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_target_list.Clear();
			modsa.modsa_target_list.Add(otherUnit);
			modsa.valueList[9] = 0;
			modsa.Enact(unit, skill, action, otherAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			if (modsa.valueList[9] == 1) {
				__result = true;
				return;
			}
		}
		
		foreach (PassiveModel pasmodel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(otherUnit);
				modsa.valueList[9] = 0;
				modsa.Enact(unit, skill, action, otherAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] == 1) {
					__result = true;
					return;
				}
			}
		}
		foreach (EgoPassiveModel pasmodel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(otherUnit);
				modsa.valueList[9] = 0;
				modsa.Enact(unit, skill, action, otherAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] == 1) {
					__result = true;
					return;
				}
			}
		}
		
		
		actevent = MainClass.timingDict["CanFreeRedirectOther"];
		
		foreach (BuffModel buf in otherUnit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(unit);
				modsa.valueList[9] = 0;
				modsa.Enact(otherUnit, otherSkill, otherAction, action, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] == 1) {
					__result = true;
					return;
				}
			}
		}
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_target_list.Clear();
			modsa.modsa_target_list.Add(unit);
			modsa.valueList[9] = 0;
			modsa.Enact(otherUnit, otherSkill, otherAction, action, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			if (modsa.valueList[9] == 1) {
				__result = true;
				return;
			}
		}
		
		foreach (PassiveModel pasmodel in otherUnit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(unit);
				modsa.valueList[9] = 0;
				modsa.Enact(otherUnit, otherSkill, otherAction, action, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] == 1) {
					__result = true;
					return;
				}
			}
		}
		foreach (EgoPassiveModel pasmodel in otherUnit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(unit);
				modsa.valueList[9] = 0;
				modsa.Enact(otherUnit, otherSkill, otherAction, action, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				if (modsa.valueList[9] == 1) {
					__result = true;
					return;
				}
			}
		}
	}

	[HarmonyPatch(typeof(BattleActionModel), nameof(BattleActionModel.OnAttackConfirmed))]
	[HarmonyPostfix]
	private static void Postfix_BattleActionModel_OnAttackConfirmed(CoinModel coin, BattleUnitModel target, BATTLE_EVENT_TIMING timing, bool isCritical, BattleActionModel __instance)
	{
		BattleUnitModel attacker = __instance._model;
		SkillModel skill = __instance.Skill;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent_BSA) continue;
			modsa.wasCrit = isCritical;
			modsa.modsa_coinModel = coin;
			modsa.modsa_target_list.Clear();
			modsa.modsa_target_list.Add(target);
			modsa.Enact(attacker, skill, __instance, null, actevent_BSA, timing);
		}
		
		foreach (ModularSA modca in GetAllModcaFromCoinModel(coin)) {
			if (modca.activationTiming != actevent_BSA) continue;
			modca.wasCrit = isCritical;
			modca.modsa_coinModel = coin;
			modca.modsa_target_list.Clear();
			modca.modsa_target_list.Add(target);
			modca.Enact(attacker, skill, __instance, null, actevent_BSA, timing);
		}
		
		foreach (BuffModel buffModel in attacker._buffDetail.GetActivatedBuffModelAll()) {
			foreach (ModularSA modba in GetAllModbaFromBuffModel(buffModel)) {
				if (modba.activationTiming != actevent_WH) continue;
				modba.wasCrit = isCritical;
				modba.modsa_coinModel = coin;
				modba.modsa_buffModel = buffModel;
				modba.modsa_target_list.Clear();
				modba.modsa_target_list.Add(target);
				modba.Enact(attacker, skill, __instance, null, actevent_BSA, timing);
			}
		}
		
		foreach (PassiveModel passiveModel in attacker._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modpa.activationTiming != actevent_BSA) continue;
				modpa.wasCrit = isCritical;
				modpa.modsa_coinModel = coin;
				modpa.modsa_passiveModel = passiveModel;
				modpa.modsa_target_list.Clear();
				modpa.modsa_target_list.Add(target);
				modpa.Enact(attacker, skill, __instance, null, actevent_BSA, timing);
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in attacker._passiveDetail.EgoPassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modpa.activationTiming != actevent_BSA) continue;
				modpa.wasCrit = isCritical;
				modpa.modsa_coinModel = coin;
				modpa.modsa_passiveModel = egoPassiveModel;
				modpa.modsa_target_list.Clear();
				modpa.modsa_target_list.Add(target);
				modpa.Enact(attacker, skill, __instance, null, actevent_BSA, timing);
			}
		}
		
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList)
		{
			List<ModularSA> modpaList = GetAllModpaFromPasmodelSupport(supportPassive);
			for (int i = 0; i < modpaList.Count; i++)
			{
				modpaList[i].wasCrit = isCritical;
				modpaList[i].modsa_coinModel = coin;
				supportPassive._script._owner = attacker;
				modpaList[i].modsa_target_list.Clear();
				modpaList[i].modsa_target_list.Add(target);
				modpaList[i].Enact(attacker, skill, __instance, null, actevent_BSA, timing);
			}
		}
		
		foreach (BuffModel buffModel in target._buffDetail.GetActivatedBuffModelAll()) {
			foreach (ModularSA modba in GetAllModbaFromBuffModel(buffModel)) {
				if (modba.activationTiming != actevent_BWH) continue;
				modba.wasCrit = isCritical;
				modba.modsa_coinModel = coin;
				modba.modsa_buffModel = buffModel;
				modba.modsa_target_list.Clear();
				modba.modsa_target_list.Add(target);
				modba.Enact(attacker, skill, __instance, null, actevent_BWH, timing);
			}
		}
		
		foreach (PassiveModel passiveModel in target._passiveDetail.PassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modpa.activationTiming != actevent_BWH) continue;
				modpa.wasCrit = isCritical;
				modpa.modsa_coinModel = coin;
				modpa.modsa_passiveModel = passiveModel;
				modpa.modsa_target_list.Clear();
				modpa.modsa_target_list.Add(target);
				modpa.Enact(attacker, skill, __instance, null, actevent_BWH, timing);
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in target._passiveDetail.EgoPassiveList.CopyList()) {
			foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modpa.activationTiming != actevent_BWH) continue;
				modpa.wasCrit = isCritical;
				modpa.modsa_coinModel = coin;
				modpa.modsa_passiveModel = egoPassiveModel;
				modpa.modsa_target_list.Clear();
				modpa.modsa_target_list.Add(target);
				modpa.Enact(attacker, skill, __instance, null, actevent_BWH, timing);
			}
		}
		
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList)
		{
			List<ModularSA> modpaList = GetAllModpaFromPasmodelSupport(supportPassive);
			for (int i = 0; i < modpaList.Count; i++)
			{
				modpaList[i].wasCrit = isCritical;
				modpaList[i].modsa_coinModel = coin;
				supportPassive._script._owner = attacker;
				modpaList[i].modsa_target_list.Clear();
				modpaList[i].modsa_target_list.Add(target);
				modpaList[i].Enact(attacker, skill, __instance, null, actevent_BWH, timing);
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnSucceedEvade))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnSucceedEvade(BattleActionModel evadeAction, BattleActionModel attackAction, BATTLE_EVENT_TIMING timing, BattleUnitModel __instance)
	{
		BattleUnitModel attacker = attackAction.Model;
		SkillModel skill = evadeAction.Skill;
		int actevent = MainClass.timingDict["OnSucceedEvade"];
		ModularTiming_Evade(__instance, attacker, skill, evadeAction, attackAction, actevent, timing);
	}
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnFailedEvade))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnFailedEvade(BattleActionModel evadeAction, BattleActionModel attackAction, BATTLE_EVENT_TIMING timing, BattleUnitModel __instance) {
		BattleUnitModel attacker = attackAction.Model;
		SkillModel skill = evadeAction.Skill;
		int actevent = MainClass.timingDict["OnDefeatEvade"];
		ModularTiming_Evade(__instance, attacker, skill, evadeAction, attackAction, actevent, timing);
	}
	public static void ModularTiming_Evade(
		BattleUnitModel unit, BattleUnitModel attacker,
		SkillModel skill, BattleActionModel evadeAction, BattleActionModel attackAction,
		int actevent, BATTLE_EVENT_TIMING timing)
	{
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(attacker);
				modsa.Enact(unit, skill, evadeAction, attackAction, actevent, timing);
			}
		}
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_target_list.Clear();
			modsa.modsa_target_list.Add(attacker);
			modsa.Enact(unit, skill, evadeAction, attackAction, actevent, timing);
		}
		
		foreach (PassiveModel pasmodel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(attacker);
				modsa.Enact(unit, skill, evadeAction, attackAction, actevent, timing);
			}
		}
		foreach (EgoPassiveModel pasmodel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_target_list.Clear();
				modsa.modsa_target_list.Add(attacker);
				modsa.Enact(unit, skill, evadeAction, attackAction, actevent, timing);
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnReleaseStandBy))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnReleaseStandBy(BATTLE_EVENT_TIMING timing, BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["OnFieldedFromBackup"];
		
		foreach (PassiveModel pasmodel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(__instance, null, null, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel pasmodel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(__instance, null, null, null, actevent, timing);
			}
		}
	}
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnReturnToField))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnReturnToField(
		int retreatTurn,
		//BattleUnitModel triggerUnit,
		//BUFF_UNIQUE_KEYWORD retreatKeyword,
		//List<OnReleaseStandByOrOnReturnData> batonPassTargetAbilities,
		BATTLE_EVENT_TIMING timing, BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["OnReturnFromRetreat"];
		
		foreach (PassiveModel pasmodel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.valueList[9] = retreatTurn;
				modsa.Enact(__instance, null, null, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel pasmodel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.valueList[9] = retreatTurn;
				modsa.Enact(__instance, null, null, null, actevent, timing);
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnKillTarget))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnKillTarget(BattleActionModel actionOrNull, CoinModel coinOrNull, BattleUnitModel target, DAMAGE_SOURCE_TYPE dmgSrcType, BATTLE_EVENT_TIMING timing, BattleUnitModel killer, BattleUnitModel __instance)
	{
		BattleUnitModel unit = __instance;
		SkillModel skill = actionOrNull?._skill;
		int actevent = MainClass.timingDict["EnemyKill"];
		
		foreach (BuffModel buf in unit.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;
				modsa.modsa_coinModel = coinOrNull;
				modsa.modsa_victimModel = target;
				modsa.modsa_killerModel = unit;
				modsa.Enact(unit, skill, actionOrNull, null, actevent, timing);
			}
		}

		if (skill != null)
		{
			foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coinOrNull;
				modsa.modsa_victimModel = target;
				modsa.modsa_killerModel = unit;
				modsa.Enact(unit, skill, actionOrNull, null, actevent, timing);
			}
		}

		if (coinOrNull != null)
		{
			foreach (ModularSA modsa in GetAllModcaFromCoinModel(coinOrNull)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coinOrNull;
				modsa.modsa_victimModel = target;
				modsa.modsa_killerModel = unit;
				modsa.Enact(unit, skill, actionOrNull, null, actevent, timing);
			}
		}
		
		foreach (PassiveModel pasmodel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_coinModel = coinOrNull;
				modsa.modsa_victimModel = target;
				modsa.modsa_killerModel = unit;
				modsa.Enact(unit, skill, actionOrNull, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel pasmodel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.modsa_coinModel = coinOrNull;
				modsa.modsa_victimModel = target;
				modsa.modsa_killerModel = unit;
				modsa.Enact(unit, skill, actionOrNull, null, actevent, timing);
			}
		}
		
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				if (modsa.activationTiming != actevent) continue;
				supportPassive._script._owner = __instance;
				modsa.modsa_coinModel = coinOrNull;
				modsa.modsa_victimModel = target;
				modsa.modsa_killerModel = unit;
				modsa.Enact(__instance, skill, actionOrNull, null, actevent, timing);
			}
		}
	}

	/*
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnZeroHp))]
	[HarmonyPrefix]
	private static void Prefix_BattleUnitModel_OnZeroHp(BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["OnZeroHP"];
		foreach (PassiveModel passiveModel in __instance._passiveDetail.PassiveList.CopyList()) {
			if (!passiveModel.CheckActiveCondition()) continue;
			long passiveModel_intlong = passiveModel.Pointer.ToInt64();
			if (!modpaDict.ContainsKey(passiveModel_intlong)) continue;
					
			foreach (ModularSA modpa in modpaDict[passiveModel_intlong]) {
				modpa.modsa_passiveModel = passiveModel;
				modpa.Enact(__instance, null, null, null, 25, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}
	*/

	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnEndEnemyAttack))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnEndEnemyAttack(BattleActionModel action, BATTLE_EVENT_TIMING timing, BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["EnemyEndSkill"];
		BattleUnitModel attacker = action.Model;
		SkillModel skill = action.Skill;
		
		List<BattleUnitModel> targetList = action.GetAliveTargetUnitModelList();
		foreach (BattleUnitModel victim in targetList)
		{
			foreach (BuffModel buffModel in victim._buffDetail.GetActivatedBuffModelAll())
			{
				foreach (ModularSA modba in GetAllModbaFromBuffModel(buffModel))
				{
					if (modba.activationTiming != actevent) continue;
					modba.modsa_buffModel = buffModel;
					modba.modsa_victimModel = victim;
					modba.Enact(attacker, skill, action, null, actevent, timing);
				}
			}
			foreach (PassiveModel passiveModel in victim._passiveDetail.PassiveList.CopyList()) {
				foreach (ModularSA modpa in GetAllModpaFromPasmodel(passiveModel))
				{
					if (modpa.activationTiming != actevent) continue;
					modpa.modsa_passiveModel = passiveModel;
					modpa.modsa_victimModel = victim;
					modpa.Enact(attacker, skill, action, null, actevent, timing);
				}
			}
			foreach (EgoPassiveModel egoPassiveModel in victim._passiveDetail.EgoPassiveList.CopyList()) {
				foreach (ModularSA modpa in GetAllModpaFromPasmodel(egoPassiveModel, false))
				{
					if (modpa.activationTiming != actevent) continue;
					modpa.modsa_passiveModel = egoPassiveModel;
					modpa.modsa_victimModel = victim;
					modpa.Enact(attacker, skill, action, null, actevent, timing);
				}
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnStartCoin))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnStartCoin(BattleActionModel action, CoinModel coin, BATTLE_EVENT_TIMING timing, BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["OnCoinToss"];
		SkillModel skill = action.Skill;

		foreach (BuffModel buffModel in __instance._buffDetail.GetActivatedBuffModelAll()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buffModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.modsa_buffModel = buffModel;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
			}
		}

		if (__instance.TryCast<BattleUnitModel_Abnormality>() == null) // No Cores Please
		{
			foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
			}
		
			foreach (ModularSA modsa in GetAllModcaFromCoinModel(coin)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
			}
		}

		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
			}
		}
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodelSupport(supportPassive)) {
				if (modsa.activationTiming != actevent) continue;
				supportPassive._script._owner = __instance;
				modsa.modsa_coinModel = coin;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
			}
		}

		BeforeAnyFlip(__instance, action, null, coin, timing);
	}
	
	public static void BeforeAnyFlip(BattleUnitModel unit, BattleActionModel action, BattleActionModel oppoAction, CoinModel coin, BATTLE_EVENT_TIMING timing)
	{
		int actevent = MainClass.timingDict["BeforeAnyFlip"];
		SkillModel skill = action.Skill;

		foreach (BuffModel buffModel in unit._buffDetail.GetActivatedBuffModelAll()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buffModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.modsa_buffModel = buffModel;
				modsa.Enact(unit, skill, action, oppoAction, actevent, timing);
			}
		}

		if (unit.TryCast<BattleUnitModel_Abnormality>() == null) // No Cores Please
		{
			foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.Enact(unit, skill, action, oppoAction, actevent, timing);
			}

			if (coin != null)
			{
				foreach (ModularSA modsa in GetAllModcaFromCoinModel(coin)) {
					if (modsa.activationTiming != actevent) continue;
					modsa.modsa_coinModel = coin;
					modsa.Enact(unit, skill, action, oppoAction, actevent, timing);
				}
			}
		}

		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, action, oppoAction, actevent, timing);
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, skill, action, oppoAction, actevent, timing);
			}
		}
	}
	
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnRollOneCoin_AfterAttack))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_OnCoinAfterAttack(BattleActionModel action, CoinModel coin, int value, BATTLE_EVENT_TIMING timing, BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["OnCoinAfterAttack"];
		SkillModel skill = action.Skill;
		
		foreach (BuffModel buffModel in __instance.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in GetAllModbaFromBuffModel(buffModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.modsa_buffModel = buffModel;
				modsa.lastFinalDmg = value;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
			}
		}
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_coinModel = coin;
			modsa.lastFinalDmg = value;
			modsa.Enact(__instance, skill, action, null, actevent, timing);
		}
		
		foreach (ModularSA modsa in GetAllModcaFromCoinModel(coin)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.modsa_coinModel = coin;
			modsa.lastFinalDmg = value;
			modsa.Enact(__instance, skill, action, null, actevent, timing);
		}
		
		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.modsa_passiveModel = passiveModel;
				modsa.lastFinalDmg = value;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_coinModel = coin;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.lastFinalDmg = value;
				modsa.Enact(__instance, skill, action, null, actevent, timing);
			}
		}
		
		/*
		SupportPasPatch.SupportPassiveInit(modpaDict);
		foreach (SupporterPassiveModel supportPassive in MainClass.activeSupporterPassiveList)
		{
			List<ModularSA> modpaList = GetAllModpaFromPasmodelSupport(supportPassive);
			foreach (ModularSA modpa in modpaList)
			{
				supportPassive._script._owner = __instance;
				modpa.modsa_coinModel = coin;
				modpa.lastFinalDmg = value;
				modpa.Enact(__instance, skill, action, null, actevent, timing);
			}
		}*/
	}

	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.GetMpUsageByEgoAdder))]
	[HarmonyPostfix]
	private static void Postfix_SkillModel_GetMpUsage(
		int originUsage,
		BattleActionModel actionNullable,
		BattleEgoModel egoModelNullable,
		bool isOverclock,
		ref int __result,
		BattleUnitModel __instance)
	{
		BattleUnitModel unit = __instance;
		if (unit == null) return;
		SkillModel skill = null;
		if (actionNullable != null) skill = actionNullable._skill;
		else if (egoModelNullable?._awakeningSkillModel != null) skill = egoModelNullable._awakeningSkillModel;
		else if (egoModelNullable?._corrosionSkillModel != null) skill = egoModelNullable._corrosionSkillModel;
		else return;
		
		int actevent = MainClass.timingDict["EGOCostMP"];
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.valueList[9] = originUsage + __result;
			modsa.valueList[8] = isOverclock ? 1 : 0;
			modsa.Enact(unit, skill, actionNullable, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			__result = modsa.valueList[9] - originUsage;
		}

		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.valueList[9] = originUsage + __result;
				modsa.valueList[8] = isOverclock ? 1 : 0;
				modsa.Enact(unit, skill, actionNullable, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.valueList[9] - originUsage;
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.valueList[9] = originUsage + __result;
				modsa.valueList[8] = isOverclock ? 1 : 0;
				modsa.Enact(unit, skill, actionNullable, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.valueList[9] - originUsage;
			}
		}
	}
	
	/*
	[HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.GetAttributeUseCostAdderByAttributeStock))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_EGOUseCost(
		UnitSinModel sinModel,
		ATTRIBUTE_TYPE type,
		int originCost,
		bool isOverClock,
		ref int __result,
		BattleUnitModel __instance)
	{
		int actevent = MainClass.timingDict["EGOCost"];
		SkillModel skill = sinModel.GetSkill();
		BattleActionModel action = sinModel._currentAction;
		int sintype = type == ATTRIBUTE_TYPE.NONE ? -1 : (int)type;
		
		if (skill != null)
		{
			foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = originCost + __result;
				modsa.valueList[8] = isOverClock ? 1 : 0;
				modsa.valueList[7] = sintype;
				modsa.Enact(__instance, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.valueList[9] - originCost;
			}
		}

		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.valueList[9] = originCost + __result;
				modsa.valueList[8] = isOverClock ? 1 : 0;
				modsa.valueList[7] = sintype;
				modsa.Enact(__instance, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.valueList[9] - originCost;
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.valueList[9] = originCost + __result;
				modsa.valueList[8] = isOverClock ? 1 : 0;
				modsa.valueList[7] = sintype;
				modsa.Enact(__instance, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				__result = modsa.valueList[9] - originCost;
			}
		}
	}*/
	
	/*
	[HarmonyPatch(typeof(BattleEgoModel), nameof(BattleEgoModel.GetResourceNeedArray))]
	[HarmonyPostfix]
	private static void Postfix_BattleEgoModel_EGOUseCost(
		ref Il2CppStructArray<AttributeNeed> __result,
		BattleEgoModel __instance)
	{
		UnitSinModel sin = __instance._originSin;
		if (sin == null) return;
		BattleUnitModel unit = sin.Model;
		if (unit == null) return;
		SkillModel skill = sin.GetSkill();
		BattleActionModel action = sin._currentAction;
		
		int actevent = MainClass.timingDict["EGOCost"];
		
		int need_crimson = 0;
		int need_scarlet = 0;
		int need_amber = 0;
		int need_shamrock = 0;
		int need_azure = 0;
		int need_indigo = 0;
		int need_violet = 0;
		
		for (int i = 0; i < __result.Count; i++)
		{
			AttributeNeed sinneed = __result[i];
			switch (sinneed.attributeType)
			{
				case ATTRIBUTE_TYPE.CRIMSON: {
					need_crimson = sinneed.need;
				} break;
				case ATTRIBUTE_TYPE.SCARLET: {
					need_scarlet = sinneed.need;
				} break;
				case ATTRIBUTE_TYPE.AMBER: {
					need_amber = sinneed.need;
				} break;
				case ATTRIBUTE_TYPE.SHAMROCK: {
					need_shamrock = sinneed.need;
				} break;
				case ATTRIBUTE_TYPE.AZURE: {
					need_azure = sinneed.need;
				} break;
				case ATTRIBUTE_TYPE.INDIGO: {
					need_indigo = sinneed.need;
				} break;
				case ATTRIBUTE_TYPE.VIOLET: {
					need_violet = sinneed.need;
				} break;
				default: {
					// Do nothing
				} break;
			}
		}
		
		if (skill != null)
		{
			foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[0] = need_crimson;
				modsa.valueList[1] = need_scarlet;
				modsa.valueList[2] = need_amber;
				modsa.valueList[3] = need_shamrock;
				modsa.valueList[4] = need_azure;
				modsa.valueList[5] = need_indigo;
				modsa.valueList[6] = need_violet;
				modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				need_crimson = modsa.valueList[0];
				need_scarlet = modsa.valueList[1];
				need_amber = modsa.valueList[2];
				need_shamrock = modsa.valueList[3];
				need_azure = modsa.valueList[4];
				need_indigo = modsa.valueList[5];
				need_violet = modsa.valueList[6];
			}
		}

		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.valueList[0] = need_crimson;
				modsa.valueList[1] = need_scarlet;
				modsa.valueList[2] = need_amber;
				modsa.valueList[3] = need_shamrock;
				modsa.valueList[4] = need_azure;
				modsa.valueList[5] = need_indigo;
				modsa.valueList[6] = need_violet;
				modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				need_crimson = modsa.valueList[0];
				need_scarlet = modsa.valueList[1];
				need_amber = modsa.valueList[2];
				need_shamrock = modsa.valueList[3];
				need_azure = modsa.valueList[4];
				need_indigo = modsa.valueList[5];
				need_violet = modsa.valueList[6];
			}
		}
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.valueList[0] = need_crimson;
				modsa.valueList[1] = need_scarlet;
				modsa.valueList[2] = need_amber;
				modsa.valueList[3] = need_shamrock;
				modsa.valueList[4] = need_azure;
				modsa.valueList[5] = need_indigo;
				modsa.valueList[6] = need_violet;
				modsa.Enact(unit, skill, action, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				need_crimson = modsa.valueList[0];
				need_scarlet = modsa.valueList[1];
				need_amber = modsa.valueList[2];
				need_shamrock = modsa.valueList[3];
				need_azure = modsa.valueList[4];
				need_indigo = modsa.valueList[5];
				need_violet = modsa.valueList[6];
			}
		}
		
		for (int i = 0; i < __result.Count; i++)
		{
			AttributeNeed sinneed = __result[i];
			switch (sinneed.attributeType)
			{
				case ATTRIBUTE_TYPE.CRIMSON: {
					AttributeNeed sinneed_new = new() {attributeType = sinneed.attributeType, need = need_crimson, current = sinneed.current};
					__result[i] = sinneed_new;
				} break;
				case ATTRIBUTE_TYPE.SCARLET: {
					AttributeNeed sinneed_new = new() {attributeType = sinneed.attributeType, need = need_scarlet, current = sinneed.current};
					__result[i] = sinneed_new;
				} break;
				case ATTRIBUTE_TYPE.AMBER: {
					AttributeNeed sinneed_new = new() {attributeType = sinneed.attributeType, need = need_amber, current = sinneed.current};
					__result[i] = sinneed_new;
				} break;
				case ATTRIBUTE_TYPE.SHAMROCK: {
					AttributeNeed sinneed_new = new() {attributeType = sinneed.attributeType, need = need_shamrock, current = sinneed.current};
					__result[i] = sinneed_new;
				} break;
				case ATTRIBUTE_TYPE.AZURE: {
					AttributeNeed sinneed_new = new() {attributeType = sinneed.attributeType, need = need_azure, current = sinneed.current};
					__result[i] = sinneed_new;
				} break;
				case ATTRIBUTE_TYPE.INDIGO: {
					AttributeNeed sinneed_new = new() {attributeType = sinneed.attributeType, need = need_indigo, current = sinneed.current};
					__result[i] = sinneed_new;
				} break;
				case ATTRIBUTE_TYPE.VIOLET: {
					AttributeNeed sinneed_new = new() {attributeType = sinneed.attributeType, need = need_violet, current = sinneed.current};
					__result[i] = sinneed_new;
				} break;
				default: {
					// Do nothing
				} break;
			}
		}
	}*/

	public static List<long> trigdata_pointer_list = new();
	
	[HarmonyPatch(typeof(BattleUnitView), nameof(BattleUnitView.ViewAbilityTypo))]
	[HarmonyPrefix]
	public static bool Prefix_AbilityTriggeredData_OnPrinted(
		AbilityTriggeredData triggerdData,
		BattleUnitDamageTypoUISlot slot,
		ref BattleUnitDamageTypoUISlot __result,
		BattleUnitView __instance)
	{
		long trigdata_pointer = triggerdData.Pointer.ToInt64();
		if (!trigdata_pointer_list.Contains(trigdata_pointer)) return true;
		trigdata_pointer_list.Remove(trigdata_pointer);
		int instanceID = triggerdData.TargetInstanceID;
		//if (instanceID != 666999666) return true;
		BattleObjectManager battleObjManager = SingletonBehavior<BattleObjectManager>.Instance;
		
		BattleUnitModel unit = null;
		foreach (BattleUnitModel x in battleObjManager.GetModelList()) {
			if (x.InstanceID == instanceID) {
				unit = x;
				break;
			}
		}
		if (unit == null) return true;
		
		int actevent = MainClass.timingDict["TrigData"];
		int valuevalue = triggerdData.Value;
		BATTLE_EVENT_TIMING timing = triggerdData.Timing;

		SkillModel skill = null;
		BattleActionModel action = null;
		BattleSkillViewer currentSkillViewer = __instance.GetCurrentSkillViewer();
		if (currentSkillViewer != null)
		{
			skill = currentSkillViewer._currentSkillModel;
			action = currentSkillViewer.CurrentActionModel;
			if (skill != null)
			{
				foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
					if (modsa.activationTiming != actevent) continue;
					modsa.valueList[9] = valuevalue;
					modsa.Enact(unit, skill, action, null, actevent, timing);
				}
			}
			
		}
		
		foreach (PassiveModel pasmodel in unit._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = valuevalue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(unit, skill, action, null, actevent, timing);
			}
		}
		foreach (EgoPassiveModel pasmodel in unit._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(pasmodel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = valuevalue;
				modsa.modsa_passiveModel = pasmodel;
				modsa.Enact(unit, skill, action, null, actevent, timing);
			}
		}

		__result = null;
		return false;
	}
	
	public static BattleLog battleLog_sct = null;
	
	[HarmonyPatch(typeof(BattleUnitView), nameof(BattleUnitView.OpenSkillInfoUI))]
	[HarmonyPrefix]
	private static void OpenSkillInfoUI(BattleLog log, LogSkillAbilityData skillData, bool isAttack, BattleUnitView __instance)
	{
		BattleSkillViewer currentSkillViewer = __instance.GetCurrentSkillViewer();
		if (currentSkillViewer == null) return;
		
		BattleUnitModel unit = currentSkillViewer.GetModel() ?? __instance.unitModel;
		SkillModel skill = currentSkillViewer.GetSkillModel();
		// MainClass.LogModular($"StartVisualCoinToss, skill = {skill.GetID()}");

		//var skillData_fromStatic = Singleton<StaticDataManager>.Instance._skillList.GetData(skillID);
		//var model = __instance._unitModel.UnitDataModel;
		//MainClass.LogModular($"Coin toss, skill = {skillID}, model level = {model.Level}, model sync level = {model.SyncLevel}");
		//var skillModel = new SkillModel(skillData_fromStatic, model.Level, model.SyncLevel);
		//skillModel.Init(); needed to get noticed by modular skill timing?

		int actevent = MainClass.timingDict["VisualSCT"];
		battleLog_sct = log;
		int v9 = isAttack ? 1 : 0;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.valueList[9] = v9;
			modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = v9;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[9] = v9;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}

	
	[HarmonyPatch(typeof(BattleUnitView), nameof(BattleUnitView.EndBehaviourAction))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitView_EndBehaviourAction(BattleActionLog actionLog, BattleUnitView __instance)
	{
		BattleSkillViewer currentSkillViewer = __instance.GetCurrentSkillViewer();
		if (currentSkillViewer == null) return;
		BattleUnitModel unit = currentSkillViewer.GetModel() ?? __instance.unitModel;
		SkillModel skill = currentSkillViewer.GetSkillModel();

		int actevent = MainClass.timingDict["VisualEndBhv"];
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}

	/*
	[HarmonyPatch(typeof(BattleUnitView), nameof(BattleUnitView.StartCoinToss))]
	[HarmonyPrefix]
	private static void Prefix_BattleUnitView_StartCoinToss(
		BattleLog log,
		int InstanceID,
		VIEW_TYPE vt,
		int skillId,
		int targetCharacterId,
		List<SkillPowerData> skillPowerDataList,
		int coinLogIndex,
		bool isDuel,
		LogSkillAbilityData skillData,
		bool isAttack, BattleUnitView __instance)
	{
		BattleSkillViewer currentSkillViewer = __instance.GetCurrentSkillViewer();
		if (currentSkillViewer == null) return;

		BattleUnitModel unit = currentSkillViewer.GetModel() ?? __instance.unitModel;
		SkillModel skill = currentSkillViewer.GetSkillModel();
		
		int actevent = MainClass.timingDict["VisualStartCoinToss"];
		battleLog_sct = log;
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill)) {
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in GetAllModpaFromPasmodel_Fast(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}*/
	
	[HarmonyPatch(typeof(BattleUnitView), nameof(BattleUnitView.OnEndDuel))]
	[HarmonyPrefix]
	private static void Prefix_BattleUnitView_OnEndDuel(BattleUnitView __instance)
	{
		BattleSkillViewer currentSkillViewer = __instance.GetCurrentSkillViewer();
		if (currentSkillViewer == null)
		{
			MainClass.LogModular("StartVisualDuelEnd currentSkillViewer is Null");
			return;
		}

		BattleUnitModel unit = currentSkillViewer.GetModel();
		if (unit == null)
		{
			MainClass.LogModular("StartVisualDuelEnd currentSkillViewer.GetModel() is Null. Switching to BattleUnitView.unitModel");
			unit = __instance.unitModel;
		}
		SkillModel skill = currentSkillViewer.GetSkillModel();

		int actevent = MainClass.timingDict["StartVisualDuelEnd"];
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill))
		{
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitView), nameof(BattleUnitView.OnGiveDamage))]
	[HarmonyPrefix]
	private static void Prefix_BattleUnitView_OnGiveDamage(BattleUnitView __instance)
	{
		BattleSkillViewer currentSkillViewer = __instance.GetCurrentSkillViewer();
		if (currentSkillViewer == null)
		{
			MainClass.LogModular("StartVisualGiveDamage currentSkillViewer is Null");
			return;
		}

		BattleUnitModel unit = currentSkillViewer.GetModel();
		if (unit == null)
		{
			MainClass.LogModular("StartVisualGiveDamage currentSkillViewer.GetModel() is Null. Switching to BattleUnitView.unitModel");
			unit = __instance.unitModel;
		}
		SkillModel skill = currentSkillViewer.GetSkillModel();
		
		int actevent = MainClass.timingDict["StartVisualGiveDamage"];
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill))
		{
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitView), nameof(BattleUnitView.OnStartDuel))]
	[HarmonyPrefix]
	private static void Prefix_BattleUnitView_OnStartDuel(BattleUnitView __instance)
	{
		BattleSkillViewer currentSkillViewer = __instance.GetCurrentSkillViewer();
		if (currentSkillViewer == null)
		{
			MainClass.LogModular("StartVisualDuel currentSkillViewer is Null");
			return;
		}

		BattleUnitModel unit = currentSkillViewer.GetModel();
		if (unit == null)
		{
			MainClass.LogModular("StartVisualDuel currentSkillViewer.GetModel() is Null. Switching to BattleUnitView.unitModel");
			unit = __instance.unitModel;
		}
		SkillModel skill = currentSkillViewer.GetSkillModel();
		
		int actevent = MainClass.timingDict["StartVisualDuel"];
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill))
		{
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitView), nameof(BattleUnitView.OnDie))]
	[HarmonyPrefix]
	private static void Prefix_BattleUnitView_OnVisualDie(BattleUnitView __instance)
	{
		BattleSkillViewer currentSkillViewer = __instance.GetCurrentSkillViewer();
		if (currentSkillViewer == null)
		{
			MainClass.LogModular("StartVisualDie currentSkillViewer is Null");
			return;
		}

		BattleUnitModel unit = currentSkillViewer.GetModel();
		if (unit == null)
		{
			MainClass.LogModular("StartVisualDie currentSkillViewer.GetModel() is Null. Switching to BattleUnitView.unitModel");
			unit = __instance.unitModel;
		}
		SkillModel skill = currentSkillViewer.GetSkillModel();
		
		int actevent = MainClass.timingDict["StartVisualDie"];
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill))
		{
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitView), nameof(BattleUnitView.OnChaseTarget))]
	[HarmonyPrefix]
	private static void Prefix_BattleUnitView_OnChaseTarget(BattleUnitView __instance)
	{
		BattleSkillViewer currentSkillViewer = __instance.GetCurrentSkillViewer();
		if (currentSkillViewer == null)
		{
			MainClass.LogModular("StartVisualChaseTarget currentSkillViewer is Null");
			return;
		}

		BattleUnitModel unit = currentSkillViewer.GetModel();
		if (unit == null)
		{
			MainClass.LogModular("StartVisualChaseTarget currentSkillViewer.GetModel() is Null. Switching to BattleUnitView.unitModel");
			unit = __instance.unitModel;
		}
		SkillModel skill = currentSkillViewer.GetSkillModel();
		
		int actevent = MainClass.timingDict["StartVisualChaseTarget"];
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill))
		{
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitView), nameof(BattleUnitView.OnPartDestroyed))]
	[HarmonyPrefix]
	private static void Prefix_BattleUnitView_OnPartDestroyed(BattleUnitView __instance)
	{
		BattleSkillViewer currentSkillViewer = __instance.GetCurrentSkillViewer();
		if (currentSkillViewer == null)
		{
			MainClass.LogModular("StartVisualPartDestroy currentSkillViewer is Null");
			return;
		}

		BattleUnitModel unit = currentSkillViewer.GetModel();
		if (unit == null)
		{
			MainClass.LogModular("StartVisualPartDestroy currentSkillViewer.GetModel() is Null. Switching to BattleUnitView.unitModel");
			unit = __instance.unitModel;
		}
		SkillModel skill = currentSkillViewer.GetSkillModel();
		
		int actevent = MainClass.timingDict["StartVisualPartDestroy"];
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill))
		{
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}

	[HarmonyPatch(typeof(BattleUnitView),  nameof(BattleUnitView.StartBehaviourAction))]
	[HarmonyPrefix]
	private static void StartBehaviourAction(BattleUnitView __instance)
	{
		BattleSkillViewer currentSkillViewer = __instance.GetCurrentSkillViewer();
		if (currentSkillViewer == null)
		{
			MainClass.LogModular("StartVisualSkillUse currentSkillViewer is Null");
			return;
		}
		
		BattleUnitModel unit = currentSkillViewer.GetModel();
		if (unit == null)
		{
			MainClass.LogModular("StartVisualSkillUse currentSkillViewer.GetModel() is Null. Switching to BattleUnitView.unitModel");
			unit = __instance.unitModel;
		}
		SkillModel skill = currentSkillViewer.GetSkillModel();
		
		int actevent = MainClass.timingDict["StartVisualSkillUse"];
		
		foreach (ModularSA modsa in GetAllModsaFromSkillModel(skill))
		{
			if (modsa.activationTiming != actevent) continue;
			modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
		}
		
		foreach (PassiveModel passiveModel in unit._passiveDetail._passivelist.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(passiveModel))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
		
		foreach (EgoPassiveModel egoPassiveModel in unit._passiveDetail._egoPassiveList.CopyList())
		{
			foreach (ModularSA modsa in GetAllModpaFromPasmodel(egoPassiveModel, false))
			{
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
			}
		}
	}


	[HarmonyPatch(typeof(SkillModel), nameof(SkillModel.TryGetOverwriteAtkBehaviour))]
	[HarmonyPostfix]
	public static void TryGetOverwriteAtkBehaviour_Postfix(SkillModel __instance, CoinModel coin, ref ATK_BEHAVIOUR atkBehaviour, ref bool __result)
	{
		foreach (ModularSA modsa in GetAllModsaFromSkillModel_Fast(__instance)) {
			if (modsa.EXPECTED) continue;
			ATK_BEHAVIOUR atkType = modsa.atktype;
			if (atkType != ATK_BEHAVIOUR.NONE) {
				atkBehaviour = modsa.atktype;
				__result = true;
			}
		}
		foreach (ModularSA modsa in GetAllModcaFromCoinModel(coin)) {
			if (modsa.EXPECTED) continue;
			ATK_BEHAVIOUR atkType = modsa.atktype;
			if (atkType != ATK_BEHAVIOUR.NONE) {
				atkBehaviour = modsa.atktype;
				__result = true;
			}
		}
	}
	
	[HarmonyPatch(typeof(CharacterAppearance), nameof(CharacterAppearance.ChangeMotion))]
	[HarmonyPrefix]
	private static void Prefix_CharApp_ChangeMotion(
		ref MOTION_DETAIL motiondetail,
		bool forcely,
		ref int index,
		ref bool isOverKill,
		Il2CppSystem.Action changeGroup,
		bool muteSound,
		CharacterAppearance __instance)
	{
		BattleUnitView unitView = __instance._battleUnitView;
		if (!unitView) return;
		BattleUnitModel unit = unitView._unitModel;
		if (unit == null) return;
		
		/*
		BattleActionLog actionLog = unitView.CurrentActionLog;
		if (actionLog == null) return;
		BattleLog battleLog = actionLog._systemLog;
		if (battleLog == null) return;
		BattleDuelViewer duelViewer = unitView._currentDuelViewer;
		MainClass.LogModular("DuelViewer null: " + !duelViewer, true);
		MainClass.LogModular("GetRemainedCoinCount: " + battleLog.GetRemainedCoinCount(), true);
		*/
		
		int actevent = MainClass.timingDict["ChangeMotion"];
		BattleSkillViewer skillViewer = unitView.GetCurrentSkillViewer();
		SkillModel skill = skillViewer?.GetSkillModel();
		if (skill != null)
		{
			foreach (ModularSA modsa in GetAllModsaFromSkillModel_Fast(skill)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[7] = (int)motiondetail;
				modsa.valueList[8] = isOverKill ? 1 : 0;
				modsa.valueList[9] = index;
				modsa.modsa_motionDetail = motiondetail;
				modsa.Enact(unit, skill, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
				motiondetail = modsa.modsa_motionDetail;
				index = modsa.valueList[9];
				isOverKill = modsa.valueList[8] > 0;
				/*if (modca.modsa_motionDetail == null) continue;
				motiondetail = modca.modsa_motionDetail.Detail;
				index = modca.modsa_motionDetail.Index;
				__instance._currentMotiondetail = modca.modsa_motionDetail.Detail;
				modca.modsa_motionDetail = null;*/
			}
		}
		
		
		/*
		foreach (var behavior in battleLog.GetAllBehaviourLog_Start())
		{
			var actor = battleLog.GetCharacterInfo(behavior._instanceID); //get actor

			var skillID = behavior._skillID;
			var skillViewer = unitView.GetSkillViewer(skillID);
			if (skillViewer == null) return;
			var coinIdx = skillViewer.CurCoinLogIndex;
			var model = __instance._battleUnitView._unitModel;

			var skillModel = skillViewer.CurrentSkillModel;
			if (skillModel == null) return;
		
			if (behavior._instanceID != actor.instanceID || __instance._battleUnitView._instanceID != actor.instanceID)
				continue;

			// enact on coin scripts
			var coin = skillModel.CoinList.GetLastElement();
			if (coinIdx >= 0 && coinIdx < skillModel.CoinList.Count) coin = skillModel.CoinList[coinIdx];

			int timing = MainClass.timingDict["ChangeMotion"];
			foreach (ModularSA modca in GetAllModcaFromCoinModel(coin)) {
				modca.modsa_coinModel = coin;
				modca.Enact(model, skillModel, null, null, timing, BATTLE_EVENT_TIMING.NONE);
				if (modca.modsa_motionDetail == null) continue;
				motiondetail = modca.modsa_motionDetail.Detail;
				index = modca.modsa_motionDetail.Index;
				__instance._currentMotiondetail = modca.modsa_motionDetail.Detail;
				modca.modsa_motionDetail = null;
			}
		}
		*/
	}
	
	// Added to during Combat Start in Consq tagforsort
	public static List<BattleActionModel> rangedList_modular = new();
	public static List<BattleActionModel> lateList_modular = new();
	
	[HarmonyPatch(typeof(BattleActionModelManager), nameof(BattleActionModelManager.SortActions))]
	[HarmonyPostfix]
	public static void Postfix_BattleActionModelManager_SortActions(BattleActionModelManager __instance)
	{
		//int actevent = MainClass.timingDict["SortAction"];
		//List<BattleActionModel> actionList_copy = __instance._actionList.CopyList();

		List<BattleActionModel> rangedList = new();
		List<BattleActionModel> lateList = new();
		foreach (BattleActionModel action in __instance._actionList)
		{
			if (rangedList_modular.Contains(action)) {
				rangedList.Add(action);
				continue;
			}
			if (lateList_modular.Contains(action)) {
				lateList.Add(action);
				continue;
			}
			
			SkillModel skill = action.Skill;
			List<AbilityData> abilityData_list = skill.GetSkillAbilityScript();
			foreach (AbilityData abilityData in abilityData_list)
			{
				string abilityScriptname = abilityData.ScriptName;
				if (abilityScriptname == "ranged") {
					rangedList.Add(action);
					break;
				}
				if (abilityScriptname == "late") {
					lateList.Add(action);
					break;
				}
			}
		}
		
		rangedList_modular.Clear();
		lateList_modular.Clear();
		
		rangedList.Reverse(); // so that Insert() is in correct order. InsertRange() would be the fix, but I can't get it to work.
		foreach (BattleActionModel action in rangedList)
		{
			__instance._actionList.Remove(action);
			__instance._actionList.Insert(0, action);
		}
		
		foreach (BattleActionModel action in lateList)
		{
			__instance._actionList.Remove(action);
			__instance._actionList.Add(action);
		}
	}
	
	/*
	public static Dictionary<SinActionModel_Abnormality_Part, int> speed_dict = new();
	[HarmonyPatch(typeof(SinActionModel_Abnormality_Part), nameof(SinActionModel_Abnormality_Part.GetCurrentSpeed))]
	[HarmonyPostfix]
	public static void Postfix_SinActionModel_GetCurrentSpeed(ref int __result, SinActionModel_Abnormality_Part __instance)
	{
		MainClass.LogModular("Postfix_SinActionModel_GetCurrentSpeed");
		if (speed_dict.ContainsKey(__instance))
		{
			__result = speed_dict[__instance];
			return;
		}
	
		BattleUnitModel unit = __instance.UnitModel;
		int speedAdder_max = unit.GetMaxSpeedAdder();
		int speedAdder_min = unit.GetMinSpeedAdder();
		int speedAdder_gen = unit.GetSpeedAdder();
		int speed_max = unit.GetSpeedUpperLimit();
		int speed_min = unit.GetSpeedLowerLimit();
		MainClass.LogModular(speedAdder_max + " | " + speedAdder_min + " | " + speedAdder_gen + " | " + speed_max + " | " + speed_min);
		int ult = MainClass.rng.Next(speed_min, speed_max+1);
		speed_dict[__instance] = ult;
		__result = ult;
	}*/
	
	[HarmonyPatch(typeof(SinActionModel), nameof(SinActionModel.GetSlotWeight))]
	[HarmonyPostfix]
	public static void Postfix_SinActionModel_GetSlotWeight(ref int __result, SinActionModel __instance)
	{
		if (__result > 1) return;
		if (__instance.GetSlotIndex() != 0) return;
		BattleUnitModel unit = __instance.UnitModel;
		if (unit == null) return;
		//if (unit.GetPermanentSinActionListCount() > 1) return;
		UnitDataModel unitDataModel = unit.UnitDataModel;
		if (unitDataModel == null) return;
		
		List<string> unitKeywordList = unitDataModel.ClassInfo.unitKeywordList;
		if (!unitKeywordList.Contains("2weight")) return;
		__result = 2;
	}

	[HarmonyPatch(typeof(BattleActionModel), nameof(BattleActionModel.SetTarget))]
	[HarmonyPostfix]
	public static void Postfix_SinActionModel_SelectSinB(BattleActionModel __instance)
	{
		//int errorstep = 1;
		//MainClass.LogModular("Step "+ errorstep);
		if (__instance.GetSkillTargetType() != SKILL_TARGET_TYPE.RANDOM) return;
		if (__instance.Model.Faction != UNIT_FACTION.ENEMY) return;

		foreach (AbilityData abilityData in __instance.Skill.skillData.abilityScriptList)
		{
			string abilityScriptname = abilityData.ScriptName;
			if (abilityScriptname == "slotweight_fill_disable") return;
		}
		MainClass.LogModular("Slotweight Fill In against Sinners");
		/*BattleActionModel action = sin._currentAction;
		errorstep += 1;
		MainClass.LogModular("Step "+ errorstep);
		if (action.GetSkillTargetType() != SKILL_TARGET_TYPE.RANDOM) return;*/
		//if (__instance.GetSkillTargetType() != SKILL_TARGET_TYPE.RANDOM || overwritedTargetType != SKILL_TARGET_TYPE.NONE)
		//{
		//	if (overwritedTargetType != SKILL_TARGET_TYPE.RANDOM) return;
		//}
		BattleActionModel.TargetDataDetail targetDataDetail = __instance._targetDataDetail;
		BattleActionModel.TargetDataDetail.TargetDataSet targetDataSet = targetDataDetail.GetCurrentTargetSet();
		TargetSinActionData mainTarget = targetDataSet._mainTarget;
		List<TargetSinActionData> subTargetList = targetDataSet._subTargetList;
		
		int subtarget_count = subTargetList.Count;
		int mainSlotWeight = mainTarget._targetSinAction.GetSlotWeight();
		int weightdiff = mainSlotWeight - mainTarget._count;
		if (weightdiff > 0 && subtarget_count > 0)
		{
			int i = subTargetList.Count - 1;
			while (i >= 0 && weightdiff > 0)
			{
				TargetSinActionData subtarget = subTargetList[i];
				i -= 1;
				int maxdrain = Math.Min(subtarget._count, weightdiff);
				if (subtarget._count - maxdrain < 1)
				{
					mainTarget._count += maxdrain;
					weightdiff -= maxdrain;
					subTargetList.Remove(subtarget);
				}
				else
				{
					mainTarget._count += maxdrain;
					weightdiff -= maxdrain;
					subtarget._count -= maxdrain;
				}
			}
		}
		
		
		int i_1 = 0;
		while (targetDataSet._subTargetList.Count > 0 && targetDataSet._subTargetList.Count > i_1)
		{
			TargetSinActionData subtarget_1 = subTargetList[i_1];
			i_1 += 1;
			weightdiff = subtarget_1._targetSinAction.GetSlotWeight() - subtarget_1._count;
			if (weightdiff > 0 && targetDataSet._subTargetList.Count > i_1)
			{
				int i_2 = targetDataSet._subTargetList.Count - 1;
				while (i_2 >= i_1 && weightdiff > 0)
				{
					TargetSinActionData subtarget_2 = subTargetList[i_2];
					i_2 -= 1;
					int maxdrain = Math.Min(subtarget_2._count, weightdiff);
					if (subtarget_2._count - maxdrain < 1)
					{
						subtarget_1._count += maxdrain;
						weightdiff -= maxdrain;
						targetDataSet._subTargetList.Remove(subtarget_2);
					}
					else
					{
						subtarget_1._count += maxdrain;
						weightdiff -= maxdrain;
						subtarget_2._count -= maxdrain;
					}
				}
				
			}
		}
	}
	
	[HarmonyPatch(typeof(StageBuffManager), nameof(StageBuffManager.CheckKeywordValid))]
	[HarmonyPostfix]
	private static void Postfix_StageBuffManager_CheckKeywordValid(BUFF_UNIQUE_KEYWORD keyword, ref bool __result)
	{
		__result = true;
	}
	
	[HarmonyPatch(typeof(StageController), nameof(StageController.StartRoundAfterAbnormalityChoice_UI))]
    [HarmonyPrefix]
    public static void Prefix_StageController_FixedUpdate(StageController __instance)
    {
		List<BattleUnitModel> unitList = SingletonBehavior<BattleObjectManager>.Instance.GetModelList();
		int actevent = MainClass.timingDict["WaitCommand"];
		List<BattleActionModel> bamList = Singleton<BattleActionModelManager>.Instance.GetActionList();

		bool refreshState = false;
		foreach (BattleUnitModel unit in unitList)
		{
			foreach (PassiveModel passiveModel in unit._passiveDetail.PassiveList)
			{
				if (!passiveModel.CheckActiveCondition()) continue;
				long passiveModel_intlong = passiveModel.Pointer.ToInt64();
				if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

				foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
				{
					modpa.modsa_passiveModel = passiveModel;
					modpa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
					refreshState = true;
				}
			}

			foreach (PassiveModel passiveModel in unit._passiveDetail.EgoPassiveList)
			{
				if (!passiveModel.CheckActiveCondition()) continue;
				long passiveModel_intlong = passiveModel.Pointer.ToInt64();
				if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

				foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
				{
					modpa.modsa_passiveModel = passiveModel;
					modpa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
					refreshState = true;
				}
			}

			foreach (BuffModel buffModel in unit._buffDetail.GetActivatedBuffModelAll())
			{
				long buffmodel_intlong = buffModel.Pointer.ToInt64();
				if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

				foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
				{
					modba.modsa_buffModel = buffModel;
					modba.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
					refreshState = true;
				}
			}
		}
		
		foreach(BattleActionModel bam in bamList)
		{
			SkillModel skill = bam.Skill;
			if (skill == null) continue;
			long intLong = skill.Pointer.ToInt64();
			if (SkillScriptInitPatch.modsaDict.ContainsKey(intLong))
			{
				foreach(ModularSA modsa in SkillScriptInitPatch.modsaDict[intLong])
				{
					modsa.Enact(bam._model, skill, bam, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
					refreshState = true;
				}
			}
		}

		if (refreshState) UniquePatches.VisualUpdateForSpecial();
    }

	[HarmonyPatch(typeof(SinActionModel), nameof(SinActionModel.DeSelectSin))]
    [HarmonyPostfix]
    public static void Postfix_SinActionModel_DeSelectSin(SinActionModel __instance)
    {
        // try
        // {
        //     SingletonBehavior<BattleUIRoot>.Instance?.NewOperationController?.GetSinActionSlot(sam)?._firstSinSlot?._effectManager?._skillEffectList?.Clear();
        //     SingletonBehavior<BattleUIRoot>.Instance?.NewOperationController?.GetSinActionSlot(sam)?._secondSinSlot?._effectManager?._skillEffectList?.Clear();
        // }
        // catch { }
        // List<BattleUnitModel> unitList = SingletonBehavior<BattleObjectManager>.Instance.GetModelList();
        int actevent = MainClass.timingDict["OnDeselectSin"];
        // MTCustomScripts.Main.lastSinSlotIndex = __instance.GetSlotIndex();
        BattleUnitModel sourceUnit = __instance._unitModel;

        bool refreshState = false;

        SkillModel skillModel = __instance?._currentBattleAction?._skill;
        if (skillModel != null)
        {
            long skillmodel_intlong = skillModel.Pointer.ToInt64();
            if (SkillScriptInitPatch.modsaDict.ContainsKey(skillmodel_intlong))
            {
                foreach (ModularSA modsa in SkillScriptInitPatch.modsaDict[skillmodel_intlong].ToArray())
                {
					modsa.lastSinSlotIndex = __instance.GetSlotIndex();
                    modsa.Enact(sourceUnit, skillModel, __instance?._currentBattleAction, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }
        }

        if (sourceUnit != null)
        {
            foreach (PassiveModel passiveModel in sourceUnit._passiveDetail.PassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    modpa.modsa_passiveModel = passiveModel;
					modpa.lastSinSlotIndex = __instance.GetSlotIndex();
                    modpa.Enact(sourceUnit, __instance?._currentBattleAction?._skill, __instance?._currentBattleAction, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }

            foreach (PassiveModel passiveModel in sourceUnit._passiveDetail.EgoPassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    modpa.modsa_passiveModel = passiveModel;
					modpa.lastSinSlotIndex = __instance.GetSlotIndex();
                    modpa.Enact(sourceUnit, __instance?._currentBattleAction?._skill, __instance?._currentBattleAction, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }

            foreach (BuffModel buffModel in sourceUnit._buffDetail.GetActivatedBuffModelAll())
            {
                long buffmodel_intlong = buffModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

                foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
                {
                    modba.modsa_buffModel = buffModel;
					modba.lastSinSlotIndex = __instance.GetSlotIndex();
                    modba.Enact(sourceUnit, __instance?._currentBattleAction?._skill, __instance?._currentBattleAction, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }
        }

        actevent = MainClass.timingDict["OnDeselectSinGlobal"];

        List<BattleUnitModel> unitList = SingletonBehavior<BattleObjectManager>.Instance.GetModelList();
        List<BattleActionModel> bamList = Singleton<BattleActionModelManager>.Instance.GetActionList();
        foreach (BattleUnitModel unit in unitList)
        {
            foreach (PassiveModel passiveModel in unit._passiveDetail.PassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    if (modpa.activationTiming != actevent) continue;
                    
                    modpa.modsa_passiveModel = passiveModel;
					modpa.lastSinSlotIndex = __instance.GetSlotIndex();
                    modpa.Enact(unit, null, null, __instance?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }

            foreach (PassiveModel passiveModel in unit._passiveDetail.EgoPassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    if (modpa.activationTiming != actevent) continue;

                    modpa.modsa_passiveModel = passiveModel;
					modpa.lastSinSlotIndex = __instance.GetSlotIndex();
                    modpa.Enact(unit, null, null, __instance?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }

            foreach (BuffModel buffModel in unit._buffDetail.GetActivatedBuffModelAll())
            {
                long buffmodel_intlong = buffModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

                foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
                {
                    if (modba.activationTiming != actevent) continue;

                    modba.modsa_buffModel = buffModel;
					modba.lastSinSlotIndex = __instance.GetSlotIndex();
                    modba.Enact(unit, null, null, __instance?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }
        }
        
        foreach(BattleActionModel bam in bamList)
        {
            SkillModel skill = bam.Skill;
            if (skill == null) continue;
            long intLong = skill.Pointer.ToInt64();
            if (SkillScriptInitPatch.modsaDict.ContainsKey(intLong))
            {
                foreach(ModularSA modsa in SkillScriptInitPatch.modsaDict[intLong])
                {
                    if (modsa.activationTiming != actevent) continue;
					modsa.lastSinSlotIndex = __instance.GetSlotIndex();
                    modsa.Enact(bam._model, skill, bam, __instance?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }
        }

        if (refreshState) UniquePatches.VisualUpdateForSpecial();
    }

    [HarmonyPatch(typeof(SinActionModel), nameof(SinActionModel.SelectSin), new Type[]{typeof(UnitSinModel), typeof(SinActionModel)})]
    [HarmonyPostfix]
    public static void Postfix_SinActionModel_SelectSinOne(UnitSinModel sin, SinActionModel targetSinAction, SinActionModel __instance)
    {
        BattleUnitModel selector = __instance?._unitModel;
        BattleUnitModel target = targetSinAction?._unitModel;

        bool refreshState = false;

        if (selector != null)
        {
            int actevent_OnSlotSelectsTarget = MainClass.timingDict["OnSlotSelectsTarget"];
            SkillModel skillModel = __instance?._currentBattleAction?._skill;
            if (skillModel != null)
            {
                long skillmodel_intlong = skillModel.Pointer.ToInt64();
                if (SkillScriptInitPatch.modsaDict.ContainsKey(skillmodel_intlong))
                {
                    foreach (ModularSA modsa in SkillScriptInitPatch.modsaDict[skillmodel_intlong].ToArray())
                    {
						modsa.lastSinSlotIndex = __instance.GetSlotIndex();
                        modsa.Enact(selector, skillModel, __instance._currentBattleAction, targetSinAction?._currentBattleAction, actevent_OnSlotSelectsTarget, BATTLE_EVENT_TIMING.NONE);
                        refreshState = true;
                    }
                }
            }

            foreach (PassiveModel passiveModel in selector._passiveDetail.PassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
					modpa.lastSinSlotIndex = __instance.GetSlotIndex();
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(selector, skillModel, __instance._currentBattleAction, targetSinAction?._currentBattleAction, actevent_OnSlotSelectsTarget, BATTLE_EVENT_TIMING.NONE);
                    refreshState = true;
                }
            }

            foreach (PassiveModel passiveModel in selector._passiveDetail.EgoPassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
					modpa.lastSinSlotIndex = __instance.GetSlotIndex();
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(selector, skillModel, __instance._currentBattleAction, targetSinAction?._currentBattleAction, actevent_OnSlotSelectsTarget, BATTLE_EVENT_TIMING.NONE);
                    refreshState = true;
                }
            }

            foreach (BuffModel buffModel in selector._buffDetail.GetActivatedBuffModelAll())
            {
                long buffmodel_intlong = buffModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

                foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
                {
					modba.lastSinSlotIndex = __instance.GetSlotIndex();
                    modba.modsa_buffModel = buffModel;
                    modba.Enact(selector, skillModel, __instance._currentBattleAction, targetSinAction?._currentBattleAction, actevent_OnSlotSelectsTarget, BATTLE_EVENT_TIMING.NONE);
                    refreshState = true;
                }
            }
        }

        if (target != null)
        {
            int actevent_OnSlotSelectedAsTarget = MainClass.timingDict["OnSlotSelectedAsTarget"];
            SkillModel skillModel = targetSinAction?._currentBattleAction?._skill;
            if (skillModel != null)
            {
                long skillmodel_intlong = skillModel.Pointer.ToInt64();
                if (SkillScriptInitPatch.modsaDict.ContainsKey(skillmodel_intlong))
                {
                    foreach (ModularSA modsa in SkillScriptInitPatch.modsaDict[skillmodel_intlong].ToArray())
                    {
                        modsa.Enact(target, skillModel, targetSinAction._currentBattleAction, __instance._currentBattleAction, actevent_OnSlotSelectedAsTarget, BATTLE_EVENT_TIMING.NONE);
                        refreshState = true;
                    }
                }
            }

            foreach (PassiveModel passiveModel in target._passiveDetail.PassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(target, skillModel, targetSinAction?._currentBattleAction, __instance._currentBattleAction, actevent_OnSlotSelectedAsTarget, BATTLE_EVENT_TIMING.NONE);
                    refreshState = true;
                }
            }

            foreach (PassiveModel passiveModel in target._passiveDetail.EgoPassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(target, skillModel, targetSinAction?._currentBattleAction, __instance._currentBattleAction, actevent_OnSlotSelectedAsTarget, BATTLE_EVENT_TIMING.NONE);
                    refreshState = true;
                }
            }

            foreach (BuffModel buffModel in target._buffDetail.GetActivatedBuffModelAll())
            {
                long buffmodel_intlong = buffModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

                foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
                {
                    modba.modsa_buffModel = buffModel;
                    modba.Enact(target, skillModel, targetSinAction?._currentBattleAction, __instance._currentBattleAction, actevent_OnSlotSelectedAsTarget, BATTLE_EVENT_TIMING.NONE);
                    refreshState = true;
                }
            }
        }

        if (refreshState) UniquePatches.VisualUpdateForSpecial();
    }

	[HarmonyPatch(typeof(OneCoinLog), nameof(OneCoinLog.SetAfterLog_Parrying))]
    [HarmonyPostfix]
    public static void Postfix_OneCoinLog_SetAfterLog_Parrying(BattleActionModel actorAction, BattleActionModel opponentAction, ParryingStatus parryingStatus, OneCoinLog __instance)
    {
        // MTCustomScripts.Main.Logger.LogFatalError("Postfix_OneCoinLog_SetAfterLog_Parrying ran");
        // MTCustomScripts.Main.Logger.LogFatalError($"Coin _isHead: {__instance._isHead}");
        // MTCustomScripts.Main.Logger.LogFatalError($"Coin _coinLogIdx: {__instance._coinLogIdx}; _originCoinIdx: {__instance._originCoinIdx}; _realCoinIdx: {__instance._realCoinIdx}");
        // SkillPowerData skillPowerData = __instance._oneSkillPowerData;
        // MTCustomScripts.Main.Logger.LogFatalError($"SkillPowerData adderResultSkillPower: {skillPowerData.adderResultSkillPower}; finalValue: {skillPowerData.finalValue}; modifiedSkillPower: {skillPowerData.modifiedSkillPower}; resultValue: {skillPowerData.resultValue}; vanillaSkillPower: {skillPowerData.vanillaSkillPower}");
        // CoinData coinData = skillPowerData.coinData;
        // MTCustomScripts.Main.Logger.LogFatalError($"CoinData battleResult: {coinData.battleResult}");
        // OneCoinResult selfCoin = coinData.oneCoinResult;
        // OneCoinResult oppoCoin = coinData.opponentCoinResult;
        // MTCustomScripts.Main.Logger.LogFatalError($"OneCoinResult-SELF accumulatedValue: {selfCoin.accumulatedValue}; addedResultScale: {selfCoin.addedResultScale}; afterDmg: {selfCoin.afterDmg}; beforeDmg: {selfCoin.beforeDmg}; idx: {selfCoin.idx}; operatorType: {selfCoin.operatorType}; prob: {selfCoin.prob}; scale: {selfCoin.scale};");
        // MTCustomScripts.Main.Logger.LogFatalError($"OneCoinResult-OPPO accumulatedValue: {oppoCoin.accumulatedValue}; addedResultScale: {oppoCoin.addedResultScale}; afterDmg: {oppoCoin.afterDmg}; beforeDmg: {oppoCoin.beforeDmg}; idx: {oppoCoin.idx}; operatorType: {oppoCoin.operatorType}; prob: {oppoCoin.prob}; scale: {oppoCoin.scale};");

        int actevent = MainClass.timingDict["AfterCoinParrying"];
        BattleUnitModel unit = actorAction._model;

        if (unit == null) return;

        foreach (PassiveModel passiveModel in unit._passiveDetail.PassiveList)
        {
            if (!passiveModel.CheckActiveCondition()) continue;
            long passiveModel_intlong = passiveModel.Pointer.ToInt64();
            if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

            foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
            {
                if (modpa.activationTiming != actevent) continue;
                modpa.modsa_passiveModel = passiveModel;
                modpa.modsa_coinModel = __instance._coin;
                modpa.Enact(unit, actorAction._skill, actorAction, opponentAction, actevent, BATTLE_EVENT_TIMING.NONE);
            }
        }

        foreach(PassiveModel passiveModel in unit._passiveDetail.EgoPassiveList)
        {
            if (!passiveModel.CheckActiveCondition()) continue;
            long passiveModel_intlong = passiveModel.Pointer.ToInt64();
            if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

            foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
            {
                if (modpa.activationTiming != actevent) continue;
                modpa.modsa_passiveModel = passiveModel;
                modpa.modsa_coinModel = __instance._coin;
                modpa.Enact(unit, actorAction._skill, actorAction, opponentAction, actevent, BATTLE_EVENT_TIMING.NONE);
            }
        }

        foreach (BuffModel buffModel in unit._buffDetail.GetActivatedBuffModelAll())
        {
            long buffmodel_intlong = buffModel.Pointer.ToInt64();
            if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

            foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
            {
                if (modba.activationTiming != actevent) continue;
                modba.modsa_buffModel = buffModel;
                modba.modsa_coinModel = __instance._coin;
                modba.Enact(unit, actorAction._skill, actorAction, opponentAction, actevent, BATTLE_EVENT_TIMING.NONE);
            }
        }

        SkillModel skillModel = actorAction._skill;
        if (skillModel != null)
        {
            long skillmodel_intlong = skillModel.Pointer.ToInt64();
            if (SkillScriptInitPatch.modsaDict.ContainsKey(skillmodel_intlong))
            {
                foreach (ModularSA modsa in SkillScriptInitPatch.modsaDict[skillmodel_intlong].ToArray())
                {
                    if (modsa.activationTiming != actevent) continue;
                    modsa.modsa_coinModel = __instance._coin;
                    modsa.modsa_skillModel = skillModel;
                    modsa.Enact(unit, skillModel, actorAction, opponentAction, actevent, BATTLE_EVENT_TIMING.NONE);
                }
            }
        }
    }

	[HarmonyPatch(typeof(DanteAbilityManager), nameof(DanteAbilityManager.ActivateDanteAbility))]
    [HarmonyPostfix]
    public static void Postfix_DanteAbility_ActivateDanteAbility(SEPIRA level, int id)
    {
        // MTCustomScripts.Main.Logger.LogFatalError("DanteAbilityManager.ActivateDanteAbility");
        // SEPIRA sepira = __instance._classInfo._sepira;
        List<BattleUnitModel> unitList = SingletonBehavior<BattleObjectManager>.Instance.GetModelList();
        int actevent = MainClass.timingDict["OnActivateDurante"];
        List<BattleActionModel> bamList = Singleton<BattleActionModelManager>.Instance.GetActionList();
        // MTCustomScripts.Main.Instance.durante_keyword = level;

        bool refreshState = false;

        foreach (BattleUnitModel unit in unitList)
        {
            foreach (PassiveModel passiveModel in unit._passiveDetail.PassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    // if (!MTCustomScripts.Main.Instance.duranteTriggerDict.ContainsKey(modpa.Pointer.ToInt64())) continue;
                    if (modpa.activationTiming != actevent) continue;
                    SEPIRA trigger = modpa.duranteKeyword_Trigger;
                    if ((trigger != SEPIRA.NONE) && (trigger != level)) continue;
                    modpa.duranteKeyword_Triggered = level;
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }

            foreach (PassiveModel passiveModel in unit._passiveDetail.EgoPassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    // if (!MTCustomScripts.Main.Instance.duranteTriggerDict.ContainsKey(modpa.Pointer.ToInt64())) continue;
                    if (modpa.activationTiming != actevent) continue;
                    SEPIRA trigger = modpa.duranteKeyword_Trigger;
                    if ((trigger != SEPIRA.NONE) && (trigger != level)) continue;
					modpa.duranteKeyword_Triggered = level;
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }

            foreach (BuffModel buffModel in unit._buffDetail.GetActivatedBuffModelAll())
            {
                long buffmodel_intlong = buffModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

                foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
                {
                    // if (!MTCustomScripts.Main.Instance.duranteTriggerDict.ContainsKey(modba.Pointer.ToInt64())) continue;
                    if (modba.activationTiming != actevent) continue;
                    SEPIRA trigger = modba.duranteKeyword_Trigger;
                    if ((trigger != SEPIRA.NONE) && (trigger != level)) continue;
					modba.duranteKeyword_Triggered = level;
                    modba.modsa_buffModel = buffModel;
                    modba.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }
        }
        
        foreach(BattleActionModel bam in bamList)
        {
            SkillModel skill = bam.Skill;
            if (skill == null) continue;
            long intLong = skill.Pointer.ToInt64();
            if (SkillScriptInitPatch.modsaDict.ContainsKey(intLong))
            {
                foreach(ModularSA modsa in SkillScriptInitPatch.modsaDict[intLong])
                {
                    // if (!MTCustomScripts.Main.Instance.duranteTriggerDict.ContainsKey(modsa.Pointer.ToInt64())) continue;
                    if (modsa.activationTiming != actevent) continue;
                    SEPIRA trigger = modsa.duranteKeyword_Trigger;
                    if ((trigger != SEPIRA.NONE) && (trigger != level)) continue;
					modsa.duranteKeyword_Triggered = level;
                    modsa.Enact(bam._model, skill, bam, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }
        }

        if (refreshState) UniquePatches.VisualUpdateForSpecial();
    }


    [HarmonyPatch(typeof(DanteAbilityUIController), nameof(DanteAbilityUIController.AddActivatedDanteAbility))]
    [HarmonyPostfix]
    public static void Postfix_DanteAbilityUIController_AddActivatedDanteAbility(int abilityId, int activeTurns)
    {
        // MTCustomScripts.Main.Logger.LogFatalError($"DanteAbilityUIController.AddActivatedDanteAbility abilityId: {abilityId}");

        List<BattleUnitModel> unitList = SingletonBehavior<BattleObjectManager>.Instance.GetModelList();
        int actevent = MainClass.timingDict["AfterDuranteAnim"];
        List<BattleActionModel> bamList = Singleton<BattleActionModelManager>.Instance.GetActionList();
        SEPIRA sepira = GetDuranteKeywordIdForUI(abilityId);
        // MTCustomScripts.Main.Instance.durante_keyword = sepira;

        bool refreshState = false;

        foreach (BattleUnitModel unit in unitList)
        {
            foreach (PassiveModel passiveModel in unit._passiveDetail.PassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    // if (!MTCustomScripts.Main.Instance.duranteTriggerDict.ContainsKey(modpa.Pointer.ToInt64())) continue;
                    if (modpa.activationTiming != actevent) continue;
                    SEPIRA trigger = modpa.duranteKeyword_Trigger;
                    if ((trigger != SEPIRA.NONE) && (trigger != sepira)) continue;
                    modpa.duranteKeyword_Triggered = sepira;
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }

            foreach (PassiveModel passiveModel in unit._passiveDetail.EgoPassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    // if (!MTCustomScripts.Main.Instance.duranteTriggerDict.ContainsKey(modpa.Pointer.ToInt64())) continue;
                    if (modpa.activationTiming != actevent) continue;
                    SEPIRA trigger = modpa.duranteKeyword_Trigger;
                    if ((trigger != SEPIRA.NONE) && (trigger != sepira)) continue;
					modpa.duranteKeyword_Triggered = sepira;
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }

            foreach (BuffModel buffModel in unit._buffDetail.GetActivatedBuffModelAll())
            {
                long buffmodel_intlong = buffModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

                foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
                {
                    // if (!MTCustomScripts.Main.Instance.duranteTriggerDict.ContainsKey(modba.Pointer.ToInt64())) continue;
                    if (modba.activationTiming != actevent) continue;
                    SEPIRA trigger = modba.duranteKeyword_Trigger;
                    if ((trigger != SEPIRA.NONE) && (trigger != sepira)) continue;
					modba.duranteKeyword_Triggered = sepira;
                    modba.modsa_buffModel = buffModel;
                    modba.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }
        }
        
        foreach(BattleActionModel bam in bamList)
        {
            SkillModel skill = bam.Skill;
            if (skill == null) continue;
            long intLong = skill.Pointer.ToInt64();
            if (SkillScriptInitPatch.modsaDict.ContainsKey(intLong))
            {
                foreach(ModularSA modsa in SkillScriptInitPatch.modsaDict[intLong])
                {
                    // if (!MTCustomScripts.Main.Instance.duranteTriggerDict.ContainsKey(modsa.Pointer.ToInt64())) continue;
                    if (modsa.activationTiming != actevent) continue;
                    SEPIRA trigger = modsa.duranteKeyword_Trigger;
                    if ((trigger != SEPIRA.NONE) && (trigger != sepira)) continue;
					modsa.duranteKeyword_Triggered = sepira;
                    modsa.Enact(bam._model, skill, bam, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }
        }

        if (refreshState) UniquePatches.VisualUpdateForSpecial();
    }

    private static SEPIRA GetDuranteKeywordIdForUI(int abilityId)
    {
        return abilityId switch
        {
            90101 => SEPIRA.HOKMA,
            80101 => SEPIRA.BINAH,
            70101 => SEPIRA.CHESED,
            60101 => SEPIRA.GEBURA,
            50101 => SEPIRA.TIPHERETH,
            10101 => SEPIRA.MALKUTH,
            _ => SEPIRA.NONE
        };
    }

	[HarmonyPatch(typeof(NewOperationController), nameof(NewOperationController.ShowSkillInfoByOperation))]
    [HarmonyPostfix]
    public static void Postfix_NewOperationController_ShowSkillInfoByOperation(SinActionModel sinAction, UnitSinModel unitsin)
    {
        // MTCustomScripts.Main.Logger.LogFatalError($"Postfix_NewOperationController_ShowSkillInfoByOperation");
        // MTCustomScripts.Main.currentSinActionModelPlayer = sinAction;
        BattleUnitModel unit = sinAction._unitModel;
        int actevent = MainClass.timingDict["OnDashboardSkillHover"];

        bool refreshState = false;

        if (unit != null)
        {
            foreach (PassiveModel passiveModel in unit._passiveDetail.PassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    if (modpa.activationTiming != actevent) continue;
                    modpa.lastSinSlotIndex = sinAction.GetSlotIndex();
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(unit, sinAction?._currentBattleAction?._skill, sinAction?._currentBattleAction, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }

            foreach (PassiveModel passiveModel in unit._passiveDetail.EgoPassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
                    if (modpa.activationTiming != actevent) continue;
					modpa.lastSinSlotIndex = sinAction.GetSlotIndex();
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(unit, sinAction?._currentBattleAction?._skill, sinAction?._currentBattleAction, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }

            foreach (BuffModel buffModel in unit._buffDetail.GetActivatedBuffModelAll())
            {
                long buffmodel_intlong = buffModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

                foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
                {
                    if (modba.activationTiming != actevent) continue;
					modba.lastSinSlotIndex = sinAction.GetSlotIndex();
                    modba.modsa_buffModel = buffModel;
                    modba.Enact(unit, sinAction?._currentBattleAction?._skill, sinAction?._currentBattleAction, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }
        }

        SkillModel skill = sinAction?._currentBattleAction?.Skill;
        if (skill != null)
        {
            long intLong = skill.Pointer.ToInt64();
            if (SkillScriptInitPatch.modsaDict.ContainsKey(intLong))
            {
                foreach(ModularSA modsa in SkillScriptInitPatch.modsaDict[intLong])
                {
                    if (modsa.activationTiming != actevent) continue;
					modsa.lastSinSlotIndex = sinAction.GetSlotIndex();
                    modsa.Enact(unit, skill, sinAction?._currentBattleAction, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }
        }

        if (refreshState) UniquePatches.VisualUpdateForSpecial();
    }
    // SingletonBehavior<BattleUIRoot>.Instance.ShowExpectedSkillInfoByOverAction(abActionSlot.currentSelectSin, abActionSlot);

    [HarmonyPatch(typeof(BattleUIRoot), nameof(BattleUIRoot.ShowExpectedSkillInfoByOverAction))]
    [HarmonyPostfix]
    public static void Postfix_BattleUIRoot_ShowExpectedSkillInfoByOverAction(UnitSinModel sin, SinActionModel targetSinAction, BattleUIRoot __instance)
    {
        // MTCustomScripts.Main.Logger.LogFatalError($"Postfix_BattleUIRoot_ShowExpectedSkillInfoByOverAction");

        SinActionModel targeterSAM = sin?._currentAction?._sinAction;

        bool refreshState = false;

        if (targeterSAM != null)
        {
            int actevent = MainClass.timingDict["OnSlotHoverTarget"];
            BattleUnitModel unit = targeterSAM._unitModel;
            if (unit != null)
            {
                foreach (PassiveModel passiveModel in unit._passiveDetail.PassiveList)
                {
                    if (!passiveModel.CheckActiveCondition()) continue;
                    long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                    if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                    foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                    {
                        if (modpa.activationTiming != actevent) continue;
                        modpa.lastSinSlotIndex = targeterSAM.GetSlotIndex();
                        modpa.modsa_passiveModel = passiveModel;
                        modpa.Enact(unit, targeterSAM?._currentBattleAction?._skill, targeterSAM?._currentBattleAction, targetSinAction?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                        refreshState = true;
                    }
                }

                foreach (PassiveModel passiveModel in unit._passiveDetail.EgoPassiveList)
                {
                    if (!passiveModel.CheckActiveCondition()) continue;
                    long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                    if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                    foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                    {
                        if (modpa.activationTiming != actevent) continue;
						modpa.lastSinSlotIndex = targeterSAM.GetSlotIndex();
                        modpa.modsa_passiveModel = passiveModel;
                        modpa.Enact(unit, targeterSAM?._currentBattleAction?._skill, targeterSAM?._currentBattleAction, targetSinAction?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                        refreshState = true;
                    }
                }

                foreach (BuffModel buffModel in unit._buffDetail.GetActivatedBuffModelAll())
                {
                    long buffmodel_intlong = buffModel.Pointer.ToInt64();
                    if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

                    foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
                    {
                        if (modba.activationTiming != actevent) continue;
						modba.lastSinSlotIndex = targeterSAM.GetSlotIndex();
                        modba.modsa_buffModel = buffModel;
                        modba.Enact(unit, targeterSAM?._currentBattleAction?._skill, targeterSAM?._currentBattleAction, targetSinAction?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                        refreshState = true;
                    }
                }
            }
            
            SkillModel skill = targeterSAM?._currentBattleAction?.Skill;
            if (skill != null)
            {
                long intLong = skill.Pointer.ToInt64();
                if (SkillScriptInitPatch.modsaDict.ContainsKey(intLong))
                {
                    foreach(ModularSA modsa in SkillScriptInitPatch.modsaDict[intLong])
                    {
                        if (modsa.activationTiming != actevent) continue;
						modsa.lastSinSlotIndex = targeterSAM.GetSlotIndex();
                        modsa.Enact(unit, skill, targeterSAM?._currentBattleAction, targetSinAction?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                        refreshState = true;
                    }
                }
            }
        }

        if (targetSinAction != null)
        {
            int actevent = MainClass.timingDict["OnSlotHoveredBy"];
            BattleUnitModel unit = targetSinAction._unitModel;
            if (unit != null)
            {
                foreach (PassiveModel passiveModel in unit._passiveDetail.PassiveList)
                {
                    if (!passiveModel.CheckActiveCondition()) continue;
                    long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                    if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                    foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                    {
                        if (modpa.activationTiming != actevent) continue;
                        
                        modpa.modsa_passiveModel = passiveModel;
                        modpa.Enact(unit, targetSinAction?._currentBattleAction?._skill, targetSinAction?._currentBattleAction, targeterSAM?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                        refreshState = true;
                    }
                }

                foreach (PassiveModel passiveModel in unit._passiveDetail.EgoPassiveList)
                {
                    if (!passiveModel.CheckActiveCondition()) continue;
                    long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                    if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                    foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                    {
                        if (modpa.activationTiming != actevent) continue;

                        modpa.modsa_passiveModel = passiveModel;
                        modpa.Enact(unit, targetSinAction?._currentBattleAction?._skill, targetSinAction?._currentBattleAction, targeterSAM?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                        refreshState = true;
                    }
                }

                foreach (BuffModel buffModel in unit._buffDetail.GetActivatedBuffModelAll())
                {
                    long buffmodel_intlong = buffModel.Pointer.ToInt64();
                    if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

                    foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
                    {
                        if (modba.activationTiming != actevent) continue;

                        modba.modsa_buffModel = buffModel;
                        modba.Enact(unit, targetSinAction?._currentBattleAction?._skill, targetSinAction?._currentBattleAction, targeterSAM?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                        refreshState = true;
                    }
                }
            }
            
            SkillModel skill = targetSinAction?._currentBattleAction?.Skill;
            if (skill != null)
            {
                long intLong = skill.Pointer.ToInt64();
                if (SkillScriptInitPatch.modsaDict.ContainsKey(intLong))
                {
                    foreach(ModularSA modsa in SkillScriptInitPatch.modsaDict[intLong])
                    {
                        if (modsa.activationTiming != actevent) continue;

                        modsa.Enact(unit, skill, targetSinAction?._currentBattleAction, targeterSAM?._currentBattleAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                        refreshState = true;
                    }
                }
            }
        }

        if (refreshState) UniquePatches.VisualUpdateForSpecial();
    }

	public static bool _TIMING_OpenInfo_RunOriginMethod = true;

	[HarmonyPatch(typeof(BattleUnitUIManager), nameof(BattleUnitUIManager.OpenInformation))]
    [HarmonyPrefix]
    public static bool Prefix_BattleUnitUIManager_OpenInformation(bool isTutorial, BattleUnitUIManager __instance)
    {
        _TIMING_OpenInfo_RunOriginMethod = true;
        int actevent = MainClass.timingDict["OpenInfo"];
        BattleUnitModel unit = __instance._model;
        if (unit == null) return true;

        bool refreshState = false;

        foreach (PassiveModel passiveModel in unit._passiveDetail.PassiveList)
        {
            if (!passiveModel.CheckActiveCondition()) continue;
            long passiveModel_intlong = passiveModel.Pointer.ToInt64();
            if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

            foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
            {
                modpa.modsa_passiveModel = passiveModel;
                modpa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                refreshState = true;
            }
        }

        foreach (PassiveModel passiveModel in unit._passiveDetail.EgoPassiveList)
        {
            if (!passiveModel.CheckActiveCondition()) continue;
            long passiveModel_intlong = passiveModel.Pointer.ToInt64();
            if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

            foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
            {
                modpa.modsa_passiveModel = passiveModel;
                modpa.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                refreshState = true;
            }
        }

        foreach (BuffModel buffModel in unit._buffDetail.GetActivatedBuffModelAll())
        {
            long buffmodel_intlong = buffModel.Pointer.ToInt64();
            if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

            foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
            {
                modba.modsa_buffModel = buffModel;
                modba.Enact(unit, null, null, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                refreshState = true;
            }
        }

        List<BattleActionModel> bamList = Singleton<BattleActionModelManager>.Instance.GetActionList();        
        foreach(BattleActionModel bam in bamList)
        {
            if (bam._model == null) continue;
            if (bam._model._instanceID != unit._instanceID) continue;
            SkillModel skill = bam.Skill;
            if (skill == null) continue;
            long intLong = skill.Pointer.ToInt64();
            if (SkillScriptInitPatch.modsaDict.ContainsKey(intLong))
            {
                foreach(ModularSA modsa in SkillScriptInitPatch.modsaDict[intLong])
                {
                    modsa.Enact(bam._model, skill, bam, null, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                    refreshState = true;
                }
            }
        }

        if (refreshState) UniquePatches.VisualUpdateForSpecial();
        
        return _TIMING_OpenInfo_RunOriginMethod;
    }

	[HarmonyPatch(typeof(BattleLog_Parrying), nameof(BattleLog_Parrying.SetAfterLog), new Type[]{typeof(BattleActionModel), typeof(BattleActionModel), typeof(ParryingStatus)})]
	[HarmonyPostfix]
	public static void Postfix_BattleLog_Parrying_SetAfterLog(BattleActionModel actorAction, BattleActionModel opponentAction, ParryingStatus parryingStatus, BattleLog_Parrying __instance)
	{
		// MTCustomScripts.Main.Logger.LogFatalError($"[BATTLELOG_SetAfterLog] actor Result: {__instance.GetAllCoinTotalResult(actorAction._model._instanceID)}; opponent Result: {__instance.GetAllCoinTotalResult(opponentAction._model._instanceID)}");
        //Runs after AfterDuelClash from Modular

        // MTCustomScripts.Main.currentBattleLog_Parrying = __instance;

		int actevent = MainClass.timingDict["AfterDuelClashLog"];

		BattleUnitModel actorUnit = actorAction._model;
        BattleUnitModel opponentUnit = opponentAction._model;

        if (actorUnit != null)
        {
            foreach (PassiveModel passiveModel in actorUnit._passiveDetail.PassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
					modpa.modsa_battleLogParrying = __instance;
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(actorUnit, actorAction._skill, actorAction, opponentAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                }
            }

            foreach (PassiveModel passiveModel in actorUnit._passiveDetail.EgoPassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
					modpa.modsa_battleLogParrying = __instance;
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(actorUnit, actorAction._skill, actorAction, opponentAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                }
            }

            foreach (BuffModel buffModel in actorUnit._buffDetail.GetActivatedBuffModelAll())
            {
                long buffmodel_intlong = buffModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

                foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
                {
					modba.modsa_battleLogParrying = __instance;
                    modba.modsa_buffModel = buffModel;
                    modba.Enact(actorUnit, actorAction._skill, actorAction, opponentAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                }
            }
        }

        if (opponentUnit != null)
        {
            foreach (PassiveModel passiveModel in opponentUnit._passiveDetail.PassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
					modpa.modsa_battleLogParrying = __instance;
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(opponentUnit, opponentAction._skill, opponentAction, actorAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                }
            }

            foreach (PassiveModel passiveModel in opponentUnit._passiveDetail.EgoPassiveList)
            {
                if (!passiveModel.CheckActiveCondition()) continue;
                long passiveModel_intlong = passiveModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modpaDict.ContainsKey(passiveModel_intlong)) continue;

                foreach (ModularSA modpa in SkillScriptInitPatch.modpaDict[passiveModel_intlong])
                {
					modpa.modsa_battleLogParrying = __instance;
                    modpa.modsa_passiveModel = passiveModel;
                    modpa.Enact(opponentUnit, opponentAction._skill, opponentAction, actorAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                }
            }

            foreach (BuffModel buffModel in opponentUnit._buffDetail.GetActivatedBuffModelAll())
            {
                long buffmodel_intlong = buffModel.Pointer.ToInt64();
                if (!SkillScriptInitPatch.modbaDict.ContainsKey(buffmodel_intlong)) continue;

                foreach (ModularSA modba in SkillScriptInitPatch.modbaDict[buffmodel_intlong])
                {
					modba.modsa_battleLogParrying = __instance;
                    modba.modsa_buffModel = buffModel;
                    modba.Enact(opponentUnit, opponentAction._skill, opponentAction, actorAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                }
            }
        }

        SkillModel actorSkill = actorAction._skill;
        if (actorSkill != null)
        {
            long intLong2 = actorSkill.Pointer.ToInt64();
            if (SkillScriptInitPatch.modsaDict.ContainsKey(intLong2))
            {
                foreach(ModularSA modsa in SkillScriptInitPatch.modsaDict[intLong2])
                {
					modsa.modsa_battleLogParrying = __instance;
                    modsa.Enact(actorUnit, actorSkill, actorAction, opponentAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
                }
            }
        }

        SkillModel opponentSkill = opponentAction._skill;
        if (opponentSkill == null) return;
        long intLong = opponentSkill.Pointer.ToInt64();
        if (SkillScriptInitPatch.modsaDict.ContainsKey(intLong))
        {
            foreach(ModularSA modsa in SkillScriptInitPatch.modsaDict[intLong])
            {
				modsa.modsa_battleLogParrying = __instance;
                modsa.Enact(opponentUnit, opponentSkill, opponentAction, actorAction, actevent, BATTLE_EVENT_TIMING.ALL_TIMING);
            }
        }
	}
}
