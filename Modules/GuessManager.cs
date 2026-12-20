using Hazel;
using System;
using System.Text.RegularExpressions;
using TMPro;
using BHR.Modules;
using BHR.Modules.ChatManager;
using BHR.Modules.Rpc;
using BHR.Patches;
using BHR.Roles.AddOns.Common;
using BHR.Roles.AddOns.Impostor;
using BHR.Roles.Core;
using BHR.Roles.Coven;
using BHR.Roles.Crewmate;
using BHR.Roles.Double;
using BHR.Roles.Impostor;
using BHR.Roles.Neutral;
using UnityEngine;
using static BHR.Translator;

namespace BHR;

public static class GuessManager
{
    public static string GetFormatString()
    {
        string text = GetString("PlayerIdList");
        foreach (var pc in Main.EnumerateAlivePlayerControls().OrderBy(x => x.GetVisiblePlayerId()))
        {
            string id = pc.GetVisiblePlayerId().ToString();
            string name = pc.GetRealName();
            text += $"\n{id} → {name}";
        }
        return text;
    }

    public static bool CheckCommond(ref string msg, string command, bool exact = true) => ChatManager.CheckCommond(ref msg, command, exact);

    public static byte GetColorFromMsg(string msg)
    {
        if (ComfirmIncludeMsg(msg, "红|紅|red")) return 0;
        if (ComfirmIncludeMsg(msg, "蓝|藍|深蓝|blue")) return 1;
        if (ComfirmIncludeMsg(msg, "绿|綠|深绿|green")) return 2;
        if (ComfirmIncludeMsg(msg, "粉红|粉紅|pink")) return 3;
        if (ComfirmIncludeMsg(msg, "橘|橘|orange")) return 4;
        if (ComfirmIncludeMsg(msg, "黄|黃|yellow")) return 5;
        if (ComfirmIncludeMsg(msg, "黑|黑|black")) return 6;
        if (ComfirmIncludeMsg(msg, "白|白|white")) return 7;
        if (ComfirmIncludeMsg(msg, "紫|紫|perple")) return 8;
        if (ComfirmIncludeMsg(msg, "棕|棕|brown")) return 9;
        if (ComfirmIncludeMsg(msg, "青|青|cyan")) return 10;
        if (ComfirmIncludeMsg(msg, "黄绿|黃綠|浅绿|lime")) return 11;
        if (ComfirmIncludeMsg(msg, "红褐|紅褐|深红|maroon")) return 12;
        if (ComfirmIncludeMsg(msg, "玫红|玫紅|浅粉|rose")) return 13;
        if (ComfirmIncludeMsg(msg, "焦黄|焦黃|淡黄|banana")) return 14;
        if (ComfirmIncludeMsg(msg, "灰|灰|gray")) return 15;
        if (ComfirmIncludeMsg(msg, "茶|茶|tan")) return 16;
        if (ComfirmIncludeMsg(msg, "珊瑚|珊瑚|coral")) return 17;
        else return byte.MaxValue;
    }

    private static bool ComfirmIncludeMsg(string msg, string key)
    {
        var keys = key.Split('|');
        return keys.Any(x => msg.Contains(x));
    }

    public static void ShowInfoMessage(this PlayerControl player, bool isUI, string message, string title = "")
    {
        if (isUI) player.ShowPopUp(message, title);
        else
        {
            _ = new LateTask(
                () =>
                {
                    Utils.SendMessage(message, player.PlayerId, title);
                },
                0.2f, "ShowInfoMessage", shoudLog: false
            );

        }
    }

    public static void GuessCommand(PlayerControl player, string commandKey, string text, string[] args)
    {
        if (!AmongUsClient.Instance.AmHost)
        {
            ChatCommands.RequestCommandProcessingFromHost(text, commandKey);
            return;
        }

        GuesserMsg(player, text);
    }

    public static readonly Dictionary<byte, int> GuesserGuessed = [];

