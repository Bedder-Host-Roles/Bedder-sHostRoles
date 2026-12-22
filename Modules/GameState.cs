using AmongUs.GameOptions;
using System;
using BHR.Modules;
using BHR.Modules.Rpc;
using BHR.Roles.AddOns.Impostor;
using BHR.Roles.Core;
using BHR.Roles.Impostor;
using BHR.Roles.Neutral;
using UnityEngine;
using static BHR.Utils;

namespace BHR;

public class PlayerState(byte playerId)
{
    public readonly byte PlayerId = playerId;
    public RoleBase RoleClass { get; set; } = new DefaultSetup();
    public CustomRoles MainRole { get; set; } = CustomRoles.NotAssigned;
    public List<CustomRoles> SubRoles { get; set; } = [];
#pragma warning disable IDE1006 // Naming Styles
    public CountTypes countTypes { get; set; } = CountTypes.OutOfGame;
#pragma warning restore IDE1006 // Naming Styles
    public bool IsDead { get; set; } = false;
    public bool Disconnected { get; set; } = false;
    public CustomRoles RoleofKiller { get; set; } = CustomRoles.NotAssigned;
#pragma warning disable IDE1006 // Naming Styles
    public DeathReason deathReason { get; set; } = DeathReason.etc;
    public TaskState taskState { get; set; } = new();
#pragma warning restore IDE1006
    public bool IsBlackOut { get; set; } = false;
    private bool _canUseMovingPlatform = true;
    public bool CanUseMovingPlatform
    {
        get => _canUseMovingPlatform;
        set
        {
            Logger.Info($"player {PlayerId} set to use moving platform as {value}", nameof(PlayerState));
            _canUseMovingPlatform = value;
        }
    }
    public byte? StolenId { get; set; } = null;
    /// <summary>
    /// IsNecromancer or IsRandomizer
    /// </summary>
    public bool IsFalseRole => IsNecromancer || IsRandomizer;
    public bool IsNecromancer { get; set; } = false;
    public (DateTime, byte) RealKiller = (DateTime.MinValue, byte.MaxValue);
    public List<(DateTime, CustomRoles)> MainRoleLogs { get; set; } = [];
    public PlainShipRoom LastRoom { get; set; } = null;
    public bool HasSpawned { get; set; } = false;
    public Dictionary<byte, string> TargetColorData { get; set; } = [];
    public NetworkedPlayerInfo.PlayerOutfit NormalOutfit { get; set; }

