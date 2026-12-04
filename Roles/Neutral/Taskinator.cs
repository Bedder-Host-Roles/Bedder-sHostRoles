using AmongUs.GameOptions;
using BHR.Modules;
using BHR.Roles.Core;
using static BHR.Translator;

namespace BHR.Roles.Neutral;

internal class Taskinator : PariahManager
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Taskinator;
    private const int Id = 13700;
    public static bool HasEnabled => CustomRoleManager.HasEnabled(CustomRoles.Taskinator);
    public override CustomRoles ThisRoleBase => CustomRoles.Crewmate;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.NeutralPariah;
    //==================================================================\\

    private static OptionItem TaskMarkPerRoundOpt {get; set;}

    private readonly HashSet<int> TaskIndex = [];

    private static int MaxTasksMarkedPerRound {get; set;} = new();

    public override void SetupCustomOption()
    {
        Options.SetupRoleOptions(Id, TabGroup.NeutralRoles, CustomRoles.Taskinator);
        TaskMarkPerRoundOpt = IntegerOptionItem.Create(Id + 10, "TasksMarkPerRound", new(1, 14, 1), 3, TabGroup.NeutralRoles, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Taskinator])
            .SetValueFormat(OptionFormat.Votes);
        Options.OverrideTasksData.Create(Id + 11, TabGroup.NeutralRoles, CustomRoles.Taskinator);
    }

    public override void Init()
    {
        TaskIndex.Clear();
        MaxTasksMarkedPerRound = TaskMarkPerRoundOpt.GetInt();
    }
    public override void Add(byte playerId)
    {
        playerId.SetAbilityUseLimit(0);
    }
    public override bool HasTasks(NetworkedPlayerInfo player, CustomRoles role, bool ForRecompute) => !ForRecompute;

    public override void AfterMeetingTasks()
    {
        if (_Player == null) return;
        var playerId = _Player.PlayerId;

        TaskIndex.Clear();
        playerId.SetAbilityUseLimit(0);
    }
    public override void ApplyGameOptions(IGameOptions opt, byte playerId)
    {
        AURoleOptions.EngineerCooldown = 1f;
        AURoleOptions.EngineerInVentMaxTime = 0f;
    }
    public override void OnOthersTaskComplete(PlayerControl pc, PlayerTask task, bool playerIsOverridden, PlayerControl realPlayer)
    {
        if (pc == null || _Player == null) return;
        if (!pc.IsAlive()) return;

        var taskinator = _Player;
        byte playerId = pc.PlayerId;

        if (pc.Is(CustomRoles.Taskinator))
        {
            var abilityUseLimit = playerId.GetAbilityUseLimit();
            if (abilityUseLimit >= MaxTasksMarkedPerRound)
            {
                Logger.Info($"Max task per round ({abilityUseLimit}) reached for {pc.GetNameWithRole()}", "Taskinator");
                return;
            }
            TaskIndex.Add(task.Index);
            pc.RpcIncreaseAbilityUseLimitBy(1);
            pc.Notify(GetString("TaskinatorBombPlanted"));
        }
        else if (TaskIndex.Contains(task.Index) && taskinator.RpcCheckAndMurder(pc, true))
        {
            TaskIndex.Remove(task.Index);

            pc.SetDeathReason(PlayerState.DeathReason.Bombed);
            pc.RpcMurderPlayer(pc);
            pc.SetRealKiller(taskinator);

            Logger.Info($"{pc.GetAllRoleName()} died because of {taskinator.GetNameWithRole()}", "Taskinator");
        }
    }
}

