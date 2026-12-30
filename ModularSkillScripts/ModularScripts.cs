using BepInEx.Unity.IL2CPP.UnityEngine;
using Il2CppInterop.Runtime.Injection;
using Il2CppSystem.Collections.Generic;
using Lethe.EnumInjections;
using Lethe.Patches;
using Lua;
using Lua.Standard;
using ModularSkillScripts.Consequence;
using System;
using System.Buffers;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Battle;
using ModularSkillScripts.LuaFunction;
using ModularSkillScripts.LuaIntegration;
using CustomBuffs = Lethe.Patches.CustomBuffs;

using ModularSkillScripts.Patches;
using SharpCompress;
using Utils;
using static BattleActionModel.TargetDataDetail;
using IntPtr = System.IntPtr;
using Regex = System.Text.RegularExpressions.Regex;
using RegexOptions = System.Text.RegularExpressions.RegexOptions;
// ReSharper disable UseObjectOrCollectionInitializer
// ReSharper disable RedundantDefaultMemberInitializer
// ReSharper disable MemberCanBePrivate.Global

namespace ModularSkillScripts;

public class ModUnitData : Il2CppSystem.Object
{
	public ModUnitData(IntPtr ptr) : base(ptr) { }

	public ModUnitData() : base(ClassInjector.DerivedConstructorPointer<ModUnitData>())
	{
		ClassInjector.DerivedConstructorBody(this);
	}

	public long unitPtr_intlong = 0;
	public List<DataMod> data_list = new List<DataMod>();
}

public class DataMod : Il2CppSystem.Object
{
	public DataMod(IntPtr ptr) : base(ptr) { }

	public DataMod() : base(ClassInjector.DerivedConstructorPointer<DataMod>())
	{
		ClassInjector.DerivedConstructorBody(this);
	}

	public int dataID = 0;
	public int dataValue = 0;
}

public record struct LuaUnitDataKey
{
	public long unitPtr_intlong;
	public string dataID;

	public static System.Collections.Generic.Dictionary<LuaUnitDataKey, LuaValue> LuaUnitValues = new();
}

public static class Decode

{
	public static LuaValue decode(string strjson)
	{
		var jsonElem = convert(JsonDocument.Parse(strjson).RootElement);
		return jsonElem;
	}
	private static LuaValue convert(JsonElement raw)
	{
		switch (raw.ValueKind)
		{
			default:
				return LuaValue.Nil;

			case JsonValueKind.String:
				return raw.GetString();
			case JsonValueKind.Number:
				if (raw.TryGetInt64(out var longV)) return longV;
				return raw.GetDouble();

			case JsonValueKind.Object:
				var newTable = new LuaTable();
				foreach (var value in raw.EnumerateObject())
				{
					newTable[value.Name] = convert(value.Value);
				}
				return newTable;

			case JsonValueKind.Array:
				var newTable1 = new LuaTable();
				int startIndex = 1;
				foreach (var value in raw.EnumerateArray())
				{
					newTable1[startIndex++] = convert(value);
				}
				return newTable1;

			case JsonValueKind.True:
				return true;
			case JsonValueKind.False:
				return false;
			case JsonValueKind.Null:
				return LuaValue.Nil;
		}
	}
}

public class GlobalLuaValues
{
	private static GlobalLuaValues _instance;

	public static GlobalLuaValues Instance
	{
		get
		{
			if (_instance == null)
				_instance = new GlobalLuaValues();
			return _instance;
		}
	}

	private GlobalLuaValues() { }
	public System.Collections.Generic.Dictionary<string, LuaValue> gvars = new System.Collections.Generic.Dictionary<string, LuaValue>();

	public void SetGlobalValue(string key, LuaValue newVal)
	{
		if (key == null) return;
		gvars[key] = newVal;
	}

	public LuaValue GetGlobalValue(string key)
	{
		if (key == null || !gvars.TryGetValue(key, out LuaValue value))
			return LuaValue.Nil;
		return value;
	}

	public void ClearAllValue()
	{
		gvars = new System.Collections.Generic.Dictionary<string, LuaValue>();
	}
}

public class ModularSA : Il2CppSystem.Object
{
	public ModularSA(IntPtr ptr) : base(ptr) { }

	public ModularSA() : base(ClassInjector.DerivedConstructorPointer<ModularSA>())
	{
		ClassInjector.DerivedConstructorBody(this);
	}

	public string originalString = "";
	public readonly char[] parenthesisSeparator = ['(', ')'];

	public int[] valueList = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
	public object[] mobjList = [null, null, null, null, null, null, null, null, null, null];
	public void ResetValueList()
	{
		activationCounter = 0;
		for (int i = 0; i < valueList.Length; i++) valueList[i] = 0;
	}

	public void EraseAllData()
	{
		ResetValueList();
		ResetAdders();
		ResetCoinConditionals();

		ptr_intlong = 0;
		passiveID = 0;

		modsa_selfAction = null;
		modsa_oppoAction = null;
		modsa_target_list.Clear();

		modsa_victimModel = null;
		modsa_killerModel = null;
		modsa_unitModel = null;
		modsa_skillModel = null;
		modsa_passiveModel = null;
		modsa_coinModel = null;
		modsa_buffModel = null;
		dummySkillAbility = null;
		dummyPassiveAbility = null;
		dummyCoinAbility = null;
		modsa_loopTarget = null;
		modsa_loopString = "";
		modsa_luaScript = null;
		modsa_luaScriptMain = null;
		modsa_luaState = null;
		//modsa_motionDetail = null;
		modsa_expected_sinaction = null;
		
		SpecialKey = KeyCode.LeftControl;

		keywordTrigger = BUFF_UNIQUE_KEYWORD.None;
		gainbuff_stack = 0;
		gainbuff_turn = 0;
		gainbuff_activeRound = 0;
		gainbuff_source = ABILITY_SOURCE_TYPE.NONE;
		atktype = ATK_BEHAVIOUR.NONE;
		changedamage_source = DAMAGE_SOURCE_TYPE.NONE;

		sinbuffmult = 100;
	}

	public int activationTiming = 0;
	public bool resetWhenUse = false;
	public bool clearValues = false;

	private List<string> batch_list = new();

	public BattleActionModel modsa_selfAction = null;
	public BattleActionModel modsa_oppoAction = null;
	public List<BattleUnitModel> modsa_target_list = new();

	public int interactionTimer = 0;
	public bool markedForDeath = false;
	public int abilityMode = 0;
	public int passiveID = 0; // 0 means skill, 1 means coin, 2 means passive
	public long ptr_intlong;

	public LuaState modsa_luaState = null;
	
