using AmongUs.GameOptions;
using static BHR.Options;
using static BHR.Translator;

namespace BHR.Roles.AddOns.Common;

public class Rat : IAddon
{
    public CustomRoles Role => CustomRoles.Rat;
    private const int Id = 31900;
    public AddonTypes Type => AddonTypes.Helpful;
    private static readonly HashSet<byte> playerList = [];
    public static bool IsEnable {get; private set;} = false;
    public static OptionItem RatRoleCount {get; private set;}
    public static OptionItem CanFindCrew {get; private set;}
    public static OptionItem CanFindImp {get; private set;}
    public static OptionItem CanFindNeutral {get; private set;}
    public static OptionItem CanFindCoven {get; private set;}
    public static OptionItem CanFindAddons {get; private set;}
    public void SetupCustomOption()
    {
        SetupAdtRoleOptions(Id, CustomRoles.Rat, canSetNum: true, tab: TabGroup.Addons, teamSpawnOptions: true);
        RatRoleCount = IntegerOptionItem.Create(Id + 10, "RatRoleCount", new(1, 10, 1), 3, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Rat]);
        CanFindCrew = BooleanOptionItem.Create(Id + 11, "RatCanFindCrew", true, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Rat]);
        CanFindImp = BooleanOptionItem.Create(Id + 12, "RatCanFindImp", true, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Rat]);
        CanFindNeutral = BooleanOptionItem.Create(Id + 13, "RatCanFindNeutral", true, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Rat]);
        CanFindCoven = BooleanOptionItem.Create(Id + 14, "RatCanFindCoven", true, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Rat]);
        CanFindAddons = BooleanOptionItem.Create(Id + 15, "RatCanFindAddons", true, TabGroup.Addons, false).SetParent(CustomRoleSpawnChances[CustomRoles.Rat]);
    }
    public void Init()
    {
        IsEnable = false;
        playerList.Clear();
    }
    public void Add(byte playerId, bool gameIsLoading = true)
    {
        playerList.Add(playerId);
        IsEnable = true;
    }
    public void Remove(byte playerId)
    {
        playerList.Remove(playerId);

        if (!playerList.Any())
            IsEnable = false;
    }

    private static void SendMessage(byte ratId, ref int n, ref int i, List<CustomRoles> listOfRoles, string separator)
    {
        List<CustomRoles> ratRoles = [.. listOfRoles.Take(i..(i + n))];

        SortedSet<string> ratRoleList = [];
        foreach (var role in ratRoles)
        {
            ratRoleList.Add(role.GetColoredTextByRole(role.GetActualRoleName()));
        }

        MeetingHudStartPatch.AddMsg(string.Format(GetString("RatRoleList"), $"{separator[^1]}{string.Join(separator, ratRoleList)}{separator[0]}"), ratId, Utils.ColorString(Utils.GetRoleColor(CustomRoles.Rat), GetString("RatMsgTitle")));

        i += n;
        if (i + n > listOfRoles.Count) i = 0;
    }

    public static void GetMessage()
    {
        if (!MeetingStates.FirstMeeting) return;

        int n = RatRoleCount.GetInt();
        int i = 0;
        List<CustomRoles> listOfRoles = [.. CustomRolesHelper.AllRoles.Where(role => !role.IsGhostRole() && role.IsEnable() && !role.RoleExist(countDead: true) && ((role.IsCrewmate()&&CanFindCrew.GetBool())||(role.IsImpostor()&&CanFindImp.GetBool())||(role.IsNeutral()&&CanFindNeutral.GetBool())||(role.IsCoven()&&CanFindCoven.GetBool())||(role.IsAdditionRole()&&CanFindAddons.GetBool() && !role.IsAddonAssignedMidGame()))).Shuffle()];
        string separator = TranslationController.Instance.currentLanguage.languageID is SupportedLangs.English or SupportedLangs.Russian ? "], [" : "】, 【";
        if (n > listOfRoles.Count) n = listOfRoles.Count;

        foreach (var ratId in playerList)
        {
            SendMessage(ratId, ref n, ref i, listOfRoles, separator);
        }
    }
}