    public void SetMainRole(CustomRoles role)
    {
        CustomRoles preMainRole = MainRole;

        MainRole = role;
        countTypes = role.GetCountTypes();
        RoleClass = role.CreateRoleClass();

        var pc = PlayerId.GetPlayer();
        if (pc == null) return;

        if (pc.Is(CustomRoles.Necromancer))
        {
            IsNecromancer = true;
        }

        // check for role addon
        if (pc.Is(CustomRoles.Madmate))
        {
            countTypes = Madmate.MadmateCountMode.GetInt() switch
            {
                0 => CountTypes.OutOfGame,
                1 => CountTypes.Impostor,
                2 => countTypes,
                _ => throw new NotImplementedException()
            };
        }
        if (Main.PlayerStates[pc.PlayerId].IsRandomizer)
        {
            countTypes = CountTypes.OutOfGame;
        }
        if (pc.Is(CustomRoles.Charmed))
        {
            countTypes = Cultist.CharmedCountMode.GetInt() switch
            {
                0 => CountTypes.OutOfGame,
                1 => CountTypes.Cultist,
                2 => countTypes,
                _ => throw new NotImplementedException()
            };
        }
        if (pc.Is(CustomRoles.Recruit))
        {
            countTypes = Jackal.SidekickCountMode.GetInt() switch
            {
                0 => CountTypes.Jackal,
                1 => CountTypes.OutOfGame,
                2 => countTypes,
                _ => throw new NotImplementedException()
            };
        }
        if (pc.Is(CustomRoles.Infected))
        {
            countTypes = CountTypes.Infectious;
        }
        if (pc.Is(CustomRoles.Contagious))
        {
            countTypes = Virus.ContagiousCountMode.GetInt() switch
            {
                0 => CountTypes.OutOfGame,
                1 => CountTypes.Virus,
                2 => countTypes,
                _ => throw new NotImplementedException()
            };
        }
        if (pc.Is(CustomRoles.Admired) || pc.Is(CustomRoles.Narc))
        {
            countTypes = CountTypes.Crew;
        }
        if (pc.Is(CustomRoles.Soulless))
        {
            countTypes = CountTypes.OutOfGame;
        }
        if (pc.Is(CustomRoles.Enchanted))
        {
            countTypes = CountTypes.Coven;
        }
        if (Main.PlayerStates[pc.PlayerId].IsNecromancer)
        {
            countTypes = CountTypes.Coven;
        }

        MainRoleLogs.Add((DateTime.Now, role));

        if (GameStates.IsInGame && preMainRole != CustomRoles.NotAssigned)
        {
            // Role got assigned mid game.
            // Since role basis may change, we need to re assign tasks?

            //Some role may be bugged for this, need further testing.
            if (!(preMainRole == CustomRoles.Summoned || pc.GetCustomRole() == CustomRoles.Summoned))
            {
                Logger.Info($"{pc.GetNameWithRole()} previously was {GetRoleName(preMainRole)}, reassign tasks!", "PlayerState.SetMainRole");

                pc.RpcResetTasks();
            }

            if (!Main.UnShapeShifter.Contains(pc.PlayerId) && pc.GetRoleClass()?.ThisRoleBase == CustomRoles.Shapeshifter && Utils.IsMethodOverridden(pc.GetRoleClass(), "UnShapeShiftButton"))
            {
                Main.UnShapeShifter.Add(pc.PlayerId);
                pc.DoUnShiftState(true);

                Logger.Info($"Added {pc.GetNameWithRole()} to UnShapeShifter list mid game", "PlayerState.SetMainRole");
            }
        }
    }
    public void ResetSubRoles()
    {
        foreach (var subRole in SubRoles.ToArray()) // Use ToArray() to avoid modification during iteration
        {
            RemoveSubRole(subRole); // Ensure this method exists and removes a subrole correctly
        }
        SubRoles.Clear(); // Clear the SubRoles list after removal
    }
    public bool IsRandomizer { get; set; } = false; // Flag indicating if the player is a Randomizer
    public Custom_Team LockedTeam { get; set; }

    // Team flags for Randomizer
    private bool isRandCrewmateTeam;
    private bool isRandNeutralTeam;
    private bool isRandImpostorTeam;
    private bool isRandCovenTeam;

    public bool TeamLockApplied { get; set; } = false; // Flag to lock the team once set

    public Custom_RoleType? LockedRoleType { get; set; } // Role type enforced after lock
    public Custom_Team RandomizerWinCondition { get; set; } = Custom_Team.Neutral;

    public bool IsRandCrewmateTeam
    {
        get => IsRandomizer && isRandCrewmateTeam;
        set
        {
            if (IsRandomizer && !TeamLockApplied)
            {
                isRandCrewmateTeam = value;
                isRandNeutralTeam = false; // Reset others
                isRandImpostorTeam = false;
                isRandCovenTeam = false;
                TeamLockApplied = true; // Lock the team
                LockedTeam = Custom_Team.Crewmate; // Lock to Crewmate team
                LockedRoleType = Custom_RoleType.CrewmateBasic; // Enforce role type
                RandomizerWinCondition = Custom_Team.Crewmate; // Set win condition
            }
        }
    }

    public bool IsRandNeutralTeam
    {
        get => IsRandomizer && isRandNeutralTeam;
        set
        {
            if (IsRandomizer && !TeamLockApplied)
            {
                isRandNeutralTeam = value;
                isRandCrewmateTeam = false; // Reset others
                isRandImpostorTeam = false;
                isRandCovenTeam = false;
                TeamLockApplied = true; // Lock the team
                LockedTeam = Custom_Team.Neutral; // Lock to Neutral team
                LockedRoleType = Custom_RoleType.NeutralChaos; // Enforce role type
                RandomizerWinCondition = Custom_Team.Neutral; // Set win condition
            }
        }
    }

