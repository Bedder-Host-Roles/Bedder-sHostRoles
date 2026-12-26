using Hazel;
using BHR.Modules.Rpc;
using BHR.Roles.Neutral;
using static BHR.Options;

namespace BHR.Roles.AddOns.Common;

public class Lovers : IAddon
{
    public CustomRoles Role => CustomRoles.Lovers;
    private const int Id = 23600;
    public AddonTypes Type => AddonTypes.Misc;
    private static readonly List<(byte, byte)> loverPairs = [];
    private static readonly Dictionary<(byte, byte), bool> hasHeartbreak = [];
    public static byte LoverlessId { get; set; } = byte.MaxValue;
    public static bool IsEnable => loverPairs.Any();

    public static OptionItem LoverKnowRoles { get; private set; }
    public static OptionItem LoverSuicide { get; private set; }
    public void SetupCustomOption()
    {
        var spawnOption = StringOptionItem.Create(Id, "Lovers", EnumHelper.GetAllNames<RatesZeroOne>(), 0, TabGroup.Addons, false).SetColor(Utils.GetRoleColor(CustomRoles.Lovers))
            .SetHeader(true)
            .SetGameMode(CustomGameMode.Standard) as StringOptionItem;

        var countOption = IntegerOptionItem.Create(Id + 1, "NumberOfLovers", new(2, 16, 2), 2, TabGroup.Addons, false)
            .SetParent(spawnOption)
            .SetValueFormat(OptionFormat.Players)
            .SetGameMode(CustomGameMode.Standard);

        var spawnRateOption = IntegerOptionItem.Create(Id + 2, "LoverSpawnChances", new(0, 100, 5), 65, TabGroup.Addons, false)
            .SetParent(spawnOption)
            .SetValueFormat(OptionFormat.Percent)
            .SetGameMode(CustomGameMode.Standard) as IntegerOptionItem;

        LoverKnowRoles = BooleanOptionItem.Create(Id + 4, "LoverKnowRoles", true, TabGroup.Addons, false)
            .SetParent(spawnOption)
            .SetGameMode(CustomGameMode.Standard);

        LoverSuicide = BooleanOptionItem.Create(Id + 3, "LoverSuicide", true, TabGroup.Addons, false)
            .SetParent(spawnOption)
            .SetGameMode(CustomGameMode.Standard);

        var impOption = BooleanOptionItem.Create(Id + 5, "ImpCanBeInLove", true, TabGroup.Addons, false)
            .SetParent(spawnOption)
            .SetGameMode(CustomGameMode.Standard)
            .AddReplacement(("{role}", CustomRoles.Lovers.ToColoredString()));

        var neutralOption = BooleanOptionItem.Create(Id + 7, "NeutralCanBeInLove", true, TabGroup.Addons, false)
            .SetParent(spawnOption)
            .SetGameMode(CustomGameMode.Standard)
            .AddReplacement(("{role}", CustomRoles.Lovers.ToColoredString()));

        var crewOption = BooleanOptionItem.Create(Id + 6, "CrewCanBeInLove", true, TabGroup.Addons, false)
            .SetParent(spawnOption)
            .SetGameMode(CustomGameMode.Standard)
            .AddReplacement(("{role}", CustomRoles.Lovers.ToColoredString()));

        var covenOption = BooleanOptionItem.Create(Id + 8, "CovenCanBeInLove", true, TabGroup.Addons, false)
            .SetParent(spawnOption)
            .SetGameMode(CustomGameMode.Standard)
            .AddReplacement(("{role}", CustomRoles.Lovers.ToColoredString()));

        AddonCanBeSettings.Add(CustomRoles.Lovers, (impOption, neutralOption, crewOption, covenOption));


        CustomAdtRoleSpawnRate.Add(CustomRoles.Lovers, spawnRateOption);
        CustomRoleSpawnChances.Add(CustomRoles.Lovers, spawnOption);
        CustomRoleCounts.Add(CustomRoles.Lovers, countOption);
    }
    public void Init()
    {
        loverPairs.Clear();
        hasHeartbreak.Clear();
        LoverlessId = byte.MaxValue;
    }
    public void Add(byte playerId, bool gameIsLoading = true)
    {
        // A player may only belong to one Lover pair, and can never be
        // paired with themselves. This also protects against duplicate
        // SetSubRole calls during role/add-on synchronisation.
        if (loverPairs.Any(pair => pair.Item1 == playerId || pair.Item2 == playerId))
        {
            Logger.Warn($"Ignoring duplicate Lovers assignment for player {playerId}.", "Lovers.Add");
            return;
        }

        if (LoverlessId == playerId)
        {
            Logger.Warn($"Ignoring duplicate unpaired Lovers assignment for player {playerId}.", "Lovers.Add");
            return;
        }

        if (LoverlessId == byte.MaxValue)
        {
            LoverlessId = playerId;
            SendRPC();
            return;
        }

        var pair = (LoverlessId, playerId);
        loverPairs.Add(pair);
        hasHeartbreak[pair] = false;

        LoverlessId = byte.MaxValue;

        SendRPC();
    }
    public void Remove(byte playerId)
    {
        if (LoverlessId == playerId)
        {
            LoverlessId = byte.MaxValue;
            return;
        }

        var loverId = GetLoverId(playerId);
        var pair = GetPair(playerId, loverId);

        var hadHeartbreak = hasHeartbreak[pair];

        loverPairs.Remove(pair);
        hasHeartbreak.Remove(pair);

        if (LoverlessId == byte.MaxValue)
        {
            LoverlessId = loverId;
            SendRPC();
            return;
        }

        // Two broken people will find each other, because lovers crave companionship
        loverPairs.Add((LoverlessId, playerId));
        hasHeartbreak.Add((LoverlessId, playerId), hadHeartbreak);

        LoverlessId = byte.MaxValue;

        SendRPC();
    }
    public static byte GetLoverId(PlayerControl player) => GetLoverId(player.PlayerId);
    public static byte GetLoverId(byte playerId)
    {
        foreach (var pair in loverPairs)
        {
            if (LoverlessId == pair.Item1 || LoverlessId == pair.Item2) Logger.Warn("Lover is also loverless?", "Lovers");
            if (pair.Item1 == playerId) return pair.Item2;
            if (pair.Item2 == playerId) return pair.Item1;
        }

        return byte.MaxValue;
    }
    public static (byte PlayerId1, byte PlayerId2) GetPair(byte player, byte target) => loverPairs.FirstOrDefault(x => x.Item1 == player && x.Item2 == target || x.Item2 == player && x.Item1 == target);
    public static bool AreLovers(PlayerControl player, PlayerControl target) => AreLovers(player.PlayerId, target.PlayerId);
    public static bool AreLovers(byte player, byte target) => loverPairs.Any(x => (x.Item1 == player && x.Item2 == target) || (x.Item2 == player && x.Item1 == target));
    public static bool LoverIsAlive(PlayerControl player) => LoverIsAlive(player.PlayerId);
    public static bool LoverIsAlive(byte player)
    {
        var loverId = GetLoverId(player);
        var pair = GetPair(player, loverId);

        if (hasHeartbreak.TryGetValue(pair, out bool heartbreak)) return !heartbreak;

        return false;
    }

