using BattleUI.Operation;
using HarmonyLib;
using Il2CppSystem.Collections.Generic;
using BepInEx.Unity.IL2CPP.UnityEngine;
using Lua;
using ModularSkillScripts;
using ModularSkillScripts.LuaIntegration;
using Utils;

namespace ModularSkillScripts.Patches;

internal class OnGainBuffPatches
{
	[HarmonyPatch(typeof(BattleUnitModel),nameof(BattleUnitModel.CheckOverwriteGettingBuff))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_CheckOverwriteGettingBuff(
		ABILITY_SOURCE_TYPE abilitySrcType,
		BATTLE_EVENT_TIMING timing,
		BattleUnitModel giverOrNull,
		ref BUFF_UNIQUE_KEYWORD keyword,
		ref int stack,
		ref int turn,
		ref int activeRound,
		BattleUnitModel __instance)
	{
		int key_int = (int)keyword;
		int srcType_int = (int)abilitySrcType;

		BattleUnitModel gainer = __instance;
		BattleUnitModel inflicter = giverOrNull;

		if (inflicter != null) {
			int actevent = MainClass.timingDict["OverwriteGiveBuf"];
			
			foreach (BuffModel buf in inflicter.GetActivatedBuffModels()) {
				foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModbaFromBuffModel_Fast(buf)) {
					if (modsa.activationTiming != actevent) continue;
					modsa.modsa_victimModel = gainer;
					modsa.modsa_buffModel = buf;

					if (modsa.modsa_luaState != null)
					{
						bool has = modsa.modsa_luaState.Environment.TryGetValue("PacketOverwriteGiveBuf", out LuaValue packet_lua);
						PacketOverwriteGiveBuf packet = null;
						if (has) packet = packet_lua.Read<PacketOverwriteGiveBuf>();
						else {
							packet = new();
							modsa.modsa_luaState.Environment["PacketOverwriteGiveBuf"] = packet;
						}
						packet.info_abilitySrcType.ref_abilitySrcType = abilitySrcType;
						packet.postfix_stack = stack;
						packet.postfix_turn = turn;
						packet.postfix_activeRound = activeRound;
						packet.postfix_bufKeyword.ref_buf_keyword = keyword;
						modsa.Enact(inflicter, null, null, null, actevent, timing);
						stack = packet.postfix_stack;
						turn = packet.postfix_turn;
						activeRound = packet.postfix_activeRound;
						keyword = packet.postfix_bufKeyword.ref_buf_keyword;
					} else {
						modsa.valueList[6] = srcType_int;
						modsa.valueList[7] = stack;
						modsa.valueList[8] = turn;
						modsa.valueList[9] = key_int;
						modsa.Enact(inflicter, null, null, null, actevent, timing);
						if (modsa.valueList[9] != key_int) {
							key_int = modsa.valueList[9];
							keyword = (BUFF_UNIQUE_KEYWORD)key_int;
						}
						stack = modsa.valueList[7];
						turn = modsa.valueList[8];
					}

					
				}
			}
			
			foreach (PassiveModel passiveModel in inflicter._passiveDetail._passivelist) {
				foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel_Fast(passiveModel)) {
					if (modsa.activationTiming != actevent) continue;
					modsa.modsa_victimModel = gainer;
					modsa.modsa_passiveModel = passiveModel;
					
					if (modsa.modsa_luaState != null) {
						bool has = modsa.modsa_luaState.Environment.TryGetValue("PacketOverwriteGiveBuf", out LuaValue packet_lua);
						PacketOverwriteGiveBuf packet = null;
						if (has) packet = packet_lua.Read<PacketOverwriteGiveBuf>();
						else {
							packet = new();
							modsa.modsa_luaState.Environment["PacketOverwriteGiveBuf"] = packet;
						}
						packet.info_abilitySrcType.ref_abilitySrcType = abilitySrcType;
						packet.postfix_stack = stack;
						packet.postfix_turn = turn;
						packet.postfix_activeRound = activeRound;
						packet.postfix_bufKeyword.ref_buf_keyword = keyword;
						modsa.Enact(inflicter, null, null, null, actevent, timing);
						stack = packet.postfix_stack;
						turn = packet.postfix_turn;
						activeRound = packet.postfix_activeRound;
						keyword = packet.postfix_bufKeyword.ref_buf_keyword;
					} else {
						modsa.valueList[6] = srcType_int;
						modsa.valueList[7] = stack;
						modsa.valueList[8] = turn;
						modsa.valueList[9] = key_int;
						modsa.Enact(inflicter, null, null, null, actevent, timing);
						if (modsa.valueList[9] != key_int) {
							key_int = modsa.valueList[9];
							keyword = (BUFF_UNIQUE_KEYWORD)key_int;
						}
						stack = modsa.valueList[7];
						turn = modsa.valueList[8];
					}
				}
			}

			foreach (EgoPassiveModel egoPassiveModel in inflicter._passiveDetail._egoPassiveList) {
				foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel_Fast(egoPassiveModel, false)) {
					if (modsa.activationTiming != actevent) continue;
					modsa.modsa_victimModel = gainer;
					modsa.modsa_passiveModel = egoPassiveModel;
					
					if (modsa.modsa_luaState != null) {
						bool has = modsa.modsa_luaState.Environment.TryGetValue("PacketOverwriteGiveBuf", out LuaValue packet_lua);
						PacketOverwriteGiveBuf packet = null;
						if (has) packet = packet_lua.Read<PacketOverwriteGiveBuf>();
						else {
							packet = new();
							modsa.modsa_luaState.Environment["PacketOverwriteGiveBuf"] = packet;
						}
						packet.info_abilitySrcType.ref_abilitySrcType = abilitySrcType;
						packet.postfix_stack = stack;
						packet.postfix_turn = turn;
						packet.postfix_activeRound = activeRound;
						packet.postfix_bufKeyword.ref_buf_keyword = keyword;
						modsa.Enact(inflicter, null, null, null, actevent, timing);
						stack = packet.postfix_stack;
						turn = packet.postfix_turn;
						activeRound = packet.postfix_activeRound;
						keyword = packet.postfix_bufKeyword.ref_buf_keyword;
					} else {
						modsa.valueList[6] = srcType_int;
						modsa.valueList[7] = stack;
						modsa.valueList[8] = turn;
						modsa.valueList[9] = key_int;
						modsa.Enact(inflicter, null, null, null, actevent, timing);
						if (modsa.valueList[9] != key_int) {
							key_int = modsa.valueList[9];
							keyword = (BUFF_UNIQUE_KEYWORD)key_int;
						}
						stack = modsa.valueList[7];
						turn = modsa.valueList[8];
					}
				}
			}
		}

		if (gainer != null) {
			int actevent = MainClass.timingDict["OverwriteGainBuf"];
			
			foreach (BuffModel buf in gainer.GetActivatedBuffModels()) {
				foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModbaFromBuffModel_Fast(buf)) {
					if (modsa.activationTiming != actevent) continue;
					modsa.modsa_killerModel = inflicter;
					modsa.modsa_buffModel = buf;
					
					if (modsa.modsa_luaState != null) {
						bool has = modsa.modsa_luaState.Environment.TryGetValue("PacketOverwriteGiveBuf", out LuaValue packet_lua);
						PacketOverwriteGiveBuf packet = null;
						if (has) packet = packet_lua.Read<PacketOverwriteGiveBuf>();
						else {
							packet = new();
							modsa.modsa_luaState.Environment["PacketOverwriteGiveBuf"] = packet;
						}
						packet.info_abilitySrcType.ref_abilitySrcType = abilitySrcType;
						packet.postfix_stack = stack;
						packet.postfix_turn = turn;
						packet.postfix_activeRound = activeRound;
						packet.postfix_bufKeyword.ref_buf_keyword = keyword;
						modsa.Enact(gainer, null, null, null, actevent, timing);
						stack = packet.postfix_stack;
						turn = packet.postfix_turn;
						activeRound = packet.postfix_activeRound;
						keyword = packet.postfix_bufKeyword.ref_buf_keyword;
					} else {
						modsa.valueList[6] = srcType_int;
						modsa.valueList[7] = stack;
						modsa.valueList[8] = turn;
						modsa.valueList[9] = key_int;
						modsa.Enact(gainer, null, null, null, actevent, timing);
						if (modsa.valueList[9] != key_int) {
							key_int = modsa.valueList[9];
							keyword = (BUFF_UNIQUE_KEYWORD)key_int;
						}
						stack = modsa.valueList[7];
						turn = modsa.valueList[8];
					}
				}
			}
			
			foreach (PassiveModel passiveModel in gainer._passiveDetail._passivelist) {
				foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel_Fast(passiveModel)) {
					if (modsa.activationTiming != actevent) continue;
					modsa.modsa_killerModel = inflicter;
					modsa.modsa_passiveModel = passiveModel;
					
					if (modsa.modsa_luaState != null) {
						bool has = modsa.modsa_luaState.Environment.TryGetValue("PacketOverwriteGiveBuf", out LuaValue packet_lua);
						PacketOverwriteGiveBuf packet = null;
						if (has) packet = packet_lua.Read<PacketOverwriteGiveBuf>();
						else {
							packet = new();
							modsa.modsa_luaState.Environment["PacketOverwriteGiveBuf"] = packet;
						}
						packet.info_abilitySrcType.ref_abilitySrcType = abilitySrcType;
						packet.postfix_stack = stack;
						packet.postfix_turn = turn;
						packet.postfix_activeRound = activeRound;
						packet.postfix_bufKeyword.ref_buf_keyword = keyword;
						modsa.Enact(gainer, null, null, null, actevent, timing);
						stack = packet.postfix_stack;
						turn = packet.postfix_turn;
						activeRound = packet.postfix_activeRound;
						keyword = packet.postfix_bufKeyword.ref_buf_keyword;
					} else {
						modsa.valueList[6] = srcType_int;
						modsa.valueList[7] = stack;
						modsa.valueList[8] = turn;
						modsa.valueList[9] = key_int;
						modsa.Enact(gainer, null, null, null, actevent, timing);
						if (modsa.valueList[9] != key_int) {
							key_int = modsa.valueList[9];
							keyword = (BUFF_UNIQUE_KEYWORD)key_int;
						}
						stack = modsa.valueList[7];
						turn = modsa.valueList[8];
					}
				}
			}

			foreach (EgoPassiveModel egoPassiveModel in gainer._passiveDetail._egoPassiveList) {
				foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel_Fast(egoPassiveModel, false)) {
					if (modsa.activationTiming != actevent) continue;
					modsa.modsa_killerModel = inflicter;
					modsa.modsa_passiveModel = egoPassiveModel;
					
					if (modsa.modsa_luaState != null) {
						bool has = modsa.modsa_luaState.Environment.TryGetValue("PacketOverwriteGiveBuf", out LuaValue packet_lua);
						PacketOverwriteGiveBuf packet = null;
						if (has) packet = packet_lua.Read<PacketOverwriteGiveBuf>();
						else {
							packet = new();
							modsa.modsa_luaState.Environment["PacketOverwriteGiveBuf"] = packet;
						}
						packet.info_abilitySrcType.ref_abilitySrcType = abilitySrcType;
						packet.postfix_stack = stack;
						packet.postfix_turn = turn;
						packet.postfix_activeRound = activeRound;
						packet.postfix_bufKeyword.ref_buf_keyword = keyword;
						modsa.Enact(gainer, null, null, null, actevent, timing);
						stack = packet.postfix_stack;
						turn = packet.postfix_turn;
						activeRound = packet.postfix_activeRound;
						keyword = packet.postfix_bufKeyword.ref_buf_keyword;
					} else {
						modsa.valueList[6] = srcType_int;
						modsa.valueList[7] = stack;
						modsa.valueList[8] = turn;
						modsa.valueList[9] = key_int;
						modsa.Enact(gainer, null, null, null, actevent, timing);
						if (modsa.valueList[9] != key_int) {
							key_int = modsa.valueList[9];
							keyword = (BUFF_UNIQUE_KEYWORD)key_int;
						}
						stack = modsa.valueList[7];
						turn = modsa.valueList[8];
					}
				}
			}
		}
	}
	
	[HarmonyPatch(typeof(BattleUnitModel),nameof(BattleUnitModel.RightAfterAnyUnitGetAnyBuff))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_CheckOverwriteGingBuff(
		BattleUnitModel receiver,
		BUFF_UNIQUE_KEYWORD bufKeyword,
		int stack,
		int turn,
		int activeRound,
		BattleUnitModel giverOrNull,
		ABILITY_SOURCE_TYPE srcType,
		BATTLE_EVENT_TIMING timing,
		int overStack,
		int overTurn,
		BattleUnitModel __instance)
	{
		//int key_int = (int)bufKeyword;
		//int srcType_int = (int)abilitySrcType;

		int actevent = MainClass.timingDict["AfterAnyUnitGetBuf"];
		
		foreach (BuffModel buf in __instance.GetActivatedBuffModels()) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModbaFromBuffModel_Fast(buf)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_buffModel = buf;

				if (modsa.modsa_luaState != null)
				{
					PacketAfterAnyUnitGetBuf packet = new();
					modsa.modsa_luaState.Environment["PacketAfterAnyUnitGetBuf"] = packet;
					packet.info_receiver.ref_unitModel = receiver;
					packet.info_giverOrNull.ref_unitModel = giverOrNull;
					packet.info_abilitySrcType.ref_abilitySrcType = srcType;
					packet.info_stack = stack;
					packet.info_turn = turn;
					packet.info_stack_over = overStack;
					packet.info_turn_over = overTurn;
					packet.info_activeRound = activeRound;
					packet.info_bufKeyword.ref_buf_keyword = bufKeyword;
					
					modsa.Enact(__instance, null, null, null, actevent, timing);
				}
			}
		}
		
		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel_Fast(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = passiveModel;
				
				if (modsa.modsa_luaState != null) {
					PacketAfterAnyUnitGetBuf packet = new();
					modsa.modsa_luaState.Environment["PacketAfterAnyUnitGetBuf"] = packet;
					packet.info_receiver.ref_unitModel = receiver;
					packet.info_giverOrNull.ref_unitModel = giverOrNull;
					packet.info_abilitySrcType.ref_abilitySrcType = srcType;
					packet.info_stack = stack;
					packet.info_turn = turn;
					packet.info_stack_over = overStack;
					packet.info_turn_over = overTurn;
					packet.info_activeRound = activeRound;
					packet.info_bufKeyword.ref_buf_keyword = bufKeyword;
					
					modsa.Enact(__instance, null, null, null, actevent, timing);
				}
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel_Fast(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				
				if (modsa.modsa_luaState != null) {
					PacketAfterAnyUnitGetBuf packet = new();
					modsa.modsa_luaState.Environment["PacketAfterAnyUnitGetBuf"] = packet;
					packet.info_receiver.ref_unitModel = receiver;
					packet.info_giverOrNull.ref_unitModel = giverOrNull;
					packet.info_abilitySrcType.ref_abilitySrcType = srcType;
					packet.info_stack = stack;
					packet.info_turn = turn;
					packet.info_stack_over = overStack;
					packet.info_turn_over = overTurn;
					packet.info_activeRound = activeRound;
					packet.info_bufKeyword.ref_buf_keyword = bufKeyword;
					
					modsa.Enact(__instance, null, null, null, actevent, timing);
				}
			}
		}
		
	}
	
	/* It no work it hate it
	[HarmonyPatch(typeof(BattleUnitModel),nameof(BattleUnitModel.CheckOverwriteGivingBuff))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_CheckOverwriteGivingBuff(
		ABILITY_SOURCE_TYPE abilitySrcType,
		BATTLE_EVENT_TIMING timing,
		BattleUnitModel target,
		ref BUFF_UNIQUE_KEYWORD keyword,
		ref int stack,
		ref int turn,
		ref int activeRound,
		BattleUnitModel __instance)
	{
		int key_int = (int)keyword;
		int srcType_int = (int)abilitySrcType;
		
		int actevent = MainClass.timingDict["OverwriteGiveBuf"];
		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[6] = srcType_int;
				modsa.valueList[7] = stack;
				modsa.valueList[8] = turn;
				modsa.valueList[9] = key_int;
				modsa.modsa_victimModel = target;
				modsa.modsa_passiveModel = passiveModel;
				modsa.Enact(__instance, null, null, null, actevent, timing);
				if (modsa.valueList[9] != key_int) {
					key_int = modsa.valueList[9];
					keyword = (BUFF_UNIQUE_KEYWORD)key_int;
				}
				stack = modsa.valueList[7];
				turn = modsa.valueList[8];
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				modsa.valueList[6] = srcType_int;
				modsa.valueList[7] = stack;
				modsa.valueList[8] = turn;
				modsa.valueList[9] = key_int;
				modsa.gainbuff_source = abilitySrcType;
				modsa.modsa_killerModel = target;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.Enact(__instance, null, null, null, actevent, timing);
				if (modsa.valueList[9] != key_int) {
					key_int = modsa.valueList[9];
					keyword = (BUFF_UNIQUE_KEYWORD)key_int;
				}
				stack = modsa.valueList[7];
				turn = modsa.valueList[8];
			}
		}
	}*/
	
	
	public static BUFF_UNIQUE_KEYWORD ongainbuf_keyword = BUFF_UNIQUE_KEYWORD.None;
	
	[HarmonyPatch(typeof(BattleUnitModel),nameof(BattleUnitModel.RightAfterGetAnyBuff))]
	[HarmonyPostfix]
	private static void Postfix_BattleUnitModel_RightAfterGetAnyBuff( BUFF_UNIQUE_KEYWORD keyword, int stack, int turn, int activeRound, ABILITY_SOURCE_TYPE srcType, BATTLE_EVENT_TIMING timing, BattleUnitModel giverOrNull, BattleActionModel actionOrNull, int overStack, int overTurn, BattleUnitModel __instance)
	{
		ongainbuf_keyword = keyword;
		int actevent = MainClass.timingDict["OnGainBuff"];
		foreach (PassiveModel passiveModel in __instance._passiveDetail._passivelist.CopyList()) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel(passiveModel)) {
				if (modsa.activationTiming != actevent) continue;
				BUFF_UNIQUE_KEYWORD trigger = modsa.keywordTrigger;
				if (trigger != BUFF_UNIQUE_KEYWORD.None && trigger != keyword) continue;
				modsa.modsa_passiveModel = passiveModel;
				modsa.gainbuff_stack = stack;
				modsa.gainbuff_turn = turn;
				modsa.gainbuff_activeRound = activeRound;
				modsa.gainbuff_source = srcType;
				modsa.Enact(__instance, null, actionOrNull, null, actevent, timing);
			}
		}

		foreach (EgoPassiveModel egoPassiveModel in __instance._passiveDetail._egoPassiveList.CopyList()) {
			foreach (ModularSA modsa in SkillScriptInitPatch.GetAllModpaFromPasmodel(egoPassiveModel, false)) {
				if (modsa.activationTiming != actevent) continue;
				BUFF_UNIQUE_KEYWORD trigger = modsa.keywordTrigger;
				if (trigger != BUFF_UNIQUE_KEYWORD.None && trigger != keyword) continue;
				modsa.modsa_passiveModel = egoPassiveModel;
				modsa.gainbuff_stack = stack;
				modsa.gainbuff_turn = turn;
				modsa.gainbuff_activeRound = activeRound;
				modsa.gainbuff_source = srcType;
				modsa.Enact(__instance, null, actionOrNull, null, actevent, timing);
			}
		}
		
		foreach (BuffModel buffModel in __instance._buffDetail.GetActivatedBuffModelAll()) {
			foreach (ModularSA modba in SkillScriptInitPatch.GetAllModbaFromBuffModel(buffModel)) {
				if (modba.activationTiming != actevent) continue;
				BUFF_UNIQUE_KEYWORD trigger = modba.keywordTrigger;
				if (trigger != BUFF_UNIQUE_KEYWORD.None && trigger != keyword) continue;
				modba.modsa_buffModel = buffModel;
				modba.gainbuff_stack = stack;
				modba.gainbuff_turn = turn;
				modba.gainbuff_activeRound = activeRound;
				modba.gainbuff_source = srcType;
				modba.Enact(__instance, null, actionOrNull, null, actevent, timing);
			}
		}
	}
	
}