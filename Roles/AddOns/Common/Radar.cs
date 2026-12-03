using static BHR.Options;

namespace BHR.Roles.AddOns.Common;

public class Radar : IAddon
{
    public CustomRoles Role => CustomRoles.Radar;
    private const int Id = 28200;
    public AddonTypes Type => AddonTypes.Helpful;

    private static readonly Dictionary<byte, byte> ClosestPlayer = [];

    public void SetupCustomOption()
    {
        SetupAdtRoleOptions(Id, CustomRoles.Radar, canSetNum: true, tab: TabGroup.Addons, teamSpawnOptions: true);
    }
    public void Init()
    {
        ClosestPlayer.Clear();
    }
    public void Add(byte playerId, bool gameIsLoading = true)
    { }
    public void Remove(byte playerId)
    { }
    public void OnFixedUpdateLowLoad(PlayerControl pc)
    {
        if (!pc.Is(CustomRoles.Radar) || pc.inVent || !pc.IsAlive() || !GameStates.IsInTask) return;
        if (Main.AllAlivePlayerControls.Count <= 1) return;

        PlayerControl closest = Main.EnumerateAlivePlayerControls().Where(x => x.PlayerId != pc.PlayerId).MinBy(x => Utils.GetDistance(pc.GetCustomPosition(), x.GetCustomPosition()));
        if (ClosestPlayer.TryGetValue(pc.PlayerId, out var targetId))
        {
            if (targetId != closest.PlayerId)
            {
                ClosestPlayer[pc.PlayerId] = closest.PlayerId;
                TargetArrow.Remove(pc.PlayerId, targetId);
                TargetArrow.Add(pc.PlayerId, closest.PlayerId);
            }
        }
        else
        {
            ClosestPlayer[pc.PlayerId] = closest.PlayerId;
            TargetArrow.Add(pc.PlayerId, closest.PlayerId);
        }
    }
    public static string GetPlayerArrow(PlayerControl seer, PlayerControl target, bool isForMeeting = false)
    {
        if (isForMeeting || !seer.Is(CustomRoles.Radar) || seer.PlayerId != target.PlayerId) return string.Empty;
        return Utils.ColorString(Utils.GetRoleColor(CustomRoles.Radar), TargetArrow.GetArrows(seer));
    }
}

