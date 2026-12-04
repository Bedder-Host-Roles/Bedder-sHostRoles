using AmongUs.GameOptions;
using BHR.Modules;
using BHR.Roles.Core;
using UnityEngine;
using static BHR.Translator;

namespace BHR.Roles.Neutral;

internal class Pursuer : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Pursuer;
    private const int Id = 13400;
    public static bool HasEnabled => CustomRoleManager.HasEnabled(CustomRoles.Pursuer);
    public override bool IsDesyncRole => true;
    public override CustomRoles ThisRoleBase => CustomRoles.Impostor;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.NeutralBenign;
    //==================================================================\\

    private static OptionItem PursuerSkillCooldown {get; set;}
    private static OptionItem PursuerSkillLimitTimes {get; set;}

    private readonly HashSet<byte> notActiveList = [];
    private readonly HashSet<byte> clientList = [];

    public override void SetupCustomOption()
    {
        Options.SetupRoleOptions(Id, TabGroup.NeutralRoles, CustomRoles.Pursuer);
        PursuerSkillCooldown = FloatOptionItem.Create(Id + 10, GeneralOption.AbilityCooldown, new(2.5f, 180f, 2.5f), 20f, TabGroup.NeutralRoles, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Pursuer])
            .SetValueFormat(OptionFormat.Seconds);
        PursuerSkillLimitTimes = IntegerOptionItem.Create(Id + 11, GeneralOption.SkillLimitTimes, new(1, 20, 1), 2, TabGroup.NeutralRoles, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Pursuer])
            .SetValueFormat(OptionFormat.Times);
    }
    public override void Init()
    {
        notActiveList.Clear();
    }
    public override void Add(byte playerId)
    {
        playerId.SetAbilityUseLimit(PursuerSkillLimitTimes.GetInt());
    }
    public override bool CanUseKillButton(PlayerControl pc) => CanUseKillButton(pc.PlayerId);
    private static bool CanUseKillButton(byte playerId) => !Main.PlayerStates[playerId].IsDead && playerId.GetAbilityUseLimit() > 0;

    public override void SetKillCooldown(byte id) => Main.AllPlayerKillCooldown[id] = CanUseKillButton(id) ? PursuerSkillCooldown.GetFloat() : 300f;
    public override void ApplyGameOptions(IGameOptions opt, byte playerId) => opt.SetVision(true);
    private bool IsClient(byte playerId) => clientList.Contains(playerId);
    private bool CanBeClient(PlayerControl pc) => pc != null && pc.IsAlive() && !GameStates.IsMeeting && !IsClient(pc.PlayerId);
    private bool CanSeel() => _Player?.PlayerId.GetAbilityUseLimit() > 0;
    public override bool OnCheckMurderAsKiller(PlayerControl killer, PlayerControl target)
    {
        if (killer == null || target == null || !killer.Is(CustomRoles.Pursuer)) return false;
        if (target.Is(CustomRoles.SerialKiller)) return false;
        if (!(CanBeClient(target) && CanSeel())) return false;

        killer.RpcRemoveAbilityUse();

        if (target.Is(CustomRoles.KillingMachine))
        {
            Logger.Info("target is Killing Machine, ability used count reduced, but target will not die", "Purser");
            return false;
        }
        if (target.IsTransformedNeutralApocalypse())
        {
            Logger.Info("target is Transformed Neutral Apocalypse, ability used count reduced, but target will not die", "Deceiver");
            return false;
        }

        clientList.Add(target.PlayerId);

        if (!Options.DisableShieldAnimations.GetBool())
            killer.RpcGuardAndKill(killer);

        notActiveList.Add(killer.PlayerId);

        killer.SetKillCooldown();
        killer.RPCPlayCustomSound("Bet");

        Utils.NotifyRoles(SpecifySeer: killer);
        Logger.Info($"Counterfeiters {killer.GetRealName()} sell counterfeits to {target.GetRealName()}", "Pursuer");
        return false;
    }
    public override bool CheckMurderOnOthersTarget(PlayerControl killer, PlayerControl target)  // Target of Pursuer attempt to murder someone
    {
        if (!IsClient(killer.PlayerId) || notActiveList.Contains(killer.PlayerId)) return false;

        byte cfId = byte.MaxValue;
        foreach (var cf in clientList)
            if (cf == killer.PlayerId) cfId = cf;

        if (cfId == byte.MaxValue) return false;

        var realKiller = Utils.GetPlayerById(cfId);
        var tar = killer;
        if (realKiller == null) return false;
        if (tar.GetCustomRole() is not CustomRoles.SerialKiller or CustomRoles.Pursuer or CustomRoles.Deputy or CustomRoles.Deceiver or CustomRoles.Poisoner)
        {
            tar.SetDeathReason(PlayerState.DeathReason.Misfire);
            tar.RpcMurderPlayer(tar);
            tar.SetRealKiller(realKiller);
        }

        return true;
    }
    public override void SetAbilityButtonText(HudManager hud, byte playerId)
    {
        hud.KillButton.OverrideText(GetString("PursuerButtonText"));
    }
    public override Sprite GetKillButtonSprite(PlayerControl player, bool shapeshifting) => CustomButton.Get("Pursuer");
}
