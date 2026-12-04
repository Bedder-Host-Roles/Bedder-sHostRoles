using AmongUs.GameOptions;
using BHR.Modules;
using BHR.Roles.Core;
using static BHR.Options;
using static BHR.Translator;
using static BHR.Utils;

namespace BHR.Roles.Impostor;

internal class Twister : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Twister;
    private const int Id = 5700;
    public static bool HasEnabled => CustomRoleManager.HasEnabled(CustomRoles.Twister);
    public override CustomRoles ThisRoleBase => CustomRoles.Shapeshifter;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.ImpostorHindering;
    //==================================================================\\

    private static OptionItem ShapeshiftCooldown {get; set;}
    private static OptionItem ShapeshiftDuration {get; set;}
    private static OptionItem HideTwistedPlayerNames {get; set;}

    private static readonly HashSet<byte> changePositionPlayers = [];

    public override void SetupCustomOption()
    {
        SetupRoleOptions(Id, TabGroup.ImpostorRoles, CustomRoles.Twister);
        ShapeshiftCooldown = FloatOptionItem.Create(Id + 10, "TwisterCooldown", new(1f, 180f, 1f), 20f, TabGroup.ImpostorRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Twister])
            .SetValueFormat(OptionFormat.Seconds);
        ShapeshiftDuration = FloatOptionItem.Create(Id + 11, GeneralOption.ShapeshifterBase_ShapeshiftDuration, new(1f, 999f, 1f), 10f, TabGroup.ImpostorRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Twister])
                .SetValueFormat(OptionFormat.Seconds);
        HideTwistedPlayerNames = BooleanOptionItem.Create(Id + 12, "TwisterHideTwistedPlayerNames", true, TabGroup.ImpostorRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Twister]);
    }
    public override void Init()
    {
        changePositionPlayers.Clear();
    }

    public override void ApplyGameOptions(IGameOptions opt, byte playerId)
    {
        AURoleOptions.ShapeshifterCooldown = ShapeshiftCooldown.GetFloat();
        AURoleOptions.ShapeshifterDuration = ShapeshiftDuration.GetFloat();
    }
    public override bool OnShapeshift(PlayerControl shapeshifter, PlayerControl target, bool IsAnimate, bool shapeshifting)
    {
        // When is force revert shapeshift
        if (shapeshifter.PlayerId == target.PlayerId && !IsAnimate) return false;

        changePositionPlayers.Clear();

        changePositionPlayers.Add(shapeshifter.PlayerId);

        foreach (var pc in Main.EnumerateAlivePlayerControls())
        {
            if (changePositionPlayers.Contains(pc.PlayerId) || !pc.CanBeTeleported())
            {
                continue;
            }

            var filtered = Main.EnumerateAlivePlayerControls().Where(a =>
                a.CanBeTeleported() && a.PlayerId != pc.PlayerId && !changePositionPlayers.Contains(a.PlayerId)).ToList();

            if (filtered.Count == 0) return false;

            var tar = filtered.RandomElement();
            changePositionPlayers.Add(tar.PlayerId);
            changePositionPlayers.Add(pc.PlayerId);

            pc.RPCPlayCustomSound("Teleport");
            tar.RPCPlayCustomSound("Teleport");

            var originPs = tar.GetCustomPosition();
            tar.RpcTeleport(pc.GetCustomPosition());
            pc.RpcTeleport(originPs);

            if (!HideTwistedPlayerNames.GetBool())
            {
                tar.Notify(ColorString(GetRoleColor(CustomRoles.Twister), string.Format(GetString("TeleportedByTransporter"), pc.GetRealName())));
                pc.Notify(ColorString(GetRoleColor(CustomRoles.Twister), string.Format(GetString("TeleportedByTransporter"), tar.GetRealName())));
            }
        }
        return false;
    }

    public override void SetAbilityButtonText(HudManager hud, byte playerId)
    {
        hud.AbilityButton?.OverrideText(GetString("TwisterButtonText"));
    }
}