	public BattleUnitModel modsa_victimModel = null;
	public BattleUnitModel modsa_killerModel = null;
	public BattleUnitModel modsa_unitModel = null;
	public SkillModel modsa_skillModel = null;
	public PassiveModel modsa_passiveModel = null;
	public CoinModel modsa_coinModel = null;
	public BuffModel modsa_buffModel = null;
	public SkillAbility dummySkillAbility = null;
	public PassiveAbility dummyPassiveAbility = null;
	public CoinAbility dummyCoinAbility = null;
	public BattleUnitModel modsa_loopTarget = null;
	public string modsa_loopString = "";
	public LuaScript modsa_luaScript = null;
	public string modsa_luaScriptMain = null;
	public string[] modsa_luaScriptMainArgs = null;
	public MOTION_DETAIL modsa_motionDetail = MOTION_DETAIL.Default;
	public bool EXPECTED = false;
	public SinActionModel modsa_expected_sinaction = null;
	public BattleLog_Parrying modsa_battleLogParrying = null;
	public void ResetAdders()
	{
		coinScaleAdder = 0;
		skillPowerAdder = 0;
		skillPowerResultAdder = 0;
		parryingResultAdder = 0;
		atkDmgAdder = 0;
		atkMultAdder = 0;
		atkWeightAdder = 0;
		critAdder = 0;
		critRatioAdder = 0;
		headsChanceAdder = 0;
	}
	public int coinScaleAdder = 0;
	public int skillPowerAdder = 0;
	public int skillPowerResultAdder = 0;
	public int parryingResultAdder = 0;
	public int atkDmgAdder = 0;
	public int atkMultAdder = 0;
	public int atkWeightAdder = 0;
	public int slotAdder = 0;
	public int critAdder = 0;
	public int critRatioAdder = 0;
	public int headsChanceAdder = 0;
	public ATK_BEHAVIOUR atktype = ATK_BEHAVIOUR.NONE;

	public bool wasCrit = false;
	public bool wasClash = false;
	public bool wasWin = false;
	public int lastFinalDmg = 0;
	public int lastHpDmg = 0;
	public int activationCounter = 0;

	public void ResetCoinConditionals()
	{
		_onlyHeads = false;
		_onlyTails = false;
		_onlyCrit = false;
		_onlyNonCrit = false;
		//_onlyClashWin = false;
		//_onlyClashLose = false;
	}
	private bool _onlyHeads = false;
	private bool _onlyTails = false;
	private bool _onlyCrit = false;
	private bool _onlyNonCrit = false;
	//private bool _onlyClashWin = false;
	//private bool _onlyClashLose = false;

	public bool immortality = false;
	public bool ignorepanic = false;
	public bool ignorebreak = false;

	public bool ischangedamagetaken = false;
	public int changedamagetaken = 0;

	public KeyCode SpecialKey = KeyCode.LeftControl;
	public BUFF_UNIQUE_KEYWORD keywordTrigger = BUFF_UNIQUE_KEYWORD.None;
	public int gainbuff_stack = 0;
	public int gainbuff_turn = 0;
	public int gainbuff_activeRound = 0;
	public ABILITY_SOURCE_TYPE gainbuff_source = ABILITY_SOURCE_TYPE.NONE;

	public DAMAGE_SOURCE_TYPE changedamage_source = DAMAGE_SOURCE_TYPE.NONE;

	public int sinbuffmult = 100;

	private bool _fullStop = false;
	public BATTLE_EVENT_TIMING battleTiming = BATTLE_EVENT_TIMING.NONE;
	public int lastSinSlotIndex = 0;
	public SEPIRA duranteKeyword_Trigger = SEPIRA.NONE;
	public SEPIRA duranteKeyword_Triggered = SEPIRA.NONE;

	public void Enact(BattleUnitModel unitModel, SkillModel skillModel_inst, BattleActionModel selfAction, BattleActionModel oppoAction, int actevent, BATTLE_EVENT_TIMING timing)
	{
		interactionTimer = 0;
		if (activationTiming != actevent)
		{
			modsa_target_list.Clear();
			return;
		}

		if (modsa_target_list.Count > 0) modsa_loopTarget = modsa_target_list[0];

		modsa_unitModel = unitModel;
		modsa_skillModel = skillModel_inst;
		modsa_selfAction = selfAction;
		modsa_oppoAction = oppoAction;
		battleTiming = timing;

		if (modsa_selfAction != null)
		{
			if (modsa_skillModel == null) modsa_skillModel = modsa_selfAction.Skill;
			if (modsa_unitModel == null) modsa_unitModel = modsa_selfAction.Model;
		}

		if (activationTiming == 1) markedForDeath = true;
		if (activationTiming == MainClass.timingDict["OSA"] || activationTiming == MainClass.timingDict["BSA"])
		{
			if (modsa_coinModel == null)
			{
				MainClass.LogModular("succeed attack, null coin, report bug please");
				return;
			}

			//MainClass.Logg.LogWarning($"IsHead = {modsa_coinModel.IsHead()}");
			if (modsa_coinModel.IsHead() && _onlyTails) return;
			else if (modsa_coinModel.IsTail() && _onlyHeads) return;

			//MainClass.Logg.LogWarning($"wasCrit = {wasCrit}");
			if (wasCrit && _onlyNonCrit) return;
			else if (!wasCrit && _onlyCrit) return;

			//if (_onlyClashWin || _onlyClashLose)
			//{
			//	if (!wasClash) return;
			//	else if (wasWin && _onlyClashLose) return;
			//	else if (!wasWin && _onlyClashWin) return;
			//}
		}
		
		if (dummyPassiveAbility == null) {
			MainClass.LogModular("Hijacking dummy passive");
			if (modsa_unitModel._passiveDetail._passivelist.Count < 1) {
				const int placeholderPassiveId = 9012602;
				modsa_unitModel.AddPassive(placeholderPassiveId);
				MainClass.LogModular("Unit passive count = 0. Adding passive " + placeholderPassiveId);
			}
			foreach (PassiveModel otherPassive in modsa_unitModel._passiveDetail._passivelist) {
				if (otherPassive._script == null) continue;
				dummyPassiveAbility = otherPassive._script;
				break;
			}
		}
			
		if (dummyPassiveAbility == null) {
			MainClass.LogModular("Creating dummy passive Ability Script with no Parent PassiveModel (last resort)");
			PassiveAbility pa = new();
			pa.Init(modsa_unitModel, new List<PassiveConditionStaticData>(), new List<PassiveConditionStaticData>(), new List<int>());
			dummyPassiveAbility = pa;
		}
		
		if (modsa_skillModel != null) {
			if (modsa_skillModel._skillAbilityList.Count > 0) dummySkillAbility = modsa_skillModel._skillAbilityList[0];
			else {
				MainClass.LogModular("creating dummy skillability");
				SkillAbility_Empty sa = new();
				sa._skillModel = modsa_skillModel;
				sa._index = 0;
				dummySkillAbility = sa;
			}
		}

		if (modsa_coinModel != null) {
			if (modsa_coinModel._coinAbilityList.Count > 0) dummyCoinAbility = modsa_coinModel._coinAbilityList[0];
			else {
				MainClass.LogModular("creating dummy coinability");
				CoinAbility_Empty ca = new();
				ca._coin = modsa_coinModel;
				ca._index = modsa_coinModel._originCoinIndex;
				dummyCoinAbility = ca;
			}
		}

		ResetAdders();
		if (clearValues) ResetValueList();

		if (modsa_luaScript == null)
		{
			// normal non-lua execution
			List<BattleUnitModel> loopTarget_list = modsa_target_list.CopyList();
			if (modsa_loopString.Any()) loopTarget_list = GetTargetModelList(modsa_loopString);
			else if (loopTarget_list.Count < 1)
			{
				if (EXPECTED && modsa_expected_sinaction != null) loopTarget_list.Add(modsa_expected_sinaction.UnitModel);
				else loopTarget_list.Add(GetTargetModel("MainTarget"));
			}
			foreach (BattleUnitModel unit in loopTarget_list)
			{
				modsa_loopTarget = unit;
				_fullStop = false;
				for (int i = 0; i < batch_list.Count; i++)
				{
					if (_fullStop) break;
					string batch = batch_list.ToArray()[i];
					ProcessBatch(batch);
				}
			}
			modsa_target_list.Clear();
		}
		else
		{
			if (EXPECTED && modsa_expected_sinaction != null) modsa_loopTarget = modsa_expected_sinaction.UnitModel;
			else {
				if (modsa_target_list.Count < 1) modsa_loopTarget = GetTargetModel("MainTarget");
				else modsa_loopTarget = modsa_target_list[0];
				modsa_target_list.Clear();
			}
			
			try
			{
				var buffer = ArrayPool<LuaValue>.Shared.Rent(1024);
				int result = modsa_luaState.RunAsync(modsa_luaScript.Content, buffer).GetAwaiter().GetResult();
				if (!String.IsNullOrWhiteSpace(modsa_luaScriptMain))
				{
					if (!modsa_luaState.Environment.TryGetValue(modsa_luaScriptMain, out var mainVal))
					{
						throw new LuaException("LUA main function not found: " + modsa_luaScriptMain);
					}
					Lua.LuaFunction mainFunction;
					if (!mainVal.TryRead(out mainFunction))
					{
						throw new LuaException("LUA main is not a function: " + modsa_luaScriptMain);
					}

					MainClass.LogModular($"Invoking Lua main function: {modsa_luaScriptMain}");
					LuaValue[] args = GetLuaValueArgs();
					mainFunction.InvokeAsync(modsa_luaState, args).GetAwaiter().GetResult();
				}
				MainClass.LogModular($"Lua Script executed successfully: {result}");
			}
			catch (Exception ex)
			{
				MainClass.Logg.LogError($"Lua Script execution failed: {ex.Message}: {ex.StackTrace}");
			}
		}

		activationCounter += 1;
	}
	private LuaValue[] GetLuaValueArgs()
	{
		if (modsa_luaScriptMainArgs == null)
			return Array.Empty<LuaValue>();

		var result = new LuaValue[modsa_luaScriptMainArgs.Length];
		for (int i = 0; i < modsa_luaScriptMainArgs.Length; i++)
		{
			result[i] = ParseLuaValue(modsa_luaScriptMainArgs[i].Trim());
		}
		return result;
	}


