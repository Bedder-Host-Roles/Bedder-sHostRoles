using System.Text;
using BHR.Modules;
using UnityEngine;
using static BHR.Options;
using static BHR.Translator;
using static BHR.Utils;

namespace BHR.Roles.Neutral;

internal class PunchingBag : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.PunchingBag;
    private const int Id = 14500;
    public override CustomRoles ThisRoleBase => CustomRoles.Crewmate;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.NeutralEvil;
    //==================================================================\\

    private static OptionItem PunchingBagKillMax {get; set;}
    private static OptionItem PunchingBagChargeCooldown {get; set;}

    private readonly HashSet<byte> BlockGuess = [];
    private readonly Dictionary<byte, float> NextChargeTime = [];

    public override void SetupCustomOption()
    {
        SetupRoleOptions(Id, TabGroup.NeutralRoles, CustomRoles.PunchingBag);
        PunchingBagKillMax = IntegerOptionItem.Create(Id + 2, "PunchingBagKillMax", new(1, 30, 1), 5, TabGroup.NeutralRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.PunchingBag])
            .SetValueFormat(OptionFormat.Times);
        PunchingBagChargeCooldown = FloatOptionItem.Create(
                Id + 3,
                "PunchingBagChargeCooldown",
                new(0.5f, 10f, 0.5f),
                2f,
                TabGroup.NeutralRoles,
                false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.PunchingBag])
            .SetValueFormat(OptionFormat.Seconds);
    }
    public override void Init()
    {
        BlockGuess.Clear();
        NextChargeTime.Clear();
    }
    public override void Add(byte playerId)
    {
        playerId.SetAbilityUseLimit(0);
        NextChargeTime[playerId] = 0f;
    }

    private bool TryGainCharge(PlayerControl target)
    {
        if (target == null || target.PlayerId != _Player?.PlayerId)
            return false;

        float current = target.PlayerId.GetAbilityUseLimit();
        if (current >= PunchingBagKillMax.GetInt())
            return false;

        float now = Time.time;
        if (NextChargeTime.TryGetValue(target.PlayerId, out float next) && now < next)
            return false;

        NextChargeTime[target.PlayerId] = now + PunchingBagChargeCooldown.GetFloat();
        target.RpcIncreaseAbilityUseLimitBy(1);
        return true;
    }
    public override string GetProgressText(byte playerId, bool comms)
    {
        var ProgressText = new StringBuilder();
        Color TextColor = GetRoleColor(CustomRoles.PunchingBag).ShadeColor(0.25f);

        ProgressText.Append(ColorString(TextColor, $"({playerId.GetAbilityUseLimit()}/{PunchingBagKillMax.GetInt()})"));
        return ProgressText.ToString();
    }
    public override bool OnCheckMurderAsTarget(PlayerControl killer, PlayerControl target)
    {
        killer.SetKillCooldown(target: target, forceAnime: true);

        if (TryGainCharge(target))
        {
            target.Notify(string.Format(GetString("PunchingBagKill"), target.GetAbilityUseLimit()));
            CheckWin();
        }

        return false;
    }
    public override bool OnRoleGuess(bool isUI, PlayerControl target, PlayerControl guesser, CustomRoles role, ref bool guesserSuicide)
    {
        if (role != CustomRoles.PunchingBag) return false;
        if (BlockGuess.Contains(guesser.PlayerId))
        {
            guesser.ShowInfoMessage(isUI, GetString("GuessPunchingBagAgain"));
            return true;
        }

        if (!TryGainCharge(target))
        {
            guesser.ShowInfoMessage(isUI, GetString("GuessPunchingBagAgain"));
            return true;
        }

        guesser.ShowInfoMessage(isUI, GetString("GuessPunchingBag"));
        BlockGuess.Add(guesser.PlayerId);

        CheckWin();
        return true;
    }
    private void CheckWin()
    {
        var punchingBagId = _Player.PlayerId;

        if (punchingBagId.GetAbilityUseLimit() >= PunchingBagKillMax.GetInt() && !CustomWinnerHolder.CheckForConvertedWinner(punchingBagId))
        {
            CustomWinnerHolder.ResetAndSetWinner(CustomWinner.PunchingBag);
            CustomWinnerHolder.WinnerIds.Add(punchingBagId);
        }
    }
    public override bool GuessCheck(bool isUI, PlayerControl guesser, PlayerControl target, CustomRoles role, ref bool guesserSuicide)
    {
        guesser.ShowInfoMessage(isUI, GetString("GuessPunchingBagBlocked"));
        return true;
    }
}
