using AmongUs.GameOptions;
using Hazel;
using InnerNet;
using System;
using System.Threading.Tasks;
using BHR.Modules;
using BHR.Modules.Rpc;
using BHR.Patches;
using BHR.Roles.AddOns.Common;
using BHR.Roles.AddOns.Impostor;
using BHR.Roles.Core;
using BHR.Roles.Coven;
using BHR.Roles.Crewmate;
using BHR.Roles.Impostor;
using BHR.Roles.Neutral;
using static BHR.Translator;

namespace BHR;


[Obfuscation(Exclude = true)]
public enum CustomRPC : byte // 182/255 USED
{
    // RpcCalls can increase with each AU version
    // On version 2024.6.18 the last id in RpcCalls: 65

    // Adding Role rpcs that overrides BHR section and changing BetterCheck will be rejected
    // Sync Role Skill can be used under most cases so you should not make a new rpc unless it's necessary
    // NOTE: Set RPC's that are spammed to "ExtendedPlayerControl.RpcSendOption" to prevent kick due innersloth anti-cheat

    VersionCheck = 80,
    RequestRetryVersionCheck,
    SyncCustomSettings,
    SetDeathReason,
    EndGame,
    PlaySound,
    SetCustomRole,

    // BHR
    AntiBlackout,
    SetRealKiller,
    PlayCustomSound,
    SetKillTimer,
    SyncAllPlayerNames,
    SyncNameNotify,
    ShowPopUp,
    KillFlash,
    DumpLog,
    SetNameColorData,
    KNChat = 119, // Kill network chat, may conflicts with judge and guess calls
    GuessKill,
    // Judge,
    Guess,
    CouncillorJudge,
    NemesisRevenge,
    RetributionistRevenge,
    SyncLobbyTimer,
    SyncPlayerSetting,
    ShowChat,
    SyncShieldPersonDiedFirst,
    RemoveSubRole,
    FixModdedClientCNO,
    SyncGeneralOptions,
    SyncSpeedPlayer,
    Arrow,
    NotificationPopper,
    SyncDeadPassedMeetingList,
    SyncAbilityUseLimit,
    PlayGuardAndKill,
    RequestCommandProcessing,

    //Roles 
    SyncRoleSkill,
    SetBountyTarget,
    SyncPuppet,
    SetKillOrSpell,
    SetDousedPlayer,
    DoSpell,
    DoHex,
    SniperSync,
    // SetLoversPlayers,
    SetLoverPairs,

    // BetterAmongUs (BAU) RPC, This is sent to allow other BAU users know who's using BAU!
    BetterCheck = 150,

    SendFireworkerState,
    SetCurrentDousingTarget,
    SetEvilTrackerTarget,

    SetDrawPlayer,
    SetCrewpostorTasksDone,
    SetCurrentDrawTarget,
    SyncJailerData,
    SetInspectorLimit,
    KeeperRPC,
    SetAlchemistTimer,
    UndertakerLocationSync,
    LightningSetGhostPlayer,
    SetConsigliere,
    SetGreedy,
    SetInquisitor,
    BenefactorRPC,
    SetSwapperVotes,
    SetMarkedPlayer,
    PresidentEnd,
    PresidentReveal,
    SetInvestgatorLimit,
    SetOverseerRevealedPlayer,
    SetOverseerTimer,
    SetChameleonTimer,
    SyncAdmiredList,
    DictatorRPC,
    Necronomicon,
    ExorcistExorcise,
    RequestSendMessage,

    //FFA
    SyncFFAPlayer,
    SyncFFANameNotify,
    //Speed run
    SyncSpeedRunStates,
    RCXDState,
    StonerJointFlash,
}
[Obfuscation(Exclude = true)]
public enum Sounds
{
    KillSound,
    TaskComplete,
    TaskUpdateSound,
    ImpTransform,
    SabotageSound,

    Test,
}
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.ShouldProcessRpc))]
class ShouldProcessRpcPatch
{
    /*
     * Sinse stupid AU code added check process rpc for outfit players, so need patch this
     * Always return true because the check is absolutely pointless
     */
    public static bool Prefix(PlayerControl __instance, RpcCalls rpc, byte sequenceId, ref bool __result)
    {
        if (rpc is RpcCalls.SetSkinStr)
            Logger.Info($"Player Id: {__instance.PlayerId} - Old skin sequenceId {__instance.Data.DefaultOutfit.SkinSequenceId} - New skin sequenceId {sequenceId}", "ShouldProcessRpc");

        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.HandleRoleRpc))]
class HandleRoleRpcPatch
{
    public static bool Prefix(PlayerControl __instance, byte callId)
    {
        // Player data not initialized yet (early join) — skip to avoid vanilla NRE
        if (__instance.Data == null || __instance.Data.Role == null) return false;
        // Modded RPC ids must not reach vanilla role handlers
        if (callId >= (byte)CustomRPC.VersionCheck) return false;
        return true;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.HandleRpc))]
