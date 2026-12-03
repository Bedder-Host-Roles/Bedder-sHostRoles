using BHR.Modules;
using static BHR.Options;
using static BHR.Translator;
using static BHR.Utils;

namespace BHR.Roles.AddOns.Common;

public class Rebirth : IAddon
{
    public CustomRoles Role => CustomRoles.Rebirth;
    private const int Id = 29500;
    public AddonTypes Type => AddonTypes.Helpful;
    public static OptionItem RebirthUses {get; private set;}
    public static OptionItem OnlyVoted {get; private set;}

    public static Dictionary<byte, int> Rebirths {get; private set;} = [];
    public static Dictionary<byte, List<byte>> VotedCount {get; private set;} = [];
    public void SetupCustomOption()
    {
        SetupAdtRoleOptions(Id, CustomRoles.Rebirth, canSetNum: true, teamSpawnOptions: true);
        RebirthUses = IntegerOptionItem.Create(Id + 11, "RebirthUses", new(1, 14, 1), 1, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Rebirth])
           .SetValueFormat(OptionFormat.Times);
        OnlyVoted = BooleanOptionItem.Create(Id + 12, "RebirthCountVotes", false, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Rebirth]);
    }
    public void Init()
    {
        Rebirths.Clear();
        VotedCount.Clear();
    }
    public void Add(byte playerId, bool gameIsLoading = true)
    {
        Rebirths[playerId] = RebirthUses.GetInt();
        VotedCount[playerId] = [];
    }
    public void Remove(byte playerId)
    {
        Rebirths.Remove(playerId);
    }
    public static void CountVotes(byte playerid, byte voter)
    {
        if (!VotedCount.ContainsKey(playerid)) return;

        VotedCount[playerid].Add(voter);

    }
    public static void OnReportDeadBody()
    {
        foreach (var KvP in VotedCount)
        {
            KvP.Value.Clear();
        }
    }

    public static bool IsViableSwapTarget(PlayerControl x)
    {
        return !x.IsHost()
            && AntiBlackout.ExilePlayerId != x.PlayerId
            && !x.Is(CustomRoles.Rebirth)
            && !x.IsAnySubRole(x => x.IsConverted())
            && !x.Is(CustomRoles.Admired)
            && !x.Is(CustomRoles.Knighted)
            && !x.Is(CustomRoles.Cultist)
            && !x.Is(CustomRoles.Infectious)
            && !x.Is(CustomRoles.Virus)
            && !x.Is(CustomRoles.Jackal)
            && !x.Is(CustomRoles.ChiefOfPolice)
            && !x.Is(CustomRoles.Sidekick)
            && !x.Is(CustomRoles.Admirer)
            && !x.GetCustomRole().IsCoven()
            && !x.GetCustomRole().IsImpostor()
            && !x.Is(CustomRoles.Lovers)
            && !x.Is(CustomRoles.Romantic)
            && !x.Is(CustomRoles.Doppelganger)
            && !x.Is(CustomRoles.Solsticer)
            && !x.Is(CustomRoles.NiceMini);
    }

    public static bool SwapSkins(PlayerControl pc, out NetworkedPlayerInfo NewExiledPlayer)
    {
        NewExiledPlayer = default;
        if (!pc.Is(CustomRoles.Rebirth)) return false;
        List<PlayerControl> list = [.. Main.AllAlivePlayerControls];
        if (OnlyVoted.GetBool())
        {
            list = [.. VotedCount[pc.PlayerId].Select(x => GetPlayerById(x))];
        }

        var ViablePlayer = list.Where(x => x != null && x.PlayerId != pc.PlayerId).Shuffle()
            .FirstOrDefault(IsViableSwapTarget);

        if (ViablePlayer == null)
        {
            var tytyl = ColorString(GetRoleColor(CustomRoles.Rebirth), GetString("Rebirth").ToUpper());
            SendMessage(GetString("RebirthFailed"), pc.PlayerId, title: tytyl);
            return false;
        }
        Rebirths[pc.PlayerId]--;
        pc.SetNewOutfit(Main.PlayerStates[ViablePlayer.PlayerId].NormalOutfit, true, true, ViablePlayer.Data.PlayerLevel);
        Main.OvverideOutfit[pc.PlayerId] = (Main.PlayerStates[ViablePlayer.PlayerId].NormalOutfit, Main.PlayerStates[ViablePlayer.PlayerId].NormalOutfit.PlayerName);

        ViablePlayer.SetNewOutfit(Main.PlayerStates[pc.PlayerId].NormalOutfit, true, true, pc.Data.PlayerLevel);
        Main.OvverideOutfit[ViablePlayer.PlayerId] = (Main.PlayerStates[pc.PlayerId].NormalOutfit, Main.PlayerStates[pc.PlayerId].NormalOutfit.PlayerName);

        Main.PlayerStates[pc.PlayerId].StolenId = ViablePlayer.PlayerId;

        // Rebirth swaps both players' visible identities. Sync the updated names
        // immediately so clients see the original Rebirth user and the player
        // whose identity they have taken.
        RPC.SyncAllPlayerNames();
        Utils.NotifyRoles(SpecifyTarget: pc, NoCache: true);

        NewExiledPlayer = ViablePlayer.Data;
        if (Rebirths[pc.PlayerId] <= 0)
        {
            Main.PlayerStates[pc.PlayerId].RemoveSubRole(CustomRoles.Rebirth);
        }
        return true;

    }
}
