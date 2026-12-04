using AmongUs.GameOptions;
using BHR.Modules;
using BHR.Roles.Core;
using UnityEngine;
using static BHR.Options;
using static BHR.Translator;

namespace BHR.Roles.Neutral;

internal class Shocker : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Shocker;
    private const int Id = 31000;
    public static byte? PlayerId {get; private set;}
    public static bool HasEnabled => PlayerId.HasValue;
    public override bool IsExperimental => true;
    public override CustomRoles ThisRoleBase => CustomRoles.Engineer;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.NeutralKilling;
    public override bool BlockMoveInVent(PlayerControl pc) => true;
    //==================================================================\\

    private static OptionItem ShockerAbilityCooldown {get; set;}
    private static OptionItem ShockerAbilityDuration {get; set;}
    private static OptionItem ShockerAbilityResetAfterMeeting {get; set;}
    private static OptionItem ShockerAbilityPerRound {get; set;}
    private static OptionItem ShockerShockInVents {get; set;}
    private static OptionItem ShockerOutsideRadius {get; set;}
    private static OptionItem ShockerCanShockHimself {get; set;}
    private static OptionItem ShockerImpostorVision {get; set;}

    private static readonly List<Collider2D> markedRooms = [];
    private static readonly List<Collider2D> shockedRooms = [];
    private static readonly List<Collider2D> customRooms = [];
    private static bool IsShocking {get; set;} = false;

    public override void SetupCustomOption()
    {
        SetupSingleRoleOptions(Id, TabGroup.NeutralRoles, CustomRoles.Shocker);
        ShockerAbilityCooldown = FloatOptionItem.Create(Id + 10, GeneralOption.AbilityCooldown, new(0, 180, 1), 10, TabGroup.NeutralRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Shocker])
            .SetValueFormat(OptionFormat.Seconds);
        ShockerAbilityDuration = FloatOptionItem.Create(Id + 11, GeneralOption.AbilityDuration, new(0, 180, 1), 10, TabGroup.NeutralRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Shocker])
            .SetValueFormat(OptionFormat.Seconds);
        ShockerAbilityPerRound = IntegerOptionItem.Create(Id + 12, "ShockerAbilityPerRound", new(0, 10, 1), 2, TabGroup.NeutralRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Shocker]);
        ShockerAbilityResetAfterMeeting = BooleanOptionItem.Create(Id + 13, "ShockerAbilityResetAfterMeeting", true, TabGroup.NeutralRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Shocker]);
        ShockerShockInVents = BooleanOptionItem.Create(Id + 14, "ShockerShockInVents", false, TabGroup.NeutralRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Shocker]);
        ShockerOutsideRadius = FloatOptionItem.Create(Id + 15, "ShockerOutsideRadius", new(0f, 5f, 0.5f), 3, TabGroup.NeutralRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Shocker]).SetValueFormat(OptionFormat.Multiplier);
        ShockerCanShockHimself = BooleanOptionItem.Create(Id + 16, "ShockerCanShockHimself", false, TabGroup.NeutralRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Shocker]);
        ShockerImpostorVision = BooleanOptionItem.Create(Id + 20, GeneralOption.ImpostorVision, true, TabGroup.NeutralRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Shocker]);
        OverrideTasksData.Create(18, TabGroup.NeutralRoles, CustomRoles.Shocker);
    }
    public override void Init()
    {
        PlayerId = null;
        markedRooms.Clear();

        foreach (var custom in customRooms)
        {
            if (custom != null && custom.gameObject != null)
            {
                Object.Destroy(custom.gameObject);
            }
        }
        customRooms.Clear();
        shockedRooms.Clear();
    }

    public override void Add(byte playerId)
    {
        Shocker.PlayerId = playerId;
        playerId.SetAbilityUseLimit(ShockerAbilityPerRound.GetValue());

        if (AmongUsClient.Instance.AmHost)
            CustomRoleManager.OnFixedUpdateOthers.Add(OnFixedUpdateShocker);
    }
    public override void Remove(byte playerId)
    {
        Shocker.PlayerId = null;
        markedRooms.Clear();
        shockedRooms.Clear();

        foreach (var custom in customRooms)
        {
            if (custom != null && custom.gameObject != null)
            {
                Object.Destroy(custom.gameObject);
            }
        }
        customRooms.Clear();

        CustomRoleManager.OnFixedUpdateOthers.Remove(OnFixedUpdateShocker);
    }
    public override void AfterMeetingTasks()
    {
        if (_Player == null) return;

        _Player.SetAbilityUseLimit(ShockerAbilityPerRound.GetValue());

        if (ShockerAbilityResetAfterMeeting.GetBool())
        {
            IsShocking = false;
            markedRooms.Clear();
            shockedRooms.Clear();
        }
    }
    public override void ApplyGameOptions(IGameOptions opt, byte playerId)
    {
        AURoleOptions.EngineerCooldown = playerId.GetAbilityUseLimit() > 0 ? ShockerAbilityCooldown.GetFloat() : 300;
        AURoleOptions.EngineerInVentMaxTime = 1;
        opt.SetVision(ShockerImpostorVision.GetBool());
    }
    public override void OnEnterVent(PlayerControl pc, Vent vent)
    {
        if (pc.GetAbilityUseLimit() < 1 || PlayerId != pc.PlayerId)
            return;

        if (IsShocking)
        {
            pc.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Shocker), GetString("ShockerIsShocking")));
            return;
        }

        pc.RpcRemoveAbilityUse();
        pc.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Shocker), GetString("ShockerAbilityActivate")));

        IsShocking = true;
        shockedRooms.Clear();
        shockedRooms.AddRange(markedRooms);
        markedRooms.Clear();
        _ = new LateTask(() =>
        {
            shockedRooms.Clear();
            IsShocking = false;
            pc.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Shocker), GetString("ShockerAbilityDeactivate")));
        }, ShockerAbilityDuration.GetValue(), "Shocker Is Shocking");
    }
    public override bool OnTaskComplete(PlayerControl player, int completedTaskCount, int totalTaskCount)
    {
        if (completedTaskCount == totalTaskCount)
        {
            player.RpcResetTasks();
        }
        if (player.GetPlainShipRoom() != null)
        {
            PlainShipRoom room = player.GetPlainShipRoom();
            markedRooms.Add(room.roomArea);
            Logger.Info($"Player {player.PlayerId} is in a room {room.RoomId} {room.name}", "Shocker");
            player.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Shocker), GetString("ShockerRoomMarked")));
        }
        else
        {
            Logger.Info($"Player {player.PlayerId} is not in a room {player.GetTruePosition()}", "Shocker");
            Collider2D collider2D = new GameObject("ShockerOutside").AddComponent<CircleCollider2D>();
            collider2D.transform.position = player.GetTruePosition();
            ((CircleCollider2D)collider2D).radius = ShockerOutsideRadius.GetFloat();
            collider2D.isTrigger = true;
            markedRooms.Add(collider2D);
            customRooms.Add(collider2D);
            player.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Shocker), GetString("ShockerRoomMarked")));
        }
        return true;
    }
    public override void SetAbilityButtonText(HudManager hud, byte playerId)
    {
        hud.AbilityButton.OverrideText(GetString("ShockerVentButtonText"));
        hud.AbilityButton.SetUsesRemaining((int)playerId.GetAbilityUseLimit());
    }
    public override bool HasTasks(NetworkedPlayerInfo player, CustomRoles role, bool ForRecompute) => !ForRecompute && _Player.IsAlive();
    private void OnFixedUpdateShocker(PlayerControl player, bool lowLoad, long nowTime)
    {
        if (!player.IsAlive() || !PlayerId.HasValue)
            return;

        if (!ShockerShockInVents.GetBool() && player.inVent)
            return;

        if (!ShockerCanShockHimself.GetBool() && PlayerId == player.PlayerId)
            return;

        if (player.IsTransformedNeutralApocalypse()) return;

        if (IsShocking && shockedRooms.Any(c => c.IsTouching(player.Collider)))
        {
            Collider2D collider = shockedRooms.First(c => c.IsTouching(player.Collider));
            Logger.Info($"{player.PlayerId} overlaps {collider.name}", "Shocker.OnUpdate");
            player.SetDeathReason(PlayerState.DeathReason.Electrocuted);
            player.RpcMurderPlayer(player);
            player.SetRealKiller(_Player);
        }
    }
}
