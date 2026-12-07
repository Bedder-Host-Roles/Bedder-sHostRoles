using BHR;

namespace BHR.Tests.Modules;

public class GameStateTests
{
    [Theory]
    [InlineData(true, false, 42, 42, true, false)]
    [InlineData(false, true, 42, 42, true, true)]
    [InlineData(true, false, 42, 43, true, true)]
    [InlineData(true, false, 42, 42, false, true)]
    [InlineData(true, null, null, 42, true, true)]
    [InlineData(false, null, null, 42, true, false)]
    public void ResolveLobbyServerIsVanilla_UsesOnlyTheJoinedGamesRegion(bool selectedIsVanilla,
        bool? cachedIsVanilla, int? cachedGameId, int gameId, bool joined, bool expected)
    {
        Assert.Equal(expected, GameStates.ResolveLobbyServerIsVanilla(selectedIsVanilla, cachedIsVanilla,
            cachedGameId, gameId, joined));
    }
}