    public bool IsRandImpostorTeam
    {
        get => IsRandomizer && isRandImpostorTeam;
        set
        {
            if (IsRandomizer && !TeamLockApplied)
            {
                isRandImpostorTeam = value;
                isRandCrewmateTeam = false; // Reset others
                isRandNeutralTeam = false;
                isRandCovenTeam = false;
                TeamLockApplied = true; // Lock the team
                LockedTeam = Custom_Team.Impostor; // Lock to Impostor team
                LockedRoleType = Custom_RoleType.ImpostorVanilla; // Enforce role type
                RandomizerWinCondition = Custom_Team.Impostor; // Set win condition
            }
        }
    }

    public bool IsRandCovenTeam
    {
        get => IsRandomizer && isRandCovenTeam;
        set
        {
            if (IsRandomizer && !TeamLockApplied)
            {
                isRandCovenTeam = value;
                isRandCrewmateTeam = false; // Reset others
                isRandNeutralTeam = false;
                isRandImpostorTeam = false;
                TeamLockApplied = true; // Lock the team
                LockedTeam = Custom_Team.Coven; // Lock to Impostor team
                LockedRoleType = Custom_RoleType.CovenKilling; // Enforce role type
                RandomizerWinCondition = Custom_Team.Coven; // Set win condition
            }
        }
    }

    /// <summary>
    /// Resets team lock and related properties. Should be used cautiously.
    /// </summary>


    /// <summary>
    /// Gets the effective role type for the player based on the Randomizer logic.
    /// </summary>
    /// <returns>The enforced role type if the player is Randomizer; otherwise, the default.</returns>
    /// 
    public CustomRoles GetCustomRole()
    {
        return (CustomRoles)(Main.PlayerStates[this.PlayerId]?.MainRole); // No clue why you would fetch a local variable like this?
    }

    public void SetSubRole(CustomRoles role, PlayerControl pc = null)
    {
        if (role == CustomRoles.Cleansed)
        {
            if (pc != null) countTypes = pc.GetCustomRole().GetCountTypes();

            foreach (var subRole in SubRoles.Where(x => x != CustomRoles.Narc))
            {
                RemoveSubRole(subRole);
            }
        }

        if (!SubRoles.Contains(role))
            SubRoles.Add(role);

        if (CustomRoleManager.AddonClasses.TryGetValue(role, out var IAddOn))
        {
            var target = PlayerId.GetPlayer();
            if (target != null)
            {
                IAddOn?.Add(target.PlayerId, !Main.IntroDestroyed);
            }
        }

        if (role.IsBetrayalAddonV2())
        {
            SubRoles.RemoveAll(AddON => AddON != role && AddON.IsBetrayalAddonV2());
            SubRoles.Remove(CustomRoles.Rascal);
            SubRoles.Remove(CustomRoles.Loyal);
        }

        switch (role)
        {
            case CustomRoles.LastImpostor:
                SubRoles.Remove(CustomRoles.Mare);
                SubRoles.Remove(CustomRoles.Overclocked);
                break;

            case CustomRoles.Madmate:
                countTypes = Madmate.MadmateCountMode.GetInt() switch
                {
                    0 => CountTypes.OutOfGame,
                    1 => CountTypes.Impostor,
                    2 => countTypes,
                    _ => throw new NotImplementedException()
                };
                break;

            case CustomRoles.Charmed:
                countTypes = Cultist.CharmedCountMode.GetInt() switch
                {
                    0 => CountTypes.OutOfGame,
                    1 => CountTypes.Cultist,
                    2 => countTypes,
                    _ => throw new NotImplementedException()
                };
                break;

            case CustomRoles.Recruit:
                countTypes = Jackal.SidekickCountMode.GetInt() switch
                {
                    0 => CountTypes.Jackal,
                    1 => CountTypes.OutOfGame,
                    2 => countTypes,
                    _ => throw new NotImplementedException()
                };
                break;

            case CustomRoles.Infected:
                countTypes = CountTypes.Infectious;
                break;

            case CustomRoles.Contagious:
                countTypes = Virus.ContagiousCountMode.GetInt() switch
                {
                    0 => CountTypes.OutOfGame,
                    1 => CountTypes.Virus,
                    2 => countTypes,
                    _ => throw new NotImplementedException()
                };
                break;

            // This exist as it would be possible for them to exist on the same player via Bandit
            // But since Bandit can't vent without Nimble, allowing them to have Circumvent is pointless
            case CustomRoles.Nimble:
                SubRoles.Remove(CustomRoles.Circumvent);
                break;

            case CustomRoles.Admired:
            case CustomRoles.Narc:
                countTypes = CountTypes.Crew;
                break;

            case CustomRoles.Soulless:
                countTypes = CountTypes.OutOfGame;
                break;

            case CustomRoles.Enchanted:
                countTypes = CountTypes.Coven;
                break;
        }
    }
    public void RemoveSubRole(CustomRoles addOn)
    {
        if (SubRoles.Contains(addOn))
            SubRoles.Remove(addOn);

        if (CustomRoleManager.AddonClasses.TryGetValue(addOn, out var IAddon))
        {
            var target = PlayerId.GetPlayer();
            if (target != null)
            {
                IAddon?.Remove(target.PlayerId);
            }
        }

        var pc = PlayerId.GetPlayer();
        if (pc == null) return;

        // check for role addon
        if (pc.Is(CustomRoles.Madmate))
        {
            countTypes = Madmate.MadmateCountMode.GetInt() switch
            {
                0 => CountTypes.OutOfGame,
                1 => CountTypes.Impostor,
                2 => countTypes,
                _ => throw new NotImplementedException()
            };
        }
        if (pc.Is(CustomRoles.Charmed))
        {
            countTypes = Cultist.CharmedCountMode.GetInt() switch
            {
                0 => CountTypes.OutOfGame,
                1 => CountTypes.Cultist,
                2 => countTypes,
                _ => throw new NotImplementedException()
            };
        }
        if (pc.Is(CustomRoles.Recruit))
        {
            countTypes = Jackal.SidekickCountMode.GetInt() switch
            {
                0 => CountTypes.Jackal,
                1 => CountTypes.OutOfGame,
                2 => countTypes,
                _ => throw new NotImplementedException()
            };
        }
        if (pc.Is(CustomRoles.Infected))
        {
            countTypes = CountTypes.Infectious;
        }
        if (pc.Is(CustomRoles.Contagious))
        {
            countTypes = Virus.ContagiousCountMode.GetInt() switch
            {
                0 => CountTypes.OutOfGame,
                1 => CountTypes.Virus,
                2 => countTypes,
                _ => throw new NotImplementedException()
            };
        }
        if (pc.Is(CustomRoles.Admired) || pc.Is(CustomRoles.Narc))
        {
            countTypes = CountTypes.Crew;
        }
        if (pc.Is(CustomRoles.Soulless))
        {
            countTypes = CountTypes.OutOfGame;
        }
        if (pc.Is(CustomRoles.Enchanted))
        {
            countTypes = CountTypes.Coven;
        }
        if (Main.PlayerStates[pc.PlayerId].IsNecromancer)
        {
            countTypes = CountTypes.Coven;
        }

        if (!AmongUsClient.Instance.AmHost) return;
        LegacyRpcSenders.SendRemoveSubRole(PlayerControl.LocalPlayer.NetId, PlayerId, addOn);

    }

