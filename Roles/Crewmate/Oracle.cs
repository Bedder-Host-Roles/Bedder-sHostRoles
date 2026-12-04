using BHR.Modules;
using BHR.Roles.Core;
using BHR.Roles.Coven;
using BHR.Roles.Neutral;
using static BHR.Options;
using static BHR.Translator;
using static BHR.Utils;

namespace BHR.Roles.Crewmate;

internal class Oracle : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Oracle;
    private const int Id = 9100;
    public static bool HasEnabled => CustomRoleManager.HasEnabled(CustomRoles.Oracle);
    public override CustomRoles ThisRoleBase => CustomRoles.Crewmate;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.CrewmateInvestigative;
    //==================================================================\\

    private static OptionItem CheckLimitOpt {get; set;}
    private static OptionItem FailChance {get; set;}
    private static OptionItem ChangeRecruitTeam {get; set;}

    private readonly HashSet<byte> DidVote = [];

    public override void SetupCustomOption()
    {
        SetupRoleOptions(Id, TabGroup.CrewmateRoles, CustomRoles.Oracle);
        CheckLimitOpt = IntegerOptionItem.Create(Id + 10, "OracleSkillLimit", new(0, 10, 1), 1, TabGroup.CrewmateRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Oracle])
            .SetValueFormat(OptionFormat.Times);
        FailChance = IntegerOptionItem.Create(Id + 13, "FailChance", new(0, 100, 5), 0, TabGroup.CrewmateRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Oracle])
            .SetValueFormat(OptionFormat.Percent);
        OracleAbilityUseGainWithEachTaskCompleted = FloatOptionItem.Create(Id + 14, "AbilityUseGainWithEachTaskCompleted", new(0f, 5f, 0.1f), 1f, TabGroup.CrewmateRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Oracle])
            .SetValueFormat(OptionFormat.Times);
        ChangeRecruitTeam = BooleanOptionItem.Create(Id + 15, "OracleCheckAddons", false, TabGroup.CrewmateRoles, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Oracle]);

    }
    public override void Add(byte playerId)
    {
        playerId.SetAbilityUseLimit(CheckLimitOpt.GetFloat());
    }

    public override bool CheckVote(PlayerControl voter, PlayerControl target)
    {
        if (UseJudgeAbilityAsTrigger.GetBool()) return true;

        return OnJudge(voter, target);
    }

    private static void GetOracleFailMessage(ref string text)
    {
        int random_number_1 = IRandom.Instance.Next(100);
        if (random_number_1 < FailChance.GetInt())
        {
            var lookup = new List<string> { "Crewmate", "Neutral", "Impostor", "Coven" };
            int random_number_2 = IRandom.Instance.Next(1, 4);
            var current = lookup.IndexOf(text);
            var newIndex = (current + random_number_2) % lookup.Count;
            text = lookup[newIndex];
        }
    }

    private static void GetOracleMessageConsiderRecruit(PlayerControl target, ref string text)
    {
        if (Lich.IsCursed(target)) text = "Neutral";
        else if (target.Is(CustomRoles.Admired) || target.Is(CustomRoles.Narc)) text = "Crewmate";
        else if (Illusionist.IsCovIllusioned(target.PlayerId)) text = "Crewmate";
        else if (Illusionist.IsNonCovIllusioned(target.PlayerId)) text = "Coven";
        else if (target.GetCustomRole().IsImpostorTeamV2() || target.GetCustomSubRoles().Any(role => role.IsImpostorTeamV2())) text = "Impostor";
        else if (target.GetCustomRole().IsNeutralTeamV2() || target.GetCustomSubRoles().Any(role => role.IsNeutralTeamV2())) text = "Neutral";
        else if (target.IsPlayerCoven() || target.Is(CustomRoles.Enchanted)) text = "Coven";
        else if (target.GetCustomRole().IsCrewmateTeamV2() && (target.GetCustomSubRoles().Any(role => role.IsCrewmateTeamV2()) || (target.GetCustomSubRoles().Count == 0))) text = "Crewmate";
    }

    private static void GetOracleMessage(PlayerControl target, ref string text)
    {
        if (Lich.IsCursed(target)) text = "Neutral";
        else if (Illusionist.IsCovIllusioned(target.PlayerId)) text = "Crewmate";
        else if (Illusionist.IsNonCovIllusioned(target.PlayerId)) text = "Coven";
        else if (target.Is(CustomRoles.Narc)) text = "Crewmate";
        else if (target.Is(Custom_Team.Impostor) && !target.Is(CustomRoles.Trickster)) text = "Impostor";
        else if (target.GetCustomRole().IsNeutral()) text = "Neutral";
        else if (target.Is(Custom_Team.Coven)) text = "Coven";
        else text = "Crewmate";
    }

    private static string GetOracleCheckMessage(PlayerControl target)
    {
        bool targetIsVM = false;
        if (target.Is(CustomRoles.VoodooMaster) && VoodooMaster.Dolls[target.PlayerId].Count > 0)
        {
            target = GetPlayerById(VoodooMaster.Dolls[target.PlayerId].Where(x => x.GetPlayer().IsAlive()).ToList().RandomElement());
            SendMessage(string.Format(GetString("VoodooMasterTargetInMeeting"), target.GetRealName()), Utils.GetPlayerListByRole(CustomRoles.VoodooMaster)[0].PlayerId);
            targetIsVM = true;
        }
        var targetName = target.GetRealName();
        if (targetIsVM) targetName = Utils.GetPlayerListByRole(CustomRoles.VoodooMaster)[0].GetRealName();
        string text = "Crewmate";
        if (ChangeRecruitTeam.GetBool())
        {
            GetOracleMessageConsiderRecruit(target, ref text);
        }
        else
        {
            GetOracleMessage(target, ref text);
        }

        if (FailChance.GetInt() > 0)
        {
            GetOracleFailMessage(ref text);
        }
        return string.Format(GetString("OracleCheck." + text), targetName);
    }

    public override bool OnJudge(PlayerControl voter, PlayerControl target)
    {
        if (voter == null || target == null) return true;
        if (DidVote.Contains(voter.PlayerId)) return true;
        DidVote.Add(voter.PlayerId);

        var abilityUse = voter.GetAbilityUseLimit();
        if (abilityUse < 1)
        {
            SendMessage(GetString("OracleCheckReachLimit"), voter.PlayerId, ColorString(GetRoleColor(CustomRoles.Oracle), GetString("Oracle").ToUpper()));
            return true;
        }

        voter.RpcRemoveAbilityUse();
        abilityUse--;

        if (voter.PlayerId == target.PlayerId)
        {
            SendMessage(GetString("OracleCheckSelfMsg") + "\n\n" + string.Format(GetString("OracleCheckLimit"), abilityUse), voter.PlayerId, ColorString(GetRoleColor(CustomRoles.Oracle), GetString("Oracle").ToUpper()));
            return true;
        }

        SendMessage(GetString("OracleCheck") + "\n" + GetOracleCheckMessage(target) + "\n\n" + string.Format(GetString("OracleCheckLimit"), abilityUse), voter.PlayerId, ColorString(GetRoleColor(CustomRoles.Oracle), GetString("Oracle").ToUpper()));
        SendMessage(GetString("VoteHasReturned"), voter.PlayerId, title: ColorString(GetRoleColor(CustomRoles.Oracle), string.Format(GetString("VoteAbilityUsed"), GetString("Oracle"))), addToHistory: false);
        return false;
    }
    public override void OnReportDeadBody(PlayerControl reporter, NetworkedPlayerInfo target)
    {
        DidVote.Clear();
    }
}
