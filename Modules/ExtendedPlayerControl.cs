using AmongUs.GameOptions;
using AmongUs.InnerNet.GameDataMessages;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using Hazel;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using InnerNet;
using System;
using System.Collections;
using System.Runtime.CompilerServices;
using System.Text;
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
using UnityEngine;
using static BHR.Translator;
using BHR.GameModes;

namespace BHR;

public static class ExtendedPlayerControl
{
    public static readonly HashSet<byte> BlackScreenWaitingPlayers = [];
    // Client-targeted black-screen recovery can temporarily create a local-only fake body
    // when no real dead player exists. Suppress only reports from the affected client
    // for that temporary body; other clients and normal bodies are untouched.
    public static readonly HashSet<(byte TargetPlayerId, int ReporterClientId)> BlackScreenRecoveryReports = [];
    public static readonly HashSet<byte> CancelBlackScreenFix = [];
    // checkAddons disable checks in MainRole Set, checkAAconflict disable checks in SubRole Set
    public static void RpcSetCustomRole(this PlayerControl player, CustomRoles role, bool checkAddons = true, bool checkAAconflict = true)
    {
        if (IsMainRoleAssignment(role))
        {
            Main.PlayerStates[player.PlayerId].SetMainRole(role);

            // Remove incompatible Add-ons
            if (checkAddons && Options.RemoveIncompatibleAddOnsMidGame.GetBool())
            {
                player.StartCoroutine(player.RemoveIncompatibleAddOnsAsync().WrapToIl2Cpp());
            }
        }
        else if (role >= CustomRoles.NotAssigned)   //500:NoSubRole 501~:SubRole 
        {
            if (Cleanser.CantGetAddon() && player.Is(CustomRoles.Cleansed)) return;

            // Check conflict
            if (checkAAconflict && Options.RemoveIncompatibleAddOnsMidGame.GetBool())
            {
                player.StartCoroutine(player.CheckAndAssignAddOnAsync(role).WrapToIl2Cpp());
            }
            else
            {
                Main.PlayerStates[player.PlayerId].SetSubRole(role, pc: player);
            }
        }
        // Role changes can happen outside the normal fixed-update cadence
        // (CopyCat, Lawyer conversions, etc.). Refresh local-only visuals now so
        // visual roles such as Car do not appear one frame behind or retain the
        // previous role's appearance.
        if (PlayerControl.LocalPlayer != null && player.PlayerId == PlayerControl.LocalPlayer.PlayerId)
            CarVisualManager.UpdatePlayer(player);

        ControllerManagerUpdatePatch.ResetRoleInfoIndexes();

        if (AmongUsClient.Instance.AmHost)
        {
            LegacyRpcSenders.SendSetCustomRole(PlayerControl.LocalPlayer.NetId, player.PlayerId, role);
        }

    }

    public static bool IsMainRoleAssignment(CustomRoles role) => role < CustomRoles.NotAssigned;

    public static void CheckConflictedAddOnsFromList(this PlayerControl player, ref List<CustomRoles> addOnList)
    {
        var accepted = new List<CustomRoles>();

        foreach (var addon in addOnList.ToArray())
        {
            if (!CustomRolesHelper.CheckAddonConfilct(addon, player, checkLimitAddons: false))
            {
                Logger.Msg($"{addon} have conflict, remove from list", $"{player.GetCustomRole()}");
                addOnList.Remove(addon);
                continue;
            }

            bool conflictsWithSelected = accepted.Any(existing =>
                CustomRolesHelper.AddonXorConflicts(existing, addon));

            if (conflictsWithSelected)
            {
                Logger.Msg($"{addon} conflicts with an earlier addon, remove from list", $"{player.GetCustomRole()}");
                addOnList.Remove(addon);
                continue;
            }

            accepted.Add(addon);
        }
    }

    public static List<CustomRoles> GetConflictedAddOns(IEnumerable<CustomRoles> addOns,
        Func<CustomRoles, bool> isCompatible)
    {
        return [.. addOns.Where(addOn => !isCompatible(addOn))];
    }

    private static IEnumerator RemoveIncompatibleAddOnsAsync(this PlayerControl player)
    {
        var currentAddOns = player.GetCustomSubRoles().Where(x => !x.IsAddonAssignedMidGame()).ToArray();

        yield return new WaitForSecondsRealtime(0.1f);

        foreach (var addon in currentAddOns)
        {
            if (!CustomRolesHelper.CheckAddonConfilct(addon, player, checkLimitAddons: false, checkConditions: false))
            {
                Main.PlayerStates[player.PlayerId].RemoveSubRole(addon);
                Logger.Msg($"{player.GetNameWithRole()} had incompatible addon {addon}, removing addon", $"RemoveIncompatibleAddOnsAsync: {player.GetCustomRole()}");
            }
            yield return new WaitForSecondsRealtime(0.2f);
        }
    }
    private static IEnumerator CheckAndAssignAddOnAsync(this PlayerControl player, CustomRoles newAddOn)
    {
        var currentAddOns = player.GetCustomSubRoles().Where(x => !x.IsAddonAssignedMidGame()).ToArray();

        Main.PlayerStates[player.PlayerId].SetSubRole(newAddOn, pc: player);

        yield return new WaitForSecondsRealtime(0.1f);

        foreach (var addOn in currentAddOns)
        {
            if (!CustomRolesHelper.CheckAddonConfilct(addOn, player, checkLimitAddons: false, checkConditions: false))
            {
                Main.PlayerStates[player.PlayerId].RemoveSubRole(addOn);
                Logger.Msg($"{player.GetNameWithRole()} had incompatible addon {addOn}, removing addon", $"CheckAndAssignAddOnAsync: {player.GetCustomRole()}");
            }
            yield return new WaitForSecondsRealtime(0.2f);
        }

    }
    public static void SetRole(this PlayerControl player, RoleTypes role, bool canOverride)
    {
        player.StartCoroutine(player.CoSetRole(role, canOverride));
    }
    public static void RpcSetRoleDesync(this PlayerControl player, RoleTypes role,/* bool canOverride,*/ int clientId)
    {
        if (player == null) return;
        if (AmongUsClient.Instance.ClientId == clientId)
        {
            player.SetRole(role, true);
            return;
        }

        var message = new RpcSetRoleMessage(player.NetId, role, true);
        RpcUtils.LateSpecificSendMessage(message, clientId, SendOption.Reliable);
    }

    public static (RoleTypes RoleType, CustomRoles CustomRole) GetRoleMap(this PlayerControl player, byte targetId = byte.MaxValue) => Utils.GetRoleMap(player.PlayerId, targetId);

    /// <summary>
    /// Revives the player if the given roletype is alive and player is dead.
    /// </summary>
    public static void RpcRevive(this PlayerControl player)
    {
        if (player == null) return;
        if (!player.Data.IsDead && player.IsAlive())
        {
            Logger.Warn($"Invalid Revive for {player.GetRealName()} / player have data is dead: {player.Data.IsDead}, in game states is dead: {!player.IsAlive()}", "RpcRevive");
            return;
        }

        if (player.HasGhostRole())
        {
            player.GetRoleClass().OnRemove(player.PlayerId);
            player.RpcSetCustomRole(player.GetRoleMap().CustomRole, false, false);
            player.GetRoleClass().OnAdd(player.PlayerId);
        }

        if (Camouflage.IsCamouflage)
            Camouflage.RpcSetSkin(player);

        var customRole = player.GetCustomRole();
        Main.PlayerStates[player.PlayerId].IsDead = false;
        Main.PlayerStates[player.PlayerId].deathReason = PlayerState.DeathReason.etc;

        player.RpcChangeRoleBasis(customRole, true);
        player.ResetKillCooldown();
        player.SyncSettings();
        player.SetKillCooldown();
        player.RpcResetAbilityCooldown();
        player.SyncGeneralOptions();

        Utils.NotifyRoles(SpecifyTarget: player);
    }
    /// <summary>
    /// Changes the Role Basis of player during the game
    /// </summary>
    /// <param name="newCustomRole">The custom role to change and auto set role type for others</param>
    public static void RpcChangeRoleBasis(this PlayerControl player, CustomRoles newCustomRole, bool loggerRoleMap = false)
    {
        if (!CanPerformInGameHostAction(AmongUsClient.Instance.AmHost, GameStates.IsInGame, player != null)) return;

        var playerClientId = player.GetClientId();
        var newRoleType = newCustomRole.GetRoleTypes();

        // sender => player clientid
        if (newCustomRole.IsDesyncRole())
        {
            foreach (var target in Main.EnumeratePlayerControls())
            {
                if (target.PlayerId == player.PlayerId)
                {
                    if (player.AmOwner)
                    {
                        player.SetRole(newRoleType, true);
                        continue;
                    }

                    var message = new RpcSetRoleMessage(player.NetId, newRoleType, true);
                    RpcUtils.LateSpecificSendMessage(message, playerClientId, SendOption.Reliable);

                    continue;
                }

                if (target.IsAlive() || !target.Data.IsDead && !target.Data.Disconnected)
                {
                    var roletype = target.GetCustomRole().GetVNRole() is CustomRoles.Noisemaker ? RoleTypes.Noisemaker : RoleTypes.Crewmate;
                    var message = new RpcSetRoleMessage(target.NetId, target.HasImpKillButton() ? RoleTypes.Scientist : roletype, true);
                    RpcUtils.LateSpecificSendMessage(message, playerClientId, SendOption.Reliable);

                    if (target.AmOwner)
                    {
                        player.SetRole(RoleTypes.Scientist, true);
                        continue;
                    }

                    var message2 = new RpcSetRoleMessage(player.NetId, RoleTypes.Scientist, true);
                    RpcUtils.LateSpecificSendMessage(message2, target.GetClientId(), SendOption.Reliable);
                }
            }
        }
        else
        {
            foreach (var target in Main.EnumeratePlayerControls())
            {
                if (target.PlayerId == player.PlayerId)
                {
                    if (player.AmOwner)
                    {
                        player.SetRole(newRoleType, true);
                        continue;
                    }

                    var message = new RpcSetRoleMessage(player.NetId, newRoleType, true);
                    RpcUtils.LateSpecificSendMessage(message, playerClientId, SendOption.Reliable);
                    continue;
                }

                if (target.IsAlive() || !target.Data.IsDead && !target.Data.Disconnected)
                {
                    var targetRole = target.GetCustomRole();

                    var message = new RpcSetRoleMessage(target.NetId, targetRole.IsDesyncRole() ? RoleTypes.Scientist : targetRole.GetRoleTypes(), true);
                    RpcUtils.LateSpecificSendMessage(message, playerClientId, SendOption.Reliable);

                    if (target.AmOwner)
                    {
                        player.SetRole(targetRole.IsDesyncRole() ? RoleTypes.Scientist : targetRole.GetRoleTypes(), true);
                        continue;
                    }

                    var message2 = new RpcSetRoleMessage(player.NetId, newRoleType, true);
                    RpcUtils.LateSpecificSendMessage(message2, target.GetClientId(), SendOption.Reliable);
                }
            }
        }
        Logger.Info($"{player.GetNameWithRole()}'s role basis was changed to {newRoleType} ({newCustomRole}) newRoleIsDesync: {newCustomRole.IsDesyncRole()}", nameof(RpcChangeRoleBasis));
    }

    /// <summary>
    /// Changes the RoleType but have same CustomRole of player during the game
    /// </summary>
    public static void RpcSetRoleType(this PlayerControl player, RoleTypes roleType, bool removeFromDesyncList)
    {
        if (!CanPerformInGameHostAction(AmongUsClient.Instance.AmHost, GameStates.IsInGame, player != null)) return;

        var customRole = player.GetCustomRole();
        player.RpcSetRole(roleType, canOverrideRole: true);

        foreach (var seer in Main.EnumeratePlayerControls())
        {
            RpcSetRoleReplacer.RoleMap[(seer.PlayerId, player.PlayerId)] = (roleType, customRole);
        }

        if (removeFromDesyncList)
            Main.DesyncPlayerList.Remove(player.PlayerId);
    }
    /// <summary>
    /// Full reassign tasks for player
    /// </summary>
    public static void RpcResetTasks(this PlayerControl player)
    {
        if (!CanPerformInGameHostAction(AmongUsClient.Instance.AmHost, GameStates.IsInGame, player != null)) return;

        player.Data.RpcSetTasks(new Il2CppStructArray<byte>(0));
        Main.PlayerStates[player.PlayerId].InitTask(player);
    }

    public static bool CanPerformInGameHostAction(bool isHost, bool isInGame, bool hasPlayer)
    {
        return isHost && isInGame && hasPlayer;
    }