    public void SetDead()
    {
        var caller = new System.Diagnostics.StackFrame(1, false);
        var callerMethod = caller.GetMethod();
        string callerMethodName = callerMethod.Name;
        string callerClassName = callerMethod.DeclaringType.FullName;
        Logger.Msg($"Player {PlayerId} was dead, activated from: {callerClassName}.{callerMethodName}", "PlayerState.SetDead()");

        IsDead = true;
        try
        {
            if (AmongUsClient.Instance.AmHost)
            {
                RPC.SendDeathReason(PlayerId, deathReason);
                if (GameStates.IsMeeting && MeetingHud.Instance.state is MeetingHud.MeetingStates.Discussion or MeetingHud.MeetingStates.NotVoted or MeetingHud.MeetingStates.Voted)
                {
                    MeetingHud.Instance.CheckForEndVoting();
                }
            }
        }
        catch (Exception e)
        {
            Logger.Error(e.StackTrace, "SetDead()");
        }
    }
    public bool IsSuicide => deathReason == DeathReason.Suicide;
    public TaskState TaskState => taskState;
    public void InitTask(PlayerControl player) => taskState.Init(player);
    public void UpdateTask(PlayerControl player) => taskState.Update(player);

    [Obfuscation(Exclude = true)]
    public enum DeathReason
    {
        Kill,
        Vote,
        Suicide,
        Spell,
        Curse,
        Hex,
        FollowingSuicide,
        Bite,
        Poison,
        Bombed,
        Misfire,
        Torched,
        Sniped,
        Revenge,
        Execution,
        Fall,
        Exorcised,

