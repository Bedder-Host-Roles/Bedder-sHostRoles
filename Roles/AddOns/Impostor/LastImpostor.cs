using BHR.Roles.Core;

namespace BHR.Roles.AddOns.Impostor;

public class LastImpostor : IAddon
{
    public CustomRoles Role => CustomRoles.LastImpostor;
    private const int Id = 22800;
    public AddonTypes Type => AddonTypes.Impostor;
    public static byte CurrentId {get; set;} = byte.MaxValue;

    private static OptionItem CooldownReduction {get; set;}

    public void SetupCustomOption()
    {
        Options.SetupSingleRoleOptions(Id, TabGroup.Addons, CustomRoles.LastImpostor, 1);
        CooldownReduction = FloatOptionItem.Create(Id + 15, "OverclockedReduction", new(5f, 95f, 5f), 50f, TabGroup.Addons, false)
            .SetParent(Options.CustomRoleSpawnChances[CustomRoles.LastImpostor])
            .SetValueFormat(OptionFormat.Percent);
    }
    public void Init() => CurrentId = byte.MaxValue;
    public void Add(byte playerId, bool gameIsLoading = true)
    { }
    public static void AddMidGame(byte id) => CurrentId = id;
    public void Remove(byte playerId)
    { }
    public static void SetKillCooldown()
    {
        if (CurrentId == byte.MaxValue) return;
        if (!Main.AllPlayerKillCooldown.TryGetValue(CurrentId, out var currentCD)) return;
        var removeCooldown = currentCD * (CooldownReduction.GetFloat() / 100);
        Main.AllPlayerKillCooldown[CurrentId] -= removeCooldown;
    }
    private static bool CanBeLastImpostor(PlayerControl pc)
        => pc.IsAlive() && !pc.Is(CustomRoles.LastImpostor) && (pc.Is(Custom_Team.Impostor) || pc.GetCustomRole().IsMadmate()) && !Main.PlayerStates[pc.PlayerId].IsNecromancer && !pc.Is(CustomRoles.Narc);

    public static void SetSubRole()
    {
        if (CurrentId != byte.MaxValue || !AmongUsClient.Instance.AmHost) return;
        if (Options.CurrentGameMode != CustomGameMode.Standard || !CustomRoles.LastImpostor.IsEnable() || Main.AliveImpostorCount != 1) return;

        foreach (var pc in Main.EnumerateAlivePlayerControls().Where(CanBeLastImpostor))
        {
            pc.RpcSetCustomRole(CustomRoles.LastImpostor);
            AddMidGame(pc.PlayerId);
            SetKillCooldown();
            pc.SyncSettings();
            Utils.NotifyRoles(SpecifySeer: pc, ForceLoop: false);

            // reset Crewpostor's tasks upon getting Last Impostor
            if (pc.Is(CustomRoles.Crewpostor)) pc.GetRoleClass().AfterMeetingTasks();
        }
    }
}