internal class RPCHandlerPatch
{
    public static bool TrustedRpc(byte id)
    => (CustomRPC)id is CustomRPC.VersionCheck
        or CustomRPC.RequestRetryVersionCheck
        or CustomRPC.AntiBlackout
        or CustomRPC.RequestCommandProcessing
        // or CustomRPC.Judge
        or CustomRPC.ExorcistExorcise
        or CustomRPC.CouncillorJudge
        or CustomRPC.NemesisRevenge
        or CustomRPC.RetributionistRevenge
        or CustomRPC.Guess
        or CustomRPC.GuessKill
        or CustomRPC.PresidentEnd
        or CustomRPC.SetSwapperVotes
        or CustomRPC.DumpLog
        or CustomRPC.BetterCheck
        or CustomRPC.DictatorRPC
        or CustomRPC.RequestSendMessage;
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] byte callId, [HarmonyArgument(1)] MessageReader reader)
    {
        var rpcType = (RpcCalls)callId;
        MessageReader subReader = MessageReader.Get(reader);
        try
        {
            if (EAC.PlayerControlReceiveRpc(__instance, callId, reader))
            {
                subReader.Recycle();
                return false;
            }
            Logger.Info($"{__instance?.Data?.PlayerId}({(__instance.IsHost() ? "Host" : __instance?.Data?.PlayerName)}):{callId}({RPC.GetRpcName(callId)})", "ReceiveRPC");
            switch (rpcType)
            {
                case RpcCalls.SetName: //SetNameRPC
                    subReader.ReadUInt32();
                    string name = subReader.ReadString();
                    if (subReader.BytesRemaining > 0 && subReader.ReadBoolean())
                    {
                        subReader.Recycle();
                        return false;
                    }
                    Logger.Info("RPC Set Name For Player: " + __instance.GetNameWithRole() + " => " + name, "SetName");
                    break;
                case RpcCalls.SetRole: //SetRoleRPC
                    var role = (RoleTypes)subReader.ReadUInt16();
                    var canOverriddenRole = subReader.ReadBoolean();
                    Logger.Info("RPC Set Role For Player: " + __instance.GetRealName() + " => " + role + " CanOverrideRole: " + canOverriddenRole, "SetRole");
                    break;
                case RpcCalls.SendChat: // Free chat
                    var text = subReader.ReadString();
                    Logger.Info($"{__instance.GetNameWithRole().RemoveHtmlTags()}:{text}", "ReceiveChat");
                    ChatCommands.OnReceiveChat(__instance, text, out var canceled);
                    if (canceled) return false;
                    break;
                case RpcCalls.SendQuickChat:
                    Logger.Info($"{__instance.GetNameWithRole().RemoveHtmlTags()}:Some message from quick chat", "ReceiveChat");
                    ChatCommands.OnReceiveChat(__instance, "Some message from quick chat", out var canceledQuickChat);
                    if (canceledQuickChat) return false;
                    break;
                case RpcCalls.StartMeeting:
                    var p = Utils.GetPlayerById(subReader.ReadByte());
                    Logger.Info($"{__instance.GetNameWithRole()} => {p?.GetNameWithRole() ?? "null"}", "StartMeeting");
                    break;
            }
            if (!__instance.IsHost() &&
                (Enum.IsDefined(typeof(CustomRPC), callId) && !TrustedRpc(callId) // Is Custom RPC
                || !Enum.IsDefined(typeof(CustomRPC), callId) && !Enum.IsDefined(typeof(RpcCalls), callId))) //Is not Custom RPC and not Vanilla RPC
            {
                Logger.Warn($"{__instance?.Data?.PlayerName}:{callId}({RPC.GetRpcName(callId)}) has been canceled because it was sent by someone other than the host", "CustomRPC");
                if (AmongUsClient.Instance.AmHost)
                {
                    AmongUsClient.Instance.KickPlayer(__instance.GetClientId(), false);
                    Logger.Warn($"Received an uncredited RPC from {__instance?.Data?.PlayerName} and kicked it out", "Kick");
                    Logger.SendInGame(string.Format(GetString("Warning.InvalidRpc"), __instance?.Data?.PlayerName));
                }
                subReader.Recycle();
                return false;
            }
        }
        finally
        {
            subReader.Recycle();
        }
        return true;
    }
    public static void Postfix(PlayerControl __instance, [HarmonyArgument(0)] byte callId, [HarmonyArgument(1)] MessageReader reader)
    {
        // Process nothing but CustomRPC
        if (callId < (byte)CustomRPC.VersionCheck) return;

        var rpcType = (CustomRPC)callId;
        int seerId = -1;
        switch (rpcType)
        {
            case CustomRPC.AntiBlackout:
                CriticalErrorManager.ReadRpc(__instance, reader);
                break;

            case CustomRPC.VersionCheck:
                VersionCheck(__instance, reader);
                break;

            case CustomRPC.RequestRetryVersionCheck:
                // Reply only to the BHR client that initiated the handshake.
                // A broadcast would expose this BHR-only RPC to vanilla clients.
                RPC.RpcVersionCheck(__instance.GetClientId());
                break;

            // case CustomRPC.SetFriendCode:
            //     RPC.SetFriendCode(__instance, reader.ReadString());
            //     break;

            case CustomRPC.SyncCustomSettings:
                if (AmongUsClient.Instance.AmHost) break;

                var isSingle = reader.ReadBoolean();

                if (isSingle)
                {
                    var id = reader.ReadPackedInt32();
                    var value = reader.ReadPackedInt32();

                    if (OptionItem.FastOptions.TryGetValue(id, out var optionItem))
                    {
                        optionItem.SetValue(value, false);
                    }

                    // Reset pages in OptionShower
                    OptionShower.GetText();

                    return;
                }

                List<OptionItem> listOptions = [];
                List<OptionItem> allOptionsList = [.. OptionItem.FastOptions.OrderBy(kv => kv.Key).Select(kv => kv.Value)];

                var startAmount = reader.ReadPackedInt32();
                var lastAmount = reader.ReadPackedInt32();

                var countAllOptions = OptionItem.AllOptions.Count;

                // Add Options
                for (var option = startAmount; option < countAllOptions && option <= lastAmount; option++)
                {
                    listOptions.Add(allOptionsList[option]);
                }

                var countOptions = listOptions.Count;
                Logger.Msg($"Handling StartAmount/LastAmount: {startAmount}/{lastAmount} :--: ListOptionsCount/AllOptions: {countOptions}/{countAllOptions}", "CustomRPC.SyncCustomSettings");

                // Sync Settings
                foreach (var option in listOptions.ToArray())
                {
                    // Set Value Options
                    option.SetValue(reader.ReadPackedInt32(), false);

                    // Set Preset 5 for modded non-host players
                    if (startAmount == 0 && option.Name == "Preset" && option.CurrentValue != 4)
                    {
                        option.SetValue(4); // 4 => Preset 5
                    }
                }

                // Reset pages in OptionShower
                OptionShower.GetText();
                break;

            case CustomRPC.RemoveSubRole:
                byte targetId = reader.ReadByte();
                var Subrole = (CustomRoles)reader.ReadPackedInt32();
                Main.PlayerStates[targetId].RemoveSubRole(Subrole);
                break;

            case CustomRPC.SetDeathReason:
                RPC.GetDeathReason(reader);
                break;
            case CustomRPC.EndGame:
                RPC.EndGame(reader);
                break;
            case CustomRPC.PlaySound:
                byte playerID = reader.ReadByte();
                Sounds sound = (Sounds)reader.ReadByte();
                RPC.PlaySound(playerID, sound);
                break;
            case CustomRPC.ShowPopUp:
                {
                    seerId = reader.ReadPackedInt32();
                    if (seerId != PlayerControl.LocalPlayer.PlayerId) break;
                    string message = reader.ReadString();
                    string title = reader.ReadString();

                    // add title
                    if (title != "")
                        message = $"{title}\n{message}";

                    HudManager.Instance.ShowPopUp(message);
                }
                break;
            case CustomRPC.SetCustomRole:
                byte CustomRoleTargetId = reader.ReadByte();
                int roleId = reader.ReadPackedInt32();
                CustomRoles role = (CustomRoles)roleId;
                Logger.Info($"playerId: {CustomRoleTargetId} - roleid {roleId} - role: {role}", "CustomRPC.SetCustomRole");
                RPC.SetCustomRole(CustomRoleTargetId, role);
                break;
            case CustomRPC.SyncLobbyTimer:
                GameStartManagerPatch.timer = reader.ReadPackedInt32();
                break;
            case CustomRPC.SyncRoleSkill:
                RPC.SyncRoleSkillReader(reader);
                break;
            case CustomRPC.Arrow:
                {
                    if (reader.ReadBoolean()) TargetArrow.ReceiveRPC(reader);
                    else LocateArrow.ReceiveRPC(reader);
                }
                break;
            case CustomRPC.RequestSendMessage:
                {
                    if (!AmongUsClient.Instance.AmHost) break;

                    string text = reader.ReadString();
                    byte sendTo = reader.ReadByte();
                    string title = reader.ReadString();
                    bool noSplit = reader.ReadBoolean();
                    Utils.SendMessage(text, sendTo, title, noSplit);
                    break;
                }
            case CustomRPC.NotificationPopper:
                {
                    var item = reader.ReadPackedInt32();
                    var playSound = reader.ReadBoolean();

                    var key = OptionItem.AllOptions[item];

                    NotificationPopperPatch.AddSettingsChangeMessage(item, key, playSound);
                }
                break;
            case CustomRPC.RequestCommandProcessing:
                {
                    if (!AmongUsClient.Instance.AmHost) break;

                    string commandKey = reader.ReadString();
                    PlayerControl player = reader.ReadByte().GetPlayer();
                    string text = reader.ReadString();

                    if (!Command.AllCommands.TryGetValue(commandKey, out Command command))
                    {
                        Logger.Error($"Invalid Command {commandKey}.", "RequestCommandProcessingFromHost");
                        break;
                    }

                    if (!command.CanUseCommand(player)) break;

                    command.Action(player, commandKey, text, text.Split(' '));

                    // const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                    // typeof(ChatCommands).GetMethod(methodName, flags)?.Invoke(null, [player, text, text.Split(' ')]);
                    Logger.Info($"Invoke Command: {command.Action.Method.Name} ({player?.Data?.PlayerName}, {text})", "RequestCommandProcessing");
                    break;
                }
            case CustomRPC.SyncAbilityUseLimit:
                {
                    var pc = Utils.GetPlayerById(reader.ReadByte());
                    pc.SetAbilityUseLimit(reader.ReadSingle(), rpc: false);
                }
                break;
            case CustomRPC.SetBountyTarget:
                BountyHunter.ReceiveRPC(reader);
                break;
            case CustomRPC.SyncPuppet:
                Puppeteer.ReceiveRPC(reader);
                break;
            case CustomRPC.SetKillOrSpell:
                Witch.ReceiveRPC(reader, false);
                break;
            case CustomRPC.ShowChat:
                var clientId = reader.ReadPackedUInt32();
                var show = reader.ReadBoolean();
                if (AmongUsClient.Instance.ClientId == clientId)
                {
                    HudManager.Instance.Chat.SetVisible(show);
                }
                break;
            case CustomRPC.SetDrawPlayer:
                Revolutionist.ReceiveDrawPlayerRPC(reader);
                break;
            case CustomRPC.SetOverseerRevealedPlayer:
                Overseer.ReceiveSetRevealedPlayerRPC(reader);
                break;
            case CustomRPC.SetOverseerTimer:
                Overseer.ReceiveTimerRPC(reader);
                break;
            case CustomRPC.SetNameColorData:
                NameColorManager.ReceiveRPC(reader);
                break;
            case CustomRPC.DoSpell:
                Witch.ReceiveRPC(reader, true);
                break;
            case CustomRPC.DoHex:
                HexMaster.ReceiveRPC(reader, true);
                break;
            case CustomRPC.SniperSync:
                Sniper.ReceiveRPC(reader);
                break;
            case CustomRPC.UndertakerLocationSync:
                Undertaker.ReceiveRPC(reader);
                break;
            // case CustomRPC.SetLoversPlayers:
            //     Main.LoversPlayers.Clear();
            //     int count = reader.ReadInt32();
            //     for (int i = 0; i < count; i++)
            //         Main.LoversPlayers.Add(Utils.GetPlayerById(reader.ReadByte()));
            //     break;
            case CustomRPC.SetLoverPairs:
                Lovers.ReceiveRPC(reader);
                break;
            case CustomRPC.BetterCheck: // Better Among Us RPC
                {
                    var SetBetterUser = reader.ReadBoolean(); // Used to set player as better user, boolean is used for a future for BAU later on.
                    var IsBetterHost = reader.ReadBoolean(); // Used to set the player as better host, this should never be flagged for a BHR lobby, if it is it's a spoofed RPC
                    var Signature = reader.ReadString(); // Used to verify that the RPC isn't spoofed, only possible in BAU mod due to a special signature that can't really be replicated easily
                    var Version = reader.ReadString(); // Used to read players BAU version

                    if (IsBetterHost)
                    {
                        EAC.Report(__instance, "BetterCheck set as BetterHost");
                        EAC.HandleCheat(__instance, "BetterCheck set as BetterHost");
                        break;
                    }

                    if (string.IsNullOrEmpty(Signature) || string.IsNullOrEmpty(Version))
                    {
                        EAC.Report(__instance, "BetterCheck invalid info");
                        EAC.HandleCheat(__instance, "BetterCheck invalid info");
                        break;
                    }

                    Main.BAUPlayers[__instance.Data] = __instance.Data.Puid;
                }
                break;
            case CustomRPC.SendFireworkerState:
                Fireworker.ReceiveRPC(reader);
                break;
            case CustomRPC.SetCurrentDousingTarget:
                Arsonist.ReceiveCurrentDousingTargetRPC(reader);
                break;
            case CustomRPC.SetDousedPlayer:
                Arsonist.ReceiveSetDousedPlayerRPC(reader);
                break;
            case CustomRPC.SetCurrentDrawTarget:
                Revolutionist.ReceiveSetCurrentDrawTarget(reader);
                break;
            case CustomRPC.SetEvilTrackerTarget:
                EvilTracker.ReceiveRPC(reader);
                break;
            case CustomRPC.SetRealKiller:
                byte tarid = reader.ReadByte();
                byte killerId = reader.ReadByte();
                RPC.SetRealKiller(tarid, killerId);
                break;
            case CustomRPC.SyncJailerData:
                Jailer.ReceiveRPC(reader);
                break;
            case CustomRPC.SetCrewpostorTasksDone:
                Crewpostor.ReceiveRPC(reader);
                break;
            case CustomRPC.SyncAdmiredList:
                Admirer.ReceiveRPC(reader);
                break;
            case CustomRPC.PlayCustomSound:
                CustomSoundsManager.ReceiveRPC(reader);
                break;
            case CustomRPC.LightningSetGhostPlayer:
                Lightning.ReceiveRPC(reader);
                break;
            case CustomRPC.SetGreedy:
                Greedy.ReceiveRPC(reader);
                break;
            case CustomRPC.BenefactorRPC:
                Benefactor.ReceiveRPC(reader);
                break;
            case CustomRPC.GuessKill:
                GuessManager.RpcClientGuess(Utils.GetPlayerById(reader.ReadByte()));
                break;
            case CustomRPC.SetMarkedPlayer:
                Ninja.ReceiveRPC(reader);
                break;
            case CustomRPC.SyncGeneralOptions:
                byte paciefID = reader.ReadByte();
                //playerstate:
                {
                    int rolaId = reader.ReadPackedInt32();
                    bool isdead = reader.ReadBoolean();
                    bool IsDC = reader.ReadBoolean();
                    int deathReasonId = reader.ReadPackedInt32();

                    CustomRoles rola = (CustomRoles)rolaId;
                    PlayerState.DeathReason drip = (PlayerState.DeathReason)deathReasonId;

                    if (Main.PlayerStates.ContainsKey(paciefID))
                    {
                        var state = Main.PlayerStates[paciefID];
                        state.MainRole = rola;
                        state.IsDead = isdead;
                        state.Disconnected = IsDC;
                        state.deathReason = drip;
                    }
                }
                float Killcd = reader.ReadSingle();
                float speed = reader.ReadSingle();

                Main.AllPlayerKillCooldown[paciefID] = Killcd;
                Main.AllPlayerSpeed[paciefID] = speed;
                break;
            case CustomRPC.SyncSpeedPlayer:
                byte readerPlayerId = reader.ReadByte();
                float newSpeed = reader.ReadSingle();
                Main.AllPlayerSpeed[readerPlayerId] = newSpeed;
                break;
            case CustomRPC.SyncPlayerSetting:
                byte playerid = reader.ReadByte();
                int rlId = reader.ReadPackedInt32();
                CustomRoles rl = (CustomRoles)rlId;
                if (Main.PlayerStates.ContainsKey(playerid))
                {
                    Main.PlayerStates[playerid].MainRole = rl;
                }
                break;

            case CustomRPC.SetKillTimer:
                float time = reader.ReadSingle();
                PlayerControl.LocalPlayer.SetKillTimer(time);
                break;
            case CustomRPC.SyncFFAPlayer:
                FFAManager.ReceiveRPCSyncFFAPlayer(reader);
                break;
            case CustomRPC.SyncSpeedRunStates:
                SpeedRun.HandleSyncSpeedRunStates(reader);
                break;
            case CustomRPC.RCXDState:
                var rcxdPlayerId = reader.ReadByte();
                var rcxdDeployed = reader.ReadBoolean();
                var rcxdPlayer = Utils.GetPlayerById(rcxdPlayerId);
                if (rcxdPlayer?.GetRoleClass() is RCXD rcxdState)
                    rcxdState.SetNetworkState(rcxdPlayer, rcxdDeployed);
                break;
            case CustomRPC.StonerJointFlash:
                {
                    byte stonerPlayerId = reader.ReadByte();
                    byte category = reader.ReadByte();
                    if (PlayerControl.LocalPlayer?.PlayerId == stonerPlayerId)
                        Stoner.ReceiveJointFlash(category);
                }
                break;
            case CustomRPC.SyncAllPlayerNames:
                Main.AllPlayerNames.Clear();
                Main.AllClientRealNames.Clear();
                int num = reader.ReadPackedInt32();
                for (int i = 0; i < num; i++)
                    Main.AllPlayerNames.TryAdd(reader.ReadByte(), reader.ReadString());
                int num2 = reader.ReadPackedInt32();
                for (int i = 0; i < num2; i++)
                    Main.AllClientRealNames.TryAdd(reader.ReadInt32(), reader.ReadString());
                break;
            case CustomRPC.SyncFFANameNotify:
                FFAManager.ReceiveRPCSyncNameNotify(reader);
                break;
            case CustomRPC.SyncNameNotify:
                NameNotifyManager.ReceiveRPC(reader);
                break;
            // case CustomRPC.Judge:
            //     Prosecutor.ReceiveRPC_Custom(reader, __instance);
            //     break;
            case CustomRPC.ExorcistExorcise:
                Exorcist.ReceiveRPC_Custom(reader, __instance);
                break;
            case CustomRPC.PresidentEnd:
                President.ReceiveRPC(reader, __instance);
                break;
            case CustomRPC.PresidentReveal:
                President.ReceiveRPC(reader, __instance, isEnd: false);
                break;
            case CustomRPC.CouncillorJudge:
                Councillor.ReceiveRPC_Custom(reader, __instance);
                break;
            case CustomRPC.Guess:
                GuessManager.ReceiveRPC(reader, __instance);
                break;
            case CustomRPC.NemesisRevenge:
                Nemesis.ReceiveRPC_Custom(reader, __instance);
                break;
            case CustomRPC.RetributionistRevenge:
                Retributionist.ReceiveRPC_Custom(reader, __instance);
                break;
            case CustomRPC.SetChameleonTimer:
                Chameleon.ReceiveRPC_Custom(reader);
                break;
            case CustomRPC.SetAlchemistTimer:
                Alchemist.ReceiveRPC(reader);
                break;
            case CustomRPC.SetConsigliere:
                Consigliere.ReceiveRPC(reader);
                break;
            case CustomRPC.SetInquisitor:
                Inquisitor.ReceiveRPC(reader);
                break;
            case CustomRPC.SetInvestgatorLimit:
                Investigator.ReceiveRPC(reader);
                break;
            case CustomRPC.KillFlash:
                seerId = reader.ReadPackedInt32();
                if (seerId != PlayerControl.LocalPlayer.PlayerId) break;
                Utils.FlashColor(new(1f, 0f, 0f, 0.3f));
                var playKillSound = reader.ReadBoolean();
                if (Constants.ShouldPlaySfx()) RPC.PlaySound(PlayerControl.LocalPlayer.PlayerId, playKillSound ? Sounds.KillSound : Sounds.SabotageSound);
                break;
            case CustomRPC.DumpLog:
                var target = Utils.GetPlayerById(reader.ReadByte());
                if (target != null && !target.FriendCode.GetDevUser().DeBug)
                {
                    Logger.Info($"Player {target.GetNameWithRole()} used /dump", "RPC_DumpLogger");
                }
                break;
            case CustomRPC.FixModdedClientCNO:
                var CNO = reader.ReadNetObject<PlayerControl>();
                bool active = reader.ReadBoolean();
                if (CNO != null)
                {
                    CNO.transform.FindChild("Names").FindChild("NameText_TMP").gameObject.SetActive(active);
                    CNO.Collider.enabled = false;
                }
                break;
            case CustomRPC.SetInspectorLimit:
                Inspector.ReceiveRPC(reader);
                break;
            case CustomRPC.KeeperRPC:
                Keeper.ReceiveRPC(reader);
                break;
            case CustomRPC.SetSwapperVotes:
                Swapper.ReceiveSwapRPC(reader, __instance);
                break;
            case CustomRPC.DictatorRPC:
                Dictator.OnReceiveDictatorRPC(reader, __instance);
                break;
            case CustomRPC.SyncShieldPersonDiedFirst:
                Main.FirstDied = reader.ReadString();
                Main.FirstDiedPrevious = reader.ReadString();
                break;
            case CustomRPC.SyncDeadPassedMeetingList:
                Main.DeadPassedMeetingPlayers.Clear();
                var pnum = reader.ReadPackedInt32();
                for (int i = 0; i < pnum; i++)
                    Main.DeadPassedMeetingPlayers.Add(reader.ReadByte());
                break;
            case CustomRPC.Necronomicon:
                CovenManager.ReceiveNecroRPC(reader);
                break;
            case CustomRPC.PlayGuardAndKill:
                var gtarget = reader.ReadNetObject<PlayerControl>();
                gtarget.ShowFailedMurder();
                break;
        }
    }

    private static void VersionCheck(PlayerControl __instance, MessageReader reader)
    {
        Logger.Info($"Starting version check", "VersionCheck");
        try
        {
            Version version = Version.Parse(reader.ReadString());
            string tag = reader.ReadString();
            string forkId = reader.ReadString();
            bool cheating = reader.ReadBoolean();
            if (__instance.GetClientId() < 0)
                return;

            if (!Main.PlayerVersions.TryGetValue(__instance.GetClientId(), out _))
            {
                // The host's version response must be addressed to this BHR client only.
                RPC.RpcVersionCheck(__instance.GetClientId());
            }

            Main.PlayerVersions[__instance.GetClientId()] = new PlayerVersion(version, tag, forkId);

            if (Main.VersionCheat.Value && __instance.GetClientId() == AmongUsClient.Instance.HostId) RPC.RpcVersionCheck();

            if (__instance.GetClientId() == Main.HostClientId && cheating)
                Main.IsHostVersionCheating = true;

            if (Main.VersionCheat.Value && AmongUsClient.Instance.AmHost)
                Main.PlayerVersions[__instance.GetClientId()] = Main.PlayerVersions[AmongUsClient.Instance.HostId];

            // Kick Unmached Player Start
            if (AmongUsClient.Instance.AmHost)
            {
                if (!IsVersionMatch(__instance.GetClientId()) && !Main.VersionCheat.Value)
                {
                    _ = new LateTask(() =>
                    {
                        if (__instance?.Data?.Disconnected is not null and not true)
                        {
                            var msg = string.Format(GetString("KickBecauseDiffrentVersionOrMod"), __instance?.Data?.PlayerName);
                            Logger.Warn(msg, "Version Kick");
                            Logger.SendInGame(msg);
                            AmongUsClient.Instance.KickPlayer(__instance.GetClientId(), false);
                        }
                    }, 5f, "Kick Because Diffrent Version Or Mod");
                }
            }
            // Kick Unmached Player End
        }
        catch
        {
            Logger.Warn($"{__instance?.Data?.PlayerName}({__instance.PlayerId}): バージョン情報が無効です", "RpcVersionCheck");

            _ = new LateTask(() =>
            {
                LegacyRpcSenders.SendRequestRetryVersionCheck(PlayerControl.LocalPlayer.NetId, __instance.OwnerId);
            }, 1f, "Retry Version Check Task");
        }
    }

    private static bool IsVersionMatch(int ClientId)
    {
        if (Main.VersionCheat.Value) return true;
        Version version = Main.PlayerVersions[ClientId].version;
        string tag = Main.PlayerVersions[ClientId].tag;
        string forkId = Main.PlayerVersions[ClientId].forkId;

        if (version != Main.Version
            || tag != $"{ThisAssembly.Git.Commit}({ThisAssembly.Git.Branch})"
            || forkId != Main.ForkId)
            return false;

        return true;
    }
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.HandleRpc))]
internal class PlayerPhysicsRPCHandlerPatch
{
    private static bool HasVent(int ventId) => ShipStatus.Instance.AllVents.Any(v => v.Id == ventId);
    private static bool HasLadder(int ladderId) => ShipStatus.Instance.Ladders.Any(l => l.Id == ladderId);

