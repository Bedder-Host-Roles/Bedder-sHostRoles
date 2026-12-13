using AmongUs.GameOptions;
using BHR.Modules;
using BHR.Roles.Crewmate;
using BHR.Roles.Double;
using BHR.Roles.Impostor;
using BHR.Roles.Neutral;

namespace BHR.Roles.Core.AssignManager;

public class RoleAssign
{
    public static Dictionary<byte, CustomRoles> SetRoles {get;set;} = [];
    public static Dictionary<byte, CustomRoles> RoleResult {get;set;} = [];
    public static Dictionary<byte, CustomRoles> PrevRoleResult {get;set;} = [];
    public static Dictionary<byte, int> PrevRolePreventAttempts {get;set;} = [];
    public const int PREVENT_REPEAT_STR = 2;
    public static CustomRoles[] AllRoles => [.. RoleResult.Values];

    [Obfuscation(Exclude = true)]
    public enum RoleAssignType
    {
        Impostor,
        NeutralKilling,
        NonKillingNeutral,
        NeutralApocalypse,
        Coven,
        Crewmate,

        None
    }

    public class RoleAssignInfo(CustomRoles role, int spawnChance, int maxCount, int assignedCount = 0)
    {
        public CustomRoles Role { get => role; set => role = value; }
        public int SpawnChance { get => spawnChance; set => spawnChance = value; }
        public int MaxCount { get => maxCount; set => maxCount = value; }
        public int AssignedCount { get => assignedCount; set => assignedCount = value; }

        public RoleAssignInfo Copy()
        {
            return new(Role, SpawnChance, MaxCount, AssignedCount);
        }
    }

    private sealed class RoleAssignmentState
    {
        public IRandom rd = IRandom.Instance;
        public Dictionary<RoleAssignType, List<RoleAssignInfo>> Roles = [];
        public int PlayerCount;
        public int MaxImpostorCount;
        public int MaxNonNeutralKillingCount;
        public int MaxNeutralKillingCount;
        public int MaxNeutralApocalypseCount;
        public int MaxCovenCount;
        public int ReadyRoleCount;
        public int ReadyImpostorCount;
        public int ReadyNonNeutralKillingCount;
        public int ReadyNeutralKillingCount;
        public int ReadyNeutralApocalypseCount;
        public int ReadyCovenCount;
        public bool SpawnNK;
        public bool SpawnNA;
        public bool SpawnCoven;
        public List<CustomRoles> FinalRolesList = [];
        public Dictionary<CustomRoles, int> PreventPreviousRoleAttempts = [];
        public RoleAssignInfo[] ImpostorRoleCounts = [];
        public RoleAssignInfo[] NonNKRoleCounts = [];
        public RoleAssignInfo[] NKRoleCounts = [];
        public RoleAssignInfo[] NARoleCounts = [];
        public RoleAssignInfo[] CovenRoleCounts = [];
        public RoleAssignInfo[] CrewRoleCounts = [];
    }

    private static void GetNeutralCounts(int NKmaxOpt, int NKminOpt, int NNKmaxOpt, int NNKminOpt, int NAmaxOpt, int NAminOpt, RoleAssignmentState state)
    {
        if (NNKmaxOpt > 0 && NNKmaxOpt >= NNKminOpt)
        {
            state.MaxNonNeutralKillingCount = state.rd.Next(NNKminOpt, NNKmaxOpt + 1);
        }

        if (NKmaxOpt > 0 && NKmaxOpt >= NKminOpt)
        {
            state.MaxNeutralKillingCount = state.rd.Next(NKminOpt, NKmaxOpt + 1);
        }

        if (NAmaxOpt > 0 && NAmaxOpt >= NAminOpt)
        {
            state.MaxNeutralApocalypseCount = state.rd.Next(NAminOpt, NAmaxOpt + 1);
        }
    }
    private static void GetCovenCounts(int CVmaxOpt, int CVminOpt, RoleAssignmentState state)
    {
        if (CVmaxOpt > 0 && CVmaxOpt >= CVminOpt)
        {
            state.MaxCovenCount = state.rd.Next(CVminOpt, CVmaxOpt + 1);
        }
    }
    private static void GetImpCounts(int ImpmaxOpt, int ImpminOpt, RoleAssignmentState state)
    {
        if (!Options.UseVariableImp.GetBool())
        {
            state.MaxImpostorCount = Main.RealOptionsData.GetInt(Int32OptionNames.NumImpostors);
            return;
        }
        if (ImpmaxOpt > 0 && ImpmaxOpt >= ImpminOpt)
        {
            state.MaxImpostorCount = state.rd.Next(ImpminOpt, ImpmaxOpt + 1);
        }
    }

    private static bool AssignAlwaysImpostorRoles(RoleAssignmentState state, List<CustomRoles> alwaysRoles)
    {
        if (state.ReadyImpostorCount < state.MaxImpostorCount)
        {
            while (alwaysRoles.Any())
            {
                var selected = alwaysRoles.RandomElement();
                var info = state.ImpostorRoleCounts.FirstOrDefault(x => x.Role == selected);

                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;

                alwaysRoles.Remove(selected);
                if (info.AssignedCount >= info.MaxCount) continue;

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;
                state.ReadyImpostorCount++;

                if (state.ReadyRoleCount >= state.PlayerCount) return false;
                if (state.ReadyImpostorCount >= state.MaxImpostorCount) break;
            }
        }

        return true;
    }

