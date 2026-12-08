using System;
using AmongUs.GameOptions;
using Hazel;
using InnerNet;
using BHR.Modules;

namespace BHR.Patches;

[Obfuscation(Exclude = true)]
public enum GameDataTag : byte
{
    DataFlag = 1,
    RpcFlag = 2,
    SpawnFlag = 4,
    DespawnFlag = 5,
    SceneChangeFlag = 6,
    ReadyFlag = 7,
    ChangeSettingsFlag = 8,
    ConsoleDeclareClientPlatformFlag = 205,
    PS4RoomRequest = 206,
    XboxDeclareXuid = 207,
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.HandleGameDataInner))]
internal static class GameDataHandlerPatch
{
    public static bool Prefix(InnerNetClient __instance, MessageReader reader, int msgNum)
    {
        var tag = (GameDataTag)reader.Tag;

        switch (tag)
        {
            case GameDataTag.DataFlag:
                {
                    var netId = reader.ReadPackedUInt32();
                    if (__instance.allObjects.allObjectsFast.TryGetValue(netId, out var obj))
                    {
                        if (obj.AmOwner)
                        {
                            Logger.Warn(string.Format("Received DataFlag for object {0} {1} that we own.", netId.ToString(), obj.name), nameof(GameDataHandlerPatch));
                            EAC.WarnHost();
                            return false;
                        }
                        else
                        {
                            if (AmongUsClient.Instance.AmHost)
                            {
                                if (obj == MeetingHud.Instance)
                                {
                                    Logger.Warn(string.Format("Received DataFlag for MeetingHud {0} that we own.", netId.ToString()), nameof(GameDataHandlerPatch));
                                    EAC.WarnHost();
                                    return false;
                                }

                                if (obj == VoteBanSystem.Instance)
                                {
                                    Logger.Warn(string.Format("Received DataFlag for VoteBanSystem {0} that we own.", netId.ToString()), nameof(GameDataHandlerPatch));
                                    EAC.WarnHost();
                                    return false;
                                }

                                if (obj is NetworkedPlayerInfo)
                                {
                                    Logger.Warn(string.Format("Received DataFlag for NetworkedPlayerInfo {0} that we own.", netId.ToString()), nameof(GameDataHandlerPatch));
                                    EAC.WarnHost();
                                    return false;
                                }
                            }
                        }
                    }

                    break;
                }

            case GameDataTag.RpcFlag:
                break;

            case GameDataTag.SpawnFlag:
                break;

            case GameDataTag.DespawnFlag:
                break;

            case GameDataTag.SceneChangeFlag:
                {
                    // Sender is only allowed to change his own scene.
                    var clientId = reader.ReadPackedInt32();
                    var scene = reader.ReadString();

                    var client = Utils.GetClientById(clientId);

                    if (client == null)
                    {
                        Logger.Warn($"Received SceneChangeFlag for unknown client {clientId}.", nameof(GameDataHandlerPatch));
                        return false;
                    }

                    if (scene == string.Empty || scene == null)
                    {
                        Logger.Warn(string.Format("Client {0} ({1}) tried to send SceneChangeFlag with null scene.", client.PlayerName, client.Id), nameof(GameDataHandlerPatch));
                        EAC.WarnHost();
                        return false;
                    }

                    if (scene.ToLower() == "tutorial")
                    {
                        Logger.Warn(string.Format("Client {0} ({1}) tried to send SceneChangeFlag to Tutorial.", client.PlayerName, client.Id), nameof(GameDataHandlerPatch));
                        EAC.WarnHost(100);

                        if (GameStates.IsOnlineGame && AmongUsClient.Instance.AmHost && GameStates.IsShip && !GameStates.IsLobby)
                        {
                            CriticalErrorManager.SetCriticalError("SceneChange Tutorial Hack", false);
                            CriticalErrorManager.CheckEndGame();
                        }
                        return false;
                    }

                    if (GameStates.IsInGame)
                    {
                        Logger.Warn(string.Format("Client {0} ({1}) tried to send SceneChangeFlag during mid of game.", client.PlayerName, client.Id), nameof(GameDataHandlerPatch));
                        return false;
                    }

                    break;
                }

            case GameDataTag.ReadyFlag:
                {
                    var clientId = reader.ReadPackedInt32();
                    var client = Utils.GetClientById(clientId);

                    if (client == null)
                    {
                        Logger.Warn($"Received ReadyFlag for unknown client {clientId}.", nameof(GameDataHandlerPatch));
                        EAC.WarnHost();
                        return false;
                    }

                    if (AmongUsClient.Instance.AmHost && !StartGameHostPatch.isStartingAsHost)
                    {
                        Logger.Warn($"Received ReadyFlag while game is started from {clientId}.", nameof(GameDataHandlerPatch));
                        EAC.WarnHost();
                        return false;
                    }

                    break;
                }

            case GameDataTag.ConsoleDeclareClientPlatformFlag:
                break;
        }

        return true;
    }
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.HostGame))]
internal static class HostGamePatch
{
    public static bool Prefix(InnerNetClient __instance, IGameOptions settings, GameFilterOptions filterOpts)
    {
        // Standard HostGame method body
        MessageWriter msg = MessageWriter.Get(SendOption.Reliable);
        msg.StartMessage(Tags.HostModdedGame);
        msg.WriteBytesAndSize(__instance.gameOptionsFactory.ToBytes(settings, AprilFoolsMode.IsAprilFoolsModeToggledOn));
        msg.Write(CrossplayMode.GetCrossplayFlags());
        filterOpts.Serialize(msg);

        // Serializing your GUID as bytes in the message 
        bool guidSucceeded = Guid.TryParse(Main.PluginGuid4, out Guid guid);
        if (!guidSucceeded)
        {
            Logger.Error("Whoa guid failed to generate", nameof(HostGamePatch));
            return true;
        }
        msg.Write(guid.ToByteArray());

        // Standard HostGame method
        msg.EndMessage();
        __instance.SendOrDisconnect(msg);
        msg.Recycle();
        return false;
    }
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.CoStartGameHost))]
internal static class StartGameHostPatch
{
    public static bool isStartingAsHost {get; set;} = false;
    public static void Prefix(AmongUsClient __instance)
    {
        if (LobbyBehaviour.Instance != null)
            isStartingAsHost = true;
    }
    public static void Postfix(AmongUsClient __instance)
    {
        Logger.Info("StartGameHostPatch: Postfix called", nameof(StartGameHostPatch));
        if (ShipStatus.Instance != null)
            isStartingAsHost = false;

        GameStates.InGame = true;
    }
}

