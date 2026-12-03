using AmongUs.GameOptions;
using Hazel;
using BHR.Modules;
using BHR.Modules.Rpc;
using UnityEngine;
using static BHR.Options;
using static BHR.Translator;
using static BHR.Utils;

namespace BHR.Roles.Coven;

internal class Sacrifist : CovenManager
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Sacrifist;
    private const int Id = 30600;
    public override bool IsDesyncRole => true;
    public override CustomRoles ThisRoleBase => CustomRoles.Shapeshifter;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.CovenUtility;
    //==================================================================\\

    private static OptionItem DebuffCooldown {get; set;}
    private static OptionItem DeathsAfterVote {get; set;}
    private static OptionItem NecroReducedCooldown {get; set;}
    private static OptionItem Vision {get; set;}
    private static OptionItem VisionDuration {get; set;}
    private static OptionItem Speed {get; set;}
    private static OptionItem SpeedDuration {get; set;}
    private static OptionItem IncreasedCooldown {get; set;}

    private static byte DebuffID {get; set;} = 10;
    private static float debuffTimer {get; set;}
    private static float maxDebuffTimer {get; set;}
    private static byte randPlayer {get; set;}
    private static readonly Dictionary<byte, float> originalSpeed = [];
    private static readonly Dictionary<byte, NetworkedPlayerInfo.PlayerOutfit> OriginalPlayerSkins = [];
    private static readonly Dictionary<byte, List<byte>> VisionChange = [];




    public override void SetupCustomOption()
    {
        SetupSingleRoleOptions(Id, TabGroup.CovenRoles, CustomRoles.Sacrifist, 1, zeroOne: false);
        DebuffCooldown = FloatOptionItem.Create(Id + 10, "SacrifistDebuffCooldown", new(0f, 180f, 2.5f), 30f, TabGroup.CovenRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Sacrifist])
            .SetValueFormat(OptionFormat.Seconds);
        Vision = FloatOptionItem.Create(Id + 13, "SacrifistVision", new(0f, 5f, 0.25f), 0.5f, TabGroup.CovenRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Sacrifist])
            .SetValueFormat(OptionFormat.Multiplier);
        VisionDuration = FloatOptionItem.Create(Id + 17, "SacrifistVisionDuration", new(0f, 180f, 2.5f), 30f, TabGroup.CovenRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Sacrifist])
            .SetValueFormat(OptionFormat.Seconds);
        Speed = FloatOptionItem.Create(Id + 14, "SacrifistSpeed", new(0f, 5f, 0.25f), 0.5f, TabGroup.CovenRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Sacrifist])
            .SetValueFormat(OptionFormat.Multiplier);
        SpeedDuration = FloatOptionItem.Create(Id + 18, "SacrifistSpeedDuration", new(0f, 180f, 2.5f), 30f, TabGroup.CovenRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Sacrifist])
            .SetValueFormat(OptionFormat.Seconds);
        IncreasedCooldown = FloatOptionItem.Create(Id + 15, "SacrifistIncreasedCooldown", new(0f, 100f, 2.5f), 50f, TabGroup.CovenRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Sacrifist])
            .SetValueFormat(OptionFormat.Percent);
        DeathsAfterVote = IntegerOptionItem.Create(Id + 11, "SacrifistDeathsAfterVote", new(0, 15, 1), 0, TabGroup.CovenRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Sacrifist])
            .SetValueFormat(OptionFormat.Players);
        NecroReducedCooldown = FloatOptionItem.Create(Id + 12, "SacrifistNecroReducedCooldown", new(0f, 100f, 2.5f), 50f, TabGroup.CovenRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Sacrifist])
            .SetValueFormat(OptionFormat.Percent);
    }

    public override void Init()
    {
        DebuffID = 10;
        randPlayer = byte.MaxValue;
        originalSpeed.Clear();
        OriginalPlayerSkins.Clear();
        VisionChange.Clear();
    }
    public override void Add(byte playerId)
    {
        debuffTimer = 0;
        maxDebuffTimer = DebuffCooldown.GetFloat();
        VisionChange[playerId] = [];
    }
    private static void SendRPC(PlayerControl pc)
    {
        var writer = MessageWriter.Get(SendOption.Reliable);
        writer.Write(DebuffID);
        LegacyRpcSenders.SendSyncRoleSkill(PlayerControl.LocalPlayer.NetId, pc.NetId, writer);
    }
    public override void ReceiveRPC(MessageReader reader, PlayerControl pc)
    {
        DebuffID = reader.ReadByte();
    }
    public override bool CanUseImpostorVentButton(PlayerControl pc) => true;

    // Sacrifist shouldn't be able to kill at all but if there's solo Sacrifist the game is unwinnable so they can kill when solo
    public override bool CanUseKillButton(PlayerControl pc) => Main.EnumerateAlivePlayerControls().Count(pc => pc.Is(Custom_Team.Coven)) == 1;
    public override bool OnCheckMurderAsKiller(PlayerControl killer, PlayerControl target)
    {
        if (!CanUseKillButton(killer)) return false;
        if (HasNecronomicon(killer) && (!target.GetCustomRole().IsCovenTeam() || Main.PlayerStates[killer.PlayerId].IsRandomizer || Main.PlayerStates[target.PlayerId].IsRandomizer))
        {
            return true;
        }
        killer.Notify(GetString("CovenDontKillOtherCoven"));
        return false;
    }
    public override void UnShapeShiftButton(PlayerControl shapeshifter)
    {
        var rand = IRandom.Instance;
        DebuffID = (byte)rand.Next(0, 9);
        if (randPlayer == byte.MaxValue)
        {
            randPlayer = Main.EnumerateAlivePlayerControls().Where(x => !x.Is(Custom_Team.Coven) && !x.Is(CustomRoles.Enchanted)).ToList().RandomElement().PlayerId;
        }
        var randPlayerPC = GetPlayerById(randPlayer);
        var sacrifist = shapeshifter.PlayerId;
        if (debuffTimer >= maxDebuffTimer)
        {
            Logger.Info($"{shapeshifter.GetRealName()} Started Sacrifice", "Sacrifist");
            if (HasNecronomicon(shapeshifter))
            {
                shapeshifter.RpcMurderPlayer(shapeshifter);
                shapeshifter.SetRealKiller(shapeshifter);
                shapeshifter.SetDeathReason(PlayerState.DeathReason.Suicide);
                Logger.Info($"{shapeshifter.GetRealName()} Ultimate Sacrifice", "Sacrifist");
                var covList = Main.EnumerateAlivePlayerControls().Where(x => x.Is(Custom_Team.Coven) || x.Is(CustomRoles.Enchanted));
                foreach (var covId in covList.Select(x => x.PlayerId))
                {
                    Main.AllPlayerKillCooldown[covId] -= Main.AllPlayerKillCooldown[covId] * (NecroReducedCooldown.GetFloat() / 100);
                }
                return;
            }
            switch (DebuffID)
            {
                default:
                    break;
                // Change Speed
                case 0:
                    originalSpeed.Remove(randPlayer);
                    originalSpeed.Add(randPlayer, Main.AllPlayerSpeed[randPlayer]);
                    Main.AllPlayerSpeed[randPlayer] = Speed.GetFloat();
                    randPlayerPC.MarkDirtySettings();
                    originalSpeed.Remove(sacrifist);
                    originalSpeed.Add(sacrifist, Main.AllPlayerSpeed[sacrifist]);
                    Main.AllPlayerSpeed[sacrifist] = Speed.GetFloat();
                    shapeshifter.MarkDirtySettings();
                    Logger.Info($"{shapeshifter.GetRealName()} Changed Speed for {randPlayerPC.GetRealName()} and self", "Sacrifist");
                    shapeshifter.Notify(GetString("SacrifistSpeedDebuff"), SpeedDuration.GetFloat());
                    _ = new LateTask(() =>
                    {
                        shapeshifter.Notify(GetString("SacrifistSpeedRevert"));
                        Main.AllPlayerSpeed[randPlayer] = originalSpeed[randPlayer];
                        GetPlayerById(randPlayer).SyncSettings();
                        originalSpeed.Remove(randPlayer);
                        Main.AllPlayerSpeed[sacrifist] = originalSpeed[sacrifist];
                        shapeshifter.SyncSettings();
                        originalSpeed.Remove(sacrifist);
                    }, SpeedDuration.GetFloat(), "Sacrifist Revert Speed");
                    break;
                // Change Vision
                case 1:
                    VisionChange[sacrifist].Add(sacrifist);
                    VisionChange[sacrifist].Add(randPlayer);
                    shapeshifter.Notify(GetString("SacrifistVisionDebuff"), VisionDuration.GetFloat());
                    _ = new LateTask(() =>
                    {
                        VisionChange[sacrifist].Remove(sacrifist);
                        VisionChange[sacrifist].Remove(randPlayer);
                        DebuffID = 10;
                        shapeshifter.Notify(GetString("SacrifistVisionRevert"), 5f);
                    }, VisionDuration.GetFloat(), "Sacrifist Revert Vision");
                    break;
                // Change Cooldown
                case 2:
                    Main.AllPlayerKillCooldown[randPlayer] += Main.AllPlayerKillCooldown[randPlayer] * (IncreasedCooldown.GetFloat() / 100);
                    Main.AllPlayerKillCooldown[sacrifist] += Main.AllPlayerKillCooldown[sacrifist] * (IncreasedCooldown.GetFloat() / 100);
                    maxDebuffTimer += maxDebuffTimer * (IncreasedCooldown.GetFloat() / 100);
                    Logger.Info($"{shapeshifter.GetRealName()} Changed Cooldown for {randPlayerPC.GetRealName()} and self", "Sacrifist");
                    shapeshifter.Notify(GetString("SacrifistCooldownDebuff"), 5f);
                    break;
                // Cant Fix Sabotage (not coding allat, just give them Fool)
                case 3:
                    shapeshifter.RpcSetCustomRole(CustomRoles.Fool);
                    randPlayerPC.RpcSetCustomRole(CustomRoles.Fool);
                    Logger.Info($"{shapeshifter.GetRealName()} Gave Fool to {randPlayerPC.GetRealName()} and self", "Sacrifist");
                    shapeshifter.Notify(GetString("SacrifistFoolDebuff"), 5f);
                    break;
                // Make one of them call a meeting
                case 4:
                    shapeshifter.Notify(GetString("SacrifistMeetingDebuff"), 15f);
                    _ = new LateTask(() =>
                    {
                        switch (rand.Next(0, 2))
                        {
                            case 0:
                                randPlayerPC.NoCheckStartMeeting(null);
                                Logger.Info($"{shapeshifter.GetRealName()} Made Self Call meeting", "Sacrifist");
                                break;
                            case 1:
                                GetPlayerById(sacrifist).NoCheckStartMeeting(null);
                                Logger.Info($"{shapeshifter.GetRealName()} Made {randPlayerPC.GetRealName()} call meeting", "Sacrifist");
                                break;
                        }
                    }, 2f, "Sacrifist Call Meeting");
                    break;
                // Can't Report
                case 5:
                    ReportDeadBodyPatch.CanReport[randPlayer] = false;
                    ReportDeadBodyPatch.CanReport[sacrifist] = false;
                    Logger.Info($"{shapeshifter.GetRealName()} Made {randPlayerPC.GetRealName()} and self unable to report", "Sacrifist");
                    shapeshifter.Notify(GetString("SacrifistReportDebuff"), 5f);
                    break;
                // Reset Tasks
                case 6:
                    randPlayerPC.RpcResetTasks();
                    shapeshifter.RpcResetTasks();
                    shapeshifter.Notify(GetString("SacrifistTasksDebuff"), 5f);
                    Logger.Info($"{shapeshifter.GetRealName()} Made {randPlayerPC.GetRealName()} and self reset tasks", "Sacrifist");
                    break;
                // Swap Skins
                case 7:
                    var temp = new NetworkedPlayerInfo.PlayerOutfit()
                    .Set(shapeshifter.GetRealName(), shapeshifter.CurrentOutfit.ColorId, shapeshifter.CurrentOutfit.HatId, shapeshifter.CurrentOutfit.SkinId, shapeshifter.CurrentOutfit.VisorId, shapeshifter.CurrentOutfit.PetId, shapeshifter.CurrentOutfit.NamePlateId);
                    OriginalPlayerSkins.Add(shapeshifter.PlayerId, Camouflage.PlayerSkins[shapeshifter.PlayerId]);
                    Camouflage.PlayerSkins[shapeshifter.PlayerId] = temp;
                    shapeshifter.SetNewOutfit(randPlayerPC.CurrentOutfit, setName: true, setNamePlate: true);

                    OriginalPlayerSkins.Add(randPlayer, Camouflage.PlayerSkins[randPlayer]);
                    Camouflage.PlayerSkins[randPlayer] = randPlayerPC.CurrentOutfit;
                    randPlayerPC.SetNewOutfit(temp, setName: true, setNamePlate: true);
                    shapeshifter.Notify(GetString("SacrifistSwapSkinsDebuff"), 5f);
                    Logger.Info($"{shapeshifter.GetRealName()} swapped outfit with {randPlayerPC.GetRealName()}", "Sacrifist");
                    break;
                // Swap Sacrifist and Target
                case 8:
                    _ = new LateTask(() =>
                    {
                        var randPlayerPC = GetPlayerById(randPlayer);
                        if (shapeshifter.CanBeTeleported() && randPlayerPC.CanBeTeleported())
                        {
                            var originPs = randPlayerPC.GetCustomPosition();
                            randPlayerPC.RpcTeleport(shapeshifter.GetCustomPosition());
                            shapeshifter.RpcTeleport(originPs);

                            shapeshifter.RPCPlayCustomSound("Teleport");
                            randPlayerPC.RPCPlayCustomSound("Teleport");
                        }
                        else
                        {
                            shapeshifter.Notify(ColorString(GetRoleColor(CustomRoles.Sacrifist), GetString("ErrorTeleport")));
                        }
                    }, 0.01f, "Sacrifist Swap");
                    Logger.Info($"{shapeshifter.GetRealName()} Will Swap with {randPlayerPC.GetRealName()} 5s after exiting vent", "Sacrifist");
                    shapeshifter.Notify(GetString("SacrifistSwapDebuff"), 15f);
                    break;
            }
            SendRPC(shapeshifter);
            debuffTimer = 0;
        }
    }
    public override void OnReportDeadBody(PlayerControl reporter, NetworkedPlayerInfo target)
    {
        if (_Player == null) return;
        if (randPlayer == byte.MaxValue) return;
        var sacrifist = _Player.PlayerId;
        DebuffID = 10;

        ReportDeadBodyPatch.CanReport[randPlayer] = true;
        GetPlayerById(randPlayer).ResetKillCooldown();
        if (OriginalPlayerSkins.ContainsKey(randPlayer))
        {
            Camouflage.PlayerSkins[randPlayer] = OriginalPlayerSkins[randPlayer];

            if (!Camouflage.IsCamouflage)
            {
                PlayerControl pc =
                    Main.EnumerateAlivePlayerControls().FirstOrDefault(a => a.PlayerId == randPlayer);

                pc.SetNewOutfit(OriginalPlayerSkins[randPlayer], setName: true, setNamePlate: true);
            }
        }
        randPlayer = byte.MaxValue;
        Logger.Info($"Resetting Debuffs for Affected player", "Sacrifist");


        ReportDeadBodyPatch.CanReport[sacrifist] = true;
        _Player.ResetKillCooldown();
        maxDebuffTimer = DebuffCooldown.GetFloat();
        if (OriginalPlayerSkins.ContainsKey(sacrifist))
        {
            Camouflage.PlayerSkins[sacrifist] = OriginalPlayerSkins[sacrifist];

            if (!Camouflage.IsCamouflage)
            {
                PlayerControl pc =
                    Main.EnumerateAlivePlayerControls().FirstOrDefault(a => a.PlayerId == sacrifist);

                pc.SetNewOutfit(OriginalPlayerSkins[sacrifist], setName: true, setNamePlate: true);
            }
        }
        Logger.Info($"Resetting Debuffs for Sacrifist", "Sacrifist");
    }
    public static void SetVision(PlayerControl player, IGameOptions opt)
    {
        if (VisionChange.Any(a => a.Value.Contains(player.PlayerId) &&
           Main.EnumerateAlivePlayerControls().Any(b => b.PlayerId == a.Key)))
        {
            opt.SetVision(false);
            opt.SetFloat(FloatOptionNames.CrewLightMod, Vision.GetFloat());
            opt.SetFloat(FloatOptionNames.ImpostorLightMod, Vision.GetFloat());
        }
    }
    public override void AfterMeetingTasks()
    {
        debuffTimer = 0;
    }
    public override string GetLowerText(PlayerControl seer, PlayerControl seen = null, bool isForMeeting = false, bool isForHud = false)
    {
        return GetString("SacrifistDebuffCooldown") + ": " + string.Format("{0:f0}", debuffTimer) + "s / " + string.Format("{0:f0}", maxDebuffTimer) + "s";
    }
    public override void OnFixedUpdate(PlayerControl player, bool lowLoad, long nowTime, int timerLowLoad)
    {
        if (debuffTimer < maxDebuffTimer)
        {
            debuffTimer += Time.fixedDeltaTime;
        }
    }
    public override void OnPlayerExiled(PlayerControl player, NetworkedPlayerInfo exiled)
    {
        if (exiled == null) return;
        if (exiled != _Player) return;

        List<PlayerControl> killPotentials = [];
        var votedForExiled = MeetingHud.Instance.playerStates.Where(a => a.VotedForId == exiled.PlayerId && a.PlayerId != exiled.PlayerId).ToArray();
        foreach (var playerVote in votedForExiled)
        {
            var crewPlayer = Main.EnumeratePlayerControls().FirstOrDefault(a => a.PlayerId == playerVote.PlayerId);
            if (crewPlayer == null || crewPlayer.GetCustomRole().IsCoven() || crewPlayer.GetCustomRole().IsTNA()) return;
            killPotentials.Add(crewPlayer);
        }
        if (killPotentials.Count == 0) return;

        List<byte> killPlayers = [];

        for (int i = 0; i < DeathsAfterVote.GetInt(); i++)
        {
            if (killPotentials.Count == 0) break;

            PlayerControl target = killPotentials.RandomElement();
            target.SetRealKiller(_Player);
            killPlayers.Add(target.PlayerId);
            killPotentials.Remove(target);
        }

        CheckForEndVotingPatch.TryAddAfterMeetingDeathPlayers(PlayerState.DeathReason.Retribution, [.. killPlayers]);
    }
    public override void SetAbilityButtonText(HudManager hud, byte playerId)
    {
        if (HasNecronomicon(playerId))
        {
            hud.AbilityButton.OverrideText(GetString("SacrifistNecroShapeshiftButton"));
        }
        else
        {
            hud.AbilityButton.OverrideText(GetString("SacrifistShapeshiftButton"));
        }
    }
}

