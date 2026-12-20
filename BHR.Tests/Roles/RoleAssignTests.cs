using BHR.Roles.Core.AssignManager;

namespace BHR.Tests.Roles;

public class RoleAssignTests
{
    private sealed class ZeroRandom : IRandom
    {
        public int Next(int maxValue) => 0;
        public int Next(int minValue, int maxValue) => minValue;
    }

    [Theory]
    [InlineData(CustomGameMode.FFA, CustomRoles.Killer, true)]
    [InlineData(CustomGameMode.SpeedRun, CustomRoles.Runner, true)]
    [InlineData(CustomGameMode.Standard, CustomRoles.NotAssigned, false)]
    public void TryGetSpecialGameModeRole_MapsSupportedModes(
        CustomGameMode gameMode,
        CustomRoles expectedRole,
        bool expectedResult)
    {
        bool result = RoleAssign.TryGetSpecialGameModeRole(gameMode, out var role);

        Assert.Equal(expectedResult, result);
        Assert.Equal(expectedRole, role);
    }

    [Fact]
    public void SelectRoleOptions_PreservesAlwaysSpawnRolesWhenTeamLimitIsZero()
    {
        var options = CreateOptions();
        options[RoleAssign.RoleAssignType.Impostor].Add(
            new RoleAssign.RoleAssignInfo(CustomRoles.Shapeshifter, 100, 1));

        var selected = RoleAssign.SelectRoleOptions(
            options,
            CreateLimits(),
            new ZeroRandom());

        Assert.Contains(selected[RoleAssign.RoleAssignType.Impostor],
            x => x.Role == CustomRoles.Shapeshifter);
    }

    [Fact]
    public void SelectRoleOptions_RemovesDuplicateRolesAcrossRandomAndAlwaysPools()
    {
        var options = CreateOptions();
        options[RoleAssign.RoleAssignType.Crewmate].Add(
            new RoleAssign.RoleAssignInfo(CustomRoles.CrewmateBHR, 50, 1));
        options[RoleAssign.RoleAssignType.Crewmate].Add(
            new RoleAssign.RoleAssignInfo(CustomRoles.CrewmateBHR, 100, 1));

        var selected = RoleAssign.SelectRoleOptions(
            options,
            CreateLimits(),
            new ZeroRandom());

        Assert.Single(selected[RoleAssign.RoleAssignType.Crewmate],
            x => x.Role == CustomRoles.CrewmateBHR);
    }

    [Fact]
    public void SelectRoleOptions_DoesNotMutateTheInputPool()
    {
        var options = CreateOptions();
        options[RoleAssign.RoleAssignType.Crewmate].Add(
            new RoleAssign.RoleAssignInfo(CustomRoles.CrewmateBHR, 100, 1));
        var original = options[RoleAssign.RoleAssignType.Crewmate].ToArray();

        _ = RoleAssign.SelectRoleOptions(
            options,
            CreateLimits(),
            new ZeroRandom());

        Assert.Equal(original, options[RoleAssign.RoleAssignType.Crewmate]);
    }

    [Theory]
    [InlineData(true, 6, 1, 1)]
    [InlineData(false, 5, 0, 1)]
    public void AssignCoreRoleGroups_AssignsExactlyOneRolePerCategory(
        bool spawnCoven,
        int expectedFinalCount,
        int expectedCovenCount,
        int expectedCrewmateCount)
    {
        var previousRandom = IRandom.Instance;
        IRandom.SetInstance(new ZeroRandom());
        RoleAssign.SetRoles = [];

        try
        {
            var roles = CreateOptions();
            roles[RoleAssign.RoleAssignType.Impostor].Add(
                new RoleAssign.RoleAssignInfo(CustomRoles.Shapeshifter, 100, 1));
            roles[RoleAssign.RoleAssignType.NonKillingNeutral].Add(
                new RoleAssign.RoleAssignInfo(CustomRoles.Jester, 100, 1));
            roles[RoleAssign.RoleAssignType.NeutralKilling].Add(
                new RoleAssign.RoleAssignInfo(CustomRoles.Arsonist, 100, 1));
            roles[RoleAssign.RoleAssignType.NeutralApocalypse].Add(
                new RoleAssign.RoleAssignInfo(CustomRoles.Apocalypse, 100, 1));
            roles[RoleAssign.RoleAssignType.Coven].Add(
                new RoleAssign.RoleAssignInfo(CustomRoles.Witch, 100, 1));
            roles[RoleAssign.RoleAssignType.Crewmate].Add(
                new RoleAssign.RoleAssignInfo(CustomRoles.CrewmateBHR, 100, 1));

            var state = new RoleAssign.RoleAssignmentState
            {
                Roles = roles,
                PlayerCount = 6,
                MaxImpostorCount = 1,
                MaxNonNeutralKillingCount = 1,
                MaxNeutralKillingCount = 1,
                MaxNeutralApocalypseCount = 1,
                MaxCovenCount = 1,
                SpawnNK = true,
                SpawnNA = true,
                SpawnCoven = spawnCoven
            };

            bool completed = RoleAssign.AssignCoreRoleGroups(state);

            Assert.True(completed);
            Assert.Equal(expectedFinalCount, state.FinalRolesList.Count);
            Assert.Equal(expectedFinalCount, state.ReadyRoleCount);
            Assert.Equal(1, state.FinalRolesList.Count(x => x == CustomRoles.Shapeshifter));
            Assert.Equal(1, state.FinalRolesList.Count(x => x == CustomRoles.Jester));
            Assert.Equal(1, state.FinalRolesList.Count(x => x == CustomRoles.Arsonist));
            Assert.Equal(1, state.FinalRolesList.Count(x => x == CustomRoles.Apocalypse));
            Assert.Equal(expectedCovenCount, state.FinalRolesList.Count(x => x == CustomRoles.Witch));
            Assert.Equal(expectedCrewmateCount, state.FinalRolesList.Count(x => x == CustomRoles.CrewmateBHR));
        }
        finally
        {
            if (previousRandom != null)
                IRandom.SetInstance(previousRandom);
        }
    }

    private static RoleAssign.RoleSelectionLimits CreateLimits()
    {
        return new RoleAssign.RoleSelectionLimits
        {
            PlayerCount = 6,
            ImpostorCount = 0,
            NeutralKillingCount = 0,
            NeutralApocalypseCount = 0,
            NonKillingNeutralCount = 0,
            CovenCount = 0
        };
    }

    private static Dictionary<RoleAssign.RoleAssignType, List<RoleAssign.RoleAssignInfo>> CreateOptions()
    {
        return new Dictionary<RoleAssign.RoleAssignType, List<RoleAssign.RoleAssignInfo>>
        {
            [RoleAssign.RoleAssignType.Impostor] = new List<RoleAssign.RoleAssignInfo>(),
            [RoleAssign.RoleAssignType.NeutralKilling] = new List<RoleAssign.RoleAssignInfo>(),
            [RoleAssign.RoleAssignType.NonKillingNeutral] = new List<RoleAssign.RoleAssignInfo>(),
            [RoleAssign.RoleAssignType.NeutralApocalypse] = new List<RoleAssign.RoleAssignInfo>(),
            [RoleAssign.RoleAssignType.Coven] = new List<RoleAssign.RoleAssignInfo>(),
            [RoleAssign.RoleAssignType.Crewmate] = new List<RoleAssign.RoleAssignInfo>()
        };
    }
}