        // BHR
        Gambled,
        Eaten,
        Sacrifice,
        Quantization,
        Overtired,
        Ashamed,
        PissedOff,
        Dismembered,
        LossOfHead,
        Consumed,
        Trialed,
        Infected,
        Jinx,
        Hack,
        Pirate,
        Shrouded,
        Mauled,
        Drained,
        Shattered,
        Trap,
        Targeted,
        Retribution,
        Equilibrium,
        Slice,
        BloodLet,
        WrongAnswer,
        Starved,
        Armageddon,
        Sacrificed,
        Electrocuted,
        Scavenged,
        BlastedOff,
        Expired,
        AFK,
        Disconnected,

        //Please add all new roles with deathreason & new deathreason in Utils.DeathReasonIsEnable();
        etc = -1,
    }

    public byte GetRealKiller()
        => IsDead && RealKiller.Item1 != DateTime.MinValue ? RealKiller.Item2 : byte.MaxValue;

    public int GetKillCount(bool ExcludeSelfKill = false)
    {
        int count = 0;
        foreach (var state in Main.PlayerStates.Values.ToArray())
            if (!(ExcludeSelfKill && state.PlayerId == PlayerId) && state.GetRealKiller() == PlayerId)
                count++;
        return count;
    }
}

public class TaskState
{
    public static int InitialTotalTasks { get; set; }
    public int AllTasksCount { get; set; }
    public int CompletedTasksCount { get; set; }
    public bool hasTasks { get; set; }
    public int RemainingTasksCount => AllTasksCount - CompletedTasksCount;
    public bool DoExpose => RemainingTasksCount <= Options.SnitchExposeTaskLeft && hasTasks;
    public bool IsTaskFinished => RemainingTasksCount <= 0 && hasTasks;
    public TaskState()
    {
        AllTasksCount = -1;
        CompletedTasksCount = 0;
        hasTasks = false;
    }

    public static string GetTaskState()
    {
        var playersWithTasks = Main.PlayerStates.Where(a => a.Value.TaskState.hasTasks).ToArray();
        if (playersWithTasks.Length == 0)
        {
            return "\r\n";
        }

        var randomPlayer = playersWithTasks.RandomElement();
        var taskState = randomPlayer.Value.TaskState;

        Color TextColor;
        var TaskCompleteColor = Color.green;
        var NonCompleteColor = Color.yellow;
        var NormalColor = taskState.IsTaskFinished ? TaskCompleteColor : NonCompleteColor;

        TextColor = Camouflager.AbilityActivated || Camouflage.IsCamouflage ? Color.gray : NormalColor;
        string Completed = Camouflager.AbilityActivated || Camouflage.IsCamouflage ? "?" : $"{taskState.CompletedTasksCount}";

        return $" <size={1.5}>" + ColorString(TextColor, $"({Completed}/{taskState.AllTasksCount})") + "</size>\r\n";
    }

    public void Init(PlayerControl player)
    {
        Logger.Info($"{player.GetNameWithRole().RemoveHtmlTags()}: InitTask", "TaskState.Init");

        if (player == null || player.Data == null || player.Data.Tasks == null) return;

        if (!HasTasks(player.Data, false))
        {
            AllTasksCount = 0;
            return;
        }

        hasTasks = true;
        CompletedTasksCount = 0;
        AllTasksCount = player.Data.Tasks.Count;

        Logger.Info($"{player.GetNameWithRole().RemoveHtmlTags()}: TaskCounts = {CompletedTasksCount}/{AllTasksCount}", "TaskState.Init");
    }
    public void Update(PlayerControl player)
    {
        Logger.Info($"{player.GetNameWithRole().RemoveHtmlTags()}: UpdateTask", "TaskState.Update");

        // If not initialized, initialize it
        if (AllTasksCount == -1) Init(player);

        if (!hasTasks) return;

        // if it's clear, it doesn't count
        if (CompletedTasksCount >= AllTasksCount) return;

        //Solsticer task state is updated by host rpc
        if (player.Is(CustomRoles.Solsticer) && !AmongUsClient.Instance.AmHost) return;

        CompletedTasksCount++;

        if (player.IsAlive() && Main.IntroDestroyed)
        {
            float add = GetSettingNameAndValueForRole(player.GetCustomRole(), "AbilityUseGainWithEachTaskCompleted");
            if (Math.Abs(add - float.MaxValue) > 0.5f && add > 0) player.RpcIncreaseAbilityUseLimitBy(add);
        }

        // Display only up to the adjusted task amount
        CompletedTasksCount = Math.Min(AllTasksCount, CompletedTasksCount);
        Logger.Info($"{player.GetNameWithRole().RemoveHtmlTags()}: TaskCounts = {CompletedTasksCount}/{AllTasksCount}", "TaskState.Update");

    }
}
public class PlayerVersion(Version ver, string tag_str, string forkId)
{
    public readonly Version version = ver;
    public readonly string tag = tag_str;
    public readonly string forkId = forkId;
    public PlayerVersion(string ver, string tag_str, string forkId) : this(Version.Parse(ver), tag_str, forkId) { }

