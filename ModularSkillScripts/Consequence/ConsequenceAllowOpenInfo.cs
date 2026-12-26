using ModularSkillScripts;
using Lethe.Patches;
using System;
using ModularSkillScripts.Patches;

namespace ModularSkillScripts.Consequence;

public class ConsequenceAllowOpenInfo : IModularConsequence
{
    public void ExecuteConsequence(ModularSA modular, string section, string circledSection, string[] circles)
    {
        bool allow = modular.GetBoolFromParamString(circles[0]);
        SkillScriptInitPatch._TIMING_OpenInfo_RunOriginMethod = allow;
    }
}