    private const string GUESS_NOT_ALLOWED = "GuessNotAllowed";
    private const string GUESS_ADDON_NOT_ALLOWED = "GuessAdtRole";
    public static bool GuesserMsg(PlayerControl pc, string msg, bool isUI = false)
    {
        if (!AmongUsClient.Instance.AmHost) return false;
        if (!GameStates.IsMeeting || pc == null || GameStates.IsExilling) return false;
        if (!pc.Is(CustomRoles.NiceGuesser)
            && !pc.Is(CustomRoles.EvilGuesser)
            && !pc.Is(CustomRoles.Doomsayer)
            && !pc.Is(CustomRoles.Prosecutor)
            && !pc.Is(CustomRoles.Councillor)
            && !pc.Is(CustomRoles.Guesser)
            && !Options.GuesserMode.GetBool()) return false;

        msg = msg.ToLower().Trim();

        Logger.Msg(msg, "Msg Guesser");

        if (!pc.IsAlive())
        {
            pc.ShowInfoMessage(isUI, GetString("GuessDead"));
            return true;
        }
        if (!pc.Is(CustomRoles.NiceGuesser) && pc.GetCustomRole().IsCrewmate() && !Options.CrewmatesCanGuess.GetBool() && !pc.Is(CustomRoles.Guesser))
        {
            pc.ShowInfoMessage(isUI, GetString(GUESS_NOT_ALLOWED));
            return true;
        }
        if (!pc.Is(CustomRoles.EvilGuesser) && (pc.Is(Custom_Team.Impostor) || pc.GetCustomRole().IsMadmate()) && !Options.ImpostorsCanGuess.GetBool() && !pc.Is(CustomRoles.Guesser))
        {
            pc.ShowInfoMessage(isUI, GetString(GUESS_NOT_ALLOWED));
            return true;
        }

        if (pc.GetCustomRole().IsNK() && !Options.NeutralKillersCanGuess.GetBool() && !pc.Is(CustomRoles.Guesser))
        {
            pc.ShowInfoMessage(isUI, GetString(GUESS_NOT_ALLOWED));
            return true;
        }
        if (pc.GetCustomRole().IsNonNK() && !Options.PassiveNeutralsCanGuess.GetBool() && !pc.Is(CustomRoles.Guesser) && !pc.Is(CustomRoles.Doomsayer))
        {
            pc.ShowInfoMessage(isUI, GetString(GUESS_NOT_ALLOWED));
            return true;
        }
        if (pc.GetCustomRole().IsNA() && !Options.NeutralApocalypseCanGuess.GetBool() && !pc.Is(CustomRoles.Guesser))
        {
            pc.ShowInfoMessage(isUI, GetString(GUESS_NOT_ALLOWED));
            return true;
        }
        if (pc.GetCustomRole().IsCoven() && !Options.CovenCanGuess.GetBool() && !pc.Is(CustomRoles.Guesser))
        {
            pc.ShowInfoMessage(isUI, GetString(GUESS_NOT_ALLOWED));
            return true;
        }

        if (!MsgToPlayerAndRole(msg, out byte targetId, out CustomRoles role, out string error))
        {
            pc.ShowInfoMessage(isUI, error);
            return true;
        }
        var target = Utils.GetPlayerById(targetId, obfuscated: true);

        Logger.Msg($" {pc.PlayerId}", "Guesser - pc.PlayerId");
        Logger.Msg($" {target.PlayerId}", "Guesser - target.PlayerId");
        Logger.Msg($" {role}", "Guesser - role");

        if (role.GetStaticRoleClass().ThisRoleType == Custom_RoleType.CrewmateInvestigative &&
            !Options.CanGuessCrewInvestigative.GetBool())
        {
            Logger.Info($"Guess disabled for Crewmate Investigative roles.", "GuessManager");
            pc.ShowInfoMessage(isUI, GetString("CantGuessCrewInvestigative"));
            return true;
        }

        if (target != null)
        {

            if (target.Is(CustomRoles.VoodooMaster) && VoodooMaster.Dolls[target.PlayerId].Count > 0)
            {
                target = Utils.GetPlayerById(VoodooMaster.Dolls[target.PlayerId].Where(x => Utils.GetPlayerById(x).IsAlive()).ToList().RandomElement(), obfuscated: true);
                _ = new LateTask(() =>
                {
                    Utils.SendMessage(string.Format(GetString("VoodooMasterTargetInMeeting"), target.GetRealName()), Utils.GetPlayerListByRole(CustomRoles.VoodooMaster)[0].PlayerId);
                }, 2f, "Voodoo Master Notify");
            }
            GuessMaster.OnGuess(role);
            bool guesserSuicide = false;

            if (!GuesserGuessed.ContainsKey(pc.PlayerId)) GuesserGuessed.Add(pc.PlayerId, 0);

            if (pc.GetRoleClass().GuessCheck(isUI, pc, target, role, ref guesserSuicide)) return true;

            if (target.GetRoleClass().OnRoleGuess(isUI, target, pc, role, ref guesserSuicide)) return true;
            // Used to be a exploit. Guess may be canceled even misguessed
            // You need to manually check whether guessed correct and then perform role abilities

            if (CopyCat.playerIdList.Contains(pc.PlayerId))
            {
                Logger.Info($"Guess Disabled for this player {pc.PlayerId}", "GuessManager");
                pc.ShowInfoMessage(isUI, GetString("GuessDisabled"));
                return true;
            }
            if (Jailer.IsTarget(pc.PlayerId) && role != CustomRoles.Jailer)
            {
                pc.ShowInfoMessage(isUI, GetString("JailedCanOnlyGuessJailer"), Utils.ColorString(Utils.GetRoleColor(CustomRoles.Jailer), GetString("Jailer").ToUpper()));
                return true;
            }
            if (Jailer.IsTarget(target.PlayerId))
            {
                pc.ShowInfoMessage(isUI, GetString("CantGuessJailed"), Utils.ColorString(Utils.GetRoleColor(CustomRoles.Jailer), GetString("Jailer").ToUpper()));
                return true;
            }
            if (!Mundane.OnGuess(pc))
            {
                pc.ShowInfoMessage(isUI, GetString("GuessedAsMundane"));
                return true;
            }
            if (Medic.IsProtected(target.PlayerId) && !Medic.GuesserIgnoreShield.GetBool())
            {
                pc.ShowInfoMessage(isUI, GetString("GuessShielded"));
                return true;
            }
            if (NarcManager.CheckBlockGuesses(pc, target, isUI)) return true;

            if (!role.IsEnable() && !role.RoleExist(true) && Options.CanOnlyGuessEnabled.GetBool())
            {
                pc.ShowInfoMessage(isUI, string.Format(GetString("GuessRoleNotEnabled"), role.ToString()));
                return true;
            }
            if (role == CustomRoles.Bait && target.Is(CustomRoles.Bait) && Bait.BaitNotification.GetBool())
            {
                pc.ShowInfoMessage(isUI, GetString("GuessNotifiedBait"));
                return true;
            }
            if (role == CustomRoles.Rainbow && target.Is(CustomRoles.Rainbow))
            {
                pc.ShowInfoMessage(isUI, GetString("GuessRainbow"));
                return true;
            }
            if (role == CustomRoles.Goose && !Goose.CanBeGuessed.GetBool())
            {
                pc.ShowInfoMessage(isUI, GetString("GuessObviousAddon"));
                return true;
            }

            if (role is CustomRoles.LastImpostor or CustomRoles.Mare or CustomRoles.Cyber or CustomRoles.Flash or CustomRoles.Glow or CustomRoles.Sloth)
            {
                pc.ShowInfoMessage(isUI, GetString("GuessObviousAddon"));
                return true;
            }
            if (target.Is(CustomRoles.Onbound))
            {
                pc.ShowInfoMessage(isUI, GetString("GuessOnbound"));
                return true;
            }

            if (role == CustomRoles.GM || target.Is(CustomRoles.GM))
            {
                pc.ShowInfoMessage(isUI, GetString("GuessGM"));
                return true;
            }

            if (role.IsTNA() && role != CustomRoles.Pestilence && !Options.TransformedNeutralApocalypseCanBeGuessed.GetBool() || role == CustomRoles.Pestilence && !PlagueBearer.PestilenceKillsGuessers.GetBool())
            {
                pc.ShowInfoMessage(isUI, GetString("GuessImmune"));
                return true;
            }

            // Guesser (add-on) Cant Guess Addons
            if (role.IsAdditionRole() && pc.Is(CustomRoles.Guesser) && !Guesser.GCanGuessAdt.GetBool())
            {
                pc.ShowInfoMessage(isUI, GetString(GUESS_ADDON_NOT_ALLOWED));
                return true;
            }

            // Guesser Mode Can/Cant Guess Addons
            if (Options.GuesserMode.GetBool())
            {
                if (role.IsAdditionRole() && !Options.CanGuessAddons.GetBool())
                {
                    // Impostors Cant Guess Addons
                    if (Options.ImpostorsCanGuess.GetBool() && (pc.Is(Custom_Team.Impostor) || pc.GetCustomRole().IsMadmate()) && !(pc.Is(CustomRoles.EvilGuesser) || pc.Is(CustomRoles.Guesser)))
                    {
                        pc.ShowInfoMessage(isUI, GetString(GUESS_ADDON_NOT_ALLOWED));
                        return true;
                    }

                    // Crewmates Cant Guess Addons
                    if (Options.CrewmatesCanGuess.GetBool() && pc.Is(Custom_Team.Crewmate) && !(pc.Is(CustomRoles.NiceGuesser) || pc.Is(CustomRoles.Guesser)))
                    {
                        pc.ShowInfoMessage(isUI, GetString(GUESS_ADDON_NOT_ALLOWED));
                        return true;
                    }

                    // Coven Cant Guess Addons
                    if (Options.CovenCanGuess.GetBool() && pc.Is(Custom_Team.Coven) && !pc.Is(CustomRoles.Guesser))
                    {
                        pc.ShowInfoMessage(isUI, GetString(GUESS_ADDON_NOT_ALLOWED));
                        return true;
                    }

                    // Neutrals Cant Guess Addons
                    if ((Options.NeutralKillersCanGuess.GetBool() || Options.PassiveNeutralsCanGuess.GetBool()) && pc.Is(Custom_Team.Neutral) && !(pc.Is(CustomRoles.Doomsayer) || pc.Is(CustomRoles.Guesser)))
                    {
                        pc.ShowInfoMessage(isUI, GetString(GUESS_ADDON_NOT_ALLOWED));
                        return true;
                    }
                }
                if ((role.IsImpostor() || role.IsMadmate()) && !Options.ImpCanGuessImp.GetBool() && Options.ImpostorsCanGuess.GetBool() && (pc.Is(Custom_Team.Impostor) || pc.GetCustomRole().IsMadmate()) && !(pc.Is(CustomRoles.EvilGuesser) || pc.Is(CustomRoles.Guesser)))
                {
                    pc.ShowInfoMessage(isUI, GetString("GuessImpRole"));
                    return true;
                }
                if (role.IsCoven() && !Options.CovenCanGuessCoven.GetBool() && Options.CovenCanGuess.GetBool() && (pc.Is(Custom_Team.Coven) || pc.Is(CustomRoles.Enchanted)) && !pc.Is(CustomRoles.Guesser))
                {
                    pc.ShowInfoMessage(isUI, GetString("GuessCovenRole"));
                    return true;
                }
                if (role.IsCrewmate() && !Options.CrewCanGuessCrew.GetBool() && Options.CrewmatesCanGuess.GetBool() && pc.Is(Custom_Team.Crewmate) && !(pc.Is(CustomRoles.NiceGuesser) || pc.Is(CustomRoles.Guesser)))
                {
                    pc.ShowInfoMessage(isUI, GetString("GuessCrewRole"));
                    return true;
                }
                if (role.IsNA() && !Options.ApocCanGuessApoc.GetBool() && Options.NeutralApocalypseCanGuess.GetBool() && pc.IsNeutralApocalypse() && !pc.Is(CustomRoles.Guesser))
                {
                    pc.ShowInfoMessage(isUI, GetString("GuessApocRole"));
                    return true;
                }

            }

            if (pc.PlayerId == target.PlayerId)
            {
                if (pc.Is(CustomRoles.DoubleShot) && !DoubleShot.IsActive.Contains(pc.PlayerId))
                {
                    DoubleShot.IsActive.Add(pc.PlayerId);

                    Logger.Msg($"{pc.PlayerId}", "GuesserDoubleShotIsActive-1");

                    pc.ShowInfoMessage(isUI, GetString("GuessDoubleShot"));
                    return true;
                }
                else
                {
                    if (pc.Is(CustomRoles.DoubleShot) && DoubleShot.IsActive.Contains(pc.PlayerId))
                        DoubleShot.IsActive.Remove(pc.PlayerId);

                    pc.ShowInfoMessage(isUI, GetString("LaughToWhoGuessSelf"), Utils.ColorString(Color.cyan, GetString("MessageFromKPD")));
                    guesserSuicide = true;
                    Logger.Msg($"Self guess: guesserSuicide - {guesserSuicide}", "GuesserSuicide");
                }
            }
            else if (!target.Is(role))
            {
                if (pc.Is(CustomRoles.DoubleShot) && !DoubleShot.IsActive.Contains(pc.PlayerId))
                {
                    DoubleShot.IsActive.Add(pc.PlayerId);

                    Logger.Msg($"{pc.PlayerId}", "GuesserDoubleShotIsActive-4");

                    pc.ShowInfoMessage(isUI, GetString("GuessDoubleShot"));
                    return true;
                }
                else
                {
                    if (pc.Is(CustomRoles.DoubleShot) && DoubleShot.IsActive.Contains(pc.PlayerId))
                        DoubleShot.IsActive.Remove(pc.PlayerId);

                    guesserSuicide = true;
                    Logger.Msg($"The guesser didn't guess the role: guesserSuicide - {guesserSuicide}", "GuesserSuicide");
                }
            }

            if (target.Is(role) && target.Is(CustomRoles.Rebound))
            {
                guesserSuicide = true;
                Logger.Info($"{pc.GetNameWithRole()} guessed {target.GetNameWithRole()}, guesser suicide because rebound", "GuessManager");
            }

            Logger.Info($"{pc.GetNameWithRole().RemoveHtmlTags()} guessed => {target.GetNameWithRole().RemoveHtmlTags()}", "Guesser");

            var dp = guesserSuicide ? pc : target;
            target = dp;

            Logger.Info($" Player：{target.GetNameWithRole().RemoveHtmlTags()} was guessed", "Guesser");

            GuesserGuessed[pc.PlayerId]++;

            if (pc.GetRoleClass().CheckMisGuessed(isUI, pc, target, role, ref guesserSuicide)) return true;

            string Name = dp.GetRealName();
            if (!Options.DisableKillAnimationOnGuess.GetBool()) CustomSoundsManager.RPCPlayCustomSoundAll("Gunfire");

            if (!GameStates.IsProceeding)
            {
                _ = new LateTask(() =>
                {
                    dp.SetDeathReason(PlayerState.DeathReason.Gambled);
                    dp.SetRealKiller(pc);
                    RpcGuesserMurderPlayer(dp);

                    if (dp == pc) GuessMaster.OnGuess(role, isMisguess: true, dp: dp);

                    Main.PlayersDiedInMeeting.Add(dp.PlayerId);
                    MurderPlayerPatch.AfterPlayerDeathTasks(pc, dp, true);

                    // Guess kills happen during meetings, so the normal Stealer murder hook
                    // (which intentionally ignores meeting deaths) is not invoked. Award the
                    // Stealer notification for a successful guess kill; self-misguesses do not count.
                    if (dp != pc && pc.Is(CustomRoles.Stealer))
                        Stealer.OnMurderPlayer(pc, dp);

                    _ = new LateTask(() => { Utils.SendMessage(string.Format(GetString("GuessKill"), Name), 255, Utils.ColorString(Utils.GetRoleColor(CustomRoles.NiceGuesser), GetString("GuessKillTitle")), noSplit: true, final: true); }, 0.6f, "Guess Msg");

                    var doomsayers = Utils.GetPlayerListByRole(CustomRoles.Doomsayer);
                    if (Doomsayer.HasEnabled && doomsayers != null && doomsayers.Any()) doomsayers?.Select(x => x?.GetRoleClass())
                        .Do(x => { if (x is Doomsayer ds) ds.SendMessageAboutGuess(pc, dp, role); });

                }, 0.2f, "Guesser Kill");
            }
        }
        return true;
    }