    public static bool Prefix(PlayerPhysics __instance, byte callId, MessageReader reader)
    {
        //var rpcType = (RpcCalls)callId;
        //MessageReader subReader = MessageReader.Get(reader);

        if (EAC.PlayerPhysicsRpcCheck(__instance, callId, reader)) return false;

        var player = __instance.myPlayer;

        if (!player)
        {
            Logger.Warn("Received Physics RPC without a player", "PlayerPhysics_ReceiveRPC");
            return false;
        }

        if (!Main.MeetingIsStarted)
        {
            //__instance.myPlayer.walkingToVent = true;
            VentSystemDeterioratePatch.ForceUpadate = true;
        }

        Logger.Info($"{player.PlayerId}({(__instance.IsHost() ? "Host" : player.Data.PlayerName)}):{callId}({RPC.GetRpcName(callId)})", "PlayerPhysics_ReceiveRPC");
        return true;
    }
}

internal static class RPC
{
    //SyncCustomSettingsRPC Sender
    public static void SyncCustomSettingsRPC(int targetId = -1)
    {
        // BHR option data is private protocol data; never send it through official servers.
        if (GameStates.IsVanillaServer && !GameStates.IsLocalGame) return;
        if (!AmongUsClient.Instance.AmHost || PlayerControl.AllPlayerControls.Count <= 1) return;

        // A negative target used to broadcast BHR settings to every player,
        // including vanilla clients. Fan out only to clients that completed
        // the BHR version handshake.
        if (targetId < 0)
        {
            foreach (int clientId in Main.PlayerVersions.Keys.ToArray())
            {
                if (clientId == AmongUsClient.Instance.ClientId) continue;
                SyncCustomSettingsRPC(clientId);
            }
            return;
        }

        ClientData client = Utils.GetClientById(targetId);
        if (client == null || client.Character == null || !Main.PlayerVersions.ContainsKey(targetId)) return;

        int amount = OptionItem.AllOptions.Count;
        int divideBy = amount / 10;
        for (var i = 0; i <= 10; i++) SyncOptionsBetween(i * divideBy, (i + 1) * divideBy, targetId);
    }