	private LuaValue ParseLuaValue(string rawstring)
	{
		if (rawstring == null || 
		    string.Equals(rawstring, "nil", StringComparison.OrdinalIgnoreCase) || 
		    string.Equals(rawstring, "null", StringComparison.OrdinalIgnoreCase))
		{
			return LuaValue.Nil;
		}

		if (string.Equals(rawstring, "true", StringComparison.OrdinalIgnoreCase))
			return new LuaValue(true);
		if (string.Equals(rawstring, "false", StringComparison.OrdinalIgnoreCase))
			return new LuaValue(false);

		if (int.TryParse(rawstring, out int intVal))
			return new LuaValue(intVal);
		if (double.TryParse(rawstring, out double doubleVal))
			return new LuaValue(doubleVal);

		if (rawstring.StartsWith("VALUE_")) return new LuaValue(GetNumFromParamString(rawstring));
		return new LuaValue(rawstring);
	}

	private bool CheckIF(string param)
	{
		string[] circles = param.Split(parenthesisSeparator)[1].Split(',');

		int mode = -1; // AND
		switch (circles[0])
		{
			case "AND": mode = 0; break;
			case "OR": mode = 1; break;
			case "XOR": mode = 2; break;
		}

		int idx = 0;
		if (mode == -1) mode = 0;
		else idx++;

		char[] ifSeparator = ['<', '>', '='];
		bool success = false;
		bool success_first = false;
		for (int i = idx; i < circles.Length; i++)
		{
			string circle_string = circles[i];
			var symbols = Regex.Matches(circle_string, "(<|>|=)", RegexOptions.IgnoreCase, TimeSpan.FromMinutes(1));
			string[] parameters = circle_string.Split(ifSeparator);
			string firstParam = parameters[0];
			string secondParam = parameters[1];

			int firstValue = GetNumFromParamString(firstParam);
			int secondValue = GetNumFromParamString(secondParam);

			string symbol = symbols[0].Value;
			if (symbol == "<") success = firstValue < secondValue;
			else if (symbol == ">") success = firstValue > secondValue;
			else if (symbol == "=") success = firstValue == secondValue;

			if (mode == 0)
			{
				if (!success) break;
			}
			else if (mode == 1)
			{
				if (success) break;
			}
			else
			{
				if (i == idx) success_first = success;
				else
				{
					success = success_first == success;
					if (!success) break;
				}
			}
		}
		//MainClass.LogModular("ifsuccess: " + param + " | " + success);
		return success;
	}


	public int GetNumFromParamString(string param)
	{
		int value = 0;
		bool negative = param[0] == '-';
		if (negative) param = param.Remove(0, 1);
		bool math = param[0] == 'm';
		if (math) param = param.Remove(0, 1);
		bool acquire = param[0] == 'G';
		if (acquire) param = param.Remove(0, 1);
		if (param.Last() == ')') param = param.Remove(param.Length - 1);

		if (math) value = DoMath(param);
		else if (param.StartsWith("VALUE_"))
		{
			int value_idx = 0;
			int.TryParse(param[6].ToString(), out value_idx);
			value = valueList[value_idx];
		}
		else if (acquire)
		{
			param = Regex.Replace(param, @"{", "(");
			param = Regex.Replace(param, @"}", ")");
			param = Regex.Replace(param, @"-", ",");
			value = AcquireValue(param);
		}
		else int.TryParse(param, out value);

		if (negative) value *= -1;
		return value;
	}

	public object GetMObjFromParamString(string param)
	{
		if (param.Last() == ')') param = param.Remove(param.Length - 1);
		int.TryParse(param[5].ToString(), out int mobj_idx);
		return mobjList[mobj_idx];
	}
	
	public bool GetBoolFromParamString(string str)
	{
		if (GetNumFromParamString(str) != 0) return true;
		return str.ToLowerInvariant() == "true";
	}

