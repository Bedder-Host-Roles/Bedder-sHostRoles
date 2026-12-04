using AmongUs.GameOptions;
using Hazel;
using BHR.Modules;
using BHR.Modules.Rpc;
using UnityEngine;
using static BHR.Translator;

namespace BHR.Roles.Impostor;

internal class Fireworker : RoleBase
{
    [Obfuscation(Exclude = true)]
    [System.Flags]
    private enum FireworkerStates
    {
        Initial = 1,
        SettingFireworker = 2,
        WaitTime = 4,
        ReadyFire = 8,
        FireEnd = 16,
        CanUseKill = Initial | FireEnd
    }
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Fireworker;
    [Obfuscation(Exclude = true)]
    private const int Id = 3200;
    public override bool UsesCNOs => true;
    public override CustomRoles ThisRoleBase => CustomRoles.Shapeshifter;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.ImpostorSupport;
    //==================================================================\\
    public override Sprite GetAbilityButtonSprite(PlayerControl player, bool shapeshifting) => nowFireworkerCount[player.PlayerId] == 0 ? CustomButton.Get("FireworkD") : CustomButton.Get("FireworkP");

    private static OptionItem FireworkerCount {get; set;}
    private static OptionItem FireworkerRadius {get; set;}
    private static OptionItem CanKill {get; set;}
    private static OptionItem PlaceCooldown {get; set;}

    private static readonly Dictionary<byte, int> nowFireworkerCount = [];
    private static readonly Dictionary<byte, HashSet<Vector3>> FireworkerPosition = [];
    private static readonly Dictionary<byte, FireworkerStates> state = [];
    private static readonly Dictionary<byte, int> FireworkerBombKill = [];
    private readonly List<Firework> Fireworks = [];

    private static int fireworkerCount {get; set;} = 1;
    private static float fireworkerRadius {get; set;} = 1;