    public static TextMeshPro NameText(this PlayerControl p) => p.cosmetics.nameText;
    public static TextMeshPro NameText(this PoolablePlayer p) => p.cosmetics.nameText;
    public static void RpcGuesserMurderPlayer(this PlayerControl pc)
    {
        try
        {
            // DEATH STUFF //
            GameEndCheckerForNormal.ShouldNotCheck = true;
            var amOwner = pc.AmOwner;
            pc.Data.IsDead = true;
            pc.RpcExileV2();
            Main.PlayerStates[pc.PlayerId].SetDead();
            var meetingHud = MeetingHud.Instance;
            var hudManager = DestroyableSingleton<HudManager>.Instance;
            SoundManager.Instance.PlaySound(pc.KillSfx, false, 0.8f);
            if (!Options.DisableKillAnimationOnGuess.GetBool()) hudManager.KillOverlay.ShowKillAnimation(pc.Data, pc.Data);
            if (amOwner)
            {
                hudManager.ShadowQuad.gameObject.SetActive(false);
                pc.NameText().GetComponent<MeshRenderer>().material.SetInt("_Mask", 0);
                pc.RpcSetScanner(false);
                ImportantTextTask importantTextTask = new GameObject("_Player").AddComponent<ImportantTextTask>();
                importantTextTask.transform.SetParent(AmongUsClient.Instance.transform, false);
                meetingHud.SetForegroundForDead();
            }
            PlayerVoteArea voteArea = MeetingHud.Instance.playerStates.First(
                x => x.PlayerId == pc.PlayerId
            );
            if (voteArea == null) return;
            if (voteArea.DidVote) voteArea.UnsetVote();
            voteArea.AmDead = true;
            voteArea.Overlay.gameObject.SetActive(true);
            voteArea.Overlay.color = Color.white;
            voteArea.XMark.gameObject.SetActive(true);
            voteArea.XMark.transform.localScale = Vector3.one;
            foreach (var playerVoteArea in meetingHud.playerStates)
            {
                if (playerVoteArea.VotedForId != pc.PlayerId) continue;
                playerVoteArea.UnsetVote();
                var voteAreaPlayer = Utils.GetPlayerById(playerVoteArea.PlayerId);
                meetingHud.ClearVote(playerVoteArea.PlayerId, voteAreaPlayer.AmOwner);
            }
            Swapper.CheckSwapperTarget(pc.PlayerId);

            // Prevent double check end voting
            if (meetingHud.state is MeetingHud.MeetingStates.Discussion or MeetingHud.MeetingStates.NotVoted or MeetingHud.MeetingStates.Voted)
            {
                meetingHud.CheckForEndVoting();
            }
            _ = new LateTask(() => hudManager.SetHudActive(false), 0.3f, "SetHudActive in GuesserMurderPlayer", shoudLog: false);
            RoleRpcs.SendGuessKill(pc.NetId, pc.PlayerId);

            GameEndCheckerForNormal.ShouldNotCheck = false;
        }
        catch (Exception error)
        {
            // try{} catch{} added in case an exception occurs, and "ShouldNotCheck" will remain true forever
            Logger.Error($"Error after guesser murder: {error}", "RpcGuesserMurderPlayer");
            GameEndCheckerForNormal.ShouldNotCheck = false;
        }
    }
    public static void RpcClientGuess(PlayerControl pc)
    {
        var amOwner = pc.AmOwner;
        var meetingHud = MeetingHud.Instance;
        var hudManager = DestroyableSingleton<HudManager>.Instance;
        SoundManager.Instance.PlaySound(pc.KillSfx, false, 0.8f);
        hudManager.KillOverlay.ShowKillAnimation(pc.Data, pc.Data);
        if (amOwner)
        {
            hudManager.ShadowQuad.gameObject.SetActive(false);
            pc.NameText().GetComponent<MeshRenderer>().material.SetInt("_Mask", 0);
            pc.RpcSetScanner(false);
            ImportantTextTask importantTextTask = new GameObject("_Player").AddComponent<ImportantTextTask>();
            importantTextTask.transform.SetParent(AmongUsClient.Instance.transform, false);
            meetingHud.SetForegroundForDead();
        }
        PlayerVoteArea voteArea = MeetingHud.Instance.playerStates.First(
            x => x.PlayerId == pc.PlayerId
        );
        //pc.Die(DeathReason.Kill);
        if (voteArea == null) return;
        if (voteArea.DidVote) voteArea.UnsetVote();
        voteArea.AmDead = true;
        voteArea.Overlay.gameObject.SetActive(true);
        voteArea.Overlay.color = Color.white;
        voteArea.XMark.gameObject.SetActive(true);
        voteArea.XMark.transform.localScale = Vector3.one;
        foreach (var playerVoteArea in meetingHud.playerStates.ToArray())
        {
            if (playerVoteArea.VotedForId != pc.PlayerId) continue;
            playerVoteArea.UnsetVote();
            var voteAreaPlayer = Utils.GetPlayerById(playerVoteArea.PlayerId);
            if (!voteAreaPlayer.AmOwner) continue;
            meetingHud.ClearVote(playerVoteArea.PlayerId, voteAreaPlayer.AmOwner);
        }
        hudManager.SetHudActive(false);
        _ = new LateTask(() => hudManager.SetHudActive(false), 0.3f, "SetHudActive in ClientGuess", shoudLog: false);
    }
    public static bool MsgToPlayerAndRole(string msg, out byte id, out CustomRoles role, out string error)
    {
        if (msg.StartsWith('/')) msg = msg.Replace("/", string.Empty);

        Regex r = new("\\d+");
        MatchCollection mc = r.Matches(msg);
        string result = string.Empty;
        for (int i = 0; i < mc.Count; i++)
        {
            result += mc[i];
        }

        Logger.Info($"result: {result}", "MsgToPlayerAndRole");

        if (int.TryParse(result, out int num))
        {
            id = Convert.ToByte(num);
        }
        else
        {
            Logger.Warn($"{msg}::{result} could not be parsed as a byte", "MsgToPlayerAndRole");
            //byte color = GetColorFromMsg(msg);
            id = byte.MaxValue;
            error = GetString("GuessHelp");
            role = new();
            return false;
        }

        PlayerControl target = Utils.GetPlayerById(id);
        if (target == null || !target.IsAlive())
        {
            error = GetString("GuessNull");
            role = new();
            return false;
        }

        if (msg.Split(" ").Length > 2)
            msg = string.Join(" ", msg.Split(" ")[2..]);

        if (!ChatCommands.GetRoleByName(msg, out role))
        {
            error = GetString("GuessHelp");
            return false;
        }

        error = string.Empty;
        return true;
    }

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    public static class StartMeetingPatch
    {
        private static bool ShouldCreateGuesserModeButton()
        {
            PlayerControl localPlayer = PlayerControl.LocalPlayer;
            if (!localPlayer.IsAlive()) return false;
            return ((localPlayer.Is(Custom_Team.Impostor) || localPlayer.GetCustomRole().IsMadmate()) && Options.ImpostorsCanGuess.GetBool()) ||
                (localPlayer.Is(CustomRoles.EvilGuesser) && !Options.ImpostorsCanGuess.GetBool()) ||
                (localPlayer.GetCustomRole().IsCrewmate() && Options.CrewmatesCanGuess.GetBool()) ||
                (localPlayer.Is(CustomRoles.NiceGuesser) && !Options.CrewmatesCanGuess.GetBool()) ||
                (localPlayer.GetCustomRole().IsNK() && Options.NeutralKillersCanGuess.GetBool()) ||
                (localPlayer.GetCustomRole().IsNA() && Options.NeutralApocalypseCanGuess.GetBool()) ||
                (localPlayer.GetCustomRole().IsNonNK() && Options.PassiveNeutralsCanGuess.GetBool()) ||
                (localPlayer.GetCustomRole().IsCoven() && Options.CovenCanGuess.GetBool()) || (localPlayer.Is(CustomRoles.Doomsayer) && !Options.PassiveNeutralsCanGuess.GetBool() && !Doomsayer.CheckCantGuess) ||
                localPlayer.Is(CustomRoles.Guesser);
        }

        public static void Postfix(MeetingHud __instance)
        {

            if (Options.GuesserMode.GetBool())
            {
                if (ShouldCreateGuesserModeButton())
                    CreateGuesserButton(__instance);
            }
            else
            {
                if (PlayerControl.LocalPlayer.IsAlive() && PlayerControl.LocalPlayer.Is(CustomRoles.EvilGuesser))
                    CreateGuesserButton(__instance);

                if (PlayerControl.LocalPlayer.IsAlive() && PlayerControl.LocalPlayer.Is(CustomRoles.NiceGuesser))
                    CreateGuesserButton(__instance);

                if (PlayerControl.LocalPlayer.IsAlive() && PlayerControl.LocalPlayer.Is(CustomRoles.Doomsayer) && !Doomsayer.CheckCantGuess)
                    CreateGuesserButton(__instance);

                if (PlayerControl.LocalPlayer.IsAlive() && PlayerControl.LocalPlayer.Is(CustomRoles.Guesser))
                    CreateGuesserButton(__instance);
            }
        }
    }
    public static void CreateGuesserButton(MeetingHud __instance)
    {
        foreach (var pva in __instance.playerStates.ToArray())
        {
            var pc = Utils.GetPlayerById(pva.PlayerId);
            if (pc == null || !pc.IsAlive()) continue;
            var cancelButton = pva.Buttons?.transform?.Find("CancelButton");
            if (cancelButton == null) continue;
            GameObject targetBox = UnityEngine.Object.Instantiate(cancelButton.gameObject, pva.transform);
            targetBox.name = "ShootButton";
            targetBox.transform.localPosition = new Vector3(-0.95f, 0.03f, -1.31f);
            SpriteRenderer renderer = targetBox.GetComponent<SpriteRenderer>();
            renderer.sprite = CustomButton.Get("TargetIcon");
            PassiveButton button = targetBox.GetComponent<PassiveButton>();
            button.OnClick.RemoveAllListeners();
            button.OnClick.AddListener((UnityEngine.Events.UnityAction)(() => GuesserOnClick(pva.PlayerId, __instance)));
        }
    }

    public const int MaxOneScreenRole = 40;
    public static int Page { get; set; }
    public static PassiveButton ExitButton { get; set; }
    public static GameObject guesserUI { get; set; }
    private static Dictionary<Custom_Team, List<Transform>> RoleButtons;
    private static Dictionary<Custom_Team, SpriteRenderer> RoleSelectButtons;
    private static List<SpriteRenderer> PageButtons;
    public static Custom_Team currentTeamType { get; set; }
    static void GuesserSelectRole(Custom_Team Role, bool SetPage = true)
    {
        currentTeamType = Role;
        if (SetPage) Page = 1;
        foreach (var RoleButton in RoleButtons)
        {
            int index = 0;
            foreach (var RoleBtn in RoleButton.Value.ToArray())
            {
                if (RoleBtn == null) continue;
                index++;
                if (index <= (Page - 1) * 40) { RoleBtn.gameObject.SetActive(false); continue; }
                if ((Page * 40) < index) { RoleBtn.gameObject.SetActive(false); continue; }
                RoleBtn.gameObject.SetActive(RoleButton.Key == Role);
            }
        }
        foreach (var RoleButton in RoleSelectButtons)
        {
            if (RoleButton.Value == null) continue;
            RoleButton.Value.color = new(0, 0, 0, RoleButton.Key == Role ? 1 : 0.25f);
        }
    }

