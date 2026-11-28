using AmongUs.GameOptions;
using System;
using BHR.Modules;
using static BHR.Options;
using static BHR.Translator;
using static BHR.Utils;
using UnityEngine;

namespace BHR.Roles.Crewmate;

internal class Stoner : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Stoner;
    private const int Id = 33100;
    public override CustomRoles ThisRoleBase => CustomRoles.Shapeshifter;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.CrewmateInvestigative;
    //==================================================================\\

    private static OptionItem JointUses;

    public override void SetupCustomOption()
    {
        SetupRoleOptions(Id, TabGroup.CrewmateRoles, CustomRoles.Stoner);

        JointUses = IntegerOptionItem.Create(
            Id + 10,
            "StonerJointUses",
            new(1, 10, 1),
            3,
            TabGroup.CrewmateRoles,
            false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Stoner])
            .SetValueFormat(OptionFormat.Times);
    }

    public override void Init()
    {
        // Ability charges are reset by the normal role lifecycle.
    }

    public override void Add(byte playerId)
    {
        // The host-configured limit is the number of joints this Stoner can
        // share during the round. There is no initial grow-up timer.
        playerId.SetAbilityUseLimit(JointUses.GetInt(), rpc: false, log: false);

        // Vanilla clients use the real Shapeshifter target picker. The custom
        // role still intercepts the transformation and never performs one.
        var stoner = Utils.GetPlayerById(playerId);
        if (AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost
            && stoner != null && !stoner.IsModded())
        {
            stoner.RpcSetRoleDesync(RoleTypes.Shapeshifter, stoner.OwnerId);
            stoner.RpcResetAbilityCooldown();
        }
    }

    public override void Remove(byte playerId)
    {
    }

    public override void ApplyGameOptions(IGameOptions opt, byte playerId)
    {
        // Stoner uses the vanilla Shapeshifter target picker only as the
        // interaction mechanism. There is no separate timer/cooldown option
        // or Timer button for this role.
        AURoleOptions.ShapeshifterCooldown = 1f;
        AURoleOptions.ShapeshifterDuration = 1f;
        AURoleOptions.ShapeshifterLeaveSkin = false;
    }

    // Stoner never receives a lethal kill button. Its only active ability is
    // the target-selecting Seer button supplied by the shapeshifter base role.
    public override bool CanUseKillButton(PlayerControl player) => false;

    public override bool OnCheckShapeshift(
        PlayerControl shapeshifter,
        PlayerControl target,
        ref bool resetCooldown,
        ref bool shouldAnimate)
    {
        resetCooldown = false;
        shouldAnimate = false;

        if (shapeshifter == null || target == null || target.PlayerId == shapeshifter.PlayerId
            || !shapeshifter.IsAlive() || !target.IsAlive() || !GameStates.IsInTask)
            return false;

        if (shapeshifter.GetAbilityUseLimit() < 1f)
        {
            if (shapeshifter.PlayerId == PlayerControl.LocalPlayer?.PlayerId)
                HudManager.Instance?.ShowPopUp("You have no joints remaining.");
            return false;
        }

        // The host owns the joint count so a client cannot create extra uses.
        if (AmongUsClient.Instance == null || !AmongUsClient.Instance.AmHost)
            return false;

        shapeshifter.RpcRemoveAbilityUse();

        // The flash is shown to the Stoner who shared the joint. Its colour
        // is determined by the role/team of the player who received it.
        FlashStoner(shapeshifter, target);

        resetCooldown = true;

        if (shapeshifter.GetAbilityUseLimit() <= 0f && !shapeshifter.IsModded())
        {
            shapeshifter.RpcSetRoleDesync(RoleTypes.Crewmate, shapeshifter.OwnerId);
        }

        // Never allow the vanilla transformation to complete.
        return false;
    }

    private static void FlashStoner(PlayerControl stoner, PlayerControl recipient)
    {
        if (stoner == null || recipient == null) return;

        // The recipient determines the flash colour, but the flash itself is
        // delivered only to the Stoner who shared the joint.
        byte category = GetJointFlashCategory(recipient);
        if (stoner.PlayerId == PlayerControl.LocalPlayer?.PlayerId)
            ReceiveJointFlash(category);

        // Send the Stoner's player id, not the recipient's id, so only the
        // Stoner sees the feedback flash.
        Utils.SendRPC(CustomRPC.StonerJointFlash, stoner.PlayerId, category);
    }

    private static byte GetJointFlashCategory(PlayerControl target)
    {
        var role = target.GetCustomRole();
        if (role.IsImpostorTeamV3()) return 0; // red
        if (role.IsCovenTeam()) return 3;      // purple
        if (role.IsNeutralTeamV2()) return 2;  // green
        return 1;                              // blue / crewmate
    }

    public static void ReceiveJointFlash(byte category)
    {
        var color = category switch
        {
            0 => new Color(1f, 0.05f, 0.05f, 0.45f),
            2 => new Color(0.10f, 1f, 0.20f, 0.45f),
            3 => new Color(0.65f, 0.15f, 1f, 0.45f),
            _ => new Color(0.10f, 0.35f, 1f, 0.45f),
        };
        Utils.FlashColor(color, 0.65f);
    }

    public override void SetKillCooldown(byte id)
    {
        Main.AllPlayerKillCooldown[id] = 300f;
    }

    public override void SetAbilityButtonText(HudManager hud, byte playerId)
    {
        var player = Utils.GetPlayerById(playerId);
        bool canUse = player != null && player.IsAlive()
            && player.GetAbilityUseLimit() > 0f;
        hud.AbilityButton.OverrideText(GetString("StonerButtonText"));
        hud.AbilityButton.ToggleVisible(canUse);
    }

    public override Sprite GetAbilityButtonSprite(PlayerControl player, bool shapeshifting)
        => CustomButton.Get("Examine");

    public override string GetLowerText(PlayerControl seer, PlayerControl target = null, bool isForMeeting = false, bool isForHud = false)
    {
        if (seer == null || seer.PlayerId != target?.PlayerId || isForMeeting)
            return string.Empty;

        return ColorString(
            GetRoleColor(CustomRoles.Stoner),
            string.Format(GetString("StonerPlantReadyLower"), (int)MathF.Max(seer.GetAbilityUseLimit(), 0)));
    }

}