    public static void OnCheckForEndVoting(PlayerState.DeathReason deathReason, params byte[] exileIds)
    {
        if (!IsEnable || deathReason == PlayerState.DeathReason.Vote) return;

        List<byte> toKill = [];
        foreach (var pair in loverPairs)
        {
            if (exileIds.Contains(pair.Item1) && !exileIds.Contains(pair.Item2)) toKill.Add(pair.Item2);
            if (exileIds.Contains(pair.Item2) && !exileIds.Contains(pair.Item1)) toKill.Add(pair.Item1);
        }

        foreach (var playerId in toKill.Where(LoverIsAlive))
        {
            LoversSuicide(playerId, true);
        }
    }
    public static void OnFixedUpdate(PlayerControl player, bool lowLoad, long nowTime, int timerLowLoad)
    {
        LoversSuicide();
    }

    private static void LoversPoliticide(PlayerControl p2, byte deathId = 0x7f)
    {
        if (Main.PlayersDiedInMeeting.Contains(deathId))
        {
            p2.Data.IsDead = true;
            p2.RpcExileV2();
            Main.PlayerStates[p2.PlayerId].SetDead();
            if (MeetingHud.Instance?.state is MeetingHud.MeetingStates.Discussion or MeetingHud.MeetingStates.NotVoted or MeetingHud.MeetingStates.Voted)
            {
                MeetingHud.Instance?.CheckForEndVoting();
            }
            MurderPlayerPatch.AfterPlayerDeathTasks(p2, p2, true);
            _ = new LateTask(() => HudManager.Instance?.SetHudActive(false), 0.3f, "SetHudActive in LoversSuicide", shoudLog: false);
        }
        else
        {
            CheckForEndVotingPatch.TryAddAfterMeetingDeathPlayers(PlayerState.DeathReason.FollowingSuicide, p2.PlayerId);
        }
    }
    public static void LoversSuicide(byte deathId = 0x7f, bool isExiled = false)
    {
        if (!LoverSuicide.GetBool()) return;

        foreach (var pair in loverPairs)
        {
            PlayerControl p1 = pair.Item1.GetPlayer(), p2 = pair.Item2.GetPlayer();

            if (p1.IsAlive() && pair.Item1 != deathId && p2.IsAlive() && pair.Item2 != deathId) continue;

            if (Cupid.IsCupidLoverPair(p1, p2)) continue;

            if (hasHeartbreak[pair]) continue;

            hasHeartbreak[pair] = true;

            // Switch order so p1 is the dead one
            var playerPair = (p1, p2);
            if (p1.IsAlive() && pair.Item1 != deathId) playerPair = (p2, p1);
            (p1, p2) = playerPair;

            p2.SetDeathReason(PlayerState.DeathReason.FollowingSuicide);

            if (isExiled)
            {
                LoversPoliticide(p2, deathId);
            }
            else
            {
                p2.RpcMurderPlayer(p2);
            }
        }
    }

