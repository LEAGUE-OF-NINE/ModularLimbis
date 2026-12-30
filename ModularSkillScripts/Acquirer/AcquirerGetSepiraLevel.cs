using ModularSkillScripts;

namespace ModularSkillScripts.Acquirer;

public class AcquirerGetSepiraLevel : IModularAcquirer
{
    public int ExecuteAcquirer(ModularSA modular, string section, string circledSection, string[] circles)
    {
        return (int) modular.duranteKeyword_Triggered;
    }

    // NONE,
	// HOKMA,
	// BINAH,
	// CHESED,
	// GEBURA,
	// TIPHERETH,
	// NETZACH,
	// HOD,
	// YESOD,
	// MALKUTH,
	// MALKUTH_IMPERFECT
}