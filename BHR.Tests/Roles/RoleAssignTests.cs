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