    public static TextMeshPro textTemplate { get; set; }
    static void GuesserOnClick(byte playerId, MeetingHud __instance)
    {
        var pc = Utils.GetPlayerById(playerId);
        Logger.Info($"GuesserOnClick called for playerId: {playerId}", "GuesserOnClick");
        if (pc == null || !pc.IsAlive() || guesserUI != null ||
      __instance == null ||
      !(__instance.state is MeetingHud.MeetingStates.Voted
          or MeetingHud.MeetingStates.NotVoted))
            return;
        Logger.Info($"Player character retrieved: {pc}", "GuesserOnClick");

        try
        {
            Page = 1;
            RoleButtons = [];
            RoleSelectButtons = [];
            PageButtons = [];

            if (__instance.playerStates == null || __instance.playerStates.Count == 0)
            {
                Logger.Warn("Guesser UI: meeting HUD has no player vote areas.", "Guesser UI");
                return;
            }

            __instance.playerStates.ToList().ForEach(x =>
            {
                if (x != null) x.gameObject.SetActive(false);
            });

            var phoneUi = GameObject.Find("PhoneUI")?.transform;
            Transform container;
            if (phoneUi != null)
            {
                container = UnityEngine.Object.Instantiate(phoneUi, __instance.transform);
            }
            else
            {
                // Some modded/mobile HUD builds do not contain the vanilla PhoneUI
                // object. The meeting itself is a safe canvas parent for our controls.
                container = new GameObject("BHR_GuesserUI").transform;
                container.SetParent(__instance.transform, false);
            }

            container.transform.localPosition = new Vector3(0, 0, -200f);
            guesserUI = container.gameObject;

            List<int> info = [0, 0, 0, 0, 0];

            // Vanilla and modded MeetingHud builds do not always expose the same
            // template objects. Resolve templates from any valid player vote area
            // instead of assuming playerStates[0] has every child.
            var firstVoteArea = __instance.playerStates
                .FirstOrDefault(x => x != null && x.transform != null);
            if (firstVoteArea == null)
            {
                Logger.Warn("Guesser UI: no valid player vote area was available.", "Guesser UI");
                guesserUI = null;
                UnityEngine.Object.Destroy(container.gameObject);
                return;
            }

            var buttonTemplate = __instance.playerStates
                .Select(x => x?.transform?.FindChild("votePlayerBase"))
                .FirstOrDefault(x => x != null);
            var maskTemplate = __instance.playerStates
                .Select(x => x?.transform?.FindChild("MaskArea"))
                .FirstOrDefault(x => x != null);
            var smallButtonTemplate = __instance.playerStates
                .Select(x => x?.Buttons?.transform?.Find("CancelButton"))
                .FirstOrDefault(x => x != null);

            // If votePlayerBase is absent on this vanilla HUD, the CancelButton
            // is still a valid PassiveButton template and supports our UI use.
            buttonTemplate ??= smallButtonTemplate;
            if (smallButtonTemplate == null || buttonTemplate == null)
            {
                Logger.Warn("Guesser UI: meeting button templates were not available.", "Guesser UI");
                guesserUI = null;
                UnityEngine.Object.Destroy(container.gameObject);
                return;
            }

            // MeetingHudPatch normally creates this template. Recreate it locally
            // when the meeting HUD was initialized before that patch ran, which is
            // especially important on official/vanilla regions.
            if (textTemplate == null || textTemplate.gameObject == null)
            {
                var nameTemplate = __instance.playerStates
                    .Select(x => x?.NameText)
                    .FirstOrDefault(x => x != null);
                if (nameTemplate != null)
                {
                    textTemplate = UnityEngine.Object.Instantiate(nameTemplate);
                    textTemplate.enabled = false;
                    textTemplate.gameObject.name = "BHR_GuesserTextTemplate";
                }
            }

            if (textTemplate == null || textTemplate.gameObject == null)
            {
                Logger.Warn("Guesser UI: no TextMeshPro meeting template was available.", "Guesser UI");
                guesserUI = null;
                UnityEngine.Object.Destroy(container.gameObject);
                return;
            }

            textTemplate.enabled = true;
            if (textTemplate.transform.FindChild("RoleTextMeeting") != null) UnityEngine.Object.Destroy(textTemplate.transform.FindChild("RoleTextMeeting").gameObject);
            if (textTemplate.transform.FindChild("DeathReasonTextMeeting") != null) UnityEngine.Object.Destroy(textTemplate.transform.FindChild("DeathReasonTextMeeting").gameObject);

            Transform exitButtonParent = new GameObject().transform;
            exitButtonParent.SetParent(container);
            Transform exitButton = UnityEngine.Object.Instantiate(buttonTemplate, exitButtonParent);
            var exitHighlight = exitButton.FindChild("ControllerHighlight");
            if (exitHighlight != null) exitHighlight.gameObject.SetActive(false);
            if (maskTemplate != null)
            {
                Transform exitButtonMask = UnityEngine.Object.Instantiate(maskTemplate, exitButtonParent);
                exitButtonMask.transform.localScale = new Vector3(2.88f, 0.8f, 1f);
                exitButtonMask.transform.localPosition = new Vector3(0f, 0f, 1f);
            }
            exitButton.gameObject.GetComponent<SpriteRenderer>().sprite = smallButtonTemplate.GetComponent<SpriteRenderer>().sprite;
            exitButtonParent.transform.localPosition = new Vector3(3.88f, 2.12f, -200f);
            exitButtonParent.transform.localScale = new Vector3(0.22f, 0.9f, 1f);
            exitButtonParent.transform.SetAsFirstSibling();
            exitButton.GetComponent<PassiveButton>().OnClick.RemoveAllListeners();
            exitButton.GetComponent<PassiveButton>().OnClick.AddListener((UnityEngine.Events.UnityAction)(() =>
            {
                __instance.playerStates.ToList().ForEach(x =>
                {
                    x.gameObject.SetActive(true);
                    x.Buttons.transform.gameObject.SetActive(false);
                });

                UnityEngine.Object.Destroy(container.gameObject);
            }));
            ExitButton = exitButton.GetComponent<PassiveButton>();

            List<Transform> buttons = [];
            Transform selectedButton = null;

            /* 
                TabId:
                Crewmate   = 0
                Impostor   = 1
                Neutral    = 2
                Coven      = 3
                Add-ons    = 4
            */

            int tabCount = 0;
            for (int TabId = 0; TabId < 5; TabId++)
            {
                if (PlayerControl.LocalPlayer.Is(CustomRoles.EvilGuesser))
                {
                    if (EvilGuesser.HideTabInGuesserUI(TabId)) continue;
                }
                else if (PlayerControl.LocalPlayer.Is(CustomRoles.NiceGuesser))
                {
                    if (NiceGuesser.HideTabInGuesserUI(TabId)) continue;
                }
                else if (PlayerControl.LocalPlayer.Is(CustomRoles.Doomsayer))
                {
                    if (Doomsayer.HideTabInGuesserUI(TabId)) continue;
                }
                else if (PlayerControl.LocalPlayer.Is(CustomRoles.Guesser))
                {
                    //if (!Options.GCanGuessCrew.GetBool() && TabId == 0) continue;
                    //if (!Options.GCanGuessImp.GetBool() && TabId == 1) continue;
                    if (!Guesser.GCanGuessAdt.GetBool() && TabId == 4) continue;
                }
                else if (Options.GuesserMode.GetBool() &&
                    !(PlayerControl.LocalPlayer.Is(CustomRoles.EvilGuesser) ||
                      PlayerControl.LocalPlayer.Is(CustomRoles.NiceGuesser) ||
                      PlayerControl.LocalPlayer.Is(CustomRoles.Doomsayer) ||
                      PlayerControl.LocalPlayer.Is(CustomRoles.Guesser)))
                {
                    if (!Options.CrewCanGuessCrew.GetBool() && PlayerControl.LocalPlayer.Is(Custom_Team.Crewmate) && TabId == 0) continue;
                    if (!Options.ImpCanGuessImp.GetBool() && PlayerControl.LocalPlayer.Is(Custom_Team.Impostor) && TabId == 1) continue;
                    if (!Options.CovenCanGuessCoven.GetBool() && PlayerControl.LocalPlayer.Is(Custom_Team.Coven) && TabId == 3) continue;
                    if (!Options.CanGuessAddons.GetBool() && TabId == 4) continue;
                }

                Transform TeambuttonParent = new GameObject().transform;
                TeambuttonParent.SetParent(container);
                Transform Teambutton = UnityEngine.Object.Instantiate(buttonTemplate, TeambuttonParent);
                var teamHighlight = Teambutton.FindChild("ControllerHighlight");
                if (teamHighlight != null) teamHighlight.gameObject.SetActive(false);
                // Transform TeambuttonMask = UnityEngine.Object.Instantiate(maskTemplate, TeambuttonParent);
                TextMeshPro Teamlabel = UnityEngine.Object.Instantiate(textTemplate, Teambutton);
                Teambutton.GetComponent<SpriteRenderer>().sprite = CustomButton.Get("GuessPlateKPD");
                RoleSelectButtons.Add((Custom_Team)TabId, Teambutton.GetComponent<SpriteRenderer>());
                TeambuttonParent.localPosition = new(-3.10f + (tabCount++ * 1.47f), 2.225f, -200);
                TeambuttonParent.localScale = new(0.53f, 0.53f, 1f);
                Teamlabel.color = (Custom_Team)TabId switch
                {
                    Custom_Team.Crewmate => new Color32(140, 255, 255, byte.MaxValue),
                    Custom_Team.Impostor => new Color32(255, 25, 25, byte.MaxValue),
                    Custom_Team.Neutral => new Color32(127, 140, 141, byte.MaxValue),
                    Custom_Team.Coven => new Color32(172, 66, 242, byte.MaxValue),
                    Custom_Team.Addon => new Color32(255, 154, 206, byte.MaxValue),
                    _ => throw new NotImplementedException(),
                };
                //Logger.Info(Teamlabel.color.ToString(), ((Custom_Team)TabId).ToString());
                Teamlabel.text = GetString("Type" + ((Custom_Team)TabId).ToString());
                Teamlabel.alignment = TextAlignmentOptions.Center;
                Teamlabel.transform.localPosition = new Vector3(0, 0, Teamlabel.transform.localPosition.z);
                Teamlabel.transform.localScale *= 1.6f;
                Teamlabel.autoSizeTextContainer = true;

                static void CreateTeamButton(Transform Teambutton, Custom_Team type)
                {
                    Teambutton.GetComponent<PassiveButton>().OnClick.AddListener((UnityEngine.Events.UnityAction)(() =>
                    {
                        GuesserSelectRole(type);
                        ReloadPage();
                    }));
                }
                if (PlayerControl.LocalPlayer.IsAlive()) CreateTeamButton(Teambutton, (Custom_Team)TabId);
            }
            static void ReloadPage()
            {
                PageButtons[0].color = new(1, 1, 1, 1f);
                PageButtons[1].color = new(1, 1, 1, 1f);
                if (!RoleButtons.TryGetValue(currentTeamType, out var currentButtons) || currentButtons.Count == 0)
                {
                    var fallbackTeam = RoleButtons.Keys.FirstOrDefault();
                    if (!RoleButtons.ContainsKey(fallbackTeam))
                        return;

                    currentTeamType = fallbackTeam;
                    Page = 1;
                    foreach (var roleButton in RoleSelectButtons)
                    {
                        if (roleButton.Value == null) continue;
                        roleButton.Value.color = new(0, 0, 0, roleButton.Key == currentTeamType ? 1 : 0.25f);
                    }
                    GuesserSelectRole(currentTeamType, false);
                    return;
                }

                int maxPage = currentButtons.Count / MaxOneScreenRole + (currentButtons.Count % MaxOneScreenRole != 0 ? 1 : 0);
                if (maxPage < Page)
                {
                    Page = maxPage;
                    PageButtons[1].color = new(1, 1, 1, 0.1f);
                }
                else if (maxPage < Page + 1)
                {
                    PageButtons[1].color = new(1, 1, 1, 0.1f);
                }
                if (Page <= 1)
                {
                    Page = 1;
                    PageButtons[0].color = new(1, 1, 1, 0.1f);
                }
                GuesserSelectRole(currentTeamType, false);
            }
            static void CreatePage(bool IsNext, MeetingHud __instance, Transform container)
            {
                // Use the already-resolved meeting button template so page controls
                // use the same vanilla-compatible fallback as the main Guesser UI.
                Transform PagebuttonParent = new GameObject().transform;
                PagebuttonParent.SetParent(container);
                Transform Pagebutton = UnityEngine.Object.Instantiate(buttonTemplate, PagebuttonParent);
                var pageHighlight = Pagebutton.FindChild("ControllerHighlight");
                if (pageHighlight != null) pageHighlight.gameObject.SetActive(false);
                // Transform PagebuttonMask = UnityEngine.Object.Instantiate(maskTemplate, PagebuttonParent);
                TextMeshPro Pagelabel = UnityEngine.Object.Instantiate(textTemplate, Pagebutton);
                Pagebutton.GetComponent<SpriteRenderer>().sprite = CustomButton.Get("GuessPlateKPD");
                PagebuttonParent.localPosition = IsNext ? new(3.535f, -2.2f, -200) : new(-3.475f, -2.2f, -200);
                PagebuttonParent.localScale = new(0.55f, 0.55f, 1f);
                Pagelabel.color = Color.white;
                Pagelabel.text = GetString(IsNext ? "NextPage" : "PreviousPage");
                Pagelabel.alignment = TextAlignmentOptions.Center;
                Pagelabel.transform.localPosition = new Vector3(0, 0, Pagelabel.transform.localPosition.z);
                Pagelabel.transform.localScale *= 1.6f;
                Pagelabel.autoSizeTextContainer = true;
                if (!IsNext && Page <= 1) Pagebutton.GetComponent<SpriteRenderer>().color = new(1, 1, 1, 0.1f);
                Pagebutton.GetComponent<PassiveButton>().OnClick.AddListener((UnityEngine.Events.UnityAction)(() => ClickEvent()));
                void ClickEvent()
                {
                    if (IsNext) Page += 1;
                    else Page -= 1;
                    if (Page < 1) Page = 1;
                    ReloadPage();
                }
                PageButtons.Add(Pagebutton.GetComponent<SpriteRenderer>());
            }
            if (PlayerControl.LocalPlayer.IsAlive())
            {
                CreatePage(false, __instance, container);
                CreatePage(true, __instance, container);
            }
            int ind = 0;

            CustomRoles[] arrayOfRoles;

            if (Options.ShowOnlyEnabledRolesInGuesserUI.GetBool())
            {

                List<CustomRoles> listOfRoles = [.. CustomRolesHelper.AllRoles.Where(role => !role.IsGhostRole() && (role.IsEnable() || role.RoleExist(countDead: true)))];

                // Always show
                if (!listOfRoles.Contains(CustomRoles.ImpostorBHR))
                    listOfRoles.Add(CustomRoles.ImpostorBHR);

                if (!listOfRoles.Contains(CustomRoles.ShapeshifterBHR))
                    listOfRoles.Add(CustomRoles.ShapeshifterBHR);

                if (!listOfRoles.Contains(CustomRoles.CrewmateBHR))
                    listOfRoles.Add(CustomRoles.CrewmateBHR);

                if (!listOfRoles.Contains(CustomRoles.ScientistBHR))
                    listOfRoles.Add(CustomRoles.ScientistBHR);

                if (!listOfRoles.Contains(CustomRoles.EngineerBHR))
                    listOfRoles.Add(CustomRoles.EngineerBHR);

                if (!listOfRoles.Contains(CustomRoles.TrackerBHR))
                    listOfRoles.Add(CustomRoles.TrackerBHR);

                if (!listOfRoles.Contains(CustomRoles.PhantomBHR))
                    listOfRoles.Add(CustomRoles.PhantomBHR);

                if (!listOfRoles.Contains(CustomRoles.ViperBHR))
                    listOfRoles.Add(CustomRoles.ViperBHR);

                if (!listOfRoles.Contains(CustomRoles.DetectiveBHR))
                    listOfRoles.Add(CustomRoles.DetectiveBHR);

                if (!listOfRoles.Contains(CustomRoles.JudgeBHR))
                    listOfRoles.Add(CustomRoles.JudgeBHR);

                if (!listOfRoles.Contains(CustomRoles.Amnesiac))
                    listOfRoles.Add(CustomRoles.Amnesiac);

                if (CustomRoles.Jackal.IsEnable() && !listOfRoles.Contains(CustomRoles.Recruit))
                    listOfRoles.Add(CustomRoles.Recruit);

                if (CustomRoles.Cultist.IsEnable() && !listOfRoles.Contains(CustomRoles.Charmed))
                    listOfRoles.Add(CustomRoles.Charmed);

                if (CustomRoles.Infectious.IsEnable() && !listOfRoles.Contains(CustomRoles.Infected))
                    listOfRoles.Add(CustomRoles.Infected);

                if (CustomRoles.Virus.IsEnable() && !listOfRoles.Contains(CustomRoles.Contagious))
                    listOfRoles.Add(CustomRoles.Contagious);

                if (CustomRoles.Admirer.IsEnable() && !listOfRoles.Contains(CustomRoles.Admired))
                    listOfRoles.Add(CustomRoles.Admired);

                if (CustomRoles.PlagueBearer.IsEnable() && !listOfRoles.Contains(CustomRoles.Pestilence))
                    listOfRoles.Add(CustomRoles.Pestilence);

                if (CustomRoles.SoulCollector.IsEnable() && !listOfRoles.Contains(CustomRoles.Death))
                    listOfRoles.Add(CustomRoles.Death);

                if (CustomRoles.Lich.IsEnable() && !listOfRoles.Contains(CustomRoles.Death))
                    listOfRoles.Add(CustomRoles.Death);

                if (CustomRoles.Baker.IsEnable() && !listOfRoles.Contains(CustomRoles.Famine))
                    listOfRoles.Add(CustomRoles.Famine);

                if (CustomRoles.Berserker.IsEnable() && !listOfRoles.Contains(CustomRoles.War))
                    listOfRoles.Add(CustomRoles.War);

                if (CustomRoles.Ritualist.IsEnable() && !listOfRoles.Contains(CustomRoles.Enchanted))
                    listOfRoles.Add(CustomRoles.Enchanted);

                arrayOfRoles = [.. listOfRoles];
            }
            else
            {
                arrayOfRoles = [.. CustomRolesHelper.AllRoles.Where(role => !role.IsGhostRole())];
            }

            var roleMap = arrayOfRoles.ToDictionary(role => role, role => Utils.GetRoleName(role));

            var orderedRoleList = roleMap.OrderBy(kv => kv.Value).Select(kv => kv.Key).ToArray();


            foreach (var role in orderedRoleList)
            {
                if (role.IsVanilla()) continue;

                if (role is CustomRoles.GM
                    or CustomRoles.SpeedBooster
                    or CustomRoles.Oblivious
                    or CustomRoles.Flash
                    or CustomRoles.NotAssigned
                    or CustomRoles.SuperStar
                    or CustomRoles.Oblivious
                    or CustomRoles.Solsticer
                    or CustomRoles.Killer
                    or CustomRoles.Mini
                    or CustomRoles.Onbound
                    or CustomRoles.Rebound
                    or CustomRoles.LastImpostor
                    or CustomRoles.Mare
                    or CustomRoles.Cyber
                    or CustomRoles.Sloth
                    or CustomRoles.Apocalypse
                    or CustomRoles.Coven
                    or CustomRoles.Pariah
                    || (role.IsTNA() && !Options.TransformedNeutralApocalypseCanBeGuessed.GetBool())) continue;

                if (role is CustomRoles.NiceMini && Mini.Age < 18) continue;
                if (role is CustomRoles.EvilMini && Mini.Age < 18 && !Mini.CanGuessEvil.GetBool()) continue;

                CreateRole(role);
            }
            void CreateRole(CustomRoles role)
            {
                if (40 <= info[(int)role.GetCustomRoleTeam()]) info[(int)role.GetCustomRoleTeam()] = 0;
                Transform buttonParent = new GameObject().transform;
                buttonParent.SetParent(container);
                Transform button = UnityEngine.Object.Instantiate(buttonTemplate, buttonParent);
                var roleHighlight = button.FindChild("ControllerHighlight");
                if (roleHighlight != null) roleHighlight.gameObject.SetActive(false);
                // Transform buttonMask = UnityEngine.Object.Instantiate(maskTemplate, buttonParent);
                TextMeshPro label = UnityEngine.Object.Instantiate(textTemplate, button);
                button.GetComponent<SpriteRenderer>().sprite = CustomButton.Get("GuessPlate");
                if (!RoleButtons.ContainsKey(role.GetCustomRoleTeam()))
                {
                    RoleButtons.Add(role.GetCustomRoleTeam(), []);
                }
                RoleButtons[role.GetCustomRoleTeam()].Add(button);
                buttons.Add(button);
                int row = info[(int)role.GetCustomRoleTeam()] / 5;
                int col = info[(int)role.GetCustomRoleTeam()] % 5;
                buttonParent.localPosition = new Vector3(-3.47f + 1.75f * col, 1.5f - 0.45f * row, -200f);
                buttonParent.localScale = new Vector3(0.55f, 0.55f, 1f);
                label.text = GetString(role.ToString());
                label.color = Utils.GetRoleColor(role);
                label.alignment = TextAlignmentOptions.Center;
                label.transform.localPosition = new Vector3(0, 0, label.transform.localPosition.z);
                label.transform.localScale *= 1.6f;
                label.autoSizeTextContainer = true;
                //int copiedIndex = info[(int)role.GetCustomRoleTeam()];

                button.GetComponent<PassiveButton>().OnClick.RemoveAllListeners();
                if (PlayerControl.LocalPlayer.IsAlive()) button.GetComponent<PassiveButton>().OnClick.AddListener((UnityEngine.Events.UnityAction)(() =>
                {
                    if (selectedButton != button)
                    {
                        selectedButton = button;
                        buttons.ForEach(x => x.GetComponent<SpriteRenderer>().color = x == selectedButton ? Utils.GetRoleColor(PlayerControl.LocalPlayer.GetCustomRole()) : Color.white);
                    }
                    else
                    {
                        if (!(__instance.state == MeetingHud.MeetingStates.Voted || __instance.state == MeetingHud.MeetingStates.NotVoted) || !PlayerControl.LocalPlayer.IsAlive()) return;

                        Logger.Msg($"Click: {pc.GetNameWithRole().RemoveHtmlTags()} => {role}", "Guesser UI");

                        if (AmongUsClient.Instance.AmHost) GuesserMsg(PlayerControl.LocalPlayer, $"/bt {playerId} {GetString(role.ToString())}", true);
                        else SendRPC(playerId, role);

                        // Reset the GUI
                        __instance.playerStates.ToList().ForEach(x =>
                        {
                            x.gameObject.SetActive(true);
                            x.Buttons.transform.gameObject.SetActive(false);
                        });
                        UnityEngine.Object.Destroy(container.gameObject);
                        textTemplate.enabled = false;

                    }
                }));
                info[(int)role.GetCustomRoleTeam()]++;
                ind++;
            }
            container.transform.localScale *= 0.75f;
            var initialTeam = RoleButtons.Keys.FirstOrDefault();
            if (RoleButtons.Count == 0)
            {
                UnityEngine.Object.Destroy(container.gameObject);
                guesserUI = null;
                return;
            }

            GuesserSelectRole(initialTeam);
            ReloadPage();
        }
        catch (Exception ex)
        {
            Logger.Exception(ex, "Guesser UI");
            return;
        }

        CustomSoundsManager.Play("Gunload");

    }

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.OnDestroy))]
    public static class MeetingHudOnDestroyGuesserUIClose
    {
        public static void Postfix(MeetingHud __instance)
        {
            if (__instance == null || textTemplate == null)
            {
                return;
            }
            UnityEngine.Object.Destroy(textTemplate.gameObject);
        }
    }

    // Modded non-host client guess role/add-on
    private static void SendRPC(byte playerId, CustomRoles role)
    {
        RoleRpcs.SendGuess(PlayerControl.LocalPlayer.NetId, playerId, role);
    }
    public static void ReceiveRPC(MessageReader reader, PlayerControl pc)
    {
        Logger.Msg($"{pc}", "PlayerControl pc");

        byte PlayerId = reader.ReadByte();
        Logger.Msg($"{PlayerId}", "Player Id");

        CustomRoles role = (CustomRoles)reader.ReadPackedInt32();
        Logger.Msg($"{role}", "Role Int32");
        Logger.Msg($"{GetString(role.ToString())}", "Role String");

        GuesserMsg(pc, $"/bt {PlayerId} {GetString(role.ToString())}", true);
    }
}