    public static string GetMarkOthers(PlayerControl seer, PlayerControl seen)
    {
        string colorCode = Utils.GetRoleColorCode(CustomRoles.Lovers);
        if (AreLovers(seer, seen) || (seer.Is(CustomRoles.Lovers) && seer.PlayerId == seen.PlayerId))
        {
            return $"<color={colorCode}>♥</color>";
        }
        else if ((!seer.IsAlive() || Cupid.IsCupidLover(seer, seen)) && seen.Is(CustomRoles.Lovers))
        {
            byte loverId = GetLoverId(seen);
            return $"<color={colorCode}>♥{loverId}</color>";
        }

        return "";
    }


    public static void SendRPC()
    {
        if (!AmongUsClient.Instance.AmHost) return;

        Logger.Info($"loverless: {LoverlessId.GetPlayerName()}", "Lovers.SendRPC");
        foreach (var pair in loverPairs)
        {
            Logger.Info($"{pair.Item1.GetPlayerName()} loves {pair.Item2.GetPlayerName()}", "Lovers.SendRPC");
        }
        RoleRpcs.SendSetLoverPairs(PlayerControl.LocalPlayer.NetId, loverPairs.Count, loverPairs, LoverlessId);
    }
    public static void ReceiveRPC(MessageReader reader)
    {
        loverPairs.Clear();
        int count = reader.ReadInt32();
        Logger.Info($"Received {count} lover pairs.", "Lovers.ReceiveRPC");

        for (int i = 0; i < count; i++)
        {
            var pair = (reader.ReadByte(), reader.ReadByte());
            loverPairs.Add(pair);
            Logger.Info($"{pair.Item1.GetPlayer().GetRealName()} ♥ {pair.Item2.GetPlayer().GetRealName()}", "Lovers.ReceiveRPC");
        }

        LoverlessId = reader.ReadByte();

        Logger.Info($"{LoverlessId.GetPlayer().GetRealName()} has no lover, how sad.", "Lovers.ReceiveRPC");
    }

    public static void CheckWin()
    {
        var alivePairs = loverPairs.Where(p => !((!p.Item1.GetPlayer().IsAlive() || !p.Item2.GetPlayer().IsAlive()) && LoverSuicide.GetBool()));

        if (!alivePairs.Any()) return;
        // if not (some lovers dead and lovers suicide)
        if (CustomWinnerHolder.WinnerTeam is CustomWinner.Crewmate or CustomWinner.Impostor or CustomWinner.Jackal or CustomWinner.Pelican or CustomWinner.Coven)
        {
            CustomWinnerHolder.ResetAndSetWinner(CustomWinner.Lovers);
            foreach (var pair in alivePairs)
            {
                CustomWinnerHolder.WinnerIds.Add(pair.Item1);
                CustomWinnerHolder.WinnerIds.Add(pair.Item2);
                Logger.Info($"{pair.Item1.GetPlayer()?.GetRealName()} & {pair.Item2.GetPlayer()?.GetRealName()} stole the win as lovers", "Lovers Steal Win");
            }
        }
    }
    public static void CheckAdditionalWin()
    {
        var loverWinners = CustomWinnerHolder.WinnerIds.Where(p => p.GetPlayer().Is(CustomRoles.Lovers));

        foreach (var lover in loverWinners)
        {
            var loverId = GetLoverId(lover);
            if (!CustomWinnerHolder.WinnerIds.Contains(loverId))
            {
                CustomWinnerHolder.WinnerIds.Add(loverId);
                CustomWinnerHolder.AdditionalWinnerTeams.Add(AdditionalWinners.Lovers);
            }
        }
    }

    public static void OnPartnerLeft(byte playerId)
    {
        var loverId = GetLoverId(playerId);

        var pair = loverPairs.First(x => x.Item1 == playerId || x.Item2 == loverId);
        loverPairs.Remove(pair);

        if (LoverlessId != byte.MaxValue)
        {
            loverPairs.Add((loverId, LoverlessId));
            LoverlessId = byte.MaxValue;
        }
        else
        {
            LoverlessId = loverId;
        }
    }
}

public static class LoversUtils
{
    public static bool IsLoverWith(this PlayerControl player, PlayerControl target) => Lovers.AreLovers(player, target);
}
