using Il2CppSystem.Collections.Generic;
using Lua;

namespace ModularSkillScripts.LuaIntegration;

public static class LuaExtensions
{
	public static LuaTable MakeTable(this List<string> list) {
		int count = list.Count;
		LuaTable table = new(count, 0);
		for (int i = 0; i < count; i++) {
			table[i + 1] = list[i];
		}
		return table;
	}
  
	public static void UnpackTable(this List<string> list, LuaTable table) {
		int count = table.ArrayLength;
		list.Capacity += table.ArrayLength;
		for (int i = 0; i < count; i++) {
			list.Add(table[i + 1].Read<string>());
		}
	}
	
	public static LuaTable MakeTable(this List<SinActionModel> list) {
		int count = list.Count;
		LuaTable table = new(count, 0);
		for (int i = 0; i < count; i++) {
			table[i + 1] = new LuaSinActionModel(list[i]);
		}
		return table;
	}
  
	public static void UnpackTable(this List<SinActionModel> list, LuaTable table) {
		int count = table.ArrayLength;
		list.Capacity += table.ArrayLength;
		for (int i = 0; i < count; i++) {
			list.Add(table[i + 1].Read<LuaSinActionModel>().ref_sinAction);
		}
	}
	
	
	public static LuaTable MakeTable(this List<UnitAttribute> list) {
		int count = list.Count;
		LuaTable table = new(count, 0);
		for (int i = 0; i < count; i++) {
			table[i + 1] = new LuaUnitAttribute(list[i]);
		}
		return table;
	}
  
	public static void UnpackTable(this List<UnitAttribute> list, LuaTable table) {
		int count = table.ArrayLength;
		list.Capacity += table.ArrayLength;
		for (int i = 0; i < count; i++) {
			list.Add(table[i + 1].Read<LuaUnitAttribute>().ref_obj);
		}
	}
}