#if !ANDROID
[HarmonyPatch(typeof(AuthManager), "CoConnect")]
internal static class AuthConnectTimeoutPatch
{
    // From Reactor.gg: skip the custom-server authentication coroutine when using a vanilla server.
    public static bool Prefix(ref Il2CppSystem.Collections.IEnumerator __result)
    {
        if (GameStates.IsVanillaServer) return true;

        __result = null;
        return false;
    }
}

[HarmonyPatch(typeof(AuthManager), "CoWaitForNonce")]
internal static class AuthWaitForNonceTimeoutPatch
{
    public static bool Prefix(ref Il2CppSystem.Collections.IEnumerator __result)
    {
        if (GameStates.IsVanillaServer) return true;

        __result = null;
        return false;
    }
}

// Among Us 2026.9.29 no longer exposes the compiler-generated
// _CoJoinOnlinePublicGame_d__49 state-machine type. The old patch only
// skipped the matchmaking delay, so it is intentionally disabled here.
// Public matchmaking will use the game's normal coroutine path.
#endif

[HarmonyPatch(typeof(NetworkedPlayerInfo), nameof(NetworkedPlayerInfo.UpdateName))]
public static class NetworkedPlayerInfoPatch
{
    // Prevent mark dirty here
    public static bool Prefix(NetworkedPlayerInfo __instance, string playerName, ClientData client)
    {
        __instance.PlayerName = playerName;
        client.UpdatePlayerName(playerName);
        return false;
    }
}

