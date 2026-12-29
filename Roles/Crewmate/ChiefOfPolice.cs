using BHR.Modules;
using BHR.Modules.Rpc;
using BHR.Roles.Core;
using UnityEngine;
using static BHR.Options;
using static BHR.Translator;

namespace BHR.Roles.Crewmate;

internal class ChiefOfPolice : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.ChiefOfPolice;
    private const int Id = 12600;
    public static bool HasEnabled => CustomRoleManager.HasEnabled(CustomRoles.ChiefOfPolice);
    public override bool IsDesyncRole => true;
    public override CustomRoles ThisRoleBase => CustomRoles.Impostor;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.CrewmatePower;
    //==================================================================\\

    private static OptionItem SkillCooldown { get; set; }
    private static OptionItem CanRecruitImpostor { get; set; }
    private static OptionItem CanRecruitNeutral { get; set; }
    private static OptionItem CanRecruitCoven { get; set; }
    private static OptionItem ChiefOfPoliceCanSeePolice { get; set; }
    private static OptionItem PreventRecruitNonKiller { get; set; }
    private static OptionItem SuidiceWhenTargetNotKiller { get; set; }
    private static OptionItem PassConverted { get; set; }
    private static readonly HashSet<byte> EmpoweredChiefs = [];
    public static bool IsSheriffEmpowered(PlayerControl pc) => pc != null && EmpoweredChiefs.Contains(pc.PlayerId);
    public static bool ChiefOfPoliceCanSeePoliceEnabled => ChiefOfPoliceCanSeePolice?.GetBool() ?? false;
    public static void SetSheriffEmpowered(byte playerId, bool empowered)
    {
        if (empowered) EmpoweredChiefs.Add(playerId);
        else EmpoweredChiefs.Remove(playerId);
    }

    public override void SetupCustomOption()
    {
        SetupSingleRoleOptions(Id, TabGroup.CrewmateRoles, CustomRoles.ChiefOfPolice);
        SkillCooldown = FloatOptionItem.Create(Id + 10, "ChiefOfPoliceSkillCooldown", new(2.5f, 900f, 2.5f), 20f, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.ChiefOfPolice])
            .SetValueFormat(OptionFormat.Seconds);
        CanRecruitImpostor = BooleanOptionItem.Create(Id + 11, "PolicCanImpostor", false, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.ChiefOfPolice]);
        CanRecruitNeutral = BooleanOptionItem.Create(Id + 12, "PolicCanNeutral", false, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.ChiefOfPolice]);
        CanRecruitCoven = BooleanOptionItem.Create(Id + 13, "PolicCanCoven", false, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.ChiefOfPolice]);
        ChiefOfPoliceCanSeePolice = BooleanOptionItem.Create(Id + 14, "ChiefOfPoliceCanSeePolice", false, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.ChiefOfPolice]);
        PreventRecruitNonKiller = BooleanOptionItem.Create(Id + 15, "PolicPreventRecruitNonKiller", false, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.ChiefOfPolice]);
        SuidiceWhenTargetNotKiller = BooleanOptionItem.Create(Id + 16, "PolicSuidiceWhenTargetNotKiller", false, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.ChiefOfPolice]);
        PassConverted = BooleanOptionItem.Create(Id + 17, "PolicPassConverted", false, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.ChiefOfPolice]);
    }

    public override void Add(byte playerId)
    {
        EmpoweredChiefs.Remove(playerId);
        playerId.SetAbilityUseLimit(1);
    }

    public override bool CanUseKillButton(PlayerControl pc)
        => IsSheriffEmpowered(pc) ? Sheriff.IsUseKillButton(pc) : pc.GetAbilityUseLimit() > 0;

    public override void SetKillCooldown(byte id)
    {
        var pc = id.GetPlayer();
        if (pc == null) return;

        Main.AllPlayerKillCooldown[id] = IsSheriffEmpowered(pc)
            ? Sheriff.GetKillCooldown()
            : id.GetAbilityUseLimit() > 0 ? SkillCooldown.GetFloat() : 999f;
    }

    public override bool KnowRoleTarget(PlayerControl seer, PlayerControl target)
    {
        if (seer.IsAnySubRole(x => x.IsConverted()) || target.IsAnySubRole(x => x.IsConverted()))
            return false;
        if (ChiefOfPoliceCanSeePolice.GetBool())
        {
            bool seerPolice = seer.Is(CustomRoles.ChiefOfPolice) || seer.Is(CustomRoles.Sheriff);
            bool targetPolice = target.Is(CustomRoles.ChiefOfPolice) || target.Is(CustomRoles.Sheriff);
            if (seerPolice && targetPolice)
                return true;
        }
        return false;
    }

    public override bool ForcedCheckMurderAsKiller(PlayerControl killer, PlayerControl target)
    {
        if (IsSheriffEmpowered(killer))
            return Sheriff.OnCheckMurderAsKillerStatic(killer, target);

        if (killer.GetAbilityUseLimit() < 1) return false;

        bool suidice = false;
        bool isSuccess = false;

        if (target.IsPlayerCrewmateTeam())
        {
            if (PreventRecruitNonKiller.GetBool() && !target.CanUseKillButton() || target.Is(CustomRoles.Loyal))
            {
                suidice = true;
            }
            else
            {
                killer.RpcRemoveAbilityUse();
                killer.RpcGuardAndKill(target);
                killer.ResetKillCooldown();
                killer.SetKillCooldown();

                target.GetRoleClass()?.OnRemove(target.PlayerId);
                target.RpcChangeRoleBasis(CustomRoles.Sheriff);
                target.RpcSetCustomRole(CustomRoles.Sheriff);
                target.GetRoleClass()?.OnAdd(target.PlayerId);

                target.ResetKillCooldown();
                target.SetKillCooldown(forceAnime: true);

                killer.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.ChiefOfPolice), GetString("SheriffSuccessfullyRecruited")));
                target.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.ChiefOfPolice), GetString("BeSheriffByPolice")));

                Utils.NotifyRoles(killer);
                Utils.NotifyRoles(target);
                isSuccess = true;
            }
        }
        else
        {
            if (!CanRecruitCoven.GetBool() && target.IsPlayerCovenTeam() || !CanRecruitNeutral.GetBool() && target.IsPlayerNeutralTeam() || !CanRecruitImpostor.GetBool() && target.IsPlayerImpostorTeam() || target.IsNeutralApocalypse())
            {
                suidice = true;
            }
            else if (target.Is(CustomRoles.Zombie) || target.Is(CustomRoles.EvilMini) || target.Is(CustomRoles.Loyal))
            {
                suidice = true;
            }
            else
            {
                if (PreventRecruitNonKiller.GetBool() && !target.CanUseKillButton())
                {
                    suidice = true;
                }
                else
                {
                    killer.RpcRemoveAbilityUse();
                    killer.RpcGuardAndKill(target);
                    killer.ResetKillCooldown();
                    killer.SetKillCooldown();

                    target.GetRoleClass()?.OnRemove(target.PlayerId);
                    target.RpcChangeRoleBasis(CustomRoles.Sheriff);
                    target.RpcSetCustomRole(CustomRoles.Sheriff);
                    target.GetRoleClass()?.OnAdd(target.PlayerId);
                    if (Main.PlayerStates[target.PlayerId].IsNecromancer) Main.PlayerStates[target.PlayerId].IsNecromancer = false;
                    if (Main.PlayerStates[target.PlayerId].IsRandomizer) Main.PlayerStates[target.PlayerId].IsRandomizer = false;

                    target.ResetKillCooldown();
                    target.SetKillCooldown(forceAnime: true);

                    killer.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.ChiefOfPolice), GetString("SheriffSuccessfullyRecruited")));
                    target.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.ChiefOfPolice), GetString("BeSheriffByPolice")));

                    Utils.NotifyRoles(killer);
                    Utils.NotifyRoles(target);
                    isSuccess = true;
                }
            }
        }

        if (isSuccess)
        {
            EmpoweredChiefs.Add(killer.PlayerId);
            killer.SetAbilityUseLimit(Sheriff.ShotLimitOpt.GetInt());
            LegacyRpcSenders.SendSyncChiefSheriffState(ModdedPlayerControl.LocalPlayer.NetId, killer.PlayerId, true);
            killer.ResetKillCooldown();
            killer.SetKillCooldown(forceAnime: true);
            Utils.NotifyRoles(killer);
        }

        if (suidice && SuidiceWhenTargetNotKiller.GetBool())
        {
            killer.RpcRemoveAbilityUse();
            killer.SetDeathReason(PlayerState.DeathReason.Misfire);
            killer.SetRealKiller(killer);
            killer.RpcMurderPlayer(killer);
        }
        else if (isSuccess)
        {
            if (PassConverted.GetBool() && killer.IsAnySubRole(x => x.IsConverted() && x is not CustomRoles.Egoist))
            {
                var role = killer.GetCustomSubRoles().FirstOrDefault(x => (x.IsConverted() || x is CustomRoles.Admired) && x is not CustomRoles.Egoist);
                Logger.Info($"Giving addon {role} to {target.GetNameWithRole()}", "ChiefOfPolice");
                target.RpcSetCustomRole(role);
            }
        }
        else
        {
            killer.ResetKillCooldown();
            killer.SetKillCooldown(forceAnime: true);
            killer.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.ChiefOfPolice), GetString("PoliceFailedRecruit")));
            Utils.NotifyRoles(killer);
        }

        return false;
    }
    public override void SetAbilityButtonText(HudManager hud, byte playerId)
    {
        hud.KillButton.OverrideText(GetString(IsSheriffEmpowered(playerId.GetPlayer()) ? "SheriffKillButtonText" : "ChiefOfPoliceKillButtonText"));
    }
    public override Sprite GetKillButtonSprite(PlayerControl player, bool shapeshifting)
        => IsSheriffEmpowered(player) ? CustomButton.Get("Kill") : CustomButton.Get("CoPKill");
}
