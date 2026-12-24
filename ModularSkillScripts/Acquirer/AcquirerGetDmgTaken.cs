namespace ModularSkillScripts.Acquirer;

public class AcquirerGetDmgTaken : IModularAcquirer
{
	public int ExecuteAcquirer(ModularSA modular, string section, string circledSection, string[] circles)
	{
		BattleUnitModel targetModel = modular.GetTargetModel(circles[0]);
            var turntime = circles[1];
            if (targetModel == null) return -1;

            return turntime switch
            {
                "prev" => targetModel.GetHitAttackDamagePrevRound(),
                "total" => targetModel._state._totalTakeDamageInThisBattle,
				_ => targetModel.GetHitAttackDamageThisRound()
            };
	}
}