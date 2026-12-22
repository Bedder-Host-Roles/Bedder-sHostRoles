using Hazel;
using BHR.Modules.Rpc;
using BHR.Roles.AddOns.Common;
using BHR.Roles.Core;
using static BHR.Options;

namespace BHR.Roles.Neutral;

internal class Executioner : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Executioner;
    private const int Id = 14200;
    public static readonly HashSet<byte> playerIdList = [];
    public override CustomRoles ThisRoleBase => CustomRoles.Crewmate;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.NeutralEvil;
    //==================================================================\\

    private static OptionItem CanTargetImpostor { get; set; }
    private static OptionItem CanTargetNeutralKiller { get; set; }
    private static OptionItem CanTargetNeutralBenign { get; set; }
    private static OptionItem CanTargetNeutralEvil { get; set; }
    private static OptionItem CanTargetNeutralChaos { get; set; }
    private static OptionItem CanTargetNeutralPariah { get; set; }
    private static OptionItem CanTargetNeutralApocalypse { get; set; }
    private static OptionItem CanTargetCoven { get; set; }
    public static OptionItem KnowTargetRole { get; private set; }
    private static OptionItem ChangeRolesAfterTargetKilled { get; set; }
    private static OptionItem RevealExeTargetUponEjection { get; set; }

    public static readonly HashSet<byte> TargetList = [];
    private byte TargetId;

    public static readonly CustomRoles[] CRoleChangeRoles =
    [
        CustomRoles.Amnesiac,
        CustomRoles.Maverick,
        CustomRoles.CrewmateBHR,
        CustomRoles.Celebrity,
        CustomRoles.Bodyguard,
        CustomRoles.Dictator,
        CustomRoles.Mayor,
        CustomRoles.Doctor,
        CustomRoles.Jester,
        CustomRoles.Opportunist,
        CustomRoles.Pursuer,
        CustomRoles.Refugee,
        CustomRoles.TrackerBHR,
        CustomRoles.Sheriff,
        CustomRoles.Deputy,
        CustomRoles.Medic,
    ];
    public static readonly List<string> ChangeRoles = new List<string>();

    public override void SetupCustomOption()
    {
        SetupRoleOptions(Id, TabGroup.NeutralRoles, CustomRoles.Executioner);
        CanTargetImpostor = BooleanOptionItem.Create(Id + 10, "CanTargetImpostor", false, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Executioner]);
        CanTargetNeutralKiller = BooleanOptionItem.Create(Id + 12, "CanTargetNeutralKiller", false, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Executioner]);
        CanTargetNeutralBenign = BooleanOptionItem.Create(Id + 14, "CanTargetNeutralBenign", false, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Executioner]);
        CanTargetNeutralPariah = BooleanOptionItem.Create(Id + 20, "CanTargetNeutralPariah", false, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Executioner]);
        CanTargetNeutralEvil = BooleanOptionItem.Create(Id + 15, "CanTargetNeutralEvil", false, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Executioner]);
        CanTargetNeutralChaos = BooleanOptionItem.Create(Id + 16, "CanTargetNeutralChaos", false, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Executioner]);
        CanTargetNeutralApocalypse = BooleanOptionItem.Create(Id + 17, "CanTargetNeutralApocalypse", false, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Executioner]);
        CanTargetCoven = BooleanOptionItem.Create(Id + 19, "CanTargetCoven", false, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Executioner]);
        KnowTargetRole = BooleanOptionItem.Create(Id + 13, "KnowTargetRole", false, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Executioner]);
        ChangeRoles.Clear();
        CRoleChangeRoles.ForEach(x => ChangeRoles.Add(x.ToColoredString()));
        ChangeRolesAfterTargetKilled = StringOptionItem.Create(Id + 11, "ExecutionerChangeRolesAfterTargetKilled", ChangeRoles.ToArray(), 1, TabGroup.NeutralRoles, false, useGetString: false).SetParent(CustomRoleSpawnChances[CustomRoles.Executioner]);
        RevealExeTargetUponEjection = BooleanOptionItem.Create(Id + 18, "Executioner_RevealTargetUponEject", true, TabGroup.NeutralRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Executioner]);
    }
    public override void Init()
    {
        playerIdList.Clear();
        TargetList.Clear();
        TargetId = byte.MaxValue;
    }
    public override void Add(byte playerId)
    {
        if (!playerIdList.Contains(playerId))
        {
            playerIdList.Add(playerId);
        }

        CustomRoleManager.CheckDeadBodyOthers.Add(OnOthersDead);

        var executioner = _Player;
        if (AmongUsClient.Instance.AmHost && executioner.IsAlive())
        {
            SetTarget();
        }
    }
    public override void Remove(byte playerId)
    {
        if (AmongUsClient.Instance.AmHost)
        {
            SendRPC(SetTarget: false);
        }

        TargetList.Remove(TargetId);
        TargetId = byte.MaxValue;
    }
    private void SendRPC(bool SetTarget = false)
    {
        var writer = MessageWriter.Get(SendOption.Reliable);
        writer.Write(SetTarget);
        writer.Write(TargetId);
        LegacyRpcSenders.SendSyncRoleSkill(PlayerControl.LocalPlayer.NetId, _Player.NetId, writer);
    }
    public override void ReceiveRPC(MessageReader reader, PlayerControl pc)
    {
        bool SetTarget = reader.ReadBoolean();
        byte targetId = reader.ReadByte();
        if (SetTarget)
        {
            TargetId = targetId;
            TargetList.Add(targetId);
        }
        else
        {
            TargetId = byte.MaxValue;
            TargetList.Remove(targetId);
        }
    }

    private static bool IsValidTarget(PlayerControl executioner, PlayerControl target)
    {
        return !(executioner.PlayerId == target.PlayerId ||
            (!CanTargetImpostor.GetBool() && target.Is(Custom_Team.Impostor)) ||
            (!CanTargetNeutralApocalypse.GetBool() && target.GetCustomRole().IsNA()) ||
            (!CanTargetNeutralKiller.GetBool() && target.GetCustomRole().IsNK()) ||
            (!CanTargetNeutralBenign.GetBool() && target.GetCustomRole().IsNB()) ||
            (!CanTargetNeutralPariah.GetBool() && target.GetCustomRole().IsNP()) ||
            (!CanTargetNeutralEvil.GetBool() && target.GetCustomRole().IsNE()) ||
            (!CanTargetNeutralChaos.GetBool() && target.GetCustomRole().IsNC()) ||
            (!CanTargetCoven.GetBool() && target.Is(Custom_Team.Coven)) ||
            target.GetCustomRole() is CustomRoles.GM or CustomRoles.SuperStar or CustomRoles.NiceMini or CustomRoles.EvilMini or CustomRoles.Solsticer or CustomRoles.Workaholic ||
            Lovers.AreLovers(executioner, target));
    }

    private void SetTarget()
    {
        var executioner = _Player;
        List<PlayerControl> targetList = [];
        foreach (var target in Main.EnumeratePlayerControls())
        {
            if (!IsValidTarget(executioner, target)) continue;

            targetList.Add(target);
        }
        if (targetList.Any())
        {
            var selectedTarget = targetList.RandomElement();
            TargetId = selectedTarget.PlayerId;
            TargetList.Add(selectedTarget.PlayerId);

            SendRPC(SetTarget: true);
            Logger.Info($"{executioner?.GetNameWithRole()}:{selectedTarget.GetNameWithRole()}", "Executioner");
        }
        else
        {
            Logger.Warn("Warning! No suitableable target was found for executioner, switching role", "Executioner.Add");
            ChangeRole();
        }
    }

    public bool IsTarget(byte playerId) => TargetId == playerId;
    public byte GetTargetId() => TargetId;

    public override bool HasTasks(NetworkedPlayerInfo player, CustomRoles role, bool ForRecompute)
        => !ForRecompute;

    private void ChangeRole()
    {
        if (!_Player.IsAlive()) return;

        var executioner = _Player;
        var executionerId = _Player.PlayerId;

        SendRPC(SetTarget: false);
        var valueChanger = ChangeRolesAfterTargetKilled.GetValue();
        var newCustomRole = CRoleChangeRoles[valueChanger];

        if (executioner.IsAlive())
            executioner.RpcChangeRoleBasis(newCustomRole);

        executioner.GetRoleClass()?.OnRemove(executionerId);
        executioner.RpcSetCustomRole(newCustomRole);
        executioner.GetRoleClass().OnAdd(executionerId);

        switch (newCustomRole)
        {
            case CustomRoles.Amnesiac:
                Main.PlayerStates[executionerId].RemoveSubRole(CustomRoles.Oblivious);
                break;
            case CustomRoles.Celebrity:
                Main.PlayerStates[executionerId].RemoveSubRole(CustomRoles.Cyber);
                break;
            case CustomRoles.Dictator:
                new[] { CustomRoles.Tiebreaker, CustomRoles.Paranoia, CustomRoles.Knighted, CustomRoles.VoidBallot, CustomRoles.Silent, CustomRoles.Influenced }.Do(x => Main.PlayerStates[executionerId].RemoveSubRole(x));
                break;
            case CustomRoles.Mayor:
                new[] { CustomRoles.Knighted, CustomRoles.VoidBallot }.Do(x => Main.PlayerStates[executionerId].RemoveSubRole(x));
                break;
            case CustomRoles.Doctor:
                new[] { CustomRoles.Autopsy, CustomRoles.Necroview }.Do(x => Main.PlayerStates[executionerId].RemoveSubRole(x));
                break;
            case CustomRoles.Jester:
                new[] { CustomRoles.Rebirth, CustomRoles.Susceptible }.Do(x => Main.PlayerStates[executionerId].RemoveSubRole(x));
                break;
            case CustomRoles.Opportunist when Opportunist.OppoImmuneToAttacksWhenTasksDone.GetBool():
            case CustomRoles.Medic:
                Main.PlayerStates[executionerId].RemoveSubRole(CustomRoles.Fragile);
                break;
            case CustomRoles.Refugee:
                Main.PlayerStates[executionerId].RemoveSubRole(CustomRoles.Madmate);
                break;
        }

        Utils.NotifyRoles(SpecifySeer: executioner);
    }

    public override void OnMurderPlayerAsTarget(PlayerControl killer, PlayerControl target, bool inMeeting, bool isSuicide)
    {
        if (_Player != null && _Player.PlayerId == target.PlayerId)
        {
            SendRPC(SetTarget: false);
            TargetList.Remove(TargetId);
            TargetId = byte.MaxValue;
        }
    }
    private void OnOthersDead(PlayerControl killer, PlayerControl target, bool inMeeting)
    {
        if (IsTarget(target.PlayerId))
            ChangeRole();
    }

    public override bool KnowRoleTarget(PlayerControl seer, PlayerControl target)
    {
        if (!KnowTargetRole.GetBool()) return false;
        return seer.Is(CustomRoles.Executioner) && IsTarget(target.PlayerId);
    }
    public override string GetMarkOthers(PlayerControl seer, PlayerControl seen, bool isForMeeting = false)
    {
        // Do not leak the executioner's target marker when the target-knowledge
        // option is disabled. The marker must follow the same visibility rule as
        // the role's target information.
        if (!KnowTargetRole.GetBool() || seer == null || seen == null)
            return string.Empty;

        if ((!seer.IsAlive() || seer.Is(CustomRoles.Executioner)) && IsTarget(seen.PlayerId))
            return Utils.ColorString(Utils.GetRoleColor(CustomRoles.Executioner), "♦");

        return string.Empty;
    }

    public override void CheckExileTarget(NetworkedPlayerInfo exiled, ref bool DecidedWinner, bool isMeetingHud, ref string name)
    {
        if (!_Player.IsAlive() || !IsTarget(exiled.PlayerId)) return;

        if (isMeetingHud)
        {
            if (RevealExeTargetUponEjection.GetBool())
            {
                name = string.Format(Translator.GetString("ExiledExeTarget"), Main.LastVotedPlayer, Utils.GetDisplayRoleAndSubName(exiled.PlayerId, exiled.PlayerId, false, true));
                DecidedWinner = true;
            }
        }
        else
        {
            ExeWin(_Player.PlayerId, DecidedWinner);
            DecidedWinner = true;
        }
    }
    private static void ExeWin(byte executionerId, bool DecidedWinner)
    {
        if (!DecidedWinner && CustomWinnerHolder.WinnerTeam == CustomWinner.Default)
        {
            if (!CustomWinnerHolder.CheckForConvertedWinner(executionerId))
            {
                CustomWinnerHolder.ResetAndSetWinner(CustomWinner.Executioner);
                CustomWinnerHolder.WinnerIds.Add(executionerId);
            }
        }
        else
        {
            CustomWinnerHolder.AdditionalWinnerTeams.Add(AdditionalWinners.Executioner);
            CustomWinnerHolder.WinnerIds.Add(executionerId);
        }
    }
}
