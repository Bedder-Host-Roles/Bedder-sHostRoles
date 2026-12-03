namespace BHR.Roles.AddOns.Common;

public class Susceptible : IAddon
{
    public CustomRoles Role => CustomRoles.Susceptible;
    private const int Id = 27100;
    public AddonTypes Type => AddonTypes.Mixed;
    private static OptionItem EnabledDeathReasons {get; set;}

    public static PlayerState.DeathReason RandomReason {get; set;}

    public void SetupCustomOption()
    {
        Options.SetupAdtRoleOptions(Id, CustomRoles.Susceptible, canSetNum: true, tab: TabGroup.Addons, teamSpawnOptions: true);
        EnabledDeathReasons = BooleanOptionItem.Create(Id + 11, "OnlyEnabledDeathReasons", true, TabGroup.Addons, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Susceptible]);
    }
    public void Init()
    { }
    public void Add(byte playerId, bool gameIsLoading = true)
    { }
    public void Remove(byte playerId)
    { }
    private static void ChangeRandomDeath()
    {
        PlayerState.DeathReason[] deathReasons = EnumHelper.GetAllValues<PlayerState.DeathReason>();
        var random = IRandom.Instance;
        int randomIndex = random.Next(deathReasons.Length);
        RandomReason = deathReasons[randomIndex];
    }

    public static void CallEnabledAndChange(PlayerControl victim)
    {
        ChangeRandomDeath();
        if (EnabledDeathReasons.GetBool())
        {
            Logger.Info($"{victim.GetNameWithRole().RemoveHtmlTags()} had the death reason {RandomReason}", "Susceptible");
            Main.PlayerStates[victim.PlayerId].deathReason = RandomReason.DeathReasonIsEnable() ? RandomReason : Main.PlayerStates[victim.PlayerId].deathReason;
        }
        else
        {
            Main.PlayerStates[victim.PlayerId].deathReason = RandomReason.DeathReasonIsEnable(true) ? RandomReason : Main.PlayerStates[victim.PlayerId].deathReason;
        }
    }
}