	public List<BattleUnitModel> GetTargetModelList(string param)
	{
		List<BattleUnitModel> unitList = new List<BattleUnitModel>(8);
		
		string[] param_sub_list = param.Split('+', StringSplitOptions.RemoveEmptyEntries);
		if (param_sub_list.Length > 1) {
			foreach (string param_sub in param_sub_list) {
				List<BattleUnitModel> unitList_sub = null;
				bool except = param_sub.StartsWith("EXC");
				if (except) {
					string param_exc = param_sub.Remove(0, 3);
					unitList_sub = GetTargetModelList(param_exc);
					unitList.RemoveAll(new Func<BattleUnitModel, bool>(x => unitList_sub.Contains(x)));
				} else {
					unitList_sub = GetTargetModelList(param_sub);
					foreach (BattleUnitModel x in unitList_sub) {
						if (!unitList.Contains(x)) unitList.Add(x);
					}
				}
			}
			return unitList;
		}
		
		SinManager sinManager_inst = Singleton<SinManager>.Instance;
		BattleObjectManager battleObjectManager = sinManager_inst._battleObjectManager;

		switch (param)
		{
			case "Null": return unitList;
			case "Self":
			{
				unitList.Add(modsa_unitModel);
				return unitList;
			}
			case "SelfCore":
			{
				BattleUnitModel_Abnormality_Part part = modsa_unitModel.TryCast<BattleUnitModel_Abnormality_Part>();
				if (part != null) unitList.Add(part.Abnormality);
				else unitList.Add(modsa_unitModel);

				return unitList;
			}
			case "SelfParts":
			{
	
				BattleUnitModel_Abnormality_Part part = modsa_unitModel.TryCast<BattleUnitModel_Abnormality_Part>();
				BattleUnitModel_Abnormality isLikeAnAbno = null;
				if (part != null) isLikeAnAbno = part.Abnormality;
				else 
				{
					isLikeAnAbno = modsa_unitModel.TryCast<BattleUnitModel_Abnormality>();
				};

				if (isLikeAnAbno == null) return unitList;

				var LikeListOfAbnoParts = isLikeAnAbno._partList;
				foreach (var partOfAbno in  LikeListOfAbnoParts)
				{
					unitList.Add(partOfAbno);
				}

				return unitList;
			}
			case "Target":
			{
				if (modsa_loopTarget != null) unitList.Add(modsa_loopTarget);
				return unitList;
			}
			case "TargetCore":
			{
				if (modsa_loopTarget != null) {
					BattleUnitModel_Abnormality_Part part = modsa_loopTarget.TryCast<BattleUnitModel_Abnormality_Part>();
					if (part != null) unitList.Add(part.Abnormality);
					else unitList.Add(modsa_loopTarget);
				}
				return unitList;
			}
			case "TargetParts":
			{

				BattleUnitModel_Abnormality_Part part = modsa_loopTarget.TryCast<BattleUnitModel_Abnormality_Part>();
				BattleUnitModel_Abnormality isLikeAnAbno = null;
				if (part != null) isLikeAnAbno = part.Abnormality;
				else
				{
					isLikeAnAbno = modsa_loopTarget.TryCast<BattleUnitModel_Abnormality>();
				}
				;

				if (isLikeAnAbno == null) return unitList;

				var LikeListOfAbnoParts = isLikeAnAbno._partList;
				foreach (var partOfAbno in LikeListOfAbnoParts)
				{
					unitList.Add(partOfAbno);
				}

				return unitList;
			}
			case "MainTarget":
			{
				if (modsa_selfAction == null) { unitList.Add(null); return unitList; }
				TargetDataSet targetDataSet = modsa_selfAction._targetDataDetail.GetCurrentTargetSet();
				unitList.Add(targetDataSet.GetMainTarget());
				return unitList;
			}
			case "EveryTarget":
			{
				TargetDataSet targetDataSet = modsa_selfAction._targetDataDetail.GetCurrentTargetSet();
				unitList.Add(targetDataSet.GetMainTarget());
				foreach (SinActionModel sinActionModel in targetDataSet.GetSubTargetSinActionList())
				{
					BattleUnitModel model = sinActionModel.UnitModel;
					if (!unitList.Contains(model)) unitList.Add(sinActionModel.UnitModel);
				}
				return unitList;
			}
			case "SubTarget":
			{
				TargetDataSet targetDataSet = modsa_selfAction._targetDataDetail.GetCurrentTargetSet();
				foreach (SinActionModel sinActionModel in targetDataSet.GetSubTargetSinActionList())
				{
					BattleUnitModel model = sinActionModel.UnitModel;
					if (!unitList.Contains(model)) unitList.Add(sinActionModel.UnitModel);
				}
				return unitList;
			}
			case "Victim":
			{
				unitList.Add(modsa_victimModel);
				return unitList;
			}
			case "Killer":
			{
				unitList.Add(modsa_killerModel);
				return unitList;
			}
			case "All":
				return battleObjectManager.GetModelList();
		}

		if (param.StartsWith("id"))
		{
			string id_string = param.Remove(0, 2);
			int id = GetNumFromParamString(id_string);
			foreach (BattleUnitModel unit in battleObjectManager.GetModelList())
			{
				if (unit.GetUnitID() == id) unitList.Add(unit);
			}
			return unitList;
		}
		if (param.StartsWith("inst"))
		{
			string id_string = param.Remove(0, 4);
			int id = GetNumFromParamString(id_string);
			foreach (BattleUnitModel unit in battleObjectManager.GetModelList())
			{
				if (unit.InstanceID == id) unitList.Add(unit);
			}
			return unitList;
		}
		if (param.StartsWith("adj"))
		{
			string side_string = param.Remove(0, 3);
			if (side_string == "Left")
			{
				List<BattleUnitModel> modelList = battleObjectManager.GetPrevUnitsByPortrait(modsa_unitModel, 1);
				if (modelList.Count > 0) unitList.Add(modelList.ToArray()[0]);
			}
			else
			{
				List<BattleUnitModel> modelList = battleObjectManager.GetNextUnitsByPortrait(modsa_unitModel, 1);
				if (modelList.Count > 0) unitList.Add(modelList.ToArray()[0]);
			}
			return unitList;
		}

		UNIT_FACTION thisFaction = modsa_unitModel.Faction;
		UNIT_FACTION enemyFaction = thisFaction == UNIT_FACTION.PLAYER ? UNIT_FACTION.ENEMY : UNIT_FACTION.PLAYER;

		if (param == "EveryCoreAlly")
		{
			foreach (BattleUnitModel unit in battleObjectManager.GetAliveList(false, thisFaction))
			{
				if (unit is BattleUnitModel_Abnormality || !unit.IsAbnormalityOrPart) unitList.Add(unit);
			}
		}
		else if (param == "EveryAbnoCoreAlly")
		{
			foreach (BattleUnitModel unit in battleObjectManager.GetAliveList(false, thisFaction))
			{
				if (unit is BattleUnitModel_Abnormality) unitList.Add(unit);
			}
		}
		else if (param == "EveryCoreEnemy")
		{
			foreach (BattleUnitModel unit in battleObjectManager.GetAliveList(false, enemyFaction))
			{
				if (unit is BattleUnitModel_Abnormality || !unit.IsAbnormalityOrPart) unitList.Add(unit);
			}
		}
		else if (param == "EveryAbnoCoreEnemy")
		{
			foreach (BattleUnitModel unit in battleObjectManager.GetAliveList(false, enemyFaction))
			{
				if (unit is BattleUnitModel_Abnormality) unitList.Add(unit);
			}
		}
		else if (param.StartsWith("MOBJ"))
		{
			int.TryParse(param[5].ToString(), out int mobj_idx);
			object mobj = mobjList[mobj_idx];
			if (mobj is List<BattleUnitModel> unitList_mobj) {
				foreach (BattleUnitModel unit in unitList_mobj) {
					unitList.Add(unit);
				}
			}
		} else {
			System.Collections.Generic.List<BattleUnitModel> list = GetCustomTargetingList(battleObjectManager, param, thisFaction, enemyFaction);

			int num = 1;
			if (param.Contains("VALUE_")) {
				string[] circles = param.Split('$');
				string numstring = circles[0].Substring(circles[0].Length - 7);
				num = GetNumFromParamString(numstring);
			} else if (param.Contains("VALUE_")) {
				string[] circles = param.Split('$');
				string numstring = circles[0].Substring(circles[0].Length - 7);
				num = GetNumFromParamString(numstring);
			} else {
				string text = Regex.Replace(param, "\\D", "");
				if (text.Length > 0) num = int.Parse(text);
			}

			num = Math.Min(num, list.Count);
			if (num > 0)
			{
				for (int i = 0; i < num; i++) unitList.Add(list.ToArray()[i]);
			}
		}

		return unitList;
	}

