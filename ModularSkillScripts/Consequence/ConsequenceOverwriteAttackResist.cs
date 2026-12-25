using System;

namespace ModularSkillScripts.Consequence;

public class ConsequenceOverwriteAtkResist : IModularConsequence
{
    public void ExecuteConsequence(ModularSA modular, string section, string circledSection, string[] circles)
    {
        var modelList = modular.GetTargetModelList(circles[0]);
        if (modelList.Count < 1) return;

        int rest = modular.GetNumFromParamString(circles[2]);
        bool Meth = modular.GetBoolFromParamString(circles[3]);
        bool defaultLimit = false;
        if (circles.Length > 4) defaultLimit = true;

        ATK_BEHAVIOUR atkType;
        Enum.TryParse(circles[1], true, out atkType);
        float resist = rest / 100f;

        // MainClass.Logg.LogInfo("atkType: " + atkType + " ; resVal: " + resist);

        foreach (BattleUnitModel targetModel in modelList)
        {
            var currentRes = targetModel._resistDetail._atkResist;
            foreach (var res in currentRes)
            {
                if (res.Type == atkType)
                {
                    if (Meth)
                    res.value += resist;
                    else res.value = resist;

                    if (defaultLimit)
                    {
                        if (res.value < 0f) res.value = 0f;
                        if (res.value > 2f) res.value = 2f;
                    }
                    break;
                }
            }
        }
    }
}