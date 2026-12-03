
namespace BHR.Roles.AddOns.Crewmate;

public class Hurried : IAddon
{
    public CustomRoles Role => CustomRoles.Hurried;
    private const int Id = 21300;
    public AddonTypes Type => AddonTypes.Harmful;

    public static OptionItem CanBeOnMadMate {get; private set;}
    public static OptionItem CanBeOnTaskBasedCrew {get; private set;}
    public static OptionItem CanBeConverted {get; private set;}

    public void SetupCustomOption()
    {
        Options.SetupAdtRoleOptions(Id, CustomRoles.Hurried, canSetNum: true);
        CanBeOnMadMate = BooleanOptionItem.Create(Id + 11, "MadmateCanBeHurried", true, TabGroup.Addons, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Hurried]);
        CanBeOnTaskBasedCrew = BooleanOptionItem.Create(Id + 12, "TaskBasedCrewCanBeHurried", true, TabGroup.Addons, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Hurried]);
        CanBeConverted = BooleanOptionItem.Create(Id + 13, "HurriedCanBeConverted", true, TabGroup.Addons, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Hurried]);
    }
    public void Init()
    { }
    public void Add(byte playerId, bool gameIsLoading = true)
    { }
    public void Remove(byte playerId)
    { }

    private static bool IgnoresWinRestriction(PlayerControl pc) => 
        !pc.Is(CustomRoles.Hurried) || 
        (!pc.GetCustomRole().IsCrewmate() && !pc.Is(CustomRoles.Madmate)) || 
        pc.GetCustomRole().IsTasklessCrewmate() ||
        (pc.Is(CustomRoles.Madmate) && !CanBeOnMadMate.GetBool()) ||
        (pc.GetCustomRole().IsTaskBasedCrewmate() && !CanBeOnTaskBasedCrew.GetBool());
    
    public static bool CheckWinState(PlayerControl pc)
    {
        if (pc == null) return false;
        
        if (IgnoresWinRestriction(pc)) return true;

        var taskState = pc.GetPlayerTaskState();
        if (!taskState.hasTasks || taskState.IsTaskFinished) return true;

        foreach (var role in pc.GetCustomSubRoles())
        {
            if (!role.IsConverted()) continue;
            if (!CanBeConverted.GetBool()) return true;
        }
        return false;
    }
}