    public static void RpcSetPetDesync(this PlayerControl player, string petId, PlayerControl seer)
    {
        var clientId = seer.GetClientId();
        if (clientId == -1) return;
        if (IsLocalClient(AmongUsClient.Instance.ClientId, clientId))
        {
            player.SetPet(petId);
            return;
        }
        player.Data.DefaultOutfit.PetSequenceId += 10;
        var message = new RpcSetPetStrMessage(player.NetId, petId, player.GetNextRpcSequenceId(RpcCalls.SetPetStr));
        RpcUtils.LateSpecificSendMessage(message, clientId, SendOption.Reliable);
    }

    public static bool IsLocalClient(int currentClientId, int targetClientId) => currentClientId == targetClientId;

    public static void RpcExile(this PlayerControl player)
    {
        player.Exiled();
        LegacyRpcSenders.SendExiled(player.NetId);
    }
    public static void RpcExileDesync(this PlayerControl player, PlayerControl seer)
    {
        var clientId = seer.GetClientId();
        if (IsLocalClient(AmongUsClient.Instance.ClientId, clientId))
        {
            player.Exiled();
            return;
        }

        LegacyRpcSenders.SendExiled(player.NetId, clientId);
    }
    public static void RpcExileV2(this PlayerControl player)
    {
        if (player.Is(CustomRoles.Susceptible))
        {
            Susceptible.CallEnabledAndChange(player);
        }
        player.Exiled();

        LegacyRpcSenders.SendExiled(player.NetId);
    }
    public static void RpcCastVote(this PlayerControl player, byte suspectIdx)
    {
        if (!GameStates.IsMeeting)
        {
            Logger.Info($"Cancelled RpcCastVote for {player?.Data.PlayerName} because there is no meeting", nameof(RpcCastVote));
            return;
        }
        if (player == null) return;
        var playerId = player.PlayerId;

        if (AmongUsClient.Instance.AmHost)
        {
            MeetingHud.Instance.CmdCastVote(playerId, suspectIdx);
        }
        else
        {
            var writer = CustomRpcSender.Create("Cast Vote", SendOption.Reliable);
            writer.AutoStartRpc(MeetingHud.Instance.NetId, (byte)RpcCalls.CastVote)
                .Write(playerId)
                .Write(suspectIdx)
            .EndRpc();
            writer.SendMessage();
        }
    }
    public static void RpcClearVoteDelay(this MeetingHud meeting, PlayerId clientId)
    {
        _ = new LateTask(() =>
        {
            if (meeting == null)
            {
                Logger.Info($"Cannot be cleared because meetinghud is null", nameof(RpcClearVoteDelay));
                return;
            }
            if (AmongUsClient.Instance.ClientId == clientId)
            {
                meeting.ClearVote(clientId, meeting.AmOwner);
                return;
            }
            var writer = CustomRpcSender.Create("Clear Vote", SendOption.Reliable);
            writer.AutoStartRpc(meeting.NetId, (byte)RpcCalls.ClearVote, clientId).EndRpc();
            writer.SendMessage();
        }, 0.5f, "Clear Vote");
    }
    public static bool UsesJudgeAbilityAsTrigger(this PlayerControl player)
    {
        CustomRoles role = player.GetCustomRole();
        return UsesJudgeAbilityAsTrigger(player.IsModded(), role, customRole => customRole.UsesJudgeAbilityAsTrigger());
    }

    public static bool UsesJudgeAbilityAsTrigger(bool isModded, CustomRoles role, Func<CustomRoles, bool> roleUsesJudgeAbility)
    {
        if (isModded && role is CustomRoles.Councillor
            or CustomRoles.Inspector
            or CustomRoles.Prosecutor
            or CustomRoles.Retributionist
            or CustomRoles.Starspawn
            or CustomRoles.Swapper)
        {
            return false;
        }

        return roleUsesJudgeAbility(role);
    }
    public static void RpcSetNameEx(this PlayerControl player, string name)
    {
        name = SanitizePlayerName(name);
        foreach (var seer in Main.EnumeratePlayerControls())
        {
            Main.LastNotifyNames[(player.PlayerId, seer.PlayerId)] = name;
        }

        Logger.Info($"Set:{player?.Data?.PlayerName}:{name} for All", nameof(RpcSetNameEx));
        player.RpcSetName(name);
    }

    public static void RpcSetNamePrivate(this PlayerControl player, string name, PlayerControl seer = null, bool force = false)
    {
        //player: player whose name needs to be changed
        //seer: player who can see name changes
        if (player == null || name == null || !AmongUsClient.Instance.AmHost) return;
        if (seer == null) seer = player;

        name = SanitizePlayerName(name);
        Logger.Info($"Call:{player?.Data?.PlayerName}{player.PlayerId}:{Main.LastNotifyNames[(player.PlayerId, seer.PlayerId)]} => {name} for {seer?.GetNameWithRole()?.RemoveHtmlTags()}{seer.PlayerId}", nameof(RpcSetNamePrivate));

        if (!force && Main.LastNotifyNames[(player.PlayerId, seer.PlayerId)] == name)
        {
            Logger.Info($"Cancel", nameof(RpcSetNamePrivate));
            return;
        }
        Main.LastNotifyNames[(player.PlayerId, seer.PlayerId)] = name;
        Logger.Info($"Cached", nameof(RpcSetNamePrivate));

        var leftPlayer = OnPlayerLeftPatch.LeftPlayerId;
        if (seer?.PlayerId == leftPlayer || player?.PlayerId == leftPlayer) return;

        var clientId = seer.GetClientId();
        if (clientId == -1) return;

        var message = new RpcSetNameMessage(player.NetId, player.Data.NetId, name);
        RpcUtils.LateSpecificSendMessage(message, clientId, SendOption.Reliable);
        Logger.Info($"Set", nameof(RpcSetNamePrivate));
    }

    public static string SanitizePlayerName(string name) => name.Replace("color=", string.Empty);

    public static void RpcEnterVentDesync(this PlayerPhysics physics, int ventId, PlayerControl seer)
    {
        if (physics == null) return;

        var clientId = seer.GetClientId();
        if (IsLocalClient(AmongUsClient.Instance.ClientId, clientId))
        {
            physics.StopAllCoroutines();
            physics.StartCoroutine(physics.CoEnterVent(ventId));
            return;
        }
        MessageWriter writer = AmongUsClient.Instance.StartRpcImmediately(physics.NetId, (byte)RpcCalls.EnterVent, SendOption.Reliable, seer.GetClientId());
        writer.WritePacked(ventId);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }
    public static void RpcExitVentDesync(this PlayerPhysics physics, int ventId, PlayerControl seer)
    {
        if (physics == null) return;

        var clientId = seer.GetClientId();
        if (IsLocalClient(AmongUsClient.Instance.ClientId, clientId))
        {
            physics.StopAllCoroutines();
            physics.StartCoroutine(physics.CoExitVent(ventId));
            return;
        }
        MessageWriter writer = AmongUsClient.Instance.StartRpcImmediately(physics.NetId, (byte)RpcCalls.ExitVent, SendOption.Reliable, seer.GetClientId());
        writer.WritePacked(ventId);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }
    public static void RpcBootFromVentDesync(this PlayerPhysics physics, int ventId, PlayerControl seer)
    {
        if (physics == null) return;

        var clientId = seer.GetClientId();
        if (IsLocalClient(AmongUsClient.Instance.ClientId, clientId))
        {
            physics.BootFromVent(ventId);
            return;
        }

        var message = new RpcBootFromVentMessage(physics.NetId, ventId);
        RpcUtils.LateSpecificSendMessage(message, clientId, SendOption.Reliable);
    }
    /// <summary>
    /// ONLY to be used when killer surely may kill the target, please check with killer.RpcCheckAndMurder(target, check: true) for indirect kill.
    /// </summary>
    public static void RpcMurderPlayer(this PlayerControl killer, PlayerControl target)
    {
        // If Target is Dollmaster or Possessed Player run Dollmasters kill check instead.
        if (DollMaster.SwapPlayerInfo(target) != target)
        {
            DollMaster.CheckMurderAsPossessed(killer, target);
            return;
        }

        killer.RpcMurderPlayer(target, true);
    }
    public static void RpcGuardAndKill(this PlayerControl killer, PlayerControl target = null, bool forObserver = false, bool fromSetKCD = false)
    {
        if (!AmongUsClient.Instance.AmHost)
        {
            var caller = new System.Diagnostics.StackFrame(1, false);
            var callerMethod = caller.GetMethod();
            string callerMethodName = callerMethod.Name;
            string callerClassName = callerMethod.DeclaringType.FullName;
            Logger.Warn($"Modded non-host client activated RpcGuardAndKill from {callerClassName}.{callerMethodName}", nameof(RpcGuardAndKill));
            return;
        }

        if (target == null) target = killer;

        Logger.Info($"RpcGuardAndKill for [{killer.PlayerId}]{killer.GetRealName()} => [{target.PlayerId}]{target.GetRealName()}, forObserver: {forObserver}, fromSetKCD: {fromSetKCD}", nameof(RpcGuardAndKill));

        // Check Observer
        if (ShouldActivateObserverGuardAnimation(Observer.HasEnabled, forObserver, MeetingStates.FirstMeeting))
        {
            Observer.ActivateGuardAnimation(killer.PlayerId, target);
        }

        // Vanilla clients can black-screen when they receive the modded
        // DataFlag/game-options payload that accompanies the synthetic
        // FailedProtected murder. Use the game's native shield animation for
        // vanilla clients instead; modded clients keep the existing path.
        if (!killer.IsModded())
        {
            int colorId = killer.Data?.DefaultOutfit?.ColorId ?? 0;
            killer.RpcSpecificProtectPlayer(target, colorId);
        }
        // Host
        else if (killer.IsHost())
        {
            killer.MurderPlayer(target, MurderResultFlags.FailedProtected);
        }
        // Other modded clients
        else
        {
            LegacyRpcSenders.SendGuardAndKill(killer, target, killer.OwnerId);
        }

        if (!fromSetKCD) killer.SetKillTimer(half: true);
    }

    public static bool ShouldActivateObserverGuardAnimation(bool hasObserver, bool isForObserver, bool isFirstMeeting)
    {
        return hasObserver && !isForObserver && !isFirstMeeting;
    }

    public static void SetKillCooldown(this PlayerControl player, float time = -1f, PlayerControl target = null, bool forceAnime = false)
    {
        if (player == null) return;

        if (!player.HasImpKillButton(considerVanillaShift: true)) return;
        if (player.HasImpKillButton(false) && !player.CanUseKillButton()) return;

        if (AntiBlackout.SkipTasks)
        {
            Logger.Info($"player {player.PlayerId} should reset cooldown ({(time >= 0f ? time : Main.AllPlayerKillCooldown[player.PlayerId])}) while AntiBlackout", nameof(SetKillCooldown));
        }

        player.SetKillTimer(CD: time);
        if (target == null) target = player;

        Logger.Info($"SetKillCooldown for [{player.PlayerId}]{player.GetRealName()} => [{time}, forceAnime: {forceAnime}]", nameof(SetKillCooldown));

        if (time >= 0f) Main.AllPlayerKillCooldown[player.PlayerId] = time * 2;
        else Main.AllPlayerKillCooldown[player.PlayerId] *= 2;
        if (player.GetRoleClass() is Glitch gc)
        {
            if (gc.NotSetCD)
            {
                gc.NotSetCD = false;
            }
            else
            {
                gc.LastKill = Utils.GetTimeStamp() + ((int)(time / 2) - Glitch.KillCooldown.GetInt());
                gc.KCDTimer = (int)(time / 2);
            }
        }
        else if (forceAnime || !player.IsModded())
        {
            if (player.AmOwner)
            {
                time = Main.AllPlayerKillCooldown[player.PlayerId] /= 2;
                target.ShowFailedMurder();
                player.SetKillTimer(time);
            }
            else if (player.IsModded())
            {
                time = Main.AllPlayerKillCooldown[player.PlayerId] /= 2;
                player.SetKillTimer(time);

                LegacyRpcSenders.SendGuardAndKillModded(player, target, time, player.OwnerId);
            }
            else
            {
                player.SyncSettings();
                player.RpcGuardAndKill(target, fromSetKCD: true);
            }
        }
        else
        {
            time = Main.AllPlayerKillCooldown[player.PlayerId] / 2;
            if (player.IsHost()) PlayerControl.LocalPlayer.SetKillTimer(time);
            else
            {
                LegacyRpcSenders.SendSetKillTimer(PlayerControl.LocalPlayer.NetId, time, player.GetClientId());
            }
            // Check Observer
            if (Observer.HasEnabled)
            {
                Observer.ActivateGuardAnimation(target.PlayerId, target);
            }
        }
        player.ResetKillCooldown();
    }
    public static void SetKillCooldownV2(this PlayerControl player, float time = -1f)
    {
        if (player == null) return;
        if (!player.CanUseKillButton()) return;
        player.SetKillTimer(CD: time);
        if (time >= 0f) Main.AllPlayerKillCooldown[player.PlayerId] = time * 2;
        else Main.AllPlayerKillCooldown[player.PlayerId] *= 2;
        player.RpcGuardAndKill(fromSetKCD: true);
        player.ResetKillCooldown();
    }
    public static void SetKillCooldownV3(this PlayerControl player, float time = -1f, PlayerControl target = null, bool forceAnime = false)
    {
        if (player == null) return;
        if (!player.CanUseKillButton()) return;
        player.SetKillTimer(CD: time);
        if (target == null) target = player;
        if (time >= 0f) Main.AllPlayerKillCooldown[player.PlayerId] = time * 2;
        else Main.AllPlayerKillCooldown[player.PlayerId] *= 2;
        if (forceAnime || !player.IsModded())
        {
            player.RpcGuardAndKill(target, fromSetKCD: true);
        }
        else
        {
            time = Main.AllPlayerKillCooldown[player.PlayerId] / 2;
            if (player.IsHost()) PlayerControl.LocalPlayer.SetKillTimer(time);
            else
            {
                LegacyRpcSenders.SendSetKillTimer(PlayerControl.LocalPlayer.NetId, time, player.GetClientId());
            }
            // Check Observer
            if (Observer.HasEnabled)
            {
                Observer.ActivateGuardAnimation(target.PlayerId, target);
            }
        }
        player.ResetKillCooldown();
    }