	private System.Collections.Generic.List<BattleUnitModel> GetCustomTargetingList(BattleObjectManager battleObjectManager, string param, UNIT_FACTION thisFaction, UNIT_FACTION enemyFaction)
	{
		System.Collections.Generic.List<BattleUnitModel> list = new System.Collections.Generic.List<BattleUnitModel>();
		UNIT_FACTION filterFaction = UNIT_FACTION.NONE;
		bool filterKeyword = param.Contains("$");

		bool noCores = param.Contains("NoCores");
		bool noParts = param.Contains("NoParts");

		bool assistance = param.Contains("Assist");

		if (param.Contains("Enemy")) filterFaction = enemyFaction;
		else if (param.Contains("Ally")) filterFaction = thisFaction;

		bool deads = param.Contains("Deads");
		
		if (filterKeyword)
		{
			string[] circles = param.Split('$');
			param = circles[0];
			BUFF_UNIQUE_KEYWORD bufKeyword = CustomBuffs.ParseBuffUniqueKeyword(circles[1]);

			foreach (BattleUnitModel unit in battleObjectManager.GetAliveList(bufKeyword, 0, assistance, filterFaction)) list.Add(unit);
		}
		else if (param.Contains("Retreats"))
		{
			foreach (BattleUnitModel unit in battleObjectManager.GetModelList(filterFaction, assistance))
			{
				if (unit.IsDead()) continue;
				if (!unit.IsRetreated()) continue;
				if (noCores && unit.TryCast<BattleUnitModel_Abnormality>() != null) continue;
				if (noParts && unit.TryCast<BattleUnitModel_Abnormality_Part>() != null) continue;
				list.Add(unit);
			}
		}
		else if (param.Contains("SkillTargets"))
		{
			bool lives = param.Contains("Lives");
			TargetDataSet targetDataSet = modsa_selfAction._targetDataDetail.GetCurrentTargetSet();
			BattleUnitModel mainTarget = targetDataSet.GetMainTarget();
			if (!(lives && mainTarget.IsDead() || deads && !mainTarget.IsDead())) list.Add(mainTarget);
			foreach (SinActionModel sinActionModel in targetDataSet.GetSubTargetSinActionList())
			{
				BattleUnitModel model = sinActionModel.UnitModel;
				if (list.Contains(model)) continue;
				if (lives && model.IsDead()) continue;
				if (deads && !model.IsDead()) continue;
				list.Add(sinActionModel.UnitModel);
			}
		}
		else if (param.Contains("SkillSubTargets"))
		{
			bool lives = param.Contains("Lives");
			TargetDataSet targetDataSet = modsa_selfAction._targetDataDetail.GetCurrentTargetSet();
			foreach (SinActionModel sinActionModel in targetDataSet.GetSubTargetSinActionList())
			{
				BattleUnitModel model = sinActionModel.UnitModel;
				if (list.Contains(model)) continue;
				if (lives && model.IsDead()) continue;
				if (deads && !model.IsDead()) continue;
				list.Add(sinActionModel.UnitModel);
			}
		}
		else if (deads)
		{
			foreach (BattleUnitModel unit in battleObjectManager.GetModelList(filterFaction, assistance))
			{
				if (!unit.IsDead()) continue;
				/*UNIT_FACTION faction = unit.Faction;
				if (filterFaction != UNIT_FACTION.NONE)
				{
					if (faction != filterFaction) continue;
				}
				if (!assistance && unit.IsFactionAlsoNotAssistance(faction)) continue;*/
				if (noCores && unit.TryCast<BattleUnitModel_Abnormality>() != null) continue;
				if (noParts && unit.TryCast<BattleUnitModel_Abnormality_Part>() != null) continue;
				list.Add(unit);
			}
		}
		else
		{
			if (noCores) foreach (BattleUnitModel unit in battleObjectManager.GetAliveListExceptAbnormalitySelf(filterFaction, assistance)) list.Add(unit);
			else if (noParts) foreach (BattleUnitModel unit in battleObjectManager.GetAliveListExceptAbnormalityPart(filterFaction, assistance)) list.Add(unit);
			else foreach (BattleUnitModel unit in battleObjectManager.GetAliveList(assistance, filterFaction)) list.Add(unit);
		}

		if (param.Contains("AbnoOnly"))
		{
			System.Collections.Generic.List<BattleUnitModel> goodones = new(list.Capacity);
			foreach (BattleUnitModel unit in list)
			{
				if (unit.IsAbnormalityOrPart) goodones.Add(unit);
			}
			list = goodones;
		}
		else if (param.Contains("NoAbnos"))
		{
			System.Collections.Generic.List<BattleUnitModel> goodones = new(list.Capacity);
			foreach (BattleUnitModel unit in list)
			{
				if (!unit.IsAbnormalityOrPart) goodones.Add(unit);
			}
			list = goodones;
		}

		if (param.Contains("ExceptSelf")) list.Remove(modsa_unitModel);
		if (param.Contains("ExceptTarget")) list.Remove(modsa_loopTarget);

		if (param.Contains("Random")) list = MainClass.ShuffleUnits(list);
		else if (param.Contains("Deploy")) list.Sort((x, y) => x.PARTICIPATE_ORDER.CompareTo(y.PARTICIPATE_ORDER));
		else if (param.Contains("Reversedeploy")) list.Sort((x, y) => y.PARTICIPATE_ORDER.CompareTo(x.PARTICIPATE_ORDER));

		if (param.StartsWith("Slowest")) list.Sort((x, y) => x.GetOriginSpeedForCompare().CompareTo(y.GetOriginSpeedForCompare()));
		else if (param.StartsWith("Fastest")) list.Sort((x, y) => y.GetOriginSpeedForCompare().CompareTo(x.GetOriginSpeedForCompare()));
		else if (param.StartsWith("HighestHPRatio")) list.Sort((x, y) => y.GetHpRatio().CompareTo(x.GetHpRatio()));
		else if (param.StartsWith("LowestHPRatio")) list.Sort((x, y) => x.GetHpRatio().CompareTo(y.GetHpRatio()));
		else if (param.StartsWith("HighestHP")) list.Sort((x, y) => y.Hp.CompareTo(x.Hp));
		else if (param.StartsWith("LowestHP")) list.Sort((x, y) => x.Hp.CompareTo(y.Hp));
		else if (param.StartsWith("HighestMaxHP")) list.Sort((x, y) => y.MaxHp.CompareTo(x.MaxHp));
		else if (param.StartsWith("LowestMaxHP")) list.Sort((x, y) => x.MaxHp.CompareTo(y.MaxHp));
		else if (param.StartsWith("HighestMP")) list.Sort((x, y) => y.Mp.CompareTo(x.Mp));
		else if (param.StartsWith("LowestMP")) list.Sort((x, y) => x.Mp.CompareTo(y.Mp));
		else if (param.StartsWith("HighestSP")) list.Sort((x, y) => y.Mp.CompareTo(x.Mp));
		else if (param.StartsWith("LowestSP")) list.Sort((x, y) => x.Mp.CompareTo(y.Mp));

		return list;
	}