    private static bool AssignChanceImpostorRoles(RoleAssignmentState state, List<CustomRoles> chanceRoles)
    {
        if (state.ReadyRoleCount < state.PlayerCount && state.ReadyImpostorCount < state.MaxImpostorCount)
        {
            while (chanceRoles.Any())
            {
                var selected = chanceRoles.RandomElement();
                var info = state.ImpostorRoleCounts.FirstOrDefault(x => x.Role == selected);

                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;

                for (int j = 0; j < info.SpawnChance / 5; j++)
                    chanceRoles.Remove(selected);

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;
                state.ReadyImpostorCount++;

                if (info.AssignedCount >= info.MaxCount)
                    while (chanceRoles.Contains(selected))
                        chanceRoles.Remove(selected);

                if (state.ReadyRoleCount >= state.PlayerCount) return false;
                if (state.ReadyImpostorCount >= state.MaxImpostorCount) break;
            }
        }
        return true;
    }

    private static void PopulateAlwaysAndChanceRoles(RoleAssignmentState state, out List<CustomRoles> alwaysRoles, out List<CustomRoles> chanceRoles)
    {
        List<CustomRoles> _alwaysRoles = [];
        List<CustomRoles> _chanceRoles = [];
        for (int i = 0; i < state.Roles[RoleAssignType.Impostor].Count; i++)
        {
            RoleAssignInfo item = state.Roles[RoleAssignType.Impostor][i];

            if (item.SpawnChance == 100)
            {
                for (int j = 0; j < item.MaxCount; j++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;
                    _alwaysRoles.Add(item.Role);
                }
            }
            else
            {
                for (int k = 0; k < item.MaxCount; k++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;

                    for (int j = 0; j < item.SpawnChance / 5; j++)
                    {
                        _chanceRoles.Add(item.Role);
                    }
                }
            }
        }
        alwaysRoles = _alwaysRoles;
        chanceRoles = _chanceRoles;
    }

