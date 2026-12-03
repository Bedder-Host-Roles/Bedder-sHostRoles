using static BHR.Options;

namespace BHR.Roles.AddOns.Common;

public class Cyber : IAddon
{
    public CustomRoles Role => CustomRoles.Cyber;
    private const int Id = 19100;
    public AddonTypes Type => AddonTypes.Helpful;

    public static readonly HashSet<byte> CyberDead = [];

    public static OptionItem ImpKnowCyberDead {get; private set;}
    public static OptionItem CrewKnowCyberDead {get; private set;}
    public static OptionItem NeutralKnowCyberDead {get; private set;}
    public static OptionItem CovenKnowCyberDead {get; private set;}
    public static OptionItem CyberKnown {get; private set;}

    public void SetupCustomOption()
    {
        SetupAdtRoleOptions(Id, CustomRoles.Cyber, canSetNum: true, teamSpawnOptions: true);
        ImpKnowCyberDead = BooleanOptionItem.Create(Id + 13, "ImpKnowCyberDead", true, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Cyber]);
        CrewKnowCyberDead = BooleanOptionItem.Create(Id + 14, "CrewKnowCyberDead", true, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Cyber]);
        NeutralKnowCyberDead = BooleanOptionItem.Create(Id + 15, "NeutralKnowCyberDead", true, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Cyber]);
        CovenKnowCyberDead = BooleanOptionItem.Create(Id + 17, "CovenKnowCyberDead", true, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Cyber]);
        CyberKnown = BooleanOptionItem.Create(Id + 16, "CyberKnown", true, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Cyber]);
    }

    public void Init()
    {
        CyberDead.Clear();
    }
    public void Add(byte playerId, bool gameIsLoading = true)
    { }
    public void Remove(byte playerId)
    { }

    public static void Clear()
    {
        CyberDead.Clear();
    }

    private static bool KnowsCyberDead(PlayerControl pc)
    {
        if (pc.GetCustomRole().IsImpostor() && ImpKnowCyberDead.GetBool()) return true;
        if (pc.GetCustomRole().IsCrewmate() && CrewKnowCyberDead.GetBool()) return true;
        if (pc.GetCustomRole().IsNeutral() && NeutralKnowCyberDead.GetBool()) return true;
        if (pc.GetCustomRole().IsCoven() && CovenKnowCyberDead.GetBool()) return true;
        return false;
    }

    public static void AfterCyberDeadTask(PlayerControl target, bool inMeeting)
    {
        if (target.IsDisconnected()) return;

        foreach (var pc in Main.EnumeratePlayerControls())
        {
            if (!KnowsCyberDead(pc)) continue;

            if (inMeeting)
            {
                Utils.SendMessage(string.Format(Translator.GetString("CyberDead"), target.GetRealName()), pc.PlayerId, Utils.ColorString(Utils.GetRoleColor(CustomRoles.Cyber), Translator.GetString("Cyber").ToUpper()));
            }
            else
            {
                pc.KillFlash();
                pc.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Cyber), Translator.GetString("OnCyberDead")));
            }
        }

        if (!inMeeting && !CyberDead.Contains(target.PlayerId))
            CyberDead.Add(target.PlayerId);
    }
}
