using ModularSkillScripts;
using Lethe.Patches;
using System;
using BattleUI;
using BattleUI.Operation;

namespace ModularSkillScripts.Acquirer;

public class AcquirerHasSkillEffect : IModularAcquirer
{
    public int ExecuteAcquirer(ModularSA modular, string section, string circledSection, string[] circles)
    {
        BattleUnitModel target = modular.GetTargetModel(circles[0]);
        if (target == null) return -1;

        int slotIdx = modular.GetNumFromParamString(circles[1]);
        string topOrBottom = circles[2];
        OPERATION_SKILL_EFFECT_TYPE effectType;
        Enum.TryParse(circles[3], true, out effectType);

        NewOperationSinActionSlot nosas = (slotIdx == -1) ? SingletonBehavior<BattleUIRoot>.Instance.NewOperationController.GetSinActionSlot(target.GetSinActionList()[modular.lastSinSlotIndex]) : SingletonBehavior<BattleUIRoot>.Instance.NewOperationController.GetSinActionSlot(target.GetSinActionList()[slotIdx]);

        switch (topOrBottom)
        {
            case "Top":
                return nosas._secondSinSlot._effectManager.ContainEffect(effectType) ? 1 : 0;
            case "Bottom":
                return nosas._firstSinSlot._effectManager.ContainEffect(effectType) ? 1 : 0;
            default:
                return -1;
        }
    }
}
