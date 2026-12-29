using AmongUs.GameOptions;
using BHR.Modules;
using BHR.Roles.Core;

namespace BHR.Roles.Crewmate;

internal class Ivincible : RoleBase
{
    public override CustomRoles Role => CustomRoles.Invincible;
    public override bool IsDesyncRole => true;
    public override CustomRoles ThisRoleBase => CustomRoles.Impostor;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.CrewmateKilling;

    public override void SetKillCooldown(byte id)
        => Main.AllPlayerKillCooldown[id] = 15f;

    public override void ApplyGameOptions(IGameOptions opt, byte playerId)
        => opt.SetVision(true);

    public override bool CanUseKillButton(PlayerControl pc) => pc != null && pc.IsAlive();
    public override bool CanUseImpostorVentButton(PlayerControl pc) => false;

    public override bool OnCheckMurderAsTarget(PlayerControl killer, PlayerControl target)
        => killer != null && target != null;

    public override bool OnCheckMurderAsKiller(PlayerControl killer, PlayerControl target)
        => killer != null && target != null && target.IsAlive();
}