    public static void RpcShowGuardAndKill(this PlayerControl seer, PlayerControl target)
    {
        MessageWriter writer = AmongUsClient.Instance.StartRpcImmediately(PlayerControl.LocalPlayer.NetId, (byte)CustomRPC.PlayGuardAndKill, RpcSendOption, seer.OwnerId);
        writer.WriteNetObject(target);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }
    public static void RpcSpecificShapeshift(this PlayerControl player, PlayerControl target, bool shouldAnimate)
    {
        if (!AmongUsClient.Instance.AmHost) return;
        if (player.IsHost())
        {
            player.Shapeshift(target, shouldAnimate);
            return;
        }
        MessageWriter messageWriter = AmongUsClient.Instance.StartRpcImmediately(player.NetId, (byte)RpcCalls.Shapeshift, SendOption.Reliable, player.GetClientId());
        messageWriter.WriteNetObject(target);
        messageWriter.Write(shouldAnimate);
        AmongUsClient.Instance.FinishRpcImmediately(messageWriter);
    }
    public static void RpcSpecificRejectShapeshift(this PlayerControl player, PlayerControl target, bool shouldAnimate)
    {
        if (!AmongUsClient.Instance.AmHost) return;
        foreach (var seer in Main.EnumeratePlayerControls())
        {
            if (seer != player)
            {
                MessageWriter msg = AmongUsClient.Instance.StartRpcImmediately(player.NetId, (byte)RpcCalls.RejectShapeshift, SendOption.Reliable, seer.GetClientId());
                AmongUsClient.Instance.FinishRpcImmediately(msg);
            }
            else
            {
                player.RpcSpecificShapeshift(target, shouldAnimate);
            }
        }
    }
    public static void DoUnShiftState(this PlayerControl unshifter, bool updateName = false)
    {
        if (!AmongUsClient.Instance.AmHost || !unshifter.IsAlive() || !Main.UnShapeShifter.Contains(unshifter.PlayerId)) return;

        Logger.Info($"Set UnShift State: {unshifter.GetNameWithRole()}", "DoUnShiftState");

        if (unshifter.IsHost())
        {
            // Host is Unshapeshifter, make button into unshapeshift state
            PlayerControl.LocalPlayer.waitingForShapeshiftResponse = false;
            var newOutfit = PlayerControl.LocalPlayer.Data.Outfits[PlayerOutfitType.Default];
            PlayerControl.LocalPlayer.RawSetOutfit(newOutfit, PlayerOutfitType.Shapeshifted);
            PlayerControl.LocalPlayer.shapeshiftTargetPlayerId = PlayerControl.LocalPlayer.PlayerId;
            DestroyableSingleton<HudManager>.Instance.AbilityButton.OverrideText(DestroyableSingleton<TranslationController>.Instance.GetString(StringNames.ShapeshiftAbilityUndo));
            return;
        }

        var currentOutfit = unshifter.Data.Outfits[PlayerOutfitType.Default];
        unshifter.RpcSpecificShapeshift(PlayerControl.LocalPlayer, false);
        unshifter.RawSetOutfit(currentOutfit, PlayerOutfitType.Shapeshifted);
        Main.CheckShapeshift[unshifter.PlayerId] = false;

        _ = new LateTask(() =>
        {
            if (currentOutfit != null)
            {
                unshifter?.SetNewOutfit(currentOutfit);
                unshifter?.Data?.MarkDirty();
            }

            if (updateName)
            {
                Utils.NotifyRoles(SpecifySeer: unshifter, NoCache: true, ForceLoop: false);
            }
        }, 0.2f, "Wait and change outfit", shoudLog: false);
    }
    public static Vent GetClosestVent(this PlayerControl player)
    {
        var pos = player.GetCustomPosition();
        return ShipStatus.Instance.AllVents.Where(x => x != null).MinBy(x => Vector2.Distance(pos, x.transform.position));
    }

    public static List<Vent> GetVentsFromClosest(this PlayerControl player)
    {
        Vector2 playerpos = player.transform.position;
        List<Vent> vents = new(ShipStatus.Instance.AllVents);
        vents.Sort((v1, v2) => Vector2.Distance(playerpos, v1.transform.position).CompareTo(Vector2.Distance(playerpos, v2.transform.position)));

        // If player is inside a vent, we get the nearby vents that the player can snapto and insert them to the top of the list
        // Idk how to directly get the vent a player is in, so just assume the closet vent from the player is the vent that player is in
        // Not sure about whether inVent flags works 100% correct here. Maybe player is being kicked from a vent and inVent flags can return true there
        if ((player.MyPhysics.Animations.IsPlayingEnterVentAnimation() || player.walkingToVent || player.inVent) && vents[0] != null)
        {
            var nextvents = vents[0].NearbyVents.ToList();
            nextvents.RemoveAll(v => v == null);

            foreach (var vent in nextvents)
            {
                vents.Remove(vent);
            }

            vents.InsertRange(0, nextvents.FindAll(v => v != null));
        }

        return vents;
    }

    /// <summary>
    /// Update vent interaction if player again can use vent
    /// Or vice versa if he cannot use it
    /// </summary>
    public static void RpcSetVentInteraction(this PlayerControl player)
    {
        VentSystemDeterioratePatch.SerializeV2(ShipStatus.Instance.Systems[SystemTypes.Ventilation].CastFast<VentilationSystem>(), player);
    }
    public static void RpcSetSpecificScanner(this PlayerControl target, PlayerControl seer, bool IsActive)
    {
        var seerClientId = seer.GetClientId();
        if (seerClientId == -1) return;
        byte cnt = ++target.scannerCount;
        if (AmongUsClient.Instance.ClientId == seerClientId)
        {
            target.SetScanner(IsActive, cnt);
            return;
        }

        var message = new RpcSetScannerMessage(target.NetId, IsActive, cnt);
        RpcUtils.LateSpecificSendMessage(message, seerClientId, SendOption.Reliable);

        target.scannerCount = cnt;
    }
    public static void RpcCheckVanishDesync(this PlayerControl player, PlayerControl seer)
    {
        if (IsLocalClient(AmongUsClient.Instance.ClientId, seer.GetClientId()))
        {
            player.CheckVanish();
            return;
        }

        LegacyRpcSenders.SendCheckVanish(player.NetId, seer.OwnerId);
    }
    public static void RpcStartVanishDesync(this PlayerControl player, PlayerControl seer)
    {
        if (IsLocalClient(AmongUsClient.Instance.ClientId, seer.GetClientId()))
        {
            player.SetRoleInvisibility(true, false, true);
            return;
        }

        LegacyRpcSenders.SendVanish(player.NetId, seer.OwnerId);
    }
    public static void RpcCheckAppearDesync(this PlayerControl player, bool shouldAnimate, PlayerControl seer)
    {
        if (IsLocalClient(AmongUsClient.Instance.ClientId, seer.GetClientId()))
        {
            player.CheckAppear(shouldAnimate);
            return;
        }

        LegacyRpcSenders.SendCheckAppear(player.NetId, shouldAnimate, seer.OwnerId);
    }
    public static void RpcStartAppearDesync(this PlayerControl player, bool shouldAnimate, PlayerControl seer)
    {
        if (IsLocalClient(AmongUsClient.Instance.ClientId, seer.GetClientId()))
        {
            player.SetRoleInvisibility(false, shouldAnimate, true);
            return;
        }

        LegacyRpcSenders.SendAppear(player.NetId, shouldAnimate, seer.OwnerId);
    }
    public static void RpcCheckAppear(this PlayerControl player, bool shouldAnimate)
    {
        player.CheckAppear(shouldAnimate);
        MessageWriter messageWriter = AmongUsClient.Instance.StartRpcImmediately(player.NetId, (byte)RpcCalls.CheckAppear, RpcSendOption);
        messageWriter.Write(shouldAnimate);
        AmongUsClient.Instance.FinishRpcImmediately(messageWriter);
    }
    public static void RpcSpecificMurderPlayer(this PlayerControl killer, PlayerControl target, PlayerControl seer)
    {
        if (seer.IsHost())
        {
            killer.MurderPlayer(target, MurderResultFlags.Succeeded);
            return;
        }

        LegacyRpcSenders.SendMurderPlayer(killer.NetId, target.NetId, MurderResultFlags.Succeeded, seer.GetClientId());
    } //Must provide seer, target
    public static void RpcSpecificProtectPlayer(this PlayerControl killer, PlayerControl target = null, int colorId = 0)
    {
        if (AmongUsClient.Instance.AmClient)
        {
            killer.ProtectPlayer(target, colorId);
        }

        LegacyRpcSenders.SendProtectPlayer(killer.NetId, target.NetId, colorId, killer.GetClientId());
    }
    public static void RpcResetAbilityCooldown(this PlayerControl target)
    {
        if (!AmongUsClient.Instance.AmHost || target == null) return; // Nothing happens when run by anyone other than the host.
        Logger.Info($"Ability cooldown reset: {target.name}({target.PlayerId})", "RpcResetAbilityCooldown");

        if (target.GetRoleClass() is Glitch gc)
        {
            gc.LastHack = Utils.TimeStamp;
            gc.HackCDTimer = 10;
        }
        else if (PlayerControl.LocalPlayer.PlayerId == target.PlayerId)
        {
            //if target is the host, except for guardian angel, that breaks it.
            PlayerControl.LocalPlayer.Data.Role.SetCooldown();
        }
        else
        {
            LegacyRpcSenders.SendProtectPlayer(target.NetId, target.NetId, 0, target.GetClientId());
        }
        /*
            When a player puts up a barrier, the cooldown of the ability is reset regardless of the player's position.
            Due to the addition of logs, it is no longer possible to put up a barrier to nothing, so we have changed it to put up a 0 second barrier to oneself instead.
            This change disables guardian angel as a position.
            The cooldown of the host resets directly.
        */
    }
    public static void RpcDesyncUpdateSystem(this PlayerControl target, SystemTypes systemType, int amount)
    {
        var messageWriter = AmongUsClient.Instance.StartRpcImmediately(ShipStatus.Instance.NetId, (byte)RpcCalls.UpdateSystem, SendOption.Reliable, target.GetClientId());
        messageWriter.Write((byte)systemType);
        messageWriter.WriteNetObject(PlayerControl.LocalPlayer);
        messageWriter.Write((byte)amount);
        AmongUsClient.Instance.FinishRpcImmediately(messageWriter);
    }

