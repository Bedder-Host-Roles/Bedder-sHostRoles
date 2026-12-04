using Hazel;
using TMPro;
using BHR.Modules;
using BHR.Modules.Rpc;
using BHR.Patches;
using BHR.Roles.Core;
using UnityEngine;
using static BHR.Translator;

namespace BHR.Roles.Impostor;

internal class Exorcist : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Exorcist;
    private const int Id = 31200;
    public static readonly HashSet<byte> PlayerIds = [];
    public static bool HasEnabled => PlayerIds.Any();
    public override CustomRoles ThisRoleBase => CustomRoles.Impostor;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.ImpostorKilling;
    //==================================================================\\

    private static OptionItem ExorcismActiveFor {get; set;}
    private static OptionItem ExorcismPerGame {get; set;}
    private static OptionItem ExorcismDelay {get; set;}
    private static OptionItem ExorcismSacrificesToDispel {get; set;}
    private static OptionItem ExorcismLimitMeeting {get; set;}
    private static OptionItem ExorcismEndOnKill {get; set;}

    private static readonly Dictionary<byte, int> ExorcismLimitPerMeeting = [];
    private static readonly Dictionary<byte, bool> Dispelled = [];
    private static readonly Dictionary<byte, int> Sacrifices = [];
    private static bool IsExorcismActive {get; set;}
    private static bool IsDelayActive {get; set;}
    private static PlayerControl ExorcistPlayer {get; set;}

    public override void SetupCustomOption()
    {
        Options.SetupRoleOptions(Id, TabGroup.ImpostorRoles, CustomRoles.Exorcist);
        ExorcismActiveFor = FloatOptionItem.Create(Id + 11, "ExorcismActiveFor", new(1f, 10f, 1f), 3f, TabGroup.ImpostorRoles, false)
            .SetParent(Options.CustomRoleSpawnChances[CustomRoles.Exorcist])
            .SetValueFormat(OptionFormat.Seconds);
        ExorcismPerGame = IntegerOptionItem.Create(Id + 12, "ExorcismPerGame", new(1, 10, 1), 3, TabGroup.ImpostorRoles, false)
            .SetParent(Options.CustomRoleSpawnChances[CustomRoles.Exorcist]);
        ExorcismDelay = FloatOptionItem.Create(Id + 13, "ExorcismDelay", new(0f, 10f, 1f), 3f, TabGroup.ImpostorRoles, false)
            .SetParent(Options.CustomRoleSpawnChances[CustomRoles.Exorcist])
            .SetValueFormat(OptionFormat.Seconds);
        ExorcismSacrificesToDispel = IntegerOptionItem.Create(Id + 14, "ExorcismSacrificesToDispel", new(1, 10, 1), 2, TabGroup.ImpostorRoles, false)
            .SetParent(Options.CustomRoleSpawnChances[CustomRoles.Exorcist]);
        ExorcismLimitMeeting = IntegerOptionItem.Create(Id + 15, "ExorcismLimitMeeting", new(1, 5, 1), 1, TabGroup.ImpostorRoles, false)
            .SetParent(Options.CustomRoleSpawnChances[CustomRoles.Exorcist]);
        ExorcismEndOnKill = BooleanOptionItem.Create(Id + 16, "ExorcismEndOnKill", true, TabGroup.ImpostorRoles, false)
            .SetParent(Options.CustomRoleSpawnChances[CustomRoles.Exorcist]);
    }
    public override void Init()
    {
        PlayerIds.Clear();
        ExorcismLimitPerMeeting.Clear();
        Dispelled.Clear();
        Sacrifices.Clear();
    }
    public override void Add(byte playerId)
    {
        PlayerIds.Add(playerId);
        ExorcismLimitPerMeeting[playerId] = ExorcismLimitMeeting.GetInt();
        Dispelled[playerId] = false;
        Sacrifices[playerId] = 0;
        playerId.SetAbilityUseLimit(ExorcismPerGame.GetInt());
    }
    public override void Remove(byte playerId)
    {
        PlayerIds.Remove(playerId);
        ExorcismLimitPerMeeting.Remove(playerId);
        Dispelled.Remove(playerId);
        Sacrifices.Remove(playerId);
    }

    public override void AfterMeetingTasks()
    {
        ExorcismLimitPerMeeting[_Player.PlayerId] = ExorcismLimitMeeting.GetInt();
    }

    public static void ExorcismCommand(PlayerControl player, string commandKey, string text, string[] args)
    {
        if (!AmongUsClient.Instance.AmHost)
        {
            ChatCommands.RequestCommandProcessingFromHost(text, commandKey);
            return;
        }

        if (!GameStates.IsMeeting || player == null || GameStates.IsExilling) return;
        if (!player.Is(CustomRoles.Exorcist) || !player.IsAlive()) return;

        bool isUI = player.IsModded();

        if (player.PlayerId.GetAbilityUseLimit() <= 0 || !ExorcismLimitPerMeeting.ContainsKey(player.PlayerId) || ExorcismLimitPerMeeting[player.PlayerId] <= 0)
        {
            player.ShowInfoMessage(isUI, GetString("ExorcistOutOfUsages"));
            return;
        }
        if (!Dispelled.ContainsKey(player.PlayerId) || Dispelled[player.PlayerId])
        {
            player.ShowInfoMessage(isUI, GetString("ExorcistDispelled"));
            return;
        }
        if (IsExorcismActive || IsDelayActive)
        {
            player.ShowInfoMessage(isUI, GetString("ExorcistActive"));
            return;
        }
        ActivateExorcism(player);
    }

    public static bool IsExorcismCurrentlyActive()
    {
        return IsExorcismActive;
    }

    public static void ExorcisePlayer(PlayerControl player)
    {
        if (ExorcismEndOnKill.GetBool() && IsExorcismActive)
        {
            IsExorcismActive = false;
            RPC.PlaySoundRPC(Sounds.TaskComplete, byte.MaxValue);
            Utils.SendMessage(GetString("ExorcistEnd"));
        }
        player.SetDeathReason(PlayerState.DeathReason.Exorcised);
        player.SetRealKiller(ExorcistPlayer);
        GuessManager.RpcGuesserMurderPlayer(player);
        Main.PlayersDiedInMeeting.Add(player.PlayerId);
        MurderPlayerPatch.AfterPlayerDeathTasks(player, PlayerControl.LocalPlayer, true);
        Utils.SendMessage(string.Format(GetString("ExorcistKill"), player.name.RemoveHtmlTags()));
        Sacrifice(player.PlayerId);
    }

    public static void ActivateExorcism(PlayerControl player)
    {
        ExorcismLimitPerMeeting[player.PlayerId]--;
        player.RPCPlayCustomSound("Line");
        player.RpcRemoveAbilityUse();

        ExorcistPlayer = player;
        IsDelayActive = true;
        if (ExorcismDelay.GetFloat() > 0)
            Utils.SendMessage(string.Format(GetString("ExorcistNotify"), ExorcismDelay.GetFloat()));

        _ = new LateTask(() =>
        {
            IsExorcismActive = true;
            IsDelayActive = false;
            RPC.PlaySoundRPC(Sounds.SabotageSound, byte.MaxValue);
            Utils.SendMessage(string.Format(Translator.GetString("ExorcistStart"), ExorcismActiveFor.GetFloat()));

            _ = new LateTask(() =>
            {
                if (IsExorcismActive)
                {
                    IsExorcismActive = false;

                    RPC.PlaySoundRPC(Sounds.TaskComplete, byte.MaxValue);
                    Utils.SendMessage(GetString("ExorcistEnd"));
                }
            }, ExorcismActiveFor.GetFloat(), "ExorcistNotify");

        }, ExorcismDelay.GetFloat(), "ExorcistNotify");
    }

    public static void Sacrifice(byte exorcistId)
    {
        Sacrifices[exorcistId]++;
        if (Sacrifices[exorcistId] >= ExorcismSacrificesToDispel.GetInt())
            Dispelled[exorcistId] = true;
    }
    public override string GetProgressText(byte playerId, bool comms)
        => Utils.ColorString(playerId.GetAbilityUseLimit() <= 0 ? Color.gray : Utils.GetRoleColor(CustomRoles.Exorcist), $"({playerId.GetAbilityUseLimit()})") ?? "Invalid";

    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    public static class StartMeetingPatch
    {
        public static void Postfix(MeetingHud __instance)
        {
            if (PlayerControl.LocalPlayer.Is(CustomRoles.Exorcist))
                CreateExorcistButton(__instance);
        }
    }

    public static void CreateExorcistButton(MeetingHud __instance)
    {

        if (GameObject.Find("ExorcistButton") != null)
            Object.Destroy(GameObject.Find("ExorcistButton"));

        PlayerControl pc = PlayerControl.LocalPlayer;
        if (!pc.IsAlive()) return;

        GameObject parent = GameObject.Find("Main Camera").transform.Find("Hud").Find("ChatUi").Find("ChatScreenRoot").Find("ChatScreenContainer").gameObject;
        GameObject template = __instance.transform.Find("MeetingContents").Find("ButtonStuff").Find("button_skipVoting").gameObject;
        GameObject exorcistButton = Object.Instantiate(template, parent.transform);
        exorcistButton.name = "ExorcistButton";
        exorcistButton.transform.localPosition = new Vector3(3.46f, 0f, 45f);
        exorcistButton.SetActive(true);
        SpriteRenderer renderer = exorcistButton.GetComponent<SpriteRenderer>();
        renderer.sprite = CustomButton.Get("shush");
        renderer.color = Color.white;
        GameObject Text_TMP = exorcistButton.GetComponentInChildren<TextMeshPro>().gameObject;
        Text_TMP.SetActive(false);
        PassiveButton button = exorcistButton.GetComponent<PassiveButton>();
        button.OnClick.RemoveAllListeners();
        button.OnClick.AddListener((UnityEngine.Events.UnityAction)(() => ExorcistOnClick(exorcistButton)));
        GameObject ControllerHighlight = exorcistButton.transform.Find("ControllerHighlight").gameObject;
        ControllerHighlight.transform.localScale = new Vector3(0.5f, 2f, 0.5f);
    }


    private static void ExorcistOnClick(GameObject exorcistButton)
    {
        if (!PlayerControl.LocalPlayer.IsAlive()) return;
        Logger.Msg($"Exorcist Click: ID {PlayerControl.LocalPlayer.PlayerId}", "Exorcist UI");
        if (AmongUsClient.Instance.AmHost && PlayerControl.LocalPlayer.Is(CustomRoles.Exorcist))
        {
            if (PlayerControl.LocalPlayer.PlayerId.GetAbilityUseLimit() <= 0)
            {
                PlayerControl.LocalPlayer.ShowInfoMessage(true, GetString("ExorcistOutOfUsages"));
                return;
            }
            ExorcismCommand(PlayerControl.LocalPlayer, "Command.Exorcism", "/ex", ["/ex"]);
            // exorcist.CheckCommand(PlayerControl.LocalPlayer, "/ex", true);
        }
        else if (PlayerControl.LocalPlayer.Is(CustomRoles.Exorcist))
        {
            SendExorcismRPC(PlayerControl.LocalPlayer.PlayerId);
        }
        exorcistButton.SetActive(false);
        _ = new LateTask(() => exorcistButton.SetActive(true), 1f, "ExorcistButton");
    }

    private static void SendExorcismRPC(byte exorcistId)
    {
        RoleRpcs.SendExorcistExorcise(PlayerControl.LocalPlayer.NetId, exorcistId);
    }

    public static void ReceiveRPC_Custom(MessageReader reader, PlayerControl pc)
    {
        if (pc.Is(CustomRoles.Exorcist))
        {
            byte exorcistId = reader.ReadByte();
            PlayerControl exorcistPlayer = Utils.GetPlayerById(exorcistId);
            if (exorcistPlayer == null) return;
            ExorcismCommand(PlayerControl.LocalPlayer, "Command.Exorcism", "/ex", ["/ex"]);
            // exorcist.CheckCommand(exorcistPlayer, "/ex", false);
        }
    }
}
