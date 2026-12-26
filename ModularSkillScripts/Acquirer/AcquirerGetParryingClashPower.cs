using ModularSkillScripts;

namespace ModularSkillScripts.Acquirer
{
    public class AcquirerGetParryingClashPower : IModularAcquirer
    {
        public int ExecuteAcquirer(ModularSA modular, string section, string circledSection, string[] circles)
        {
            if (modular.modsa_battleLogParrying == null) return -1;
            return circles[0] == "Self" ? modular.modsa_battleLogParrying.GetAllCoinTotalResult(modular.modsa_unitModel._instanceID) : modular.modsa_battleLogParrying.GetAllCoinTotalResult(modular.modsa_oppoAction._model._instanceID);
        }
    }
}