    public bool IsEqual(PlayerVersion pv)
    {
        return pv.version == version && pv.tag == tag;
    }
}
public static class GameStates
{
    public static bool InGame { get; set; } = false;
    public static bool AlreadyDied { get; set; } = false;
    /**********Check Game Status***********/
    // On official/vanilla regions the BHR version handshake is intentionally disabled,
    // so the host will not appear in Main.PlayerVersions.  The local client is
    // authoritative about being the modded host; remote clients still require the
    // normal version handshake before they are treated as a modded host.
    private static bool RemoteBhrHostDetected { get; set; }

    public static void MarkRemoteBhrHost()
    {
        if (AmongUsClient.Instance != null && !AmongUsClient.Instance.AmHost)
            RemoteBhrHostDetected = true;
    }

    public static void ResetRemoteBhrHost()
    {
        RemoteBhrHostDetected = false;
    }

    public static bool IsModHost => AmongUsClient.Instance != null &&
        (AmongUsClient.Instance.AmHost
         || Main.PlayerVersions.ContainsKey(AmongUsClient.Instance.HostId)
         || RemoteBhrHostDetected);
    public static bool IsNormalGame => GameOptionsManager.Instance.CurrentGameOptions.GameMode is AmongUs.GameOptions.GameModes.Normal or AmongUs.GameOptions.GameModes.NormalFools;
    public static bool IsHideNSeek => GameOptionsManager.Instance.CurrentGameOptions.GameMode is AmongUs.GameOptions.GameModes.HideNSeek or AmongUs.GameOptions.GameModes.SeekFools;
    public static bool SkeldIsActive => (MapNames)GameOptionsManager.Instance.CurrentGameOptions.MapId == MapNames.Skeld;
    public static bool MiraHQIsActive => (MapNames)GameOptionsManager.Instance.CurrentGameOptions.MapId == MapNames.MiraHQ;
    public static bool PolusIsActive => (MapNames)GameOptionsManager.Instance.CurrentGameOptions.MapId == MapNames.Polus;
    public static bool DleksIsActive => (MapNames)GameOptionsManager.Instance.CurrentGameOptions.MapId == MapNames.Dleks;
    public static bool AirshipIsActive => (MapNames)GameOptionsManager.Instance.CurrentGameOptions.MapId == MapNames.Airship;
    public static bool FungleIsActive => (MapNames)GameOptionsManager.Instance.CurrentGameOptions.MapId == MapNames.Fungle;
    public static bool IsLobby => AmongUsClient.Instance.GameState == InnerNet.InnerNetClient.GameStates.Joined;
    public static bool IsCoStartGame => !InGame && !DestroyableSingleton<GameStartManager>.InstanceExists;
    public static bool IsInGame => InGame;
    public static bool IsEnded => AmongUsClient.Instance.IsGameOver || GameStates.IsLobby || GameEndCheckerForNormal.GameIsEnded;
    public static bool IsNotJoined => AmongUsClient.Instance.GameState == InnerNet.InnerNetClient.GameStates.NotJoined;
    public static bool IsOnlineGame => AmongUsClient.Instance.NetworkMode == NetworkModes.OnlineGame;
    /// <summary>
    /// True when the current connection should be treated as an official/vanilla
    /// Among Us connection.  This is deliberately fail-safe: if the region has
    /// not been populated yet, we must NOT start Reactor/custom-server
    /// authentication or send mod-only matchmaking packets.
    ///
    /// Official servers reject modded-host/auth traffic with a Hacking
    /// disconnect.  During the first few seconds after joining, CurrentRegion
    /// can be null, which used to make this check return false and allowed the
    /// custom authentication path to run.
    /// </summary>
    private static bool IsOfficialAmongUsEndpoint(string endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint)) return false;

        // Region endpoints may be stored as full URLs, bare hostnames, or
        // hostnames with a trailing path/port. Compare the actual hostname.
        string host = endpoint.Trim();
        if (Uri.TryCreate(host, UriKind.Absolute, out var uri))
        {
            host = uri.Host;
        }
        else
        {
            int slash = host.IndexOf('/');
            if (slash >= 0) host = host[..slash];

            int colon = host.LastIndexOf(':');
            if (colon > 0) host = host[..colon];
        }

        return host.Equals("among.us", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".among.us", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsVanillaServer
    {
        get
        {
            if (IsLocalGame && !IsNotJoined) return true;

            var region = ServerManager.Instance?.CurrentRegion?.CastFast<StaticHttpRegionInfo>();
            return IsOfficialRegion(region);
        }
    }

    public static bool ResolveLobbyServerIsVanilla(bool selectedIsVanilla, bool? cachedIsVanilla,
        int? cachedGameId, int gameId, bool joined)
        => joined && cachedGameId == gameId && cachedIsVanilla.HasValue
            ? cachedIsVanilla.Value
            : selectedIsVanilla;

    public static bool IsVanillaLobbyServer
    {
        get
        {
            if (IsLocalGame && !IsNotJoined) return true;

            var cachedRegion = Patches.EnterCodeManagerPatch.tempRegion;
            int? cachedGameId = cachedRegion != null ? Patches.EnterCodeManagerPatch.tempGameId : null;
            bool? cachedIsVanilla = cachedRegion != null
                ? IsOfficialRegion(cachedRegion.CastFast<StaticHttpRegionInfo>())
                : null;
            return ResolveLobbyServerIsVanilla(IsVanillaServer, cachedIsVanilla, cachedGameId,
                AmongUsClient.Instance.GameId, !IsNotJoined);
        }
    }

    private static bool IsOfficialRegion(StaticHttpRegionInfo region)
    {
        // Unknown regions must not enable custom-server traffic.
        if (region == null) return true;

        if (IsOfficialAmongUsEndpoint(region.PingServer)) return true;

        return region.Servers.Count > 0 &&
               region.Servers.All(serverInfo =>
                   IsOfficialAmongUsEndpoint(serverInfo?.Ip));
    }
    public static bool IsLocalGame => AmongUsClient.Instance.NetworkMode == NetworkModes.LocalGame;
    public static bool IsFreePlay => AmongUsClient.Instance.NetworkMode == NetworkModes.FreePlay;
    public static bool IsInTask => InGame && !MeetingHud.Instance && !Main.MeetingIsStarted;
    public static bool IsMeeting => InGame && (MeetingHud.Instance || Main.MeetingIsStarted);
    public static bool IsVoting => IsMeeting && MeetingHud.Instance.state is MeetingHud.MeetingStates.Voted or MeetingHud.MeetingStates.NotVoted;
    public static bool IsProceeding => IsMeeting && MeetingHud.Instance.state is MeetingHud.MeetingStates.Proceeding;
    public static bool IsExilling => ExileController.Instance != null && !(AirshipIsActive && Minigame.Instance != null && Minigame.Instance.isActiveAndEnabled);
    public static bool IsCountDown => GameStartManager.InstanceExists && GameStartManager.Instance.startState == GameStartManager.StartingStates.Countdown;
    /**********TOP ZOOM.cs***********/
    public static bool IsShip => ShipStatus.Instance != null;
    public static bool IsCanMove => PlayerControl.LocalPlayer?.CanMove is true;
    public static bool IsDead => PlayerControl.LocalPlayer?.Data?.IsDead is true;
}
public static class MeetingStates
{
    public static DeadBody[] DeadBodies { get; set; } = null;
    public static NetworkedPlayerInfo ReportTarget { get; set; } = null;
    public static bool IsEmergencyMeeting => ReportTarget == null;
    public static bool IsExistDeadBody => DeadBodies.Any();
    public static bool MeetingCalled { get; set; } = false;
    public static bool FirstMeeting { get; set; } = true;
}

