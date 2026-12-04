using AmongUs.GameOptions;
using Hazel;
using System;
using BHR.Modules.Rpc;
using BHR.Roles.AddOns.Common;
using BHR.Roles.AddOns.Impostor;
using BHR.Roles.Core;
using static BHR.Options;
using static BHR.Translator;

namespace BHR.Roles.Neutral;

internal class Huntsman : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Huntsman;
    private const int Id = 16500;
    public static bool HasEnabled => CustomRoleManager.HasEnabled(CustomRoles.Huntsman);
    public override bool IsDesyncRole => true;
    public override CustomRoles ThisRoleBase => CustomRoles.Impostor;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.NeutralKilling;
    //==================================================================\\

    private static OptionItem KillCooldown {get; set;}
    private static OptionItem CanVent {get; set;}
    private static OptionItem HasImpostorVision {get; set;}
    private static OptionItem SuccessKillCooldown {get; set;}
    private static OptionItem FailureKillCooldown {get; set;}
    private static OptionItem NumOfTargets {get; set;}
    private static OptionItem MinKCD {get; set;}
    private static OptionItem MaxKCD {get; set;}

    private bool IsDead = false;
    private readonly HashSet<byte> Targets = [];
    private float KCD = 25;

    public override void SetupCustomOption()
    {
        SetupSingleRoleOptions(Id, TabGroup.NeutralRoles, CustomRoles.Huntsman, 1, zeroOne: false);
        KillCooldown = FloatOptionItem.Create(Id + 10, GeneralOption.KillCooldown, new(0f, 180f, 2.5f), 30f, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Huntsman])
            .SetValueFormat(OptionFormat.Seconds);
        SuccessKillCooldown = FloatOptionItem.Create(Id + 11, "HHSuccessKCDDecrease", new(0f, 180f, 0.5f), 5f, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Huntsman])
            .SetValueFormat(OptionFormat.Seconds);
        FailureKillCooldown = FloatOptionItem.Create(Id + 12, "HHFailureKCDIncrease", new(0f, 180f, 0.5f), 10f, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Huntsman])
            .SetValueFormat(OptionFormat.Seconds);
        CanVent = BooleanOptionItem.Create(Id + 13, GeneralOption.CanVent, true, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Huntsman]);
        HasImpostorVision = BooleanOptionItem.Create(Id + 14, GeneralOption.ImpostorVision, true, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Huntsman]);
        NumOfTargets = IntegerOptionItem.Create(Id + 15, "HHNumOfTargets", new(0, 10, 1), 3, TabGroup.NeutralRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Huntsman])
            .SetValueFormat(OptionFormat.Times);
        MaxKCD = FloatOptionItem.Create(Id + 16, "HHMaxKCD", new(0f, 180f, 2.5f), 60f, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Huntsman])
            .SetValueFormat(OptionFormat.Seconds);
        MinKCD = FloatOptionItem.Create(Id + 17, "HHMinKCD", new(0f, 180f, 2.5f), 10f, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Huntsman])
            .SetValueFormat(OptionFormat.Seconds);
    }
    public override void Add(byte playerId)
    {
        KCD = KillCooldown.GetFloat();
        IsDead = false;

        _ = new LateTask(() =>
        {
            ResetTargets(isStartedGame: true);
        }, 8f, "Huntsman Reset Targets");
    }

    public void SendRPC(bool isSetTarget, byte targetId = byte.MaxValue)
    {
        var writer = MessageWriter.Get(SendOption.Reliable);
        writer.Write(isSetTarget);
        if (isSetTarget)
        {
            writer.Write(targetId);
        }
        LegacyRpcSenders.SendSyncRoleSkill(PlayerControl.LocalPlayer.NetId, _Player.NetId, writer);
    }
    public override void ReceiveRPC(MessageReader reader, PlayerControl pc)
    {
        bool isSetTarget = reader.ReadBoolean();
        if (!isSetTarget)
        {
            Targets.Clear();
            return;
        }
        byte targetId = reader.ReadByte();
        Targets.Add(targetId);
    }

    public override void ApplyGameOptions(IGameOptions opt, byte playerId) => opt.SetVision(HasImpostorVision.GetBool());
    public override void OnReportDeadBody(PlayerControl reporter, NetworkedPlayerInfo target)
    {
        ResetTargets(isStartedGame: false);
    }
    public override bool OnCheckMurderAsKiller(PlayerControl killer, PlayerControl target)
    {
        float tempkcd = KCD;
        if (Targets.Contains(target.PlayerId)) 
        {
            tempkcd -= SuccessKillCooldown.GetFloat();
            KCD = Math.Clamp(tempkcd, MinKCD.GetFloat(), MaxKCD.GetFloat());
        }
        else 
        {
            tempkcd += FailureKillCooldown.GetFloat();
            KCD = Math.Clamp(tempkcd, MinKCD.GetFloat(), MaxKCD.GetFloat());
        }
        if (Math.Abs(KCD - tempkcd) > 0.001f)
        {
            killer.ResetKillCooldown();
            killer.SyncSettings();
        }
        return true;
    }
    public override void OnMurderPlayerAsTarget(PlayerControl killer, PlayerControl target, bool inMeeting, bool isSuicide)
    {
        Targets.Clear();
        SendRPC(isSetTarget: false);
        IsDead = true;
    }
    public override void SetKillCooldown(byte id) => Main.AllPlayerKillCooldown[id] = KCD;
    public override bool CanUseKillButton(PlayerControl pc) => true;
    public override bool CanUseImpostorVentButton(PlayerControl pc) => CanVent.GetBool();

    public override string GetLowerText(PlayerControl seer, PlayerControl seen = null, bool isForMeeting = false, bool isForHud = false)
    {
        if (isForMeeting || IsDead) return string.Empty;

        var targetId = seer.PlayerId;
        string output = string.Empty;
        byte item = 0;
        foreach (var playerId in Targets)
        {
            if (item != 0) output += ", ";
            output += Utils.GetPlayerById(playerId).GetRealName();
            item++;
        }
        return targetId != 0xff ? GetString("Targets") + $"<b><color=#ff1919>{output}</color></b>" : string.Empty;
    }
    private static bool PotentialTargets(PlayerControl player, PlayerControl target)
    {
        if (target == null || player == null) return false;

        if (Lovers.AreLovers(player, target) ||
            (target.Is(CustomRoles.Romantic)
                && Romantic.BetPlayer.TryGetValue(target.PlayerId, out byte romanticPartner) && romanticPartner == player.PlayerId) ||
            (target.Is(CustomRoles.Lawyer)
                && Lawyer.TargetList.Contains(player.PlayerId) && Lawyer.TargetKnowLawyer) ||
            (player.Is(CustomRoles.Charmed)
                && (target.Is(CustomRoles.Cultist) || (target.Is(CustomRoles.Charmed) && Cultist.TargetKnowOtherTargets))) ||
            (player.Is(CustomRoles.Infected)
                && (target.Is(CustomRoles.Infectious) || (target.Is(CustomRoles.Infected) && Infectious.TargetKnowOtherTargets))) ||
            (player.Is(CustomRoles.Recruit)
                && (target.Is(CustomRoles.Jackal) || target.Is(CustomRoles.Recruit) || target.Is(CustomRoles.Sidekick))) ||
            player.Is(CustomRoles.Contagious)
                && target.Is(CustomRoles.Virus) || (target.Is(CustomRoles.Contagious) && Virus.TargetKnowOtherTarget.GetBool()) || 
            player.Is(CustomRoles.Admired)
                && target.Is(CustomRoles.Admirer) || target.Is(CustomRoles.Admired) ||
            player.Is(CustomRoles.Soulless)
                && target.Is(CustomRoles.CursedSoul) || target.Is(CustomRoles.Soulless) ||
            player.Is(CustomRoles.Madmate)
                && target.GetCustomRole().IsImpostor()
                || ((target.GetCustomRole().IsMadmate() || target.Is(CustomRoles.Madmate)) && Madmate.MadmateKnowWhosMadmate.GetBool())) return false;

        return true;

    }
    private void ResetTargets(bool isStartedGame = false)
    {
        if (!AmongUsClient.Instance.AmHost || IsDead || _Player == null) return;

        Targets.Clear();
        SendRPC(isSetTarget: false);

        int potentialTargetCount = Main.AllAlivePlayerControls.Count - 1;
        if (potentialTargetCount < 0) potentialTargetCount = 0;
        int maxLimit = Math.Min(potentialTargetCount, NumOfTargets.GetInt());
        for (var i = 0; i < maxLimit; i++)
        {
            try
            {
                var cTargets = new List<PlayerControl>(Main.EnumerateAlivePlayerControls().Where(pc => !Targets.Contains(pc.PlayerId) && PotentialTargets(_Player, pc) && pc.GetCustomRole() is not CustomRoles.Huntsman and not CustomRoles.Solsticer));
                var target = cTargets.RandomElement();
                var targetId = target.PlayerId;
                Targets.Add(targetId);
                SendRPC(isSetTarget: true, targetId: targetId);

                if (isStartedGame)
                    Utils.NotifyRoles(SpecifySeer: _Player, SpecifyTarget: target);
            }
            catch (Exception ex)
            {
                Logger.Warn($"Not enough targets for Head Hunter could be assigned. This may be due to a low player count or the following error:\n\n{ex}", "HuntsmanAssignTargets");
                break;
            }
        }
    }

    public override string PlayerKnowTargetColor(PlayerControl seer, PlayerControl target)
        => !IsDead && Targets.Contains(target.PlayerId) ? "6e5524" : string.Empty;
}