    public override void SetupCustomOption()
    {
        Options.SetupRoleOptions(Id, TabGroup.ImpostorRoles, CustomRoles.Fireworker);
        PlaceCooldown = FloatOptionItem.Create(Id + 9, GeneralOption.AbilityCooldown, new(1f, 180f, 0.5f), 15f, TabGroup.ImpostorRoles, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Fireworker])
            .SetValueFormat(OptionFormat.Seconds);
        FireworkerCount = IntegerOptionItem.Create(Id + 10, "FireworkerMaxCount", new(1, 20, 1), 3, TabGroup.ImpostorRoles, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Fireworker])
            .SetValueFormat(OptionFormat.Pieces);
        FireworkerRadius = FloatOptionItem.Create(Id + 11, "FireworkerRadius", new(0.5f, 5f, 0.5f), 2f, TabGroup.ImpostorRoles, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Fireworker])
            .SetValueFormat(OptionFormat.Multiplier);
        CanKill = BooleanOptionItem.Create(Id + 12, GeneralOption.CanKill, false, TabGroup.ImpostorRoles, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Fireworker]);
    }

    public override void Init()
    {
        nowFireworkerCount.Clear();
        FireworkerPosition.Clear();
        state.Clear();
        FireworkerBombKill.Clear();

        fireworkerCount = FireworkerCount.GetInt();
        fireworkerRadius = FireworkerRadius.GetFloat();
    }

    public override void Add(byte playerId)
    {
        nowFireworkerCount[playerId] = fireworkerCount;
        FireworkerPosition[playerId] = [];
        state.TryAdd(playerId, FireworkerStates.Initial);
        FireworkerBombKill[playerId] = 0;
    }

    private static void SendRPC(byte playerId)
    {
        Logger.Info($"Player{playerId}:SendRPC nowFireworkerCount:{nowFireworkerCount[playerId]} state:{state[playerId]}", "Fireworker");
        RoleRpcs.SendFireworkerState(PlayerControl.LocalPlayer.NetId, playerId, nowFireworkerCount[playerId], (int)state[playerId]);
    }

    public static void ReceiveRPC(MessageReader msg)
    {
        var playerId = msg.ReadByte();
        nowFireworkerCount[playerId] = msg.ReadInt32();
        state[playerId] = (FireworkerStates)msg.ReadInt32();
        Logger.Info($"Player{playerId}:ReceiveRPC", "Fireworker");
    }

    public override void ApplyGameOptions(IGameOptions opt, byte playerId)
    {
        AURoleOptions.ShapeshifterCooldown = PlaceCooldown.GetFloat();
    }

    public override bool CanUseKillButton(PlayerControl pc)
    {
        if (!state.ContainsKey(pc.PlayerId) || !pc.IsAlive()) return false;

        var canUse = false;
        if ((state[pc.PlayerId] & FireworkerStates.CanUseKill) != 0)
        {
            canUse = true;
        }
        if (CanKill.GetBool())
        {
            canUse = true;
        }
        return canUse;
    }

    public override void UnShapeShiftButton(PlayerControl shapeshifter)
    {
        Logger.Info($"Fireworker ShapeShift", "Fireworker");

        var shapeshifterId = shapeshifter.PlayerId;
        switch (state[shapeshifterId])
        {
            case FireworkerStates.Initial:
            case FireworkerStates.SettingFireworker:
                Logger.Info("One firework set up", "Fireworker");

                FireworkerPosition[shapeshifterId].Add(shapeshifter.transform.position);
                Fireworks.Add(new(shapeshifter.GetCustomPosition(), [.. Main.EnumeratePlayerControls().Where(x => x.GetCountTypes() == CountTypes.Impostor).Select(x => x.PlayerId)], _state.PlayerId));
                nowFireworkerCount[shapeshifterId]--;
                if (nowFireworkerCount[shapeshifterId] == 0)
                {
                    state[shapeshifterId] = Main.AliveImpostorCount <= 1 ? FireworkerStates.ReadyFire : FireworkerStates.WaitTime;
                }
                else
                {
                    state[shapeshifterId] = FireworkerStates.SettingFireworker;
                }

                shapeshifter.Notify(GetString("RejectShapeshift.AbilityWasUsed"), time: 2f);
                break;

            case FireworkerStates.ReadyFire:
                Logger.Info("Blowing up fireworks", "Fireworker");
                bool suicide = false;
                Fireworks.Do(x => x.Despawn());
                Fireworks.Clear();
                foreach (var player in Main.EnumerateAlivePlayerControls())
                {
                    foreach (var pos in FireworkerPosition[shapeshifterId].ToArray())
                    {
                        var dis = Utils.GetDistance(pos, player.transform.position);
                        if (dis > fireworkerRadius) continue;
                        if (player.IsTransformedNeutralApocalypse()) continue;

                        if (player == shapeshifter)
                        {
                            suicide = true;
                        }
                        else
                        {
                            player.SetDeathReason(PlayerState.DeathReason.Bombed);
                            player.RpcMurderPlayer(player);
                            player.SetRealKiller(shapeshifter);
                        }
                    }
                }
                if (suicide)
                {
                    var totalAlive = Main.AllAlivePlayerControls.Count;
                    if (totalAlive != 1)
                    {
                        shapeshifterId.SetDeathReason(PlayerState.DeathReason.Misfire);
                        shapeshifter.RpcMurderPlayer(shapeshifter);
                    }
                    shapeshifter.MarkDirtySettings();
                }
                state[shapeshifterId] = FireworkerStates.FireEnd;
                break;
        }
        SendRPC(shapeshifterId);
        Utils.NotifyRoles(ForceLoop: true);
    }

    public override string GetLowerText(PlayerControl seer, PlayerControl seen = null, bool isForMeeting = false, bool isForHud = false)
    {
        string retText = string.Empty;
        var seerId = seer.PlayerId;
        if (seer == null || !seer.IsAlive()) return retText;
        if (!state.ContainsKey(seerId)) return retText;

        if (state[seer.PlayerId] == FireworkerStates.WaitTime && Main.AliveImpostorCount <= 1)
        {
            Logger.Info("Ready to blow up", "Fireworker");
            state[seerId] = FireworkerStates.ReadyFire;
            SendRPC(seerId);
            Utils.NotifyRoles(SpecifySeer: seer);
        }
        switch (state[seerId])
        {
            case FireworkerStates.Initial:
            case FireworkerStates.SettingFireworker:
                retText = string.Format(GetString("FireworkerPutPhase"), nowFireworkerCount[seerId]);
                break;
            case FireworkerStates.WaitTime:
                retText = GetString("FireworkerWaitPhase");
                break;
            case FireworkerStates.ReadyFire:
                retText = GetString("FireworkerReadyFirePhase");
                break;
            case FireworkerStates.FireEnd:
                break;
        }
        return retText;
    }

    public override void SetAbilityButtonText(HudManager hud, byte playerId)
    {
        if (state[playerId] == FireworkerStates.ReadyFire)
            hud.AbilityButton.OverrideText(GetString("FireworkerExplosionButtonText"));
        else
            hud.AbilityButton.OverrideText(GetString("FireworkerInstallAtionButtonText"));
    }
}
