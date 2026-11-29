using ModularSkillScripts;
using ModularSkillScripts.LuaFunction;
using Lua;
using System.Threading.Tasks;
using System.Threading;

namespace ModularSkillScripts.LuaFunction;

public class LuaFunctionGetHighestResonance : IModularLuaFunction
{
	public ValueTask<int> ExecuteLuaFunction(ModularSA modular, LuaFunctionExecutionContext context, System.Span<LuaValue> buffer, CancellationToken ct)
	{
		SinManager inst = Singleton<SinManager>.Instance;
		if (inst == null) return ValueTask.FromResult(0);

		int max = inst.GetMaxAttributeResonanceOfAll(UNIT_FACTION.PLAYER, out Il2CppSystem.Collections.Generic.List<ATTRIBUTE_TYPE> attributes);

		var table = new LuaTable();
		if (attributes != null)
		{
			for (int i = 0; i < attributes.Count; i++)
			{
				table[attributes[i].ToString()] = (double)max;
			}
		}

		buffer[0] = table;
		return ValueTask.FromResult(1);
	}
}