	public BattleUnitModel GetTargetModel(string param)
	{
		switch (param)
		{
			case "Null": return null;
			case "Self": return modsa_unitModel;
			case "SelfCore":
				{
					BattleUnitModel_Abnormality_Part part = modsa_unitModel.TryCast<BattleUnitModel_Abnormality_Part>();
					if (part != null) return part.Abnormality;
					else return modsa_unitModel;
				}
			case "Target": return modsa_loopTarget;
			case "TargetCore":
				{
					BattleUnitModel_Abnormality_Part part = modsa_loopTarget.TryCast<BattleUnitModel_Abnormality_Part>();
					if (part != null) return part.Abnormality;
					else return modsa_loopTarget;
				}
			case "MainTarget":
				{
					if (modsa_selfAction == null) return null;
					TargetDataSet targetDataSet = modsa_selfAction._targetDataDetail.GetCurrentTargetSet();
					return targetDataSet.GetMainTarget();
				}
			case "Victim":
				{
					return modsa_victimModel;
				}
			case "Killer":
				{
					return modsa_killerModel;
				}
		}

		if (param.StartsWith("id"))
		{
			SinManager sinManager_inst = Singleton<SinManager>.Instance;
			BattleObjectManager battleObjectManager = sinManager_inst._battleObjectManager;
			string id_string = param.Remove(0, 2);
			int id = GetNumFromParamString(id_string);
			return battleObjectManager.GetModelByUnitID(id);
		}
		else if (param.StartsWith("inst"))
		{
			SinManager sinManager_inst = Singleton<SinManager>.Instance;
			BattleObjectManager battleObjectManager = sinManager_inst._battleObjectManager;

			string id_string = param.Remove(0, 4);
			int id = GetNumFromParamString(id_string);

			foreach (BattleUnitModel unit in battleObjectManager.GetModelList())
			{
				if (unit.InstanceID == id) return unit;
			}
			return null;
		}
		else if (param.StartsWith("adj"))
		{
			BattleObjectManager battleObjectManager_inst = SingletonBehavior<BattleObjectManager>.Instance;
			if (battleObjectManager_inst == null) return null;
			BattleUnitModel foundUnit = null;

			string side_string = param.Remove(0, 3);
			if (side_string == "Left")
			{
				List<BattleUnitModel> modelList = battleObjectManager_inst.GetPrevUnitsByPortrait(modsa_unitModel, 1);
				if (modelList.Count > 0) foundUnit = modelList.ToArray()[0];
			}
			else
			{
				List<BattleUnitModel> modelList = battleObjectManager_inst.GetNextUnitsByPortrait(modsa_unitModel, 1);
				if (modelList.Count > 0) foundUnit = modelList.ToArray()[0];
			}
			return foundUnit;
		}
		else if (param.StartsWith("MOBJ"))
		{
			if (!int.TryParse(param[5].ToString(), out int mobj_idx)) return null;
			object mobj = mobjList[mobj_idx];
			if (mobj is BattleUnitModel unit_mobj) return unit_mobj;
			if (mobj is List<BattleUnitModel> unitList_mobj) {
				if (unitList_mobj.Count > 0) return unitList_mobj[0];
			}
			return null;
		} else {
			BattleObjectManager battleObjectManager_inst = SingletonBehavior<BattleObjectManager>.Instance;
			if (battleObjectManager_inst == null) return null;
			BattleUnitModel foundUnit = null;

			UNIT_FACTION thisFaction = modsa_unitModel.Faction;
			UNIT_FACTION enemyFaction = thisFaction == UNIT_FACTION.PLAYER ? UNIT_FACTION.ENEMY : UNIT_FACTION.PLAYER;

			System.Collections.Generic.List<BattleUnitModel> list = GetCustomTargetingList(battleObjectManager_inst, param, thisFaction, enemyFaction);
			if (list.Count > 0) foundUnit = list.ToArray()[0];
			return foundUnit;
		}
	}

	public void SetupModular(string instructions)
	{
		/*AntlrInputStream inputStream = new AntlrInputStream(instructions);
		ModsaLangLexer lexer = new ModsaLangLexer(inputStream);
		CommonTokenStream tokenStream = new CommonTokenStream(lexer);
		ModsaLangParser parser = new ModsaLangParser(tokenStream);
		ModsaLangParser.ProgramContext tree = parser.program();*/

		instructions = MainClass.sWhitespace.Replace(instructions, "");
		string[] batches = instructions.Split('/');
		bool luaFound = false;

		for (int i = 0; i < batches.Length; i++)
		{
			string batch = batches[i];
			if (batch.StartsWith("TIMING:"))
			{
				string timingArg = batch.Remove(0, 7);
				string[] circles = timingArg.Split(parenthesisSeparator);
				string circle_0 = circles[0];
				if (MainClass.timingDict.TryGetValue(circle_0, out int value)) activationTiming = value;
				if (activationTiming == FakePowerPatches.actevent_FakePower) EXPECTED = true;
					
				if (circles.Length > 1)
				{
					string circle_1 = circles[1];
					if (circle_1.Contains("Head")) _onlyHeads = true;
					else if (circle_1.Contains("Tail")) _onlyTails = true;

					if (circle_1.Contains("NoCrit")) _onlyNonCrit = true;
					else if (circle_1.Contains("Crit")) _onlyCrit = true;

					if (!Il2CppSystem.Enum.TryParse(circle_1, out BUFF_UNIQUE_KEYWORD parsedKeyword)) parsedKeyword = BUFF_UNIQUE_KEYWORD.None;
					keywordTrigger = parsedKeyword;
					if (!Enum.TryParse(circle_1, true, out KeyCode parsedKey)) parsedKey = KeyCode.LeftControl;
					SpecialKey = parsedKey;
					MainClass.LogModular("Parsed key and set to SpecialKey: " + SpecialKey.ToString());
					if (!Enum.TryParse(circle_1, true, out SEPIRA duranteTrigger)) duranteTrigger = SEPIRA.NONE;
					duranteKeyword_Trigger = duranteTrigger;
				}
				else if (circle_0 == "SpecialAction")
				{
					MainClass.LogModular("SpecialAction with no parsed key, default to LeftControl");
				}
				else if (circle_0 == "OnGainBuff")
				{
					MainClass.LogModular("OnGainBuff with no parsed keyword, default to None");
				}
				else if (circle_0 == "OnActivateDurante")
				{
					MainClass.LogModular("OnActivateDurante with no parsed keyword, default to NONE");
				}
				else if (circle_0 == "AfterDuranteAnim")
				{
					MainClass.LogModular("AfterDuranteAnim with no parsed keyword, default to NONE");
				}
				//else if (circle_0 == "ChangeTakeDamage")
				//{
				//	MainClass.LogModular("ChangeTakeDamage with no parsed keyword, default to None");
				//}
			}
			else if (batch.StartsWith("LUA:", StringComparison.OrdinalIgnoreCase))
			{
				if (!String.IsNullOrWhiteSpace(modsa_loopString))
				{
					MainClass.Logg.LogError("LUA cannot be used with LOOP");
					return;
				}
				var luaScriptName = batch.Remove(0, 4);
				if (!LuaScript.loadedScripts.TryGetValue(luaScriptName, out modsa_luaScript))
				{
					MainClass.Logg.LogError("LUA script used but not found: " + luaScriptName);
					return;
				}
				luaFound = true;
				if (modsa_luaState == null) {
					modsa_luaState = LuaState.Create();
					InitializeLuaState(modsa_luaState);
				}
			}
			else if (batch.StartsWith("LOOP:", StringComparison.OrdinalIgnoreCase))
			{
				if (modsa_luaScript != null)
				{
					MainClass.Logg.LogError("LOOP cannot be used with LUA");
					return;
				}
				modsa_loopString = batch.Remove(0, 5);
			}
			else if (batch.StartsWith("LUAMAIN:", StringComparison.OrdinalIgnoreCase))
			{
				modsa_luaScriptMainArgs = null;
				var luaMainName = batch.Remove(0, 8);
				string[] sectionArgs = luaMainName.Split(parenthesisSeparator);
				luaMainName = sectionArgs[0];
				if (sectionArgs.Length >= 2)
				{
					modsa_luaScriptMainArgs = sectionArgs[1].Split(',');
				}
				modsa_luaScriptMain = luaMainName;
			}
			else if (batch.Equals("RESETWHENUSE", StringComparison.OrdinalIgnoreCase)) resetWhenUse = true;
			else if (batch.Equals("CLEARVALUES", StringComparison.OrdinalIgnoreCase)) clearValues = true;
			else if (batch.Equals("EXPECTED", StringComparison.OrdinalIgnoreCase)) EXPECTED = true;
			else if (luaFound)
			{
				MainClass.Logg.LogError("LUA cannot be used with other batches");
				return;
			}
			else batch_list.Add(batch);
		}
	}

