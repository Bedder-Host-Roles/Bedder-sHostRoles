using BHR.Roles.AddOns.Common;
using static BHR.Options;

namespace BHR.Roles.AddOns.Impostor;

public class Stealer : IAddon
{
    public CustomRoles Role => CustomRoles.Stealer;
    private const int Id = 23200;
    public AddonTypes Type => AddonTypes.Impostor;

    private static OptionItem TicketsPerKill {get; set;}
    private static OptionItem HideAdditionalVotes {get; set;}

    public void SetupCustomOption()
    {
        SetupAdtRoleOptions(Id, CustomRoles.Stealer, canSetNum: true, tab: TabGroup.Addons);
        TicketsPerKill = FloatOptionItem.Create(Id + 3, "TicketsPerKill", new(0.1f, 10f, 0.1f), 0.5f, TabGroup.Addons, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Stealer]);
        HideAdditionalVotes = BooleanOptionItem.Create(Id + 4, "HideAdditionalVotes", false, TabGroup.Addons, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Stealer]);
    }
    public void Init()
    { }
    public void Add(byte playerId, bool gameIsLoading = true)
    { }
    public void Remove(byte playerId)
    { }
    public static int AddRealVotesNum(PlayerVoteArea ps)
    {
        return (int)(Main.PlayerStates.Count(x => x.Value.GetRealKiller() == ps.PlayerId) * TicketsPerKill.GetFloat());
    }
    public static void AddVisualVotes(PlayerVoteArea votedPlayer, ref List<MeetingHud.VoterState> statesList)
    {
        if (HideAdditionalVotes.GetBool()) return;

        var additionalVotes = (int)(Main.PlayerStates.Count(x => x.Value.GetRealKiller() == votedPlayer.PlayerId) * TicketsPerKill.GetFloat());

        for (var i = 0; i < additionalVotes; i++)
        {
            statesList.Add(new MeetingHud.VoterState()
            {
                VoterId = votedPlayer.PlayerId,
                VotedForId = votedPlayer.VotedForId
            });
        }
    }
    public static void OnMurderPlayer(PlayerControl killer, PlayerControl target)
    {
        _ = new LateTask(() =>
        {
            killer.Notify(string.Format(Translator.GetString("StealerGetTicket"),
                (Main.PlayerStates.Count(x => x.Value.GetRealKiller() == killer.PlayerId) * TicketsPerKill.GetFloat() + 1f)
                .ToString("0.0#####")));
        }, target.Is(CustomRoles.Burst) ? Burst.BurstKillDelay.GetFloat() : 0f, "BurstKillCheck");
    }
}