    public static void RpcTeleportAllPlayers(Vector2 location)
    {
        foreach (var pc in Main.EnumerateAlivePlayerControls())
        {
            pc.RpcTeleport(location);
        }
    }
    public static void RpcDesyncTeleport(this PlayerControl player, Vector2 position, PlayerControl seer)
    {
        if (player == null) return;
        var netTransform = player.NetTransform;
        var clientId = seer.GetClientId();
        if (AmongUsClient.Instance.ClientId == clientId)
        {
            netTransform.SnapTo(position, (ushort)(6 + netTransform.lastSequenceId));
            return;
        }
        netTransform.lastSequenceId += 326;
        netTransform.SetDirtyBit(uint.MaxValue);

        ushort newSid = (ushort)(8 + netTransform.lastSequenceId);
        MessageWriter writer = AmongUsClient.Instance.StartRpcImmediately(netTransform.NetId, (byte)RpcCalls.SnapTo, SendOption.Reliable, clientId);
        NetHelpers.WriteVector2(position, writer);
        writer.Write(newSid);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }
    public static void RpcTeleport(this PlayerControl player, Vector2 position, bool isRandomSpawn = false, bool sendInfoInLogs = true)
    {
        if (sendInfoInLogs)
        {
            Logger.Info($" {player.GetNameWithRole().RemoveHtmlTags()} => {position}", nameof(RpcTeleport));
            Logger.Info($" Player Id: {player.PlayerId}", nameof(RpcTeleport));
        }

        // Don't check player status during random spawn
        if (!isRandomSpawn)
        {
            var cancelTeleport = false;

            if (player.inVent || player.MyPhysics.Animations.IsPlayingEnterVentAnimation())
            {
                Logger.Info($"Target: ({player.GetNameWithRole().RemoveHtmlTags()}) in vent", nameof(RpcTeleport));
                cancelTeleport = true;
            }
            else if (player.onLadder || player.MyPhysics.Animations.IsPlayingAnyLadderAnimation())
            {
                Logger.Warn($"Teleporting canceled - Target: ({player.GetNameWithRole().RemoveHtmlTags()}) is in on Ladder", nameof(RpcTeleport));
                cancelTeleport = true;
            }
            else if (player.inMovingPlat)
            {
                Logger.Warn($"Teleporting canceled - Target: ({player.GetNameWithRole().RemoveHtmlTags()}) use moving platform (Airship/Fungle)", nameof(RpcTeleport));
                cancelTeleport = true;
            }

            if (cancelTeleport)
            {
                player.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Impostor), GetString("ErrorTeleport")));
                return;
            }
        }

        var netTransform = player.NetTransform;

        if (AmongUsClient.Instance.AmHost)
        {
            // +328 because lastSequenceId has delay between the host and the vanilla client
            // And this cannot forced teleport the player
            netTransform.SnapTo(position, (ushort)(netTransform.lastSequenceId + 328));
            netTransform.SetDirtyBit(uint.MaxValue);
        }

        if (!AmongUsClient.Instance.AmHost && !netTransform.AmOwner)
        {
            Logger.Error($"Canceled RpcTeleport bcz I am not host and not the owner of {player.PlayerId}'s netTransform.", nameof(RpcTeleport));
            return;
        }

        if (!TryGetTeleportSendOption(Main.CurrentServerIsVanilla, Options.BypassRateLimitAC.GetBool(), player.PlayerId,
                FixedUpdateInNormalGamePatch.BufferTime, FixedUpdateInNormalGamePatch.TeleportBuffer, out var sendOption))
        {
            Logger.Error($"Canceled RpcTeleport bcz bufferTime is null.", nameof(RpcTeleport));
            return;
        }

        ushort newSid = (ushort)(netTransform.lastSequenceId + 8);
        MessageWriter messageWriter = AmongUsClient.Instance.StartRpcImmediately(netTransform.NetId, (byte)RpcCalls.SnapTo, sendOption);
        NetHelpers.WriteVector2(position, messageWriter);
        messageWriter.Write(newSid);
        AmongUsClient.Instance.FinishRpcImmediately(messageWriter);

        AFKDetector.TempIgnoredPlayers.Add(player.PlayerId);
        _ = new LateTask(() => AFKDetector.TempIgnoredPlayers.Remove(player.PlayerId), 0.2f + Utils.CalculatePingDelay());
    }

    public static bool TryGetTeleportSendOption(bool isVanillaServer, bool bypassRateLimit, byte playerId,
        IReadOnlyDictionary<byte, int> bufferTimes, IDictionary<byte, int> teleportBuffers, out SendOption sendOption)
    {
        sendOption = SendOption.Reliable;
        if (!isVanillaServer || !bypassRateLimit) return true;
        if (!bufferTimes.TryGetValue(playerId, out var bufferTime)) return false;

        if (!teleportBuffers.TryGetValue(playerId, out var teleportBuffer) || bufferTime <= teleportBuffer - 6)
        {
            teleportBuffers[playerId] = bufferTime;
            return true;
        }

        sendOption = SendOption.None;
        return true;
    }
    public static void RpcRandomVentTeleport(this PlayerControl player)
    {
        var vents = ShipStatus.Instance.AllVents;
        var vent = vents.RandomElement();

        Logger.Info($" {vent.transform.position}", nameof(RpcRandomVentTeleport));
        player.RpcTeleport(new Vector2(vent.transform.position.x, vent.transform.position.y + 0.3636f));
    }

    public static ClientData GetClient(this PlayerControl player)
    {
        try
        {
            var client = AmongUsClient.Instance.allClients.ToArray().FirstOrDefault(cd => cd.Character.PlayerId == player.PlayerId);
            return client;
        }
        catch
        {
            return null;
        }
    }
    public static int GetClientId(this PlayerControl player)
    {
        if (player == null) return -1;
        var data = player.Data;
        return data == null ? -1 : data.ClientId;
    }
    public static int GetClientId(this NetworkedPlayerInfo playerData) => playerData == null ? -1 : playerData.ClientId;

    /// <summary>
    /// Only roles (no add-ons)
    /// </summary>
    public static CustomRoles GetCustomRole(this NetworkedPlayerInfo player) => player == null || player.Object == null ? CustomRoles.Crewmate : player.Object.GetCustomRole();
    /// <summary>
    /// Only roles (no add-ons)
    /// </summary>
    public static CustomRoles GetCustomRole(this PlayerControl player)
    {
        if (player == null)
        {
            var caller = new System.Diagnostics.StackFrame(1, false);
            var callerMethod = caller.GetMethod();
            string callerMethodName = callerMethod.Name;
            string callerClassName = callerMethod.DeclaringType.FullName;
            Logger.Warn($"{callerClassName}.{callerMethodName} tried to retrieve CustomRole, but the target was null", nameof(GetCustomRole));
            return CustomRoles.Crewmate;
        }
        return Main.PlayerStates.TryGetValue(player.PlayerId, out var State) ? State.MainRole : CustomRoles.Crewmate;
    }

    public static List<CustomRoles> GetCustomSubRoles(this PlayerControl player)
    {
        if (player == null)
        {
            var caller = new System.Diagnostics.StackFrame(1, false);
            var callerMethod = caller.GetMethod();
            string callerMethodName = callerMethod.Name;
            string callerClassName = callerMethod.DeclaringType.FullName;
            Logger.Warn($"{callerClassName}.{callerMethodName} tried to get CustomSubRole, but the target was null", nameof(GetCustomSubRoles));
            return [CustomRoles.NotAssigned];
        }
        if (Main.PlayerStates.TryGetValue(player.PlayerId, out var State))
        {
            if (CopyCat.playerIdList.Contains(player.PlayerId)) return [.. State.SubRoles, .. CopyCat.OldAddons[player.PlayerId]];

            return State.SubRoles;
        }

        return [CustomRoles.NotAssigned];
    }
    public static CountTypes GetCountTypes(this PlayerControl player)
    {
        if (player == null)
        {
            var caller = new System.Diagnostics.StackFrame(1, false);
            var callerMethod = caller.GetMethod();
            string callerMethodName = callerMethod.Name;
            string callerClassName = callerMethod.DeclaringType.FullName;
            Logger.Warn($"{callerClassName}.{callerMethodName} tried to get CountTypes, but the target was null", nameof(GetCountTypes));
            return CountTypes.None;
        }

        return Main.PlayerStates.TryGetValue(player.PlayerId, out var State) ? State.countTypes : CountTypes.None;
    }

    public static DeadBody GetDeadBody(this NetworkedPlayerInfo playerData)
    {
        return UnityEngine.Object.FindObjectsOfType<DeadBody>().FirstOrDefault(bead => bead.ParentId == playerData.PlayerId);
    }

    public static float GetKillDistances(bool ovverideValue = false, int newValue = 2)
        => NormalGameOptionsV12.KillDistances[GetKillDistanceIndex(ovverideValue, newValue, Main.NormalOptions.KillDistance)];

    public static int GetKillDistanceIndex(bool overrideValue, int newValue, int configuredValue)
    {
        return Math.Clamp(overrideValue ? newValue : configuredValue, 0, 2);
    }

    public static void MarkDirtySettings(this PlayerControl player)
    {
        PlayerGameOptionsSender.SetDirty(player.PlayerId);
    }
    public static void SyncSettings(this PlayerControl player)
    {
        PlayerGameOptionsSender.SetDirty(player.PlayerId);
        PlayerGameOptionsSender.SendAllImmediately();
    }
    public static void WriteSettingsInWriter(this MessageWriter writer, PlayerControl player)
    {
        var optionsender = PlayerGameOptionsSender.AllSenders.OfType<PlayerGameOptionsSender>().FirstOrDefault(x => x.Player.PlayerId == player.PlayerId);
        if (optionsender == null) return;

        var options = optionsender.BuildGameOptions();

        var logicOptions = GameManager.Instance.LogicOptions;
        var id = GameManager.Instance.LogicComponents.IndexOf(logicOptions);

        writer.StartMessage(1);
        writer.WritePacked(GameManager.Instance.NetId);
        writer.StartMessage((byte)id); // LogicOptions is always 4 for normal, 5 for hns
        writer.WriteBytesAndSize(logicOptions.gameOptionsFactory.ToBytes(options, false));
        writer.EndMessage();
        writer.EndMessage();
    }
    public static TaskState GetPlayerTaskState(this PlayerControl player)
    {
        return Main.PlayerStates[player.PlayerId].TaskState;
    }
    public static string GetDisplayRoleAndSubName(this PlayerControl seer, PlayerControl target, bool isMeeting, bool notShowAddOns = false)
    {
        return Utils.GetDisplayRoleAndSubName(seer.PlayerId, target.PlayerId, isMeeting, notShowAddOns);
    }
    public static string GetSubRoleName(this PlayerControl player, bool forUser = false)
    {
        if (GameStates.IsHideNSeek) return string.Empty;

        var SubRoles = Main.PlayerStates[player.PlayerId].SubRoles.ToArray();
        if (SubRoles.Length == 0) return string.Empty;

        var sb = new StringBuilder();
        foreach (var role in SubRoles)
        {
            if (role == CustomRoles.NotAssigned) continue;
            sb.Append($"{Utils.ColorString(Color.white, " + ")}{Utils.GetRoleName(role, forUser)}");
        }

        return sb.ToString();
    }
    public static string GetAllRoleName(this PlayerControl player, bool forUser = true)
    {
        if (!player) return null;
        var text = Utils.GetRoleName(player.GetCustomRole(), forUser);
        text += player.GetSubRoleName(forUser);
        return text;
    }
    public static string GetNameWithRole(this PlayerControl player, bool forUser = false)
    {
        if (!forUser)
        {
            return GetRealName(player);
        }
        return $"{player?.Data?.PlayerName}" + (GameStates.IsInGame && Options.CurrentGameMode != CustomGameMode.FFA ? $"({player?.GetAllRoleName(forUser)})" : string.Empty);
    }
    public static string GetRoleColorCode(this PlayerControl player) => ((IPlayerControl)(ModdedPlayerControl)player).GetRoleColorCode();
    public static string GetRoleColorCode(this IPlayerControl player)
    {
        return Utils.GetRoleColorCode(player.GetCustomRole());
    }
    public static Color GetRoleColor(this PlayerControl player) => ((IPlayerControl)(ModdedPlayerControl)player).GetRoleColor();
    public static Color GetRoleColor(this IPlayerControl player)
    {
        return Utils.GetRoleColor(player.GetCustomRole());
    }
    public static void ResetPlayerCam(this PlayerControl pc, float delay = 0f)
    {
        if (pc == null || !AmongUsClient.Instance.AmHost || pc.IsModded()) return;

        var systemtypes = Utils.GetCriticalSabotageSystemType();

        _ = new LateTask(() =>
        {
            pc.RpcDesyncUpdateSystem(systemtypes, 128);
        }, 0f + delay, "Reactor Desync");

        _ = new LateTask(() =>
        {
            pc.RpcSpecificMurderPlayer(pc, pc);
        }, 0.2f + delay, "Murder To Reset Cam");

        _ = new LateTask(() =>
        {
            pc.RpcDesyncUpdateSystem(systemtypes, 16);

            if (GameStates.AirshipIsActive)
                pc.RpcDesyncUpdateSystem(systemtypes, 17);
        }, 0.4f + delay, "Fix Desync Reactor");
    }
    public static void ReactorFlash(this PlayerControl pc, float delay = 0f)
    {
        if (pc == null || pc.AmOwner) return;
        var systemtypes = Utils.GetCriticalSabotageSystemType();
        float FlashDuration = Options.KillFlashDuration.GetFloat();

        if (!ShipStatusSerializePatch.ReactorFlashList.Contains(pc.OwnerId))
        {
            ShipStatusSerializePatch.ReactorFlashList.Add(pc.OwnerId);
        }

        pc.RpcDesyncUpdateSystem(systemtypes, 128);

        _ = new LateTask(() =>
        {
            ShipStatusSerializePatch.ReactorFlashList.Remove(pc.OwnerId);
            pc.RpcDesyncUpdateSystem(systemtypes, 16);

            if (GameStates.AirshipIsActive)
                pc.RpcDesyncUpdateSystem(systemtypes, 17);

        }, FlashDuration + delay, "Fix Desync Reactor");
    }
    /// <summary>
    /// Gets the obfuscated playerId, taking Doppleganger/Rebirth into account
    /// </summary>
    /// <param name="player"></param>
    /// <returns></returns>
    public static byte GetVisiblePlayerId(this PlayerControl player)
    {
        return GetVisiblePlayerId(player.PlayerId, Main.PlayerStates[player.PlayerId].StolenId);
    }

    public static byte GetVisiblePlayerId(byte playerId, byte? stolenId)
    {
        return stolenId ?? playerId;
    }

    public static string GetRealName(this PlayerControl player, bool isMeeting = false, bool clientData = false)
    {
        if (player == null) return string.Empty;

        var client = player.GetClient();

        if (clientData && client != null)
        {
            if (Main.AllClientRealNames.TryGetValue(client.Id, out var realname)
                && !string.IsNullOrWhiteSpace(realname))
            {
                return realname;
            }

            if (!string.IsNullOrWhiteSpace(client.PlayerName))
                return client.PlayerName;
        }

        // AllPlayerNames is the host-authoritative name and does not change when
        // Among Us temporarily changes PlayerControl.name to "Player" during a
        // shapeshift/name serialization transition.
        if (Main.AllPlayerNames.TryGetValue(player.PlayerId, out var storedName)
            && !string.IsNullOrWhiteSpace(storedName)
            && !string.Equals(storedName, "Player", StringComparison.Ordinal))
        {
            if (isMeeting || string.IsNullOrWhiteSpace(player.name) || string.Equals(player.name, "Player", StringComparison.Ordinal))
                return storedName;
        }

        var dataName = player.Data?.PlayerName;
        if (!string.IsNullOrWhiteSpace(dataName) && !string.Equals(dataName, "Player", StringComparison.Ordinal))
            return dataName;

        if (!string.IsNullOrWhiteSpace(player.name) && !string.Equals(player.name, "Player", StringComparison.Ordinal))
            return player.name;

        if (!string.IsNullOrWhiteSpace(storedName))
            return storedName;

        if (client != null && !string.IsNullOrWhiteSpace(client.PlayerName))
            return client.PlayerName;

        return string.Empty;
    }
    private static readonly Dictionary<byte, bool> KillButtonCache = [];
    public static bool CanUseKillButton(this PlayerControl pc)
    {
        var result = CanUseKillButtonNested(pc);
        if (KillButtonCache.TryGetValue(pc.PlayerId, out var cachedResult) && cachedResult != result)
        {
            Logger.Info($"CanUseKillButton: {pc.GetNameWithRole()} => {result}", nameof(CanUseKillButton));
        }
        KillButtonCache[pc.PlayerId] = result;
        return result;
    }
    public static bool CanUseKillButtonNested(this PlayerControl pc)
    {
        if (pc == null || !pc.IsAlive() || Pelican.IsEaten(pc.PlayerId) || DollMaster.IsDoll(pc.PlayerId))
        {
            if (KillButtonCache.TryGetValue(pc.PlayerId, out var cachedResult) && cachedResult)
            {
                Logger.Info($"CanUseKillButton: {pc.GetNameWithRole()} => false; Player is not alive, eaten, or a doll", nameof(CanUseKillButton));
            }
            return false;
        }

        if (MeetingStates.FirstMeeting && !Options.ShieldedCanUseKillButton.GetBool() && pc.CheckFirstDied()) return false;
        if (pc.Is(CustomRoles.Killer) || Mastermind.PlayerIsManipulated(pc)) return true;
        if (pc.Is(CustomRoles.Narc) && !NarcManager.NarcCanUseKillButton(pc)) return false;

        var playerRoleClass = pc.GetRoleClass();
        if (playerRoleClass != null && playerRoleClass.CanUseKillButton(pc)) return true;

        return false;
    }
    public static bool HasKillButton(this PlayerControl pc)
    {
        if (!pc.IsAlive() || pc.Data.Role.Role == RoleTypes.GuardianAngel || Pelican.IsEaten(pc.PlayerId)) return false;

        return pc.GetCustomRole().HasImpBasis();
    }
    public static bool CanUseVents(this PlayerControl player) => player != null && (player.CanUseImpostorVentButton() || player.GetCustomRole().GetVNRole() == CustomRoles.Engineer);
    public static bool CantUseVent(this PlayerControl player, int ventId) => player == null || !player.CanUseVents() || (CustomRoleManager.BlockedVentsList.TryGetValue(player.PlayerId, out var blockedVents) && blockedVents.Contains(ventId));
    public static bool HasAnyBlockedVent(this PlayerControl player) => player != null && CustomRoleManager.BlockedVentsList.TryGetValue(player.PlayerId, out var blockedVents) && blockedVents.Any();
    public static bool NotUnlockVent(this PlayerControl player, int ventId) => player != null && CustomRoleManager.DoNotUnlockVentsList.TryGetValue(player.PlayerId, out var blockedVents) && blockedVents.Contains(ventId);

    public static bool CanUseImpostorVentButton(this PlayerControl pc)
    {
        if (!pc.IsAlive()) return false;
        if (GameStates.IsHideNSeek) return true;
        if (pc.Is(CustomRoles.Killer) || pc.Is(CustomRoles.Nimble)) return true;
        if (DollMaster.IsDoll(pc.PlayerId) || Circumvent.CantUseVent(pc)) return false;
        if (Necromancer.Killer && !pc.Is(CustomRoles.Necromancer)) return false;
        if (Amnesiac.PreviousAmnesiacCanVent(pc)) return true; //this is done because amnesiac has imp basis and if amnesiac remembers a role with different basis then player will not vent as `CanUseImpostorVentButton` is false

        var playerRoleClass = pc.GetRoleClass();
        if (playerRoleClass != null && playerRoleClass.CanUseImpostorVentButton(pc)) return true;

        return false;
    }
    public static bool CanUseSabotage(this PlayerControl pc)
    {
        if (pc.Is(Custom_Team.Impostor) && !pc.IsAlive() && Options.DeadImpCantSabotage.GetBool()) return false;
        if (NarcManager.CantUseSabotage(pc)) return false;

        var playerRoleClass = pc.GetRoleClass();
        if (playerRoleClass != null && playerRoleClass.CanUseSabotage(pc)) return true;

        return false;
    }
    public static void ResetKillCooldown(this PlayerControl player)
    {
        Main.AllPlayerKillCooldown[player.PlayerId] = Options.DefaultKillCooldown;

        // FFA
        if (player.Is(CustomRoles.Killer))
        {
            Main.AllPlayerKillCooldown[player.PlayerId] = FFAManager.FFA_KCD.GetFloat();
        }
        else
        {
            player.GetRoleClass()?.SetKillCooldown(player.PlayerId);
        }

        var playerSubRoles = player.GetCustomSubRoles();

        if (playerSubRoles.Any())
            foreach (var subRole in playerSubRoles)
            {
                switch (subRole)
                {
                    case CustomRoles.LastImpostor when player.PlayerId == LastImpostor.CurrentId:
                        LastImpostor.SetKillCooldown();
                        break;

                    case CustomRoles.Mare:
                        Main.AllPlayerKillCooldown[player.PlayerId] = Mare.KillCooldownInLightsOut.GetFloat();
                        break;

                    case CustomRoles.Overclocked:
                        Main.AllPlayerKillCooldown[player.PlayerId] -= Main.AllPlayerKillCooldown[player.PlayerId] * (Overclocked.OverclockedReduction.GetFloat() / 100);
                        break;

                    case CustomRoles.Diseased:
                        Diseased.IncreaseKCD(player);
                        break;

                    case CustomRoles.Antidote:
                        Antidote.ReduceKCD(player);
                        break;
                }
            }

        if (!player.HasImpKillButton(considerVanillaShift: false))
            Main.AllPlayerKillCooldown[player.PlayerId] = 300f;

        if (Main.AllPlayerKillCooldown[player.PlayerId] == 0)
        {
            Main.AllPlayerKillCooldown[player.PlayerId] = 0.3f;
        }

        Logger.Info($"Set {player.name} cooldown to {Main.AllPlayerKillCooldown[player.PlayerId]}", "ResetKillCooldown");
    }
    public static bool IsNonCrewSheriff(this PlayerControl sheriff) => ((IPlayerControl)(ModdedPlayerControl)sheriff).IsNonCrewSheriff();
    public static bool IsNonCrewSheriff(this IPlayerControl sheriff)
    {
        return sheriff != null && (sheriff.Is(CustomRoles.Madmate)
            || sheriff.Is(CustomRoles.Charmed)
            || sheriff.Is(CustomRoles.Infected)
            || sheriff.Is(CustomRoles.Contagious)
            || sheriff.Is(CustomRoles.Egoist)
            || sheriff.Is(CustomRoles.Enchanted));
    }
    public static bool ShouldBeDisplayed(this CustomRoles subRole)
    {
        return subRole is not
            CustomRoles.LastImpostor and not
            CustomRoles.Madmate and not
            CustomRoles.Charmed and not
            CustomRoles.Recruit and not
            CustomRoles.Admired and not
            CustomRoles.Soulless and not
            CustomRoles.Lovers and not
            CustomRoles.Infected and not
            CustomRoles.Enchanted and not
            CustomRoles.Contagious and not
            CustomRoles.Narc;
    }

    public static void AddInSwitchAddons(this PlayerControl Killed, PlayerControl target, CustomRoles addOn = CustomRoles.NotAssigned)
    {
        if (CustomRoleManager.AddonClasses.TryGetValue(addOn, out var IAddon))
        {
            IAddon?.Remove(Killed.PlayerId);
            IAddon?.Add(target.PlayerId, false);
        }
    }
    public static bool RpcCheckAndMurder(this PlayerControl killer, PlayerControl target, bool check = false)
    {
        var caller = new System.Diagnostics.StackFrame(1, false);
        var callerMethod = caller.GetMethod();
        string callerMethodName = callerMethod.Name;
        string callerClassName = callerMethod.DeclaringType.FullName;
        Logger.Msg($"RpcCheckAndMurder activated from: {callerClassName}.{callerMethodName}", "RpcCheckAndMurder");

        return CheckMurderPatch.RpcCheckAndMurder(killer, target, check);
    }
    public static bool CheckForInvalidMurdering(this PlayerControl killer, PlayerControl target, bool checkCanUseKillButton = false) => CheckMurderPatch.CheckForInvalidMurdering(killer, target, checkCanUseKillButton);
    public static void NoCheckStartMeeting(this PlayerControl reporter, NetworkedPlayerInfo target, bool force = false)
    {
        //Method that can cause a meeting to occur regardless of whether it is in sabotage.
        //If target is null, it becomes a button.
        if (Options.DisableMeeting.GetBool() && !force) return;

        SetUpRoleTextPatch.IsInIntro = false;
        ReportDeadBodyPatch.AfterReportTasks(reporter, target, true);
        MeetingRoomManager.Instance.AssignSelf(reporter, target);

        _ = new LateTask(() =>
        {
            if (AmongUsClient.Instance.AmHost)
            {
                DestroyableSingleton<HudManager>.Instance.OpenMeetingRoom(reporter);
                reporter.RpcStartMeeting(target);
            }
        }, 0.15f, "No Check StartMeeting");
    }
    public static bool IsHost(this InnerNetObject innerObject) => innerObject.OwnerId == AmongUsClient.Instance.HostId;
    public static bool IsHost(this byte playerId) => playerId.GetPlayer()?.OwnerId == AmongUsClient.Instance.HostId;
    public static bool IsModded(this PlayerControl player) => player != null && (player.AmOwner || player.IsHost() || Main.PlayerVersions.ContainsKey(player.GetClientId()));
    public static bool IsNonHostModdedClient(this PlayerControl pc) => pc != null && !pc.IsHost() && Main.PlayerVersions.ContainsKey(pc.GetClientId());

    public static List<PlayerControl> GetPlayersInAbilityRangeSorted(this PlayerControl player, bool ignoreColliders = false) => GetPlayersInAbilityRangeSorted(player, pc => true, ignoreColliders);

    public static List<PlayerControl> GetPlayersInAbilityRangeSorted(this PlayerControl player, Predicate<PlayerControl> predicate, bool ignoreColliders = false)
    {
        var rangePlayersIL = RoleBehaviour.GetTempPlayerList();
        List<PlayerControl> rangePlayers = [];
        player.Data.Role.GetPlayersInAbilityRangeSorted(rangePlayersIL, ignoreColliders);
        foreach (var pc in rangePlayersIL.GetFastEnumerator().Where(pc => predicate(pc)))
        {
            rangePlayers.Add(pc);
        }
        return rangePlayers;
    }
    public static bool IsNeutralKiller(this PlayerControl player) => ((ModdedPlayerControl)player).IsNeutralKiller();
    public static bool IsNeutralKiller(this IPlayerControl player) => player.GetCustomRole().IsNK();
    public static bool IsNeutralBenign(this PlayerControl player) => ((ModdedPlayerControl)player).IsNeutralBenign();
    public static bool IsNeutralBenign(this IPlayerControl player) => player.GetCustomRole().IsNB();
    public static bool IsNeutralEvil(this PlayerControl player) => ((ModdedPlayerControl)player).IsNeutralEvil();
    public static bool IsNeutralEvil(this IPlayerControl player) => player.GetCustomRole().IsNE();
    public static bool IsNeutralChaos(this PlayerControl player) => ((ModdedPlayerControl)player).IsNeutralChaos();
    public static bool IsNeutralChaos(this IPlayerControl player) => player.GetCustomRole().IsNC();
    public static bool IsNeutralParaih(this PlayerControl player) => ((ModdedPlayerControl)player).IsNeutralParaih();
    public static bool IsNeutralParaih(this IPlayerControl player) => player.GetCustomRole().IsNP();
    public static bool IsNeutralApocalypse(this PlayerControl player) => ((ModdedPlayerControl)player).IsNeutralApocalypse();
    public static bool IsNeutralApocalypse(this IPlayerControl player) => player.GetCustomRole().IsNA();
    public static bool IsTransformedNeutralApocalypse(this PlayerControl player) => ((ModdedPlayerControl)player).IsTransformedNeutralApocalypse();
    public static bool IsTransformedNeutralApocalypse(this IPlayerControl player) => player.GetCustomRole().IsTNA();
    public static bool IsNonNeutralKiller(this PlayerControl player) => ((ModdedPlayerControl)player).IsNonNeutralKiller();
    public static bool IsNonNeutralKiller(this IPlayerControl player) => player.GetCustomRole().IsNonNK();

    public static bool IsPlayerCoven(this PlayerControl player) => ((ModdedPlayerControl)player).IsPlayerCoven();
    public static bool IsPlayerCoven(this IPlayerControl player) => player.GetCustomRole().IsCoven();
    public static bool IsMurderedThisRound(this PlayerControl player) => player.PlayerId.IsMurderedThisRound();
    public static bool IsMurderedThisRound(this byte playerId) => Main.MurderedThisRound.Contains(playerId);

    public static DataFlagRateLimiter.QueuedAction SendGameData(this NetworkedPlayerInfo player)
    {
        return DataFlagRateLimiter.Enqueue(() =>
        {
            MessageWriter writer = MessageWriter.Get(SendOption.Reliable);
            writer.StartMessage(5);
            writer.Write(AmongUsClient.Instance.GameId);
            writer.StartMessage(1);
            writer.WritePacked(player.NetId);
            player.Serialize(writer, false);
            writer.EndMessage();
            writer.EndMessage();
            AmongUsClient.Instance.SendOrDisconnect(writer);
            writer.Recycle();
        });
    }

    public static bool KnowDeathReason(this PlayerControl seer, PlayerControl target)
    {
        bool isAutopsy = seer.Is(CustomRoles.Autopsy);
        return CanKnowDeathReason(Options.EveryoneCanSeeDeathReason.GetBool(), seer.Is(CustomRoles.Doctor),
            isAutopsy, !seer.IsAlive(), Options.GhostCanSeeDeathReason.GetBool(), target.IsAlive(),
            target.Is(CustomRoles.Gravestone))
            && (!isAutopsy || CanRevealDeathInfo(target.PlayerId));
    }

    public static bool CanKnowDeathReason(bool everyoneCanSee, bool isDoctor, bool isAutopsy, bool isGhost,
        bool ghostsCanSee, bool isTargetAlive, bool isGravestone)
    {
        return !isTargetAlive && (everyoneCanSee || isDoctor || isAutopsy || isGhost && ghostsCanSee || isGravestone);
    }

    // A player who dies during a meeting must remain hidden until the next
    // meeting starts. Players who were already dead when the meeting began are
    // already in DeadPassedMeetingPlayers and remain revealable.
    public static bool CanRevealDeathInfo(byte targetPlayerId)
        => !Main.PlayersDiedInMeeting.Contains(targetPlayerId);

    public static bool KnowDeadTeam(this PlayerControl seer, PlayerControl target)
        => CanKnowDeadTeam(seer.Is(CustomRoles.Necroview), target.IsAlive(), CanRevealDeathInfo(target.PlayerId));

    public static bool CanKnowDeadTeam(bool isNecroview, bool isTargetAlive)
        => CanKnowDeadTeam(isNecroview, isTargetAlive, true);

    public static bool CanKnowDeadTeam(bool isNecroview, bool isTargetAlive, bool canRevealDeathInfo)
        => isNecroview && !isTargetAlive && canRevealDeathInfo;

    public static bool KnowLivingTeam(this PlayerControl seer, PlayerControl target)
        => CanKnowLivingTeam(seer.Is(CustomRoles.Visionary), target.IsAlive());

    public static bool CanKnowLivingTeam(bool isVisionary, bool isTargetAlive) => isVisionary && !isTargetAlive;

    public static bool LogKnowRole(bool know, [CallerLineNumber] int line = 0)
    {
        Logger.Info($"{know} from line {line}", "KnowRoleTarget");
        return know;
    }

    public static bool KnowRoleTarget(PlayerControl seer, PlayerControl target)
    {
        Logger.Info($"{seer.GetRealName()} => {target.GetRealName()}", "KnowRoleTarget");
        if (Options.CurrentGameMode == CustomGameMode.FFA || GameEndCheckerForNormal.GameIsEnded) return LogKnowRole(true);
        else if (seer.Is(CustomRoles.GM) || target.Is(CustomRoles.GM) || (seer.AmOwner && Main.GodMode.Value)) return LogKnowRole(true);
        else if (Options.SeeEjectedRolesInMeeting.GetBool() && Main.PlayerStates[target.PlayerId].deathReason == PlayerState.DeathReason.Vote) return LogKnowRole(true);
        else if (Altruist.HasEnabled && seer.IsMurderedThisRound()) return LogKnowRole(false);
        else if (seer.GetCustomRole() == target.GetCustomRole() && seer.GetCustomRole().IsNK()) return LogKnowRole(true);
        else if (Lovers.LoverKnowRoles.GetBool() && seer.IsLoverWith(target)) return LogKnowRole(true);
        else if (Cupid.LoversKnowCupid.GetBool() && Cupid.IsCupidLover(target, seer)) return LogKnowRole(true);
        else if (Options.ImpsCanSeeEachOthersRoles.GetBool() && seer.CheckImpCanSeeAllies(CheckAsSeer: true) && target.CheckImpCanSeeAllies(CheckAsTarget: true)) return LogKnowRole(true);
        else if (Madmate.MadmateKnowWhosImp.GetBool() && seer.Is(CustomRoles.Madmate) && target.CheckImpCanSeeAllies(CheckAsTarget: true)) return LogKnowRole(true);
        else if (Madmate.ImpKnowWhosMadmate.GetBool() && target.Is(CustomRoles.Madmate) && seer.CheckImpCanSeeAllies(CheckAsSeer: true)) return LogKnowRole(true);
        else if (seer.CheckImpCanSeeAllies(CheckAsSeer: true) && target.GetCustomRole().IsGhostRole() && target.GetCustomRole().IsImpostor() && !Main.PlayerStates[target.PlayerId].IsNecromancer) return LogKnowRole(true);
        else if (seer.IsNeutralApocalypse() && target.IsNeutralApocalypse() && !Main.PlayerStates[seer.PlayerId].IsFalseRole && !Main.PlayerStates[target.PlayerId].IsFalseRole) return LogKnowRole(true);
        else if (Ritualist.EnchantedKnowsCoven.GetBool() && seer.Is(CustomRoles.Enchanted) && (target.Is(Custom_Team.Coven) || (Summoner.KnowSummonedRoles.GetBool() && target.Is(CustomRoles.Summoned))) && !Main.PlayerStates[target.PlayerId].IsRandomizer) return LogKnowRole(true);
        else if (target.Is(CustomRoles.Enchanted) && (seer.Is(Custom_Team.Coven) || (Summoner.KnowSummonedRoles.GetBool() && seer.Is(CustomRoles.Summoned))) && !Main.PlayerStates[seer.PlayerId].IsRandomizer) return LogKnowRole(true);
        else if ((target.Is(Custom_Team.Coven) || (Summoner.KnowSummonedRoles.GetBool() && target.Is(CustomRoles.Summoned))) && (seer.Is(Custom_Team.Coven) || (Summoner.KnowSummonedRoles.GetBool() && seer.Is(CustomRoles.Summoned))) && !Main.PlayerStates[seer.PlayerId].IsRandomizer && !Main.PlayerStates[target.PlayerId].IsRandomizer) return LogKnowRole(true);
        else if (target.GetRoleClass().KnowRoleTarget(seer, target)) return LogKnowRole(true);
        else if (seer.GetRoleClass().KnowRoleTarget(seer, target)) return LogKnowRole(true);
        else if (PotionMaster.CovenKnowRoleTarget(seer, target)) return LogKnowRole(true);
        else if (Consigliere.ImpKnowRoleTarget(seer, target)) return LogKnowRole(true);
        else if (Baker.ApocKnowRoleTarget(seer, target)) return LogKnowRole(true);
        else if (Solsticer.OtherKnowSolsticer(target)) return LogKnowRole(true);
        else if (Overseer.IsRevealedPlayer(seer, target)) return LogKnowRole(true);
        else if (Gravestone.EveryoneKnowRole(target)) return LogKnowRole(true);
        else if (Mimic.CanSeeDeadRoles(seer, target)) return LogKnowRole(true);
        else if (Workaholic.OthersKnowWorka(target)) return LogKnowRole(true);
        else if (Jackal.JackalKnowRole(seer, target)) return LogKnowRole(true);
        else if (Cultist.KnowRole(seer, target)) return LogKnowRole(true);
        else if (Infectious.KnowRole(seer, target)) return LogKnowRole(true);
        else if (Virus.KnowRole(seer, target)) return LogKnowRole(true);
        else if (Admirer.CheckKnowRoleTarget(seer, target)) return LogKnowRole(true);
        else if (NarcManager.KnowRoleOfTarget(seer, target)) return LogKnowRole(true);
        else if (Main.VisibleTasksCount && !seer.IsAlive())
        {
            if (Nemesis.PreventKnowRole(seer)) return LogKnowRole(false);
            if (Retributionist.PreventKnowRole(seer)) return LogKnowRole(false);
            if (Doppelganger.PreventKnowRole(seer)) return LogKnowRole(false);

            if (!Options.GhostCanSeeOtherRoles.GetBool())
                return LogKnowRole(false);
            else if (Options.PreventSeeRolesImmediatelyAfterDeath.GetBool() && !Main.DeadPassedMeetingPlayers.Contains(seer.PlayerId))
                return LogKnowRole(false);
            return LogKnowRole(true);
        }

        else return LogKnowRole(false);
    }
    public static bool ShowSubRoleTarget(this PlayerControl seer, PlayerControl target, CustomRoles subRole = CustomRoles.NotAssigned)
    {
        if (seer == null) return false;
        if (target == null) target = seer;

        if (seer.PlayerId == target.PlayerId) return true;
        else if (seer.Is(CustomRoles.GM) || target.Is(CustomRoles.GM) || seer.Is(CustomRoles.God) || (seer.AmOwner && Main.GodMode.Value)) return true;
        else if (Options.SeeEjectedRolesInMeeting.GetBool() && Main.PlayerStates[target.PlayerId].deathReason == PlayerState.DeathReason.Vote
                && (Options.ShowBetrayalAddonsOnEject.GetBool() || subRole is CustomRoles.Narc)// Narc is always shown regardless of the option
                && subRole.IsBetrayalAddonV2() && (subRole != CustomRoles.Egoist || Egoist.EgoistCountAsConverted.GetBool())) return true;
        else if (Options.ImpsCanSeeEachOthersAddOns.GetBool() && seer.CheckImpCanSeeAllies(CheckAsSeer: true) && target.CheckImpCanSeeAllies(CheckAsTarget: true) && !subRole.IsBetrayalAddon() && subRole != CustomRoles.Torch) return true;
        else if (Options.CovenCanSeeEachOthersAddOns.GetBool() && seer.Is(Custom_Team.Coven) && target.Is(Custom_Team.Coven) && !subRole.IsBetrayalAddon()) return true;
        else if (Options.ApocCanSeeEachOthersAddOns.GetBool() && seer.IsNeutralApocalypse() && target.IsNeutralApocalypse() && !subRole.IsBetrayalAddon()) return true;

        else if ((subRole is CustomRoles.Madmate
                or CustomRoles.Sidekick
                or CustomRoles.Recruit
                or CustomRoles.Admired
                or CustomRoles.Charmed
                or CustomRoles.Infected
                or CustomRoles.Contagious
                or CustomRoles.Egoist
                or CustomRoles.Enchanted
                or CustomRoles.Narc)
            && KnowSubRoleTarget(seer, target))
            return true;
        else if (Main.VisibleTasksCount && !seer.IsAlive())
        {
            if (Nemesis.PreventKnowRole(seer)) return false;
            if (Retributionist.PreventKnowRole(seer)) return false;
            if (Doppelganger.PreventKnowRole(seer)) return false;

            if (!Options.GhostCanSeeOtherRoles.GetBool())
                return false;
            else if (Options.PreventSeeRolesImmediatelyAfterDeath.GetBool() && !Main.DeadPassedMeetingPlayers.Contains(seer.PlayerId))
                return false;
            return true;
        }

        return false;
    }
    public static bool KnowSubRoleTarget(PlayerControl seer, PlayerControl target)
    {
        if (seer.CheckImpCanSeeAllies(CheckAsSeer: true))
        {
            // Imp know Madmate
            if (target.Is(CustomRoles.Madmate) && Madmate.ImpKnowWhosMadmate.GetBool())
                return true;

            // Ego-Imp know other Ego-Imp
            else if (seer.Is(CustomRoles.Egoist) && target.Is(CustomRoles.Egoist) && Egoist.ImpEgoistVisibalToAllies.GetBool())
                return true;
        }
        if (seer.Is(Custom_Team.Coven) && target.Is(CustomRoles.Enchanted) && Ritualist.EnchantedKnowsCoven.GetBool()) return true;

        if (Main.PlayerStates[seer.PlayerId].IsRandomizer) return false;
        if (Admirer.HasEnabled && Admirer.CheckKnowRoleTarget(seer, target)) return true;
        if (Cultist.HasEnabled && Cultist.KnowRole(seer, target)) return true;
        if (Infectious.HasEnabled && Infectious.KnowRole(seer, target)) return true;
        if (Virus.HasEnabled && Virus.KnowRole(seer, target)) return true;
        if (Jackal.HasEnabled)
        {
            if (seer.Is(CustomRoles.Jackal) || seer.Is(CustomRoles.Recruit))
                return target.Is(CustomRoles.Sidekick) || target.Is(CustomRoles.Recruit);

            else if (seer.Is(CustomRoles.Sidekick))
                return target.Is(CustomRoles.Recruit) || target.Is(CustomRoles.Sidekick);
        }
        else if (NarcManager.KnowRoleOfTarget(seer, target)) return true;

        return false;
    }

    public static bool CanBeTeleported(this PlayerControl player)
    {
        return CanBeTeleported(player.Data == null, Main.MeetingIsStarted, player.IsAlive(), player.inVent,
            player.walkingToVent, player.inMovingPlat, player.MyPhysics.Animations.IsPlayingEnterVentAnimation(),
            player.onLadder, player.MyPhysics.Animations.IsPlayingAnyLadderAnimation(), Pelican.IsEaten(player.PlayerId),
            MoonDancer.IsBlasted(player.PlayerId));
    }

    public static bool CanBeTeleported(bool hasNoPlayerData, bool isMeetingStarted, bool isAlive, bool isInVent,
        bool isWalkingToVent, bool isUsingMovingPlatform, bool isPlayingVentAnimation, bool isOnLadder,
        bool isPlayingLadderAnimation, bool isEaten, bool isBlasted)
    {
        return !hasNoPlayerData && !isMeetingStarted && isAlive && !isInVent && !isWalkingToVent
            && !isUsingMovingPlatform && !isPlayingVentAnimation && !isOnLadder && !isPlayingLadderAnimation
            && !isEaten && !isBlasted;
    }

    public static Vector2 GetCustomPosition(this PlayerControl player) => new(player.transform.position.x, player.transform.position.y);

    public static Vector2 GetBlackRoomPosition()
    {
        var (x, y) = GetBlackRoomCoordinates(Utils.GetActiveMapId());
        return new Vector2(x, y);
    }

    public static (float X, float Y) GetBlackRoomCoordinates(int mapId)
    {
        return mapId switch
        {
            0 => (-27f, 3.3f), // The Skeld
            1 => (-11.4f, 8.2f), // MIRA HQ
            2 => (42.6f, -19.9f), // Polus
            3 => (27f, 3.3f), // dlekS ehT
            4 => (-16.8f, -6.2f), // Airship
            5 => (10.2f, 18.1f), // The Fungle
            _ => throw new NotImplementedException(),
        };
    }
    public static int GetPlayerVentId(this PlayerControl player)
    {
        if (!(ShipStatus.Instance.Systems.TryGetValue(SystemTypes.Ventilation, out var systemType) &&
              systemType.CastFast<VentilationSystem>() is VentilationSystem ventilationSystem))
            return 99;

        return ventilationSystem.PlayersInsideVents.TryGetValue(player.PlayerId, out var playerIdVentId) ? playerIdVentId : 99;
    }
    public static string GetRoleInfo(this PlayerControl player, bool InfoLong = false)
    {
        var role = player.GetCustomRole();
        if (role is CustomRoles.Crewmate or CustomRoles.Impostor)
            InfoLong = false;

        var text = role.ToString();

        var Prefix = "";
        if (!InfoLong && role == CustomRoles.Nemesis)
            Prefix = Nemesis.CheckCanUseKillButton(player) ? "After" : "Before";

        var Info = role.IsVanilla() ? "Blurb" : "Info";
        return !InfoLong ? GetString($"{Prefix}{text}{Info}") : role.GetInfoLong();
    }
    public static void SetRealKiller(this PlayerControl target, PlayerControl killer, bool NotOverRide = false)
    {
        if (target == null)
        {
            Logger.Info("target=null", nameof(SetRealKiller));
            return;
        }
        var State = Main.PlayerStates[target.PlayerId];
        if (!ShouldSetRealKiller(State.RealKiller.Item1, NotOverRide)) return;
        byte killerId = killer == null ? byte.MaxValue : killer.PlayerId;
        RPC.SetRealKiller(target.PlayerId, killerId);
    }

    public static bool ShouldSetRealKiller(DateTime existingKillerTime, bool doNotOverride)
    {
        return existingKillerTime == DateTime.MinValue || !doNotOverride;
    }

    public static PlayerControl GetRealKiller(this PlayerControl target)
    {
        var killerId = Main.PlayerStates[target.Data.PlayerId].GetRealKiller();
        return killerId == byte.MaxValue ? null : killerId.GetPlayer();
    }
    public static PlayerControl GetRealKiller(this PlayerControl target, out CustomRoles killerRole)
    {
        var killerId = Main.PlayerStates[target.Data.PlayerId].GetRealKiller();
        killerRole = Main.PlayerStates[target.Data.PlayerId].RoleofKiller;
        return killerId == byte.MaxValue ? null : killerId.GetPlayer();
    }
    public static PlayerControl GetRealKillerById(this byte targetId)
    {
        var killerId = Main.PlayerStates[targetId].GetRealKiller();
        return killerId == byte.MaxValue ? null : killerId.GetPlayer();
    }
    public static PlainShipRoom GetPlainShipRoom(this PlayerControl pc)
    {
        if (!pc.IsAlive() || Pelican.IsEaten(pc.PlayerId)) return null;
        var Rooms = ShipStatus.Instance.AllRooms.ToArray();
        if (Rooms == null) return null;
        foreach (var room in Rooms)
        {
            if (!room.roomArea) continue;
            if (pc.Collider.IsTouching(room.roomArea))
                return room;
        }
        return null;
    }

    /// <summary>
    /// Make sure to call PlayerState.Deathreason and not Vanilla Deathreason
    /// </summary>
    public static void SetDeathReason(this PlayerControl target, PlayerState.DeathReason reason) => target.PlayerId.SetDeathReason(reason);
    public static void SetDeathReason(this IPlayerControl target, PlayerState.DeathReason reason) => target.PlayerId.SetDeathReason(reason);
    public static void SetDeathReason(this byte targetId, PlayerState.DeathReason reason)
    {
        if (Main.PlayerStates.TryGetValue(targetId, out var state))
        {
            state.deathReason = reason;
        }
    }
    public static PlayerState.DeathReason GetDeathReason(this PlayerControl target) => target.PlayerId.GetDeathReason();
    public static PlayerState.DeathReason GetDeathReason(this IPlayerControl target) => target.PlayerId.GetDeathReason();
    public static PlayerState.DeathReason GetDeathReason(this byte targetId)
    {
        return Main.PlayerStates.TryGetValue(targetId, out var ps) ? ps.deathReason : PlayerState.DeathReason.etc;
    }

    public static bool Is(this PlayerControl target, CustomRoles role) => ((ModdedPlayerControl)target).Is(role);
    public static bool Is(this IPlayerControl target, CustomRoles role) =>
        target != null && (role > CustomRoles.NotAssigned ? target.GetCustomSubRoles().Contains(role) : target.GetCustomRole() == role);

    public static bool Is(this PlayerControl target, Custom_Team type) => ((ModdedPlayerControl)target).Is(type);
    public static bool Is(this IPlayerControl target, Custom_Team type) => target != null && target.GetCustomRole().GetCustomRoleTeam() == type;

    public static bool Is(this PlayerControl target, RoleTypes type) => ((ModdedPlayerControl)target).Is(type);
    public static bool Is(this IPlayerControl target, RoleTypes type) => target != null && target.GetCustomRole().GetRoleTypes() == type;

    public static bool Is(this PlayerControl target, CountTypes type) => ((ModdedPlayerControl)target).Is(type);
    public static bool Is(this IPlayerControl target, CountTypes type) => target != null && target.GetCountTypes() == type;

    public static bool IsAnySubRole(this PlayerControl target, Func<CustomRoles, bool> predicate) => ((ModdedPlayerControl)target).IsAnySubRole(predicate);
    public static bool IsAnySubRole(this IPlayerControl target, Func<CustomRoles, bool> predicate) => target != null && target.GetCustomSubRoles().Any() && target.GetCustomSubRoles().Any(predicate);

    public static bool IsAlive(this PlayerControl target) => ((ModdedPlayerControl)target).IsAlive();
    public static bool IsAlive(this IPlayerControl target)
    {
        if (target == null || target.Is(CustomRoles.GM)) return false;

        return GameStates.IsLobby || !Main.PlayerStates.TryGetValue(target.PlayerId, out PlayerState ps) || !ps.IsDead;
    }
    public static bool IsDisconnected(this PlayerControl target) => ((ModdedPlayerControl)target).IsDisconnected();
    public static bool IsDisconnected(this IPlayerControl target)
    {
        //In lobby all not disconnected
        if (GameStates.IsLobby && !GameStates.IsInGame)
        {
            return false;
        }
        //if target is null, is disconnected
        if (target == null)
        {
            return true;
        }

        //if the target status is disconnected
        return !Main.PlayerStates.TryGetValue(target.PlayerId, out var playerState) || playerState.Disconnected;
    }
    public static bool IsExiled(this PlayerControl target) => ((ModdedPlayerControl)target).IsExiled();
    public static bool IsExiled(this IPlayerControl target)
    {
        return IsExiled(GameStates.IsInGame,
            target != null && Main.PlayerStates.TryGetValue(target.PlayerId, out var ps) && ps.deathReason == PlayerState.DeathReason.Vote);
    }

    public static bool IsExiled(bool isInGame, bool wasVotedOut) => isInGame || wasVotedOut;
    ///<summary>Is the player currently protected</summary>
    public static bool IsProtected(this PlayerControl self) => self.protectedByGuardianId > -1;

    public static bool IsDisguised(this PlayerControl player) => Illusionist.IsCovIllusioned(player.PlayerId) || player.Is(CustomRoles.Trickster);

    public const MurderResultFlags ResultFlags = MurderResultFlags.Succeeded; //No need for DecisonByHost
    public static SendOption RpcSendOption => Main.CurrentServerIsVanilla && Options.BypassRateLimitAC.GetBool() ? SendOption.None : SendOption.Reliable;

    // Credit to EHR for the original recovery approach.
    // Living vanilla clients use only targeted system repair; never synthesize a
    // MurderPlayer transition for them, as it can produce a kill animation/body.
    public static void FixBlackScreen(this PlayerControl pc)
    {
        if (pc == null || !AmongUsClient.Instance.AmHost) return;

        if (MeetingStates.FirstMeeting)
        {
            pc.RpcSetRoleDesync(pc.GetCustomRole().GetRoleTypes(), pc.OwnerId);
            return;
        }

        var targetPlatform = pc.GetClient()?.PlatformData.Platform;
        if (pc.IsModded() && targetPlatform != Platforms.Android) return;

        var playerId = pc.PlayerId;
        if (ShouldWait())
        {
            if (BlackScreenWaitingPlayers.Add(pc.PlayerId))
                Main.Instance.StartCoroutine(Wait());
            return;

            IEnumerator Wait()
            {
                while (pc != null && pc.Data != null && !pc.Data.Disconnected && GameStates.InGame && !GameStates.IsEnded
                    && !CancelBlackScreenFix.Contains(playerId)
                    && ShouldWait())
                    yield return null;

                if (CancelBlackScreenFix.Remove(playerId) || pc == null || pc.Data == null || pc.Data.Disconnected
                    || !GameStates.InGame || GameStates.IsEnded)
                {
                    BlackScreenWaitingPlayers.Remove(playerId);
                    yield break;
                }

                yield return new WaitForSecondsRealtime(pc.IsAlive() ? 1f : 3f);
                BlackScreenWaitingPlayers.Remove(playerId);
                if (CancelBlackScreenFix.Remove(playerId) || pc == null || pc.Data == null || pc.Data.Disconnected
                    || !GameStates.InGame || GameStates.IsEnded)
                    yield break;
                pc.FixBlackScreen();
            }
        }

        var systemtype = GetBlackScreenRepairSystemType(Utils.GetActiveMapId());
        var playerName = pc.GetNameWithRole();
        var targetClientId = pc.OwnerId;
        // An Airship ghost that has not spawned can still be moved by its spawn selection.
        var hasDeadGhost = Main.EnumeratePlayerControls().FindFirst(x => !x.IsAlive()
            && (!GameStates.AirshipIsActive || Main.PlayerStates.TryGetValue(x.PlayerId, out var state) && state.HasSpawned), out var dummyGhost);
        var cameraProxy = hasDeadGhost ? dummyGhost : pc;

        // A living vanilla player must never be passed through MurderPlayer as
        // a camera-reset trick: when there is no real ghost proxy that can create
        // a visible self-body. Refresh the player's native role/HUD state and
        // position with client-targeted RPCs instead.
        if (pc.IsAlive())
        {
            var roleType = pc.GetCustomRole().GetRoleTypes();
            var recoveryPosition = pc.GetCustomPosition();
            Logger.Info(
                $"[BHR-BS-FIX] No-corpse recovery for {playerName}; hasDeadGhost={hasDeadGhost}; role={roleType}; position={recoveryPosition}.",
                nameof(FixBlackScreen));

            var safeSender = CustomRpcSender.Create($"Fix Black Screen For {playerName} (no-corpse)", SendOption.Reliable);
            safeSender.RpcDesyncRepairSystem(pc, systemtype, 128);
            safeSender.AutoStartRpc(pc.NetTransform.NetId, RpcCalls.SnapTo, targetClientId);
            safeSender.WriteVector2(recoveryPosition);
            safeSender.Write((ushort)(pc.NetTransform.lastSequenceId + 8));
            safeSender.EndRpc();
            safeSender.SendMessage();

            _ = new LateTask(() =>
            {
                if (pc == null || pc.Data == null || pc.IsDisconnected() || !GameStates.InGame || GameStates.IsEnded)
                    return;

                var restore = CustomRpcSender.Create($"Fix Black Screen For {playerName} (no-corpse restore)", SendOption.Reliable);
                restore.RpcDesyncRepairSystem(pc, systemtype, 16);
                if (systemtype == SystemTypes.HeliSabotage)
                    restore.RpcDesyncRepairSystem(pc, systemtype, 17);
                restore.AutoStartRpc(pc.NetTransform.NetId, RpcCalls.SnapTo, targetClientId);
                restore.WriteVector2(recoveryPosition);
                restore.Write((ushort)(pc.NetTransform.lastSequenceId + 8));
                restore.EndRpc();
                restore.SendMessage();

                // Re-applying the player's actual vanilla role refreshes the
                // vanilla role HUD without creating a death or corpse.
                pc.RpcSetRoleDesync(roleType, targetClientId);
                pc.SetKillCooldown(Main.AllPlayerKillCooldown.TryGetValue(pc.PlayerId, out var cd) ? Math.Max(cd, 0.1f) : 20f);
                pc.moveable = true;
                if (pc.AmOwner)
                    DestroyableSingleton<HudManager>.Instance.PlayerCam.SnapToTarget();
                pc.Notify(GetString("BlackScreenFixCompleteNotify"));
                Logger.Info($"[BHR-BS-FIX] No-corpse role/HUD recovery sent to {playerName}.", nameof(FixBlackScreen));
            }, 1f + (AmongUsClient.Instance.Ping / 1000f));
            return;
        }

        var ghostPosition = cameraProxy.GetCustomPosition();
        var originalPosition = pc.GetCustomPosition();
        var cooldown = Main.AllPlayerKillCooldown.TryGetValue(pc.PlayerId, out var value)
            ? Math.Max(value, 0.1f) : 20f;

        var sender = CustomRpcSender.Create($"Fix Black Screen For {playerName}", SendOption.Reliable);
        sender.RpcDesyncRepairSystem(pc, systemtype, 128);

        if (pc.IsAlive())
        {
            AFKDetector.TempIgnoredPlayers.UnionWith([pc.PlayerId, cameraProxy.PlayerId]);
            _ = new LateTask(
                () => AFKDetector.TempIgnoredPlayers.ExceptWith([pc.PlayerId, cameraProxy.PlayerId]),
                3f);

            Vector2 recoveryPosition;
            var recoveryPlatform = pc.GetClient()?.PlatformData.Platform;
            var consoleClient = recoveryPlatform is Platforms.Playstation or Platforms.Xbox or Platforms.Switch;
            try
            {
                recoveryPosition = Pelican.GetBlackRoomPSForPelican();
            }
            catch (Exception ex)
            {
                Logger.Error($"[BHR-BS-FIX] No recovery position for map {Utils.GetActiveMapId()}: {ex.Message}", "FixBlackScreen");
                return;
            }

            if (hasDeadGhost)
            {
                sender.TP(pc, recoveryPosition, noCheckState: true, log: false);
                cameraProxy.NetTransform.SnapTo(recoveryPosition, (ushort)(cameraProxy.NetTransform.lastSequenceId + 328));
                cameraProxy.NetTransform.SetDirtyBit(uint.MaxValue);
            }
            else
            {
                // With no dead player, every movement RPC in this recovery sequence
                // must remain targeted at the affected vanilla client. Broadcasting
                // these SnapTo calls would visibly teleport living players for everyone.
                var proxyRecoveryPosition = consoleClient
                    ? new Vector2(500f, 500f)
                    : recoveryPosition;

                if (consoleClient)
                {
                    // Some console vanilla clients materialize the client-targeted
                    // MurderPlayer transition at the source player's position, not
                    // the proxy's position. Keep BOTH objects off-map for the actual
                    // transition so neither the kill animation nor the temporary
                    // corpse can be rendered on the playable map.
                    sender.AutoStartRpc(pc.NetTransform.NetId, RpcCalls.SnapTo, targetClientId);
                    sender.WriteVector2(proxyRecoveryPosition);
                    sender.Write((ushort)(pc.NetTransform.lastSequenceId + 8));
                    sender.EndRpc();
                }
                else
                {
                    sender.AutoStartRpc(pc.NetTransform.NetId, RpcCalls.SnapTo, targetClientId);
                    sender.WriteVector2(recoveryPosition);
                    sender.Write((ushort)(pc.NetTransform.lastSequenceId + 8));
                    sender.EndRpc();
                }

                // Keep the temporary MurderPlayer payload off-map as well.
                sender.AutoStartRpc(cameraProxy.NetTransform.NetId, RpcCalls.SnapTo, targetClientId);
                sender.WriteVector2(proxyRecoveryPosition);
                sender.Write((ushort)(cameraProxy.NetTransform.lastSequenceId + 8));
                sender.EndRpc();
            }

            // This RPC is intentionally client-targeted. Do not replace it with
            // RpcSpecificMurderPlayer(pc, pc): that broadcasts a visible self-kill/body.
            sender.AutoStartRpc(pc.NetId, RpcCalls.MurderPlayer, targetClientId);
            sender.WriteNetObject(cameraProxy);
            sender.Write((int)MurderResultFlags.Succeeded);
            sender.EndRpc();

            if (!hasDeadGhost && pc.IsAlive() && consoleClient)
            {
                // The console client only needs the MurderPlayer transition long
                // enough to repair its camera/HUD. Immediately put the real player
                // back at the recovery point after the transition so the temporary
                // off-map kill state is never left visible.
                sender.AutoStartRpc(pc.NetTransform.NetId, RpcCalls.SnapTo, targetClientId);
                sender.WriteVector2(recoveryPosition);
                sender.Write((ushort)(pc.NetTransform.lastSequenceId + 8));
                sender.EndRpc();
            }

            if (hasDeadGhost)
            {
                sender.AutoStartRpc(cameraProxy.NetTransform.NetId, RpcCalls.SnapTo);
                sender.WriteVector2(recoveryPosition);
                sender.Write((ushort)(cameraProxy.NetTransform.lastSequenceId + 8));
                sender.EndRpc();
            }
        }
        else
        {
            // EHR uses a client-targeted transition for ghosts too; it is not broadcast.
            sender.AutoStartRpc(pc.NetId, RpcCalls.MurderPlayer, targetClientId);
            sender.WriteNetObject(pc);
            sender.Write((int)MurderResultFlags.Succeeded);
            sender.EndRpc();
        }

        sender.SendMessage();

        _ = new LateTask(() =>
        {
            if (pc == null || !GameStates.InGame || GameStates.IsEnded) return;

            var repair = CustomRpcSender.Create($"Fix Black Screen For {playerName} (restore)", SendOption.Reliable);
            repair.RpcDesyncRepairSystem(pc, systemtype, 16);
            if (systemtype == SystemTypes.HeliSabotage)
                repair.RpcDesyncRepairSystem(pc, systemtype, 17);

            if (pc.IsAlive())
            {
                if (hasDeadGhost)
                {
                    repair.TP(pc, originalPosition, noCheckState: true, log: false);
                    cameraProxy.NetTransform.SnapTo(ghostPosition, (ushort)(cameraProxy.NetTransform.lastSequenceId + 328));
                    cameraProxy.NetTransform.SetDirtyBit(uint.MaxValue);
                    repair.AutoStartRpc(cameraProxy.NetTransform.NetId, RpcCalls.SnapTo);
                    repair.WriteVector2(ghostPosition);
                    repair.Write((ushort)(cameraProxy.NetTransform.lastSequenceId + 8));
                    repair.EndRpc();
                }
                else
                {
                    repair.AutoStartRpc(pc.NetTransform.NetId, RpcCalls.SnapTo, targetClientId);
                    repair.WriteVector2(originalPosition);
                    repair.Write((ushort)(pc.NetTransform.lastSequenceId + 8));
                    repair.EndRpc();

                    repair.AutoStartRpc(cameraProxy.NetTransform.NetId, RpcCalls.SnapTo, targetClientId);
                    repair.WriteVector2(ghostPosition);
                    repair.Write((ushort)(cameraProxy.NetTransform.lastSequenceId + 8));
                    repair.EndRpc();
                }
                pc.SetKillCooldown(cooldown);
                pc.moveable = true;
                if (pc.AmOwner)
                    DestroyableSingleton<HudManager>.Instance.PlayerCam.SnapToTarget();
                pc.Notify(GetString("BlackScreenFixCompleteNotify"));
            }

            repair.SendMessage();
            Logger.Msg($"[BHR-BS-FIX] EHR-style targeted camera recovery sequence sent to {playerName} (alive={pc.IsAlive()}).", nameof(FixBlackScreen));
        }, 1f + (AmongUsClient.Instance.Ping / 1000f));

        bool ShouldWait()
        {
            var waitingForAirshipSpawn = GameStates.AirshipIsActive && pc.IsAlive()
                && Main.PlayerStates.TryGetValue(pc.PlayerId, out var state) && !state.HasSpawned;
            // WrapUpFinalizer calls this recovery after ExileController.WrapUp.
            // ExileController.Instance can remain stale on some clients; waiting
            // for it to become null can defer recovery until the game ends.
            return ShouldDeferBlackScreenFix(GameStates.IsMeeting, false, AntiBlackout.SkipTasks,
                pc.inVent, pc.inMovingPlat, pc.onLadder, ShipStatusSpawnPlayerPatch.HasPendingSpawns || waitingForAirshipSpawn);
        }
    }

    public static bool ShouldDeferBlackScreenFix(bool isMeeting, bool hasExileController, bool isSkippingTasks,
        bool isInVent, bool isUsingMovingPlatform, bool isOnLadder, bool isWaitingForSpawn)
    {
        return isMeeting || hasExileController || isSkippingTasks || isInVent || isUsingMovingPlatform || isOnLadder || isWaitingForSpawn;
    }

    public static SystemTypes GetBlackScreenRepairSystemType(int mapId)
    {
        return (MapNames)mapId switch
        {
            MapNames.Polus => SystemTypes.Laboratory,
            MapNames.Airship => SystemTypes.HeliSabotage,
            _ => SystemTypes.Reactor
        };
    }
}