	private void ProcessBatch(string batch)
	{
		string[] batchArgs = batch.Split(':');
		for (int i = 0; i < batchArgs.Length; i++)
		{
			string thisBatch = batchArgs[i];
			
			if (thisBatch.StartsWith("CONTINUEIFNOT"))
			{
				if (CheckIF(thisBatch))
				{
					_fullStop = true;
					return;
				}
				continue;
			}
			else if (thisBatch.StartsWith("STOPIF") || thisBatch.StartsWith("CONTINUEIF"))
			{
				if (!CheckIF(thisBatch))
				{
					_fullStop = true;
					return;
				}
				continue;
			}
			else if (thisBatch.StartsWith("IFNOT")) { if (CheckIF(thisBatch)) break; else continue; }
			else if (thisBatch.StartsWith("IF")) { if (!CheckIF(thisBatch)) break; else continue; }
			else if (thisBatch.StartsWith("VALUE_")) {
				int.TryParse(thisBatch[6].ToString(), out int valueidx);
				valueList[valueidx] = AcquireValue(batchArgs[i + 1]); // GETTERS
				i += 1;
				continue;
			} else if (thisBatch.StartsWith("MOBJ")) {
				int.TryParse(thisBatch[5].ToString(), out int mobj_idx);
				mobjList[mobj_idx] = AcquireModularObject(batchArgs[i + 1]);
				i += 1;
				continue;
			}

			Consequence(thisBatch); // CONSEQUENCES
		}
	}

	private void Consequence(string section)
	{
		string[] sectionArgs = section.Split(parenthesisSeparator);
		string mEth = sectionArgs[0];
		string circledSection = "";
		if (sectionArgs.Length >= 2) circledSection = sectionArgs[1];
		string[] circles = circledSection.Split(',');
		if (MainClass.consequenceDict.TryGetValue(mEth, out var consequence))
		{
			consequence.ExecuteConsequence(this, section, circledSection, circles);
		}
		else
		{
			MainClass.LogModular("Invalid Consequence: " + mEth, true);
		}
	}

	public int DoMath(string s)
	{
		var symbols = MainClass.mathsymbolRegex.Matches(s);
		string[] parameters = s.Split(MainClass.mathSeparator);
		string firstParam = parameters[0];
		double finalValue = GetNumFromParamString(firstParam);

		for (int i = 0; i < symbols.Count; i++)
		{
			string param = parameters[i + 1];
			string symbol_string = symbols[i].Value;
			char symbol = symbol_string[0];
			int amount = GetNumFromParamString(param);

			switch (symbol)
			{
				case '+': finalValue += amount; break;
				case '-': finalValue -= amount; break;
				case '*': finalValue *= amount; break;
				case '%': finalValue /= amount; break;
				case '!': finalValue = Math.Min(finalValue, amount); break;
				case '¡': finalValue = Math.Max(finalValue, amount); break;
				case '?': finalValue %= amount; break;
			}
		}

		return (int)finalValue;
	}

	private int AcquireValue(string section)
	{
		string[] sectionArgs = section.Split(parenthesisSeparator, StringSplitOptions.RemoveEmptyEntries);

		if (char.IsNumber(section.Last())) return GetNumFromParamString(sectionArgs[0]);

		string methodology = sectionArgs[0];
		string circledSection = "";
		if (sectionArgs.Length > 1) circledSection = sectionArgs[1];
		string[] circles = [];
		if (circledSection.Length > 0) circles = circledSection.Split(',');

		if (MainClass.acquirerDict.TryGetValue(methodology, out var acquirer))
		{
			return acquirer.ExecuteAcquirer(this, section, circledSection, circles);
		}

		MainClass.LogModular("Invalid Getter: " + methodology, true);
		return -1;
	}
	
	private object AcquireModularObject(string section)
	{
		string[] sectionArgs = section.Split(parenthesisSeparator, StringSplitOptions.RemoveEmptyEntries);

		if (char.IsNumber(section.Last())) return GetMObjFromParamString(sectionArgs[0]);

		string methodology = sectionArgs[0];
		string circledSection = "";
		if (sectionArgs.Length > 1) circledSection = sectionArgs[1];
		string[] circles = [];
		if (circledSection.Length > 0) circles = circledSection.Split(',');

		if (MainClass.acquirerDict.TryGetValue(methodology, out var acquirer))
		{
			return acquirer.ExecuteAcquirer(this, section, circledSection, circles);
		}

		MainClass.LogModular("Invalid Getter: " + methodology, true);
		return -1;
	}

	private string[] LuaToConsequenceArgs(LuaFunctionExecutionContext context, String name)
	{
		var args = new string[context.ArgumentCount];
		for (int i = 0; i < context.ArgumentCount; i++)
		{
			var value = context.GetArgument(i);
			args[i] = value.Type switch
			{
				LuaValueType.Boolean => value.Read<bool>() ? "1" : "0",
				LuaValueType.Number => ((int)value.Read<double>()).ToString(CultureInfo.InvariantCulture),
				LuaValueType.String => value.Read<string>(),
				_ => throw new LuaException(
					$"Unsupported Lua argument type when calling {name}: {value.Type}")
			};
		}

		return args;
	}