    static void SyncOptionsBetween(int startAmount, int lastAmount, int targetId = -1)
    {
        if (targetId != -1)
        {
            ClientData client = Utils.GetClientById(targetId);
            if (client == null || client.Character == null || !Main.PlayerVersions.ContainsKey(targetId)) return;
        }

        if (!AmongUsClient.Instance.AmHost || PlayerControl.AllPlayerControls.Count <= 1) return;

        int amountAllOptions = OptionItem.AllOptions.Count;

        MessageWriter writer = AmongUsClient.Instance.StartRpcImmediately(PlayerControl.LocalPlayer.NetId, (byte)CustomRPC.SyncCustomSettings, SendOption.Reliable, targetId);
        writer.Write(startAmount);
        writer.Write(lastAmount);

        List<OptionItem> listOptions = [];

        // Add Options
        for (int option = startAmount; option < amountAllOptions && option <= lastAmount; option++) listOptions.Add(OptionItem.AllOptions[option]);

        int countListOptions = listOptions.Count;
        Logger.Info($"StartAmount: {startAmount} - LastAmount: {lastAmount} ({startAmount}/{lastAmount}) :--: ListOptionsCount: {countListOptions} - AllOptions: {amountAllOptions} ({countListOptions}/{amountAllOptions})", "SyncCustomSettings");

        // Sync Settings
        foreach (OptionItem option in listOptions) writer.WritePacked(option.GetValue());

        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    public static void PlaySoundRPC(Sounds sound, byte PlayerID = byte.MaxValue)
    {
        // 255 magic value for broadcast
        if (AmongUsClient.Instance.AmHost)
            PlaySound(PlayerID, sound);

        LegacyRpcSenders.SendPlaySound(PlayerControl.LocalPlayer.NetId, PlayerID, sound);
    }
    public static void SyncAllPlayerNames()
    {
        if (!AmongUsClient.Instance.AmHost || PlayerControl.LocalPlayer == null) return;

        // This is a BHR-only RPC. Never broadcast it to vanilla clients.
        foreach (int clientId in Main.PlayerVersions.Keys.ToArray())
        {
            if (clientId == AmongUsClient.Instance.ClientId) continue;
            LegacyRpcSenders.SendSyncAllPlayerNames(PlayerControl.LocalPlayer.NetId, clientId);
        }
    }
    public static void ShowPopUp(this PlayerControl pc, string message, string title = "")
    {
        if (!AmongUsClient.Instance.AmHost) return;
        LegacyRpcSenders.SendShowPopUp(pc.NetId, pc.PlayerId, message, title);
    }
    public static async void RpcVersionCheck(int targetClientId = -1)
    {
        // Official Among Us servers do not support BHR custom RPCs.
        // Never send the BHR version handshake through a vanilla server.
        if (GameStates.IsVanillaServer && !GameStates.IsLocalGame) return;

        try
        {
            while (PlayerControl.LocalPlayer == null || AmongUsClient.Instance.HostId < 0 || PlayerControl.LocalPlayer.GetClientId() < 0)
                await Task.Delay(500);

            bool isHost = AmongUsClient.Instance.AmHost;
            int hostId = AmongUsClient.Instance.HostId;
            int rpcTarget = isHost ? targetClientId : hostId;
            if (rpcTarget < 0)
            {
                Main.PlayerVersions[PlayerControl.LocalPlayer.GetClientId()] =
                    new PlayerVersion(Main.PluginVersion, $"{ThisAssembly.Git.Commit}({ThisAssembly.Git.Branch})", Main.ForkId);
                return;
            }

            // Never send BHR custom RPCs from a BHR client into an official
            // vanilla-hosted lobby.  The official server/host does not know
            // CustomRPC.VersionCheck and can classify the packet as invalid
            // mod traffic.  This is especially important during the first
            // seconds after joining, when the official region is being resolved.
            // if (!AmongUsClient.Instance.AmHost && GameStates.IsVanillaServer)
            // {
            //     Logger.Info("Skipping BHR version-check RPC on a vanilla host.", "VersionCheck");
            //     Main.playerVersion[PlayerControl.LocalPlayer.GetClientId()] =
            //         new PlayerVersion(Main.PluginVersion, $"{ThisAssembly.Git.Commit}({ThisAssembly.Git.Branch})", Main.ForkId);
            //     return;
            // }

            var cheating = Main.VersionCheat.Value;
            if (cheating && !Main.PlayerVersions.ContainsKey(hostId)) return;

            var writer = CustomRpcSender.Create("RpcVersionCheck", SendOption.Reliable);
            writer.AutoStartRpc(PlayerControl.LocalPlayer.NetId, (byte)CustomRPC.VersionCheck, rpcTarget)
                .Write(cheating ? Main.PlayerVersions[hostId].version.ToString() : Main.PluginVersion)
                .Write(cheating ? Main.PlayerVersions[hostId].tag : $"{ThisAssembly.Git.Commit}({ThisAssembly.Git.Branch})")
                .Write(cheating ? Main.PlayerVersions[hostId].forkId : Main.ForkId)
                .Write(cheating)
                .EndRpc();

            writer.SendMessage();
            Main.PlayerVersions[PlayerControl.LocalPlayer.GetClientId()] =
                new PlayerVersion(Main.PluginVersion, $"{ThisAssembly.Git.Commit}({ThisAssembly.Git.Branch})", Main.ForkId);
        }
        catch (Exception ex)
        {
            Logger.Error($"Error while trying to send RPCVersionCheck: {ex}", "RpcVersionCheck");
            _ = new LateTask(() => RpcVersionCheck(targetClientId), 1f, "Retry RPCVersionCheck");
        }
    }

    public static async void RpcRequestRetryVersionCheck()
    {
        // A vanilla host cannot answer BHR's custom version-check RPC.
        if (GameStates.IsVanillaServer && !GameStates.IsLocalGame) return;

        while (PlayerControl.LocalPlayer == null || AmongUsClient.Instance.GetHost() == null)
            await Task.Delay(500);

        // The retry is also a BHR-only custom RPC.  Do not send it to a vanilla
        // host/official server.
        // if (!AmongUsClient.Instance.AmHost && GameStates.IsVanillaServer)
        //     return;

        int hostId = AmongUsClient.Instance.HostId;
        if (AmongUsClient.Instance.AmHost || hostId < 0) return;

        var writer = CustomRpcSender.Create("RpcRequestRetryVersionCheck", SendOption.Reliable);
        writer.AutoStartRpc(PlayerControl.LocalPlayer.NetId, (byte)CustomRPC.RequestRetryVersionCheck, hostId)
            .EndRpc();
        writer.SendMessage();
    }
    public static void SendDeathReason(byte playerId, PlayerState.DeathReason deathReason)
    {
        LegacyRpcSenders.SendSetDeathReason(PlayerControl.LocalPlayer.NetId, playerId, deathReason);
    }
    public static void GetDeathReason(MessageReader reader)
    {
        var playerId = reader.ReadByte();
        var deathReason = reader.ReadInt32();
        Main.PlayerStates[playerId].deathReason = (PlayerState.DeathReason)deathReason;
        Main.PlayerStates[playerId].IsDead = true;
    }
    public static void ForceEndGame(CustomWinner win)
    {
        if (ShipStatus.Instance == null) return;
        try { CustomWinnerHolder.ResetAndSetWinner(win); }
        catch { }
        if (AmongUsClient.Instance.AmHost)
        {
            ShipStatus.Instance.enabled = false;
            // Utils.NotifyGameEnding();

            try { GameManager.Instance.LogicFlow.CheckEndCriteria(); }
            catch { }
            try { GameManager.Instance.RpcEndGame(GameOverReason.ImpostorDisconnect, false); }
            catch { }
        }
    }
    public static void EndGame(MessageReader reader)
    {
        try
        {
            CustomWinnerHolder.ReadFrom(reader);
        }
        catch (Exception ex)
        {
            Logger.Error($"正常にEndGameを行えませんでした。\n{ex}", "EndGame", false);
        }
    }
    public static void PlaySound(byte playerID, Sounds sound)
    {
        if (PlayerControl.LocalPlayer.PlayerId == playerID || playerID == byte.MaxValue)
        {
            switch (sound)
            {
                case Sounds.KillSound:
                    SoundManager.Instance.PlaySound(PlayerControl.LocalPlayer.KillSfx, false, 1f);
                    break;
                case Sounds.TaskComplete:
                    SoundManager.Instance.PlaySound(DestroyableSingleton<HudManager>.Instance.TaskCompleteSound, false, 1f);
                    break;
                case Sounds.TaskUpdateSound:
                    SoundManager.Instance.PlaySound(DestroyableSingleton<HudManager>.Instance.TaskUpdateSound, false, 1f);
                    break;
                case Sounds.ImpTransform:
                    SoundManager.Instance.PlaySound(DestroyableSingleton<HnSImpostorScreamSfx>.Instance.HnSOtherImpostorTransformSfx, false, 0.8f);
                    break;
                case Sounds.SabotageSound:
                    SoundManager.Instance.PlaySound(ShipStatus.Instance.SabotageSound, false, 0.8f);
                    break;
            }
        }
    }
    public static void SetCustomRole(byte targetId, CustomRoles role)
    {
        if (role < CustomRoles.NotAssigned)
        {
            Main.PlayerStates[targetId].SetMainRole(role);
            targetId.GetRoleClassById()?.OnAdd(targetId);
        }
        else if (role >= CustomRoles.NotAssigned)   //500:NoSubRole 501~:SubRole 
        {
            Main.PlayerStates[targetId].SetSubRole(role);

            switch (role)
            {
                case CustomRoles.LastImpostor:
                    LastImpostor.AddMidGame(targetId);
                    break;
            }
        }

        HudManager.Instance.SetHudActive(true);

        if (PlayerControl.LocalPlayer.PlayerId == targetId) RemoveDisableDevicesPatch.UpdateDisableDevices();
    }
    public static void SyncRoleSkillReader(MessageReader reader)
    {
        try
        {
            var pc = reader.ReadNetObject<PlayerControl>();

            switch (pc.GetRoleClass())
            {
                default:
                    pc.GetRoleClass().ReceiveRPC(reader, pc);
                    break;
            }
        }
        catch (Exception error)
        {
            Logger.Error($" Error RPC:{error}", "SyncRoleSkillReader");
        }
    }
    // public static void SyncLoversPlayers()
    // {
    //     if (!AmongUsClient.Instance.AmHost) return;

    //     var msg = new RpcSetLoversPlayers(PlayerControl.LocalPlayer.NetId, Main.LoversPlayers.Count, Main.LoversPlayers);
    //     RpcUtils.LateBroadcastReliableMessage(msg);
    // }
    public static void SyncDeadPassedMeetingList()
    {
        if (!AmongUsClient.Instance.AmHost || PlayerControl.LocalPlayer == null) return;

        // SyncDeadPassedMeetingList is a BHR custom RPC. Vanilla clients do not
        // register this RPC, so never broadcast it to unknown/unmodded clients.
        // The host already owns the authoritative list; only modded peers need it.
        foreach (var client in Main.EnumeratePlayerControls().Where(pc => pc != null && pc.IsNonHostModdedClient()))
        {
            LegacyRpcSenders.SendSyncDeadPassedMeetingList(
                PlayerControl.LocalPlayer.NetId,
                Main.DeadPassedMeetingPlayers,
                client.GetClientId());
        }
    }
    public static void SendRpcLogger(uint targetNetId, byte callId, SendOption sendOption, int targetClientId = -1)
    {
        if (!DebugModeManager.AmDebugger) return;
        string rpcName = GetRpcName(callId);
        string from = targetNetId.ToString();
        string target = targetClientId.ToString();
        try
        {
            target = targetClientId < 0 ? "All" : AmongUsClient.Instance.GetClient(targetClientId).PlayerName;
            from = Main.EnumeratePlayerControls().FirstOrDefault(c => c.NetId == targetNetId)?.GetRealName(clientData: true);
        }
        catch { }

        Logger.Info($"FromNetID:{targetNetId}({from}) TargetClientID:{targetClientId}({target}) CallID:{callId}({rpcName}) SendOption:{sendOption}", "SendRPC");
    }
    public static string GetRpcName(byte callId)
    {
        string rpcName;
        if ((rpcName = Enum.GetName(typeof(RpcCalls), callId)) != null) { }
        else if ((rpcName = Enum.GetName(typeof(CustomRPC), callId)) != null) { }
        else rpcName = callId.ToString();
        return rpcName;
    }
    public static void SetRealKiller(byte targetId, byte killerId)
    {
        var state = Main.PlayerStates[targetId];
        state.RealKiller.Item1 = DateTime.Now;
        state.RealKiller.Item2 = killerId;
        state.RoleofKiller = Main.PlayerStates.TryGetValue(killerId, out var kState) ? kState.MainRole : CustomRoles.NotAssigned;

        if (!AmongUsClient.Instance.AmHost) return;
        LegacyRpcSenders.SendSetRealKiller(PlayerControl.LocalPlayer.NetId, targetId, killerId);
    }
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.StartRpcImmediately))]
public class StartRpcImmediatelyPatch
{
    public static void Prefix(InnerNetClient __instance, [HarmonyArgument(0)] uint targetNetId, [HarmonyArgument(1)] byte callId, [HarmonyArgument(2)] SendOption option, [HarmonyArgument(3)] int targetClientId, ref MessageWriter __result)
    {
        RPC.SendRpcLogger(targetNetId, callId, option, targetClientId);
    }
}
