using AmongUs.GameOptions;
using BHR.Modules;
using BHR.Roles.Core;
using static BHR.Translator;
using static BHR.Utils;

namespace BHR.Roles.Crewmate;

internal class Archangel : RoleBase
{
    public override CustomRoles Role => CustomRoles.Archangel;
    public override bool IsDesyncRole => true;
    public override CustomRoles ThisRoleBase => CustomRoles.Impostor;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.CrewmateKilling;

    public override void SetKillCooldown(byte id)
        => Main.AllPlayerKillCooldown[id] = 20f;

    public override void ApplyGameOptions(IGameOptions opt, byte playerId)
        => opt.SetVision(true);

    public override bool CanUseKillButton(PlayerControl pc) => true;
    public override bool CanUseImpostorVentButton(PlayerControl pc) => false;

    // Crew Archangel keeps the defining Archangel defense: a direct attacker
    // is killed instead. Voting remains the counterplay.
    public override bool OnCheckMurderAsTarget(PlayerControl killer, PlayerControl target)
    {
        if (killer == null || target == null || !killer.IsAlive())
            return false;

        killer.SetDeathReason(PlayerState.DeathReason.Suicide);
        target.RpcMurderPlayer(killer);
        killer.SetRealKiller(target);
        killer.SetDeathReason(PlayerState.DeathReason.Kill);

        target.Notify(GetString("ArchangelReflected"), time: 2f);
        return false;
    }

    public override bool OnCheckMurderAsKiller(PlayerControl killer, PlayerControl target)
        => target != null && target.IsAlive();
}