	private Lua.LuaFunction LuaConsequence(String name)
	{
		return new Lua.LuaFunction((context, buffer, ct) =>
		{
			var args = LuaToConsequenceArgs(context, name);
			var circledSection = String.Join(",", args);
			MainClass.LogModular($"Lua -> Modular: {name}({circledSection})");
			MainClass.consequenceDict[name].ExecuteConsequence(this, $"{name}(${circledSection})", circledSection, args);
			return ValueTask.FromResult(0);
		});
	}

	private Lua.LuaFunction LuaAcquirer(String name)
	{
		return new Lua.LuaFunction((context, buffer, ct) =>
		{
			var args = LuaToConsequenceArgs(context, name);
			var circledSection = String.Join(",", args);
			MainClass.LogModular($"Lua -> Modular: {name}({circledSection})");
			buffer.Span[0] = MainClass.acquirerDict[name].ExecuteAcquirer(this, $"{name}(${circledSection})", circledSection, args);
			return ValueTask.FromResult(1);
		});
	}

	private void InitializeLuaState(LuaState state)
	{
		state.ModuleLoader = new LuaScript.ModularLuaModuleLoader();
		foreach (var key in MainClass.consequenceDict.Keys)
		{
			state.Environment[key] = LuaConsequence(key);
		}
		foreach (var key in MainClass.acquirerDict.Keys)
		{
			state.Environment[key] = LuaAcquirer(key);
		}

		state.OpenBasicLibrary();
		state.OpenBitwiseLibrary();
		state.OpenMathLibrary();
		state.OpenModuleLibrary();
		state.OpenStringLibrary();
		state.OpenTableLibrary();
		
		// Register Lua functions from the dictionary
		foreach (System.Collections.Generic.KeyValuePair<string, IModularLuaFunction> kvp in MainClass.luaFunctionDict)
		{
			string functionName = kvp.Key;
			IModularLuaFunction luaFunction = kvp.Value;
			state.Environment[functionName] = new Lua.LuaFunction((context, buffer, ct) => luaFunction.ExecuteLuaFunction(this, context, buffer.Span, ct));
		}
		
		state.Environment["ModsaInterface"] = new ModsaInterface(this);
		state.Environment["ModularUtil"] = new LuaModularUtil();
		state.Environment["BufKeyword"] = new BufKeyword();
		state.Environment["BufCategory"] = new BufCategory();
		state.Environment["ActionModelManager"] = new LuaActionModelManager();
		state.Environment["EventTiming"] = new EventTiming();
		state.Environment["DamageSourceType"] = new LuaDamageSourceType();
		state.Environment["AbilitySourceType"] = new AbilitySourceType();
		state.Environment["ReserveCutInActionType"] = new ReserveCutInActionType();
		state.Environment["SkillTargetType"] = new LuaSkillTargetType();
		state.Environment["AttributeType"] = new LuaAttributeType();
		state.Environment["AtkType"] = new LuaAtkType();
		state.Environment["DefType"] = new LuaDefType();
		state.Environment["MotionDetail"] = new LuaMotionDetail();
		state.Environment["Vec3"] = new LuaVector3(0,0,0);
		state.Environment["Color"] = new LuaColor(1,1,1,1);
		
		LuaFunctions.MergeTableToLuaState("ModularUtil", state, LuaFunctions.Instance.F_Util_table);
		LuaFunctions.MergeTableToLuaState("BufManager", state, LuaFunctions.Instance.F_BufManager_table);
		LuaFunctions.MergeTableToLuaState("BattleObjectManager", state, LuaFunctions.Instance.F_BattleObjManager_table);
		LuaFunctions.MergeTableToLuaState("BattleCamManager", state, LuaFunctions.Instance.F_BattleCamManager_table);
		LuaFunctions.MergeTableToLuaState("CoinModel", state, LuaFunctions.Instance.F_CoinModel_table);
		LuaFunctions.MergeTableToLuaState("ActionModel", state, LuaFunctions.Instance.F_ActionModel_table);
		LuaFunctions.MergeTableToLuaState("UnitSinModel", state, LuaFunctions.Instance.F_UnitSinModel_table);
		LuaFunctions.MergeTableToLuaState("TargetSinActionData", state, LuaFunctions.Instance.F_TargetSinActionData_table);
		LuaFunctions.MergeTableToLuaState("ResonanceManager", state, LuaFunctions.Instance.F_ResonanceManager_table);
		LuaFunctions.MergeTableToLuaState("EgoStockManager", state, LuaFunctions.Instance.F_EgoStockManager_table);
	}

	public static BattleUnitModel_Abnormality AsAbnormalityModel(BattleUnitModel targetModel)
	{
		var abnoPart = targetModel.TryCast<BattleUnitModel_Abnormality_Part>();
		return abnoPart != null ? abnoPart.Abnormality : targetModel.TryCast<BattleUnitModel_Abnormality>();
	}

}

/// <summary>
/// Interface for defining modular consequences in the system.
/// </summary>
public interface IModularConsequence
{
	/// <summary>
	/// Executes a consequence based on the provided parameters.
	/// </summary>
	/// <param name="modular">The modular instance, where all the controlling values and helper functions can be found</param>
	/// <param name="section">The raw string of the consequence declaration, e.g. "consequence(Self, argument, 3, 4)"</param>
	/// <param name="circledSection">The section inside parenthesis, e.g. "Self, argument, 3, 4"</param>
	/// <param name="circles">Arguments specified in the circled section, e.g. ["Self", "argument", "3", "4"]</param>
	void ExecuteConsequence(ModularSA modular, string section, string circledSection, string[] circles);
}

/// <summary>
/// Interface for defining modular value getters in the system.
/// </summary>
public interface IModularAcquirer
{
	/// <summary>
	/// Executes a value getter based on the provided parameters.
	/// </summary>
	/// <param name="modular">The modular instance, where all the controlling values and helper functions can be found</param>
	/// <param name="section">The raw string of the consequence declaration, e.g. "consequence(Self, argument, 3, 4)"</param>
	/// <param name="circledSection">The section inside parenthesis, e.g. "Self, argument, 3, 4"</param>
	/// <param name="circles">Arguments specified in the circled section, e.g. ["Self", "argument", "3", "4"]</param>
	/// <returns>The value which this value getter evalutes to</returns>
	int ExecuteAcquirer(ModularSA modular, string section, string circledSection, string[] circles);
}

/// <summary>
/// Interface for defining modular value getters in the system.
/// </summary>
public interface IModularMObjGetter
{
	/// <summary>
	/// Executes a mobj getter based on the provided parameters.
	/// </summary>
	/// <param name="modular">The modular instance, where all the controlling values and helper functions can be found</param>
	/// <param name="section">The raw string of the consequence declaration, e.g. "consequence(Self, argument, 3, 4)"</param>
	/// <param name="circledSection">The section inside parenthesis, e.g. "Self, argument, 3, 4"</param>
	/// <param name="circles">Arguments specified in the circled section, e.g. ["Self", "argument", "3", "4"]</param>
	/// <returns>The value which this value getter evalutes to</returns>
	object ExecuteMObjGetter(ModularSA modular, string section, string circledSection, string[] circles);
}