    private static bool AssignImpostorRoles(RoleAssignmentState state)
    {
        PopulateAlwaysAndChanceRoles(state, out List<CustomRoles> alwaysRoles, out List<CustomRoles> chanceRoles);

        RoleAssignInfo[] roleCounts = alwaysRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role)).ToArray()
            .AddRangeToArray([.. chanceRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role))]);
        state.ImpostorRoleCounts = roleCounts;

        if (!AssignAlwaysImpostorRoles(state, alwaysRoles)) return false;

        if (!AssignChanceImpostorRoles(state, chanceRoles)) return false;

        return true;
    }

    private static bool AssignNeutralNonKillingRoles(RoleAssignmentState state)
    {
        List<CustomRoles> AlwaysNonNKRoles = [];
        List<CustomRoles> ChanceNonNKRoles = [];
        for (int i = 0; i < state.Roles[RoleAssignType.NonKillingNeutral].Count; i++)
        {
            RoleAssignInfo item = state.Roles[RoleAssignType.NonKillingNeutral][i];

            if (item.SpawnChance == 100)
            {
                for (int j = 0; j < item.MaxCount; j++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;

                    AlwaysNonNKRoles.Add(item.Role);
                }
            }
            else
            {
                // Add 'MaxCount' (1) times
                for (int k = 0; k < item.MaxCount; k++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;

                    // Make "Spawn Chance ÷ 5 = x" (Example: 65 ÷ 5 = 13)
                    for (int j = 0; j < item.SpawnChance / 5; j++)
                    {
                        // Add Non-NK roles 'x' times (13)
                        ChanceNonNKRoles.Add(item.Role);
                    }
                }
            }
        }

        RoleAssignInfo[] NonNKRoleCounts = AlwaysNonNKRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role)).ToArray().AddRangeToArray([.. ChanceNonNKRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role))]);
        state.NonNKRoleCounts = NonNKRoleCounts;

        // Assign roles set to 100%
        if (state.ReadyNonNeutralKillingCount < state.MaxNonNeutralKillingCount)
        {
            while (AlwaysNonNKRoles.Any() && state.MaxNonNeutralKillingCount > 0)
            {
                var selected = AlwaysNonNKRoles.RandomElement();
                var info = NonNKRoleCounts.FirstOrDefault(x => x.Role == selected);
                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;
                AlwaysNonNKRoles.Remove(selected);
                if (info.AssignedCount >= info.MaxCount) continue;

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;
                state.ReadyNonNeutralKillingCount++;

                state.NonNKRoleCounts = NonNKRoleCounts;

                if (state.ReadyRoleCount >= state.PlayerCount) return false;
                if (state.ReadyNonNeutralKillingCount >= state.MaxNonNeutralKillingCount) break;
            }
        }

        // Assign other roles when needed
        if (state.ReadyRoleCount < state.PlayerCount && state.ReadyNonNeutralKillingCount < state.MaxNonNeutralKillingCount)
        {
            while (ChanceNonNKRoles.Any() && state.MaxNonNeutralKillingCount > 0)
            {
                var selected = ChanceNonNKRoles.RandomElement();
                var info = NonNKRoleCounts.FirstOrDefault(x => x.Role == selected);
                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;
                // Remove 'x' times
                for (int j = 0; j < info.SpawnChance / 5; j++)
                    ChanceNonNKRoles.Remove(selected);

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;
                state.ReadyNonNeutralKillingCount++;

                state.NonNKRoleCounts = NonNKRoleCounts;

                if (info.AssignedCount >= info.MaxCount)
                    while (ChanceNonNKRoles.Contains(selected))
                        ChanceNonNKRoles.Remove(selected);

                if (state.ReadyRoleCount >= state.PlayerCount) return false;
                if (state.ReadyNonNeutralKillingCount >= state.MaxNonNeutralKillingCount) break;
            }
        }

        return true;
    }

    private static bool AssignNeutralKillingRoles(RoleAssignmentState state)
    {
        List<CustomRoles> AlwaysNKRoles = [];
        List<CustomRoles> ChanceNKRoles = [];
        for (int i = 0; i < state.Roles[RoleAssignType.NeutralKilling].Count; i++)
        {
            RoleAssignInfo item = state.Roles[RoleAssignType.NeutralKilling][i];

            if (item.SpawnChance == 100)
            {
                for (int j = 0; j < item.MaxCount; j++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;

                    AlwaysNKRoles.Add(item.Role);
                }
            }
            else
            {
                // Add 'MaxCount' (1) times
                for (int k = 0; k < item.MaxCount; k++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;

                    // Make "Spawn Chance ÷ 5 = x" (Example: 65 ÷ 5 = 13)
                    for (int j = 0; j < item.SpawnChance / 5; j++)
                    {
                        // Add NK roles 'x' times (13)
                        ChanceNKRoles.Add(item.Role);
                    }
                }
            }
        }

        RoleAssignInfo[] NKRoleCounts = AlwaysNKRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role)).ToArray().AddRangeToArray([.. ChanceNKRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role))]);
        state.NKRoleCounts = NKRoleCounts;

        // Assign roles set to 100%
        if (state.ReadyNeutralKillingCount < state.MaxNeutralKillingCount)
        {
            while (AlwaysNKRoles.Any() && state.MaxNeutralKillingCount > 0)
            {
                var selected = AlwaysNKRoles.RandomElement();
                var info = NKRoleCounts.FirstOrDefault(x => x.Role == selected);
                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;
                AlwaysNKRoles.Remove(selected);
                if (info.AssignedCount >= info.MaxCount) continue;

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;
                state.ReadyNeutralKillingCount++;

                state.NKRoleCounts = NKRoleCounts;

                if (state.ReadyRoleCount >= state.PlayerCount) return false;
                if (state.ReadyNeutralKillingCount >= state.MaxNeutralKillingCount) break;
            }
        }

        // Assign other roles when needed
        if (state.ReadyRoleCount < state.PlayerCount && state.ReadyNeutralKillingCount < state.MaxNeutralKillingCount)
        {
            while (ChanceNKRoles.Any() && state.MaxNeutralKillingCount > 0)
            {
                var selected = ChanceNKRoles.RandomElement();
                var info = NKRoleCounts.FirstOrDefault(x => x.Role == selected);
                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;
                // Remove 'x' times
                for (int j = 0; j < info.SpawnChance / 5; j++)
                    ChanceNKRoles.Remove(selected);

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;
                state.ReadyNeutralKillingCount++;

                state.NKRoleCounts = NKRoleCounts;

                if (info.AssignedCount >= info.MaxCount) while (ChanceNKRoles.Contains(selected)) ChanceNKRoles.Remove(selected);

                if (state.ReadyRoleCount >= state.PlayerCount) return false;
                if (state.ReadyNeutralKillingCount >= state.MaxNeutralKillingCount) break;
            }
        }

        return true;
    }

    private static bool AssignNeutralApocalypseRoles(RoleAssignmentState state)
    {
        List<CustomRoles> AlwaysNARoles = [];
        List<CustomRoles> ChanceNARoles = [];
        for (int i = 0; i < state.Roles[RoleAssignType.NeutralApocalypse].Count; i++)
        {
            RoleAssignInfo item = state.Roles[RoleAssignType.NeutralApocalypse][i];

            if (item.SpawnChance == 100)
            {
                for (int j = 0; j < item.MaxCount; j++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;

                    AlwaysNARoles.Add(item.Role);
                }
            }
            else
            {
                // Add 'MaxCount' (1) times
                for (int k = 0; k < item.MaxCount; k++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;

                    // Make "Spawn Chance ÷ 5 = x" (Example: 65 ÷ 5 = 13)
                    for (int j = 0; j < item.SpawnChance / 5; j++)
                    {
                        // Add NA roles 'x' times (13)
                        ChanceNARoles.Add(item.Role);
                    }
                }
            }
        }

        RoleAssignInfo[] NARoleCounts = AlwaysNARoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role)).ToArray().AddRangeToArray(ChanceNARoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role)).ToArray());
        state.NARoleCounts = NARoleCounts;

        // Assign roles set to 100%
        if (state.ReadyNeutralApocalypseCount < state.MaxNeutralApocalypseCount)
        {
            while (AlwaysNARoles.Any() && state.ReadyNeutralApocalypseCount < state.MaxNeutralApocalypseCount)
            {
                var selected = AlwaysNARoles.RandomElement();
                var info = NARoleCounts.FirstOrDefault(x => x.Role == selected);
                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;
                AlwaysNARoles.Remove(selected);
                if (info.AssignedCount >= info.MaxCount) continue;

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;
                state.ReadyNeutralApocalypseCount++;

                state.NARoleCounts = NARoleCounts;

                if (state.ReadyRoleCount >= state.PlayerCount) return false;
                if (state.ReadyNeutralApocalypseCount >= state.MaxNeutralApocalypseCount) break;
            }
        }

        // Assign other roles when needed
        if (state.ReadyRoleCount < state.PlayerCount && state.ReadyNeutralApocalypseCount < state.MaxNeutralApocalypseCount)
        {
            while (ChanceNARoles.Any() && state.ReadyNeutralApocalypseCount < state.MaxNeutralApocalypseCount)
            {
                var selected = ChanceNARoles.RandomElement();
                var info = NARoleCounts.FirstOrDefault(x => x.Role == selected);

                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;
                // Remove 'x' times
                for (int j = 0; j < info.SpawnChance / 5; j++)
                    ChanceNARoles.Remove(selected);

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;
                state.ReadyNeutralApocalypseCount++;

                state.NARoleCounts = NARoleCounts;

                if (info.AssignedCount >= info.MaxCount) while (ChanceNARoles.Contains(selected)) ChanceNARoles.Remove(selected);

                if (state.ReadyRoleCount >= state.PlayerCount) return false;
                if (state.ReadyNeutralApocalypseCount >= state.MaxNeutralApocalypseCount) break;
            }
        }

        return true;
    }

    private static bool AssignNeutralRoles(RoleAssignmentState state)
    {
        if (!AssignNeutralNonKillingRoles(state)) return false;

        if (state.SpawnNK && !AssignNeutralKillingRoles(state)) return false;

        if (state.SpawnNA && !AssignNeutralApocalypseRoles(state)) return false;

        return true;
    }

    private static bool AssignCovenRoles(RoleAssignmentState state)
    {
        List<CustomRoles> AlwaysCVRoles = [];
        List<CustomRoles> ChanceCVRoles = [];
        for (int i = 0; i < state.Roles[RoleAssignType.Coven].Count; i++)
        {
            RoleAssignInfo item = state.Roles[RoleAssignType.Coven][i];

            if (item.SpawnChance == 100)
            {
                for (int j = 0; j < item.MaxCount; j++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;

                    AlwaysCVRoles.Add(item.Role);
                }
            }
            else
            {
                // Add 'MaxCount' (1) times
                for (int k = 0; k < item.MaxCount; k++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;

                    // Make "Spawn Chance ÷ 5 = x" (Example: 65 ÷ 5 = 13)
                    for (int j = 0; j < item.SpawnChance / 5; j++)
                    {
                        // Add coven roles 'x' times (13)
                        ChanceCVRoles.Add(item.Role);
                    }
                }
            }
        }

        RoleAssignInfo[] CVRoleCounts = AlwaysCVRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role)).ToArray().AddRangeToArray([.. ChanceCVRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role))]);
        state.CovenRoleCounts = CVRoleCounts;

        // Assign roles set to 100%
        if (state.ReadyCovenCount < state.MaxCovenCount)
        {
            while (AlwaysCVRoles.Any() && state.MaxCovenCount > 0)
            {
                var selected = AlwaysCVRoles.RandomElement();
                var info = CVRoleCounts.FirstOrDefault(x => x.Role == selected);
                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;
                AlwaysCVRoles.Remove(selected);
                if (info.AssignedCount >= info.MaxCount) continue;

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;
                state.ReadyCovenCount++;

                state.CovenRoleCounts = CVRoleCounts;

                if (state.ReadyRoleCount >= state.PlayerCount) return false;
                if (state.ReadyCovenCount >= state.MaxCovenCount) break;
            }
        }

        // Assign other roles when needed
        if (state.ReadyRoleCount < state.PlayerCount && state.ReadyCovenCount < state.MaxCovenCount)
        {
            while (ChanceCVRoles.Any() && state.MaxCovenCount > 0)
            {
                var selected = ChanceCVRoles.RandomElement();
                var info = CVRoleCounts.FirstOrDefault(x => x.Role == selected);
                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;
                // Remove 'x' times
                for (int j = 0; j < info.SpawnChance / 5; j++)
                    ChanceCVRoles.Remove(selected);

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;
                state.ReadyCovenCount++;

                state.CovenRoleCounts = CVRoleCounts;

                if (info.AssignedCount >= info.MaxCount)
                    while (ChanceCVRoles.Contains(selected))
                        ChanceCVRoles.Remove(selected);

                if (state.ReadyRoleCount >= state.PlayerCount) return false;
                if (state.ReadyCovenCount >= state.MaxCovenCount) break;
            }
        }

        return true;
    }

    private static void AssignCrewmateRoles(RoleAssignmentState state)
    {
        List<CustomRoles> AlwaysCrewRoles = [];
        List<CustomRoles> ChanceCrewRoles = [];
        for (int i = 0; i < state.Roles[RoleAssignType.Crewmate].Count; i++)
        {
            RoleAssignInfo item = state.Roles[RoleAssignType.Crewmate][i];

            if (item.SpawnChance == 100)
            {
                for (int j = 0; j < item.MaxCount; j++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;

                    AlwaysCrewRoles.Add(item.Role);
                }
            }
            else
            {
                // Add 'MaxCount' (1) times
                for (int k = 0; k < item.MaxCount; k++)
                {
                    if (RemoveSetAssignedRole(item.Role)) continue;

                    // Make "Spawn Chance ÷ 5 = x" (Example: 65 ÷ 5 = 13)
                    for (int j = 0; j < item.SpawnChance / 5; j++)
                    {
                        // Add Crew roles 'x' times (13)
                        ChanceCrewRoles.Add(item.Role);
                    }
                }
            }
        }

        RoleAssignInfo[] CrewRoleCounts = AlwaysCrewRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role)).ToArray().AddRangeToArray([.. ChanceCrewRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role))]);
        state.CrewRoleCounts = CrewRoleCounts;

        // Assign roles set to 100%
        if (state.ReadyRoleCount < state.PlayerCount)
        {
            while (AlwaysCrewRoles.Any())
            {
                var selected = AlwaysCrewRoles.RandomElement();
                var info = CrewRoleCounts.FirstOrDefault(x => x.Role == selected);
                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;
                AlwaysCrewRoles.Remove(selected);
                if (info.AssignedCount >= info.MaxCount) continue;

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;

                state.CrewRoleCounts = CrewRoleCounts;

                if (state.ReadyRoleCount >= state.PlayerCount) return;
            }
        }

        // Assign other roles when needed
        if (state.ReadyRoleCount < state.PlayerCount)
        {
            while (ChanceCrewRoles.Any())
            {
                var selected = ChanceCrewRoles.RandomElement();
                var info = CrewRoleCounts.FirstOrDefault(x => x.Role == selected);
                if (TryPreventPreviousRole(state.PreventPreviousRoleAttempts, selected)) continue;
                // Remove 'x' times
                for (int j = 0; j < info.SpawnChance / 5; j++)
                    ChanceCrewRoles.Remove(selected);

                state.FinalRolesList.Add(selected);
                info.AssignedCount++;
                state.ReadyRoleCount++;

                state.CrewRoleCounts = CrewRoleCounts;

                if (info.AssignedCount >= info.MaxCount) while (ChanceCrewRoles.Contains(selected)) ChanceCrewRoles.Remove(selected);

                if (state.ReadyRoleCount >= state.PlayerCount) return;
            }
        }
    }

    private static bool RemoveSetAssignedRole(CustomRoles role)
    {
        if (!SetRoles.ContainsValue(role)) return false;

        var playerId = SetRoles.FirstOrDefault(x => x.Value == role).Key;
        SetRoles.Remove(playerId);
        return true;
    }

    private static bool TryPreventPreviousRole(Dictionary<CustomRoles, int> attempts, CustomRoles role)
    {
        if (!attempts.ContainsKey(role)) return false;

        if (++attempts[role] >= PREVENT_REPEAT_STR)
            attempts.Remove(role);
        return true;
    }

    private static RoleAssignInfo FindRoleAssignInfo(Dictionary<RoleAssignType, List<RoleAssignInfo>> roles, CustomRoles role)
    {
        return roles.Values.FirstOrDefault(x => x.Any(y => y.Role == role))?.FirstOrDefault(x => x.Role == role);
    }

    private static bool AssignSpecialGameModeRoles()
    {
        CustomRoles assignedRole = Options.CurrentGameMode switch
        {
            CustomGameMode.FFA => CustomRoles.Killer,
            CustomGameMode.SpeedRun => CustomRoles.Runner,
            _ => CustomRoles.NotAssigned
        };

        if (assignedRole == CustomRoles.NotAssigned) return false;

        foreach (PlayerControl pc in Main.EnumeratePlayerControls())
        {
            if (Main.EnableGM.Value && pc.IsHost())
            {
                RoleResult[pc.PlayerId] = CustomRoles.GM;
            }
            else if (TagManager.AssignGameMaster(pc.FriendCode))
            {
                RoleResult[pc.PlayerId] = CustomRoles.GM;
                Logger.Info($"Assign Game Master due to tag for [{pc.PlayerId}]{pc.GetRealName()}", "TagManager");
            }
            else
            {
                RoleResult[pc.PlayerId] = assignedRole;
            }
        }

        return true;
    }

    private static Dictionary<RoleAssignType, List<RoleAssignInfo>> BuildRoleOptions()
    {
        Dictionary<RoleAssignType, List<RoleAssignInfo>> roles = [];
        roles[RoleAssignType.Impostor] = [];
        roles[RoleAssignType.NeutralKilling] = [];
        roles[RoleAssignType.NonKillingNeutral] = [];
        roles[RoleAssignType.NeutralApocalypse] = [];
        roles[RoleAssignType.Coven] = [];
        roles[RoleAssignType.Crewmate] = [];

        foreach (var role in Main.CustomRoleValues)
        {
            int chance = role.GetMode();
            if (ShouldSkipRole(role, chance)) continue;
            AddRoleOption(roles, role, chance);
        }

        return roles;
    }

    private static bool ShouldSkipRole(CustomRoles role, int chance)
    {
        if (role.IsVanilla() || chance == 0 || role.IsAdditionRole() || role.IsGhostRole()) return true;
        if (role.UsesCNOs() && GameStates.IsVanillaServer) return true;

        return role switch
        {
            CustomRoles.Stalker when GameStates.FungleIsActive => true,
            CustomRoles.Doctor when Options.EveryoneCanSeeDeathReason.GetBool() => true,
            CustomRoles.VengefulRomantic or
            CustomRoles.RuthlessRomantic or
            CustomRoles.GM or
            CustomRoles.NotAssigned or
            CustomRoles.NiceMini or
            CustomRoles.EvilMini or
            CustomRoles.Runner => true,
            CustomRoles.PhantomBHR when NarcManager.IsNarcAssigned() => true,
            _ => false
        };
    }

    private static void AddRoleOption(Dictionary<RoleAssignType, List<RoleAssignInfo>> roles, CustomRoles role, int chance)
    {
        int count = role.GetCount();
        RoleAssignInfo info = new(role, chance, count);

        if (role is CustomRoles.Mini)
        {
            CustomRoles miniRole = Mini.CheckSpawnEvilMini() ? CustomRoles.EvilMini : CustomRoles.NiceMini;
            RoleAssignType team = miniRole == CustomRoles.EvilMini ? RoleAssignType.Impostor : RoleAssignType.Crewmate;
            roles[team].Add(new(miniRole, chance, count));
            return;
        }

        if (role.IsImpostor())
        {
            if (role == NarcManager.RoleForNarcToSpawnAs)
                roles[RoleAssignType.Crewmate].Add(new(role, 100, 1));
            else
                roles[RoleAssignType.Impostor].Add(info);
            return;
        }

        roles[GetRoleAssignType(role)].Add(info);
    }

    private static RoleAssignType GetRoleAssignType(CustomRoles role)
    {
        if (role.IsNK()) return RoleAssignType.NeutralKilling;
        if (role.IsNA()) return RoleAssignType.NeutralApocalypse;
        if (role.IsNonNK()) return RoleAssignType.NonKillingNeutral;
        if (role.IsCoven()) return RoleAssignType.Coven;
        return RoleAssignType.Crewmate;
    }

    public static void StartSelect()
    {
        if (AssignSpecialGameModeRoles()) return;

        var rd = IRandom.Instance;

        var roleAssignmentState = new RoleAssignmentState
        {
            PlayerCount = Main.AllAlivePlayerControls.Count,
            FinalRolesList = [],
            PreventPreviousRoleAttempts = []
        };

        GetNeutralCounts(Options.NeutralKillingRolesMaxPlayer.GetInt(), Options.NeutralKillingRolesMinPlayer.GetInt(), Options.NonNeutralKillingRolesMaxPlayer.GetInt(), Options.NonNeutralKillingRolesMinPlayer.GetInt(), Options.NeutralApocalypseRolesMaxPlayer.GetInt(), Options.NeutralApocalypseRolesMinPlayer.GetInt(), roleAssignmentState);
        GetCovenCounts(Options.CovenRolesMaxPlayer.GetInt(), Options.CovenRolesMinPlayer.GetInt(), roleAssignmentState);
        GetImpCounts(Options.ImpRolesMaxPlayer.GetInt(), Options.ImpRolesMinPlayer.GetInt(), roleAssignmentState);

        Dictionary<CustomRoles, int> PreventPrevRolesAttempts = [];

        foreach (var role in PrevRoleResult.Values)
        {
            PreventPrevRolesAttempts.TryAdd(role, 0);
        }

        Dictionary<RoleAssignType, List<RoleAssignInfo>> Roles = BuildRoleOptions();
        // The assignment helpers read from RoleAssignmentState.Roles. Keep the
        // freshly built option table on the state instead of only in this local.
        roleAssignmentState.Roles = Roles;

        foreach (var id in SetRoles.Keys.Where(id => Utils.GetPlayerById(id) == null).ToArray()) SetRoles.Remove(id);

        Logger.Info($"Number of NKs: {roleAssignmentState.MaxNeutralKillingCount}, Number of NonNKs: {roleAssignmentState.MaxNonNeutralKillingCount}", "NeutralNum");
        Logger.Msg("=====================================================", "AllActiveRoles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.Impostor].Select(x => $"{x.Role}: {x.SpawnChance}% - {x.MaxCount}")), "ImpRoles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.NeutralKilling].Select(x => $"{x.Role}: {x.SpawnChance}% - {x.MaxCount}")), "NKRoles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.NeutralApocalypse].Select(x => $"{x.Role}: {x.SpawnChance}% - {x.MaxCount}")), "NARoles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.NonKillingNeutral].Select(x => $"{x.Role}: {x.SpawnChance}% - {x.MaxCount}")), "NonNKRoles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.Coven].Select(x => $"{x.Role}: {x.SpawnChance}% - {x.MaxCount}")), "CovenRoles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.Crewmate].Select(x => $"{x.Role}: {x.SpawnChance}% - {x.MaxCount}")), "CrewRoles");
        Logger.Msg("=====================================================", "AllActiveRoles");

        IEnumerable<RoleAssignInfo> TempAlwaysImpRoles = Roles[RoleAssignType.Impostor].Where(x => x.SpawnChance == 100);
        IEnumerable<RoleAssignInfo> TempAlwaysNKRoles = Roles[RoleAssignType.NeutralKilling].Where(x => x.SpawnChance == 100);
        IEnumerable<RoleAssignInfo> TempAlwaysNARoles = Roles[RoleAssignType.NeutralApocalypse].Where(x => x.SpawnChance == 100);
        IEnumerable<RoleAssignInfo> TempAlwaysNNKRoles = Roles[RoleAssignType.NonKillingNeutral].Where(x => x.SpawnChance == 100);
        IEnumerable<RoleAssignInfo> TempAlwaysCovenRoles = Roles[RoleAssignType.Coven].Where(x => x.SpawnChance == 100);
        IEnumerable<RoleAssignInfo> TempAlwaysCrewRoles = Roles[RoleAssignType.Crewmate].Where(x => x.SpawnChance == 100);

        // DistinctBy - Removes duplicate roles if there are any
        // Shuffle - Shuffles all roles in the list into a randomized order
        // Take - Takes the first x roles of the list ... x is the maximum number of roles we could need of that team

        Roles[RoleAssignType.Impostor] = [.. Roles[RoleAssignType.Impostor].Shuffle(rd).Shuffle(rd).Take(roleAssignmentState.MaxImpostorCount)];
        Roles[RoleAssignType.NeutralKilling] = [.. Roles[RoleAssignType.NeutralKilling].Shuffle(rd).Shuffle(rd).Take(roleAssignmentState.MaxNeutralKillingCount)];
        Roles[RoleAssignType.NeutralApocalypse] = [.. Roles[RoleAssignType.NeutralApocalypse].Shuffle(rd).Shuffle(rd).Take(roleAssignmentState.MaxNeutralApocalypseCount)];
        Roles[RoleAssignType.NonKillingNeutral] = [.. Roles[RoleAssignType.NonKillingNeutral].Shuffle(rd).Shuffle(rd).Take(roleAssignmentState.MaxNonNeutralKillingCount)];
        Roles[RoleAssignType.Coven] = [.. Roles[RoleAssignType.Coven].Shuffle(rd).Shuffle(rd).Take(roleAssignmentState.MaxCovenCount)];
        Roles[RoleAssignType.Crewmate] = [.. Roles[RoleAssignType.Crewmate].Shuffle(rd).Shuffle(rd).Take(roleAssignmentState.PlayerCount)];

        Roles[RoleAssignType.Impostor].AddRange(TempAlwaysImpRoles);
        Roles[RoleAssignType.NeutralKilling].AddRange(TempAlwaysNKRoles);
        Roles[RoleAssignType.NeutralApocalypse].AddRange(TempAlwaysNARoles);
        Roles[RoleAssignType.NonKillingNeutral].AddRange(TempAlwaysNNKRoles);
        Roles[RoleAssignType.Coven].AddRange(TempAlwaysCovenRoles);
        Roles[RoleAssignType.Crewmate].AddRange(TempAlwaysCrewRoles);

        Roles[RoleAssignType.Impostor] = Roles[RoleAssignType.Impostor].DistinctBy(x => x.Role).ToList();
        Roles[RoleAssignType.NeutralKilling] = Roles[RoleAssignType.NeutralKilling].DistinctBy(x => x.Role).ToList();
        Roles[RoleAssignType.NeutralApocalypse] = Roles[RoleAssignType.NeutralApocalypse].DistinctBy(x => x.Role).ToList();
        Roles[RoleAssignType.NonKillingNeutral] = Roles[RoleAssignType.NonKillingNeutral].DistinctBy(x => x.Role).ToList();
        Roles[RoleAssignType.Coven] = Roles[RoleAssignType.Coven].DistinctBy(x => x.Role).ToList();
        Roles[RoleAssignType.Crewmate] = Roles[RoleAssignType.Crewmate].DistinctBy(x => x.Role).ToList();

        Logger.Msg("======================================================", "SelectedRoles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.Impostor].Select(x => x.Role.ToString())), "Selected-Impostor-Roles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.NeutralKilling].Select(x => x.Role.ToString())), "Selected-NK-Roles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.NeutralApocalypse].Select(x => x.Role.ToString())), "Selected-NA-Roles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.NonKillingNeutral].Select(x => x.Role.ToString())), "Selected-NonNK-Roles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.Coven].Select(x => x.Role.ToString())), "Selected-Coven-Roles");
        Logger.Info(string.Join(", ", Roles[RoleAssignType.Crewmate].Select(x => x.Role.ToString())), "Selected-Crew-Roles");
        Logger.Msg("======================================================", "SelectedRoles");

        var AllPlayers = Main.AllPlayerControls.ToList();

        // Players on the EAC banned list will be assigned as GM when opening rooms
        if (BanManager.CheckEACList(PlayerControl.LocalPlayer.FriendCode, PlayerControl.LocalPlayer.GetClient().GetHashedPuid()))
        {
            Logger.Warn("Host presets in BanManager.CheckEACList", "EAC");
            Main.EnableGM.Value = true;
            RoleResult[PlayerControl.LocalPlayer.PlayerId] = CustomRoles.GM;
            AllPlayers.Remove(PlayerControl.LocalPlayer);
        }

        foreach (var player in Main.EnumeratePlayerControls())
        {
            if (player == null) continue;

            if (TagManager.AssignGameMaster(player.FriendCode))
            {
                Logger.Info($"Assign Game Master due to tag for [{player.PlayerId}]{player.GetRealName()}", "TagManager");
                RoleResult[player.PlayerId] = CustomRoles.GM;
                SetRoles.Remove(player.PlayerId);
                AllPlayers.Remove(player);
            }
            else if (Main.EnableGM.Value && player.IsHost())
            {
                RoleResult[PlayerControl.LocalPlayer.PlayerId] = CustomRoles.GM;
                SetRoles.Remove(PlayerControl.LocalPlayer.PlayerId);
                AllPlayers.Remove(PlayerControl.LocalPlayer);
            }
        }

        // Pre-Assigned Roles By Host Are Selected First
        foreach (var item in SetRoles)
        {
            PlayerControl pc = Utils.GetPlayerById(item.Key);
            if (pc == null) continue;

            RoleResult[item.Key] = item.Value;
            AllPlayers.Remove(pc);

            if (item.Value.IsImpostor())
            {
                Roles[RoleAssignType.Impostor].Where(x => x.Role == item.Value).Do(x => x.AssignedCount++);
                roleAssignmentState.ReadyImpostorCount++;
            }
            else if (item.Value.IsNK())
            {
                Roles[RoleAssignType.NeutralKilling].Where(x => x.Role == item.Value).Do(x => x.AssignedCount++);
                roleAssignmentState.ReadyNeutralKillingCount++;
            }
            else if (item.Value.IsNA())
            {
                Roles[RoleAssignType.NeutralApocalypse].Where(x => x.Role == item.Value).Do(x => x.AssignedCount++);
                roleAssignmentState.ReadyNeutralApocalypseCount++;
            }
            else if (item.Value.IsCoven())
            {
                Roles[RoleAssignType.Coven].Where(x => x.Role == item.Value).Do(x => x.AssignedCount++);
                roleAssignmentState.ReadyCovenCount++;
            }
            else if (item.Value.IsNonNK())
            {
                Roles[RoleAssignType.NonKillingNeutral].Where(x => x.Role == item.Value).Do(x => x.AssignedCount++);
                roleAssignmentState.ReadyNonNeutralKillingCount++;
            }

            Logger.Warn($"Pre-Set Role Assigned: {pc.GetRealName()} => {item.Value}", nameof(RoleAssign));
        }

        List<RoleAssignType> KillingFactions = [];

        if (Roles[RoleAssignType.NeutralKilling].Count > 0)
        {
            KillingFactions.Add(RoleAssignType.NeutralKilling);
        }
        if (Roles[RoleAssignType.NeutralApocalypse].Count > 0)
        {
            KillingFactions.Add(RoleAssignType.NeutralApocalypse);
        }
        if (Roles[RoleAssignType.Coven].Count > 0)
        {
            KillingFactions.Add(RoleAssignType.Coven);
        }

        var randomType = Options.SpawnOneRandomKillingFraction.GetBool()
            ? KillingFactions.RandomElement() : RoleAssignType.None;

        switch (randomType)
        {
            case RoleAssignType.NeutralKilling:
                roleAssignmentState.SpawnNK = true;
                break;
            case RoleAssignType.NeutralApocalypse:
                roleAssignmentState.SpawnNA = true;
                break;
            case RoleAssignType.Coven:
                roleAssignmentState.SpawnCoven = true;
                break;
            default:
                roleAssignmentState.SpawnNK = true;
                roleAssignmentState.SpawnNA = true;
                roleAssignmentState.SpawnCoven = true;
                break;
        }

        Logger.Info($"Spawn NK: {roleAssignmentState.SpawnNK}, Spawn NA: {roleAssignmentState.SpawnNA}, Spawn Coven: {roleAssignmentState.SpawnCoven}", "SpawnKillingFractions");

        roleAssignmentState.PlayerCount = AllPlayers.Count;

        if (AssignImpostorRoles(roleAssignmentState) &&
            AssignNeutralRoles(roleAssignmentState) &&
            roleAssignmentState.SpawnCoven && !AssignCovenRoles(roleAssignmentState))
            AssignCrewmateRoles(roleAssignmentState);

        if (roleAssignmentState.ImpostorRoleCounts.Any()) Logger.Info(string.Join(", ", roleAssignmentState.ImpostorRoleCounts.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "ImpRoleResult");
        if (roleAssignmentState.NonNKRoleCounts.Any()) Logger.Info(string.Join(", ", roleAssignmentState.NonNKRoleCounts.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "NNKRoleResult");
        if (roleAssignmentState.NKRoleCounts.Any()) Logger.Info(string.Join(", ", roleAssignmentState.NKRoleCounts.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "NKRoleResult");
        if (roleAssignmentState.NARoleCounts.Any()) Logger.Info(string.Join(", ", roleAssignmentState.NARoleCounts.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "NARoleResult");
        if (roleAssignmentState.CovenRoleCounts.Any()) Logger.Info(string.Join(", ", roleAssignmentState.CovenRoleCounts.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "CovRoleResult");
        if (roleAssignmentState.CrewRoleCounts.Any()) Logger.Info(string.Join(", ", roleAssignmentState.CrewRoleCounts.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "CrewRoleResult");

        if (!Options.DisableHiddenRoles.GetBool())
        {
            while (Sunnyboy.CheckSpawn() && roleAssignmentState.FinalRolesList.Remove(CustomRoles.Jester)) roleAssignmentState.FinalRolesList.Add(CustomRoles.Sunnyboy);
            while (Bard.CheckSpawn() && roleAssignmentState.FinalRolesList.Remove(CustomRoles.Arrogance)) roleAssignmentState.FinalRolesList.Add(CustomRoles.Bard);
            while (Requiter.CheckSpawn() && roleAssignmentState.FinalRolesList.Remove(CustomRoles.Knight)) roleAssignmentState.FinalRolesList.Add(CustomRoles.Requiter);
        }

        if (Romantic.HasEnabled && roleAssignmentState.FinalRolesList.Contains(CustomRoles.Romantic) && roleAssignmentState.FinalRolesList.Contains(CustomRoles.Lovers))
        {
            roleAssignmentState.FinalRolesList.Remove(CustomRoles.Lovers);
        }

        // if roles are very few, add vanilla сrewmate roles
        if (AllPlayers.Count > roleAssignmentState.FinalRolesList.Count)
        {
            while (roleAssignmentState.FinalRolesList.Count < AllPlayers.Count)
            {
                roleAssignmentState.FinalRolesList.Add(CustomRoles.CrewmateBHR);
            }
        }

        Logger.Info(string.Join(", ", roleAssignmentState.FinalRolesList.Select(x => x.ToString())), "RoleResults");

        while (AllPlayers.Any() && roleAssignmentState.FinalRolesList.Any())
        {
            // Shuffle all players list
            if (AllPlayers.Count > 2)
                AllPlayers = [.. AllPlayers.Shuffle(rd).Shuffle(rd)];

            // Shuffle final roles list
            if (roleAssignmentState.FinalRolesList.Count > 2)
                roleAssignmentState.FinalRolesList = [.. roleAssignmentState.FinalRolesList.Shuffle(rd).Shuffle(rd)];

            // Select random role and player from list
            var randomPlayer = AllPlayers.RandomElement();
            var assignedRole = roleAssignmentState.FinalRolesList.RandomElement();

            var id = randomPlayer.PlayerId;

            if (PrevRoleResult.ContainsKey(id))
            {
                PrevRolePreventAttempts.TryAdd(id, 0);

                if (++PrevRolePreventAttempts[id] >= PREVENT_REPEAT_STR)
                {
                    PrevRoleResult.Remove(id);
                }
                continue;
            }

            // Assign random role for random player
            RoleResult[id] = assignedRole;
            Logger.Info($"Player: {randomPlayer.GetRealName()} => {assignedRole}", nameof(RoleAssign));

            // Remove random role and player from list
            AllPlayers.Remove(randomPlayer);
            roleAssignmentState.FinalRolesList.Remove(assignedRole);
        }

        if (AllPlayers.Any())
            Logger.Warn("Role assignment warirng: There are players who have not been assigned a role", nameof(RoleAssign));
        if (roleAssignmentState.FinalRolesList.Any())
            Logger.Warn("Team assignment warning: There is an unassigned team", nameof(RoleAssign));
        return;
    }

    public static int AddScientistNum {get;set;}
    public static int AddEngineerNum {get;set;}
    public static int AddShapeshifterNum {get;set;}
    public static int AddNoisemakerNum {get;set;}
    public static int AddPhantomNum {get;set;}
    public static int AddTrackerNum {get;set;}
    public static int AddDetectiveNum {get;set;}
    public static int AddViperNum {get;set;}
    public static int AddJudgeNum {get;set;}

    public static void CalculateVanillaRoleCount()
    {
        // Calculate the number of base roles
        AddEngineerNum = 0;
        AddScientistNum = 0;
        AddShapeshifterNum = 0;
        AddNoisemakerNum = 0;
        AddPhantomNum = 0;
        AddTrackerNum = 0;
        AddDetectiveNum = 0;
        AddViperNum = 0;
        AddJudgeNum = 0;

        foreach (var role in AllRoles)
        {
            switch (role.GetVNRole())
            {
                case CustomRoles.Scientist:
                    AddScientistNum++;
                    break;
                case CustomRoles.Engineer:
                    AddEngineerNum++;
                    break;
                case CustomRoles.Shapeshifter:
                    AddShapeshifterNum++;
                    break;
                case CustomRoles.Noisemaker:
                    AddNoisemakerNum++;
                    break;
                case CustomRoles.Phantom:
                    AddPhantomNum++;
                    break;
                case CustomRoles.Tracker:
                    AddTrackerNum++;
                    break;
                case CustomRoles.Viper:
                    AddViperNum++;
                    break;
                case CustomRoles.Detective:
                    AddDetectiveNum++;
                    break;
                case CustomRoles.Judge:
                    AddJudgeNum++;
                    break;
            }
        }
    }
}
