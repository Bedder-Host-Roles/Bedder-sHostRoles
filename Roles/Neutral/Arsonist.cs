using AmongUs.GameOptions;
using Hazel;
using BHR.Modules;
using BHR.Modules.Rpc;
using BHR.Roles.AddOns.Common;
using BHR.Roles.Core;
using UnityEngine;
using static BHR.Options;
using static BHR.Translator;
using static BHR.Utils;

namespace BHR.Roles.Neutral;

internal class Arsonist : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Arsonist;
    private const int Id = 15900;
    public override bool IsDesyncRole => true;
    public override CustomRoles ThisRoleBase => CustomRoles.Impostor;
    public override Custom_RoleType ThisRoleType => CanIgniteAnytime() ? Custom_RoleType.NeutralKilling : Custom_RoleType.NeutralEvil;
    //==================================================================\\

    private static OptionItem ArsonistDouseTime {get; set;}
    private static OptionItem ArsonistCooldown {get; set;}
    private static OptionItem ArsonistCanIgniteAnytimeOpt {get; set;}
    private static OptionItem ArsonistMinPlayersToIgnite {get; set;}
    private static OptionItem ArsonistMaxPlayersToIgnite {get; set;}

    private static readonly Dictionary<byte, (PlayerControl, float)> ArsonistTimer = [];
    private static readonly Dictionary<(byte, byte), bool> IsDoused = [];

    public override void SetupCustomOption()
    {
        SetupRoleOptions(Id, TabGroup.NeutralRoles, CustomRoles.Arsonist);
        ArsonistDouseTime = FloatOptionItem.Create(Id + 10, "ArsonistDouseTime", new(0f, 10f, 1f), 0f, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Arsonist])
            .SetValueFormat(OptionFormat.Seconds);
        ArsonistCooldown = FloatOptionItem.Create(Id + 11, GeneralOption.Cooldown, new(0f, 180f, 1f), 25f, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Arsonist])
            .SetValueFormat(OptionFormat.Seconds);
        ArsonistCanIgniteAnytimeOpt = BooleanOptionItem.Create(Id + 12, "ArsonistCanIgniteAnytime", true, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Arsonist]);
        ArsonistMinPlayersToIgnite = IntegerOptionItem.Create(Id + 13, "ArsonistMinPlayersToIgnite", new(1, 14, 1), 1, TabGroup.NeutralRoles, false).SetParent(ArsonistCanIgniteAnytimeOpt);
        ArsonistMaxPlayersToIgnite = IntegerOptionItem.Create(Id + 14, "ArsonistMaxPlayersToIgnite", new(1, 14, 1), 3, TabGroup.NeutralRoles, false).SetParent(ArsonistCanIgniteAnytimeOpt);
    }
    public override void Init()
    {
        ArsonistTimer.Clear();
        IsDoused.Clear();
    }
    public override void Add(byte playerId)
    {
        foreach (var ar in Main.EnumeratePlayerControls())
            IsDoused.Add((playerId, ar.PlayerId), false);

        CustomRoleManager.CheckDeadBodyOthers.Add(CheckDeadBody);
    }

    private static void SendSetDousedPlayerRPC(PlayerControl player, PlayerControl target, bool isDoused)
    {
        RoleRpcs.SendSetDousedPlayer(PlayerControl.LocalPlayer.NetId, player.PlayerId, target.PlayerId, isDoused);
    }
    public static void ReceiveSetDousedPlayerRPC(MessageReader reader)
    {
        byte ArsonistId = reader.ReadByte();
        byte DousedId = reader.ReadByte();
        bool doused = reader.ReadBoolean();

        IsDoused[(ArsonistId, DousedId)] = doused;
    }

    public override void SetKillCooldown(byte id) => Main.AllPlayerKillCooldown[id] = ArsonistCooldown.GetFloat();

    public override bool CanUseKillButton(PlayerControl pc)
        => CanIgniteAnytime() ? GetDousedPlayerCount(pc.PlayerId).Item1 < ArsonistMaxPlayersToIgnite.GetInt() : !IsDouseDone(pc);

    public override bool CanUseImpostorVentButton(PlayerControl pc)
        => IsDouseDone(pc) || (CanIgniteAnytime() && (GetDousedPlayerCount(pc.PlayerId).Item1 >= ArsonistMinPlayersToIgnite.GetInt() || pc.inVent));

    public override void ApplyGameOptions(IGameOptions opt, byte playerId) => opt.SetVision(false);

    public override bool ForcedCheckMurderAsKiller(PlayerControl killer, PlayerControl target)
    {
        killer.SetKillCooldown(ArsonistDouseTime.GetFloat());
        if (!IsDoused[(killer.PlayerId, target.PlayerId)] && !ArsonistTimer.ContainsKey(killer.PlayerId))
        {
            ArsonistTimer.Add(killer.PlayerId, (target, 0f));
            NotifyRoles(SpecifySeer: killer, SpecifyTarget: target, ForceLoop: true);
            killer.RpcSetVentInteraction();
        }
        return false;
    }
    private void CheckDeadBody(PlayerControl killer, PlayerControl target, bool inMeeting)
    {
        if (!_Player.IsAlive() || target.PlayerId == _Player.PlayerId || inMeeting || Main.MeetingIsStarted) return;

        _Player.RpcSetVentInteraction();
        _ = new LateTask(() => { NotifyRoles(SpecifySeer: _Player, ForceLoop: false); }, 1f, $"Update name for Arsonist {_Player?.PlayerId}", shoudLog: false);
    }
    public override void OnFixedUpdate(PlayerControl player, bool lowLoad, long nowTime, int timerLowLoad)
    {
        if (ArsonistTimer.TryGetValue(player.PlayerId, out var arsonistTimerData))
        {
            var playerId = player.PlayerId;
            if (!player.IsAlive() || Pelican.IsEaten(playerId))
            {
                ArsonistTimer.Remove(playerId);
                NotifyRoles(SpecifySeer: player);
            }
            else
            {
                var (arTarget, arTime) = arsonistTimerData;

                if (!arTarget.IsAlive())
                {
                    ArsonistTimer.Remove(playerId);
                }
                else if (arTime >= ArsonistDouseTime.GetFloat())
                {
                    player.SetKillCooldown();
                    ArsonistTimer.Remove(playerId);
                    IsDoused[(playerId, arTarget.PlayerId)] = true;
                    SendSetDousedPlayerRPC(player, arTarget, true);
                    NotifyRoles(SpecifySeer: player, SpecifyTarget: arTarget, ForceLoop: true);
                }
                else
                {
                    float range = ExtendedPlayerControl.GetKillDistances(ovverideValue: player.Is(Reach.IsReach), newValue: 2) + 0.5f;
                    float distance = GetDistance(player.GetCustomPosition(), arTarget.GetCustomPosition());

                    if (distance <= range)
                    {
                        ArsonistTimer[playerId] = (arTarget, arTime + Time.fixedDeltaTime);
                    }
                    else
                    {
                        ArsonistTimer.Remove(playerId);
                        NotifyRoles(SpecifySeer: player, SpecifyTarget: arTarget, ForceLoop: true);

                        Logger.Info($"Canceled: {player.GetNameWithRole()}", "Arsonist");
                    }
                }
            }
        }
    }

    public override void OnReportDeadBody(PlayerControl reporter, NetworkedPlayerInfo target)
        => ArsonistTimer.Clear();

    public override string GetMark(PlayerControl seer, PlayerControl seen, bool isForMeeting = false)
    {
        if (seen == null) return string.Empty;

        if (IsDousedPlayer(seer, seen))
            return ColorString(GetRoleColor(CustomRoles.Arsonist), "▲");

        if (!isForMeeting && ArsonistTimer.TryGetValue(seer.PlayerId, out var ar_kvp) && ar_kvp.Item1 == seen)
            return ColorString(GetRoleColor(CustomRoles.Arsonist), "△");

        return string.Empty;
    }

    public override string GetLowerText(PlayerControl seer, PlayerControl seen = null, bool isForMeeting = false, bool isForHud = false)
        => !isForMeeting && IsDouseDone(seer) ? ColorString(GetRoleColor(CustomRoles.Arsonist), GetString("EnterVentToWin")) : string.Empty;

    public override string GetProgressText(byte playerId, bool comms)
    {
        var (doused, all) = GetDousedPlayerCount(playerId);

        if (!CanIgniteAnytime())
            return ColorString(GetRoleColor(CustomRoles.Arsonist).ShadeColor(0.25f), $"({doused}/{all})");
        else
            return ColorString(GetRoleColor(CustomRoles.Arsonist).ShadeColor(0.25f), $"({doused}/{ArsonistMaxPlayersToIgnite.GetInt()})");
    }

    public override void SetAbilityButtonText(HudManager hud, byte playerId)
    {
        hud.KillButton.OverrideText(GetString("ArsonistDouseButtonText"));
        hud.ImpostorVentButton.OverrideText(GetString("ArsonistVentButtonText"));
    }

    public override Sprite ImpostorVentButtonSprite(PlayerControl player)
        => (IsDouseDone(player) || (CanIgniteAnytime() && GetDousedPlayerCount(player.PlayerId).Item1 >= ArsonistMinPlayersToIgnite.GetInt())) ? CustomButton.Get("Ignite") : null;

    public override Sprite GetKillButtonSprite(PlayerControl player, bool shapeshifting) => CustomButton.Get("Douse");

    private static void IgniteDouseDone(PlayerPhysics physics)
    {
        CustomSoundsManager.RPCPlayCustomSoundAll("Boom");

        if (!CustomWinnerHolder.CheckForConvertedWinner(physics.myPlayer.PlayerId))
        {
            CustomWinnerHolder.ResetAndSetWinner(CustomWinner.Arsonist);
            CustomWinnerHolder.WinnerIds.Add(physics.myPlayer.PlayerId);
        }

        foreach (var pc in Main.EnumeratePlayerControls())
        {
            pc.KillFlash();

            if (pc.IsAlive() && pc != physics.myPlayer)
            {
                pc.SetDeathReason(PlayerState.DeathReason.Torched);
                pc.RpcMurderPlayer(pc);
                pc.SetRealKiller(physics.myPlayer);
            }
        }
    }

    private static void IgniteAnyTime(PlayerPhysics physics)
    {
        var douseCount = GetDousedPlayerCount(physics.myPlayer.PlayerId).Item1;
        if (douseCount >= ArsonistMinPlayersToIgnite.GetInt()) // Don't check for max, since the player would not be able to ignite at all if they somehow get more players doused than the max
        {
            if (douseCount > ArsonistMaxPlayersToIgnite.GetInt()) Logger.Warn("Arsonist Ignited with more players doused than the maximum amount in the settings", "Arsonist Ignite");
            foreach (var pc in Main.EnumerateAlivePlayerControls())
            {
                if (!IsDousedPlayer(physics.myPlayer, pc)) continue;
                if (pc.IsTransformedNeutralApocalypse()) continue;
                pc.KillFlash();
                pc.SetDeathReason(PlayerState.DeathReason.Torched);
                pc.RpcMurderPlayer(pc);
                pc.SetRealKiller(physics.myPlayer);
            }
            if (Main.AllAlivePlayerControls.Count == 1 && !CustomWinnerHolder.CheckForConvertedWinner(physics.myPlayer.PlayerId))
            {
                CustomWinnerHolder.ResetAndSetWinner(CustomWinner.Arsonist);
                CustomWinnerHolder.WinnerIds.Add(physics.myPlayer.PlayerId);
            }
        }
    }

    public override void OnCoEnterVent(PlayerPhysics physics, int ventId)
    {
        if (AmongUsClient.Instance.IsGameStarted)
        {
            if (IsDouseDone(physics.myPlayer))
            {
                IgniteDouseDone(physics);
            }
            else if (CanIgniteAnytime())
            {
                IgniteAnyTime(physics);
            }
        }
        else
        {
            Logger.Warn("Arsonist Vented when IsGameStarted false", "Arsonist Ignite");
        }
    }

    public static bool CanIgniteAnytime() => ArsonistCanIgniteAnytimeOpt != null && ArsonistCanIgniteAnytimeOpt.GetBool();

    public static bool IsDousedPlayer(PlayerControl arsonist, PlayerControl target)
    {
        if (arsonist == null || target == null || IsDoused == null) return false;
        IsDoused.TryGetValue((arsonist.PlayerId, target.PlayerId), out bool isDoused);
        return isDoused;
    }

    public static bool IsDouseDone(PlayerControl player)
    {
        if (!player.Is(CustomRoles.Arsonist)) return false;
        var (doused, all) = GetDousedPlayerCount(player.PlayerId);
        return doused >= all;
    }

    public static (int, int) GetDousedPlayerCount(byte playerId)
    {
        int doused = 0, all = 0;

        foreach (var targetId in Main.EnumerateAlivePlayerControls().Select(p => p.PlayerId))
        {
            if (targetId == playerId) continue;

            all++;
            if (IsDoused.TryGetValue((playerId, targetId), out var isDoused) && isDoused)
                doused++;
        }

        return (doused, all);
    }
}
