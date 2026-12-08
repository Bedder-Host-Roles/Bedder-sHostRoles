using AmongUs.GameOptions;
using AmongUs.Matchmaking;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using Il2CppInterop.Runtime.Injection;
using MonoMod.Utils;
using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BHR.Modules;
using BHR.Modules.Rpc;
using BHR.Patches;
using BHR.Patches.Crowded;
using BHR.Roles.AddOns;
using BHR.Roles.Core;
using BHR.Roles.Double;
using BHR.Roles.Neutral;
using UnityEngine;

[assembly: AssemblyFileVersion(BHR.Main.PluginVersion)]
[assembly: AssemblyInformationalVersion(BHR.Main.PluginVersion)]
[assembly: AssemblyVersion(BHR.Main.PluginVersion)]
namespace BHR;

[BepInPlugin(PluginGuid, "BHR", PluginVersion)]
[BepInIncompatibility("jp.ykundesu.supernewroles")]
[BepInIncompatibility("com.ten.betteramongus")]
[BepInIncompatibility("com.ten.thebetterroles")]
[BepInIncompatibility("xyz.crowdedmods.crowdedmod")]
[BepInIncompatibility("com.slushiegoose.townofus")]
[BepInIncompatibility("com.gurge44.endlesshostroles")]
[BepInIncompatibility("com.0xdrmoe.townofhostenhanced")]
[BepInIncompatibility("com.emptybottle.townofhost")]
[BepInIncompatibility("me.eisbison.theotherroles")]
[BepInIncompatibility("com.discussions.LotusContinued")]
[BepInProcess("Among Us.exe")]
public class Main : BasePlugin
{
    // == Program Config ==
    public const string OriginalForkId = "OriginalTOH";

    public static readonly string ModName = "BHR";
    public static readonly string ForkId = "BHR";
    public const string DATA_FOLDER = "BHR-Data";
    public static readonly string ModColor = "#75f580";
    public static readonly bool AllowPublicRoom = true;

    public static HashAuth DebugKeyAuth { get; private set; }
    public const string DebugKeyHash = "c0fd562955ba56af3ae20d7ec9e64c664f0facecef4b3e366e109306adeae29d";
    public const string DebugKeySalt = "59687b";
    public static string FileHash { get; private set; } = "";

    public static ConfigEntry<string> DebugKeyInput { get; private set; }

    public const string PluginGuid = "com.batmenzdw.bedderhostroles";
    public const string PluginGuid4 = "90759289-1d0d-494b-b36c-839f93ae0df1"; // for matchmaking token
    public const string PluginVersion = "2026.1203.103.06002"; // YEAR.MMDD.VERSION.CANARYDEV
    public const string PluginDisplayVersion = "1.0.3 beta 6 dev 2";
    public static readonly List<(int year, int month, int day, int revision)> SupportedVersionAU =
    [
        (2026, 9, 29, 0) // 2026.9.29 & 19.0.0
    ];

    // Change this to change alpha/beta/full release
    public static readonly Release RELEASE = Release.ALPHA;

#pragma warning disable IDE1006 // Naming Styles
    public static bool devRelease => RELEASE == Release.ALPHA; // Latest: 
    public static bool canaryRelease => RELEASE == Release.BETA; // Latest: 
    public static bool fullRelease => RELEASE == Release.RELEASE; // Latest: 
#pragma warning restore IDE1006 // Naming Styles

    public enum Release
    {
        ALPHA,
        BETA,
        RELEASE
    }

    public const bool hasAccess = true;

    public static readonly bool ShowUpdateButton = true;

    public static readonly bool ShowGitHubButton = true;
    public static readonly string GitHubInviteUrl = "https://github.com/Bedder-Host-Roles/Bedder-sHostRoles";

    public static readonly bool ShowDiscordButton = true;
    public static readonly string DiscordInviteUrl = "https://discord.gg/Y6gWeFU24z";

    public static readonly bool ShowWebsiteButton = false;
    public static readonly string WebsiteInviteUrl = "WIP";

    public static readonly bool ShowDonationButton = false;
    public static readonly string DonationInviteUrl = "WIP";

    public Harmony Harmony { get; } = new Harmony(PluginGuid);
    public static Version Version { get; } = Version.Parse(PluginVersion);
    public static BepInEx.Logging.ManualLogSource Logger {get; set;}
    public static bool HasArgumentException {get; set;} = false;
    public static string ExceptionMessage {get; set;}
    public static bool ExceptionMessageIsShown {get; set;} = false;
    public static string CredentialsText {get; set;}
    public Coroutines Coroutines {get; set;}
    public Dispatcher Dispatcher {get; set;}
    public static NormalGameOptionsV12 NormalOptions => GameOptionsManager.Instance.currentNormalGameOptions;
    public static HideNSeekGameOptionsV12 HideNSeekOptions => GameOptionsManager.Instance.currentHideNSeekGameOptions;
    //Client Options
    public static ConfigEntry<string> HideName { get; private set; }
    public static ConfigEntry<string> HideColor { get; private set; }
    public static ConfigEntry<int> MessageWait { get; private set; }

    public static ConfigEntry<bool> UnlockFPS { get; private set; }
    public static ConfigEntry<bool> ShowFPS { get; private set; }
    public static ConfigEntry<bool> EnableGM { get; private set; }
    public static ConfigEntry<bool> AutoStart { get; private set; }
    public static ConfigEntry<bool> DarkTheme { get; private set; }
    public static ConfigEntry<bool> DisableLobbyMusic { get; private set; }
    public static ConfigEntry<bool> ShowTextOverlay { get; private set; }
    public static ConfigEntry<bool> ShowModdedClientText { get; private set; }
    public static ConfigEntry<bool> HorseMode { get; private set; }
    public static ConfigEntry<bool> LongMode { get; private set; }
    public static ConfigEntry<bool> EnableCommandHelper { get; private set; }
    public static ConfigEntry<bool> ForceOwnLanguage { get; private set; }
    public static ConfigEntry<bool> ForceOwnLanguageRoleName { get; private set; }
    public static ConfigEntry<bool> EnableCustomButton { get; private set; }
    public static ConfigEntry<bool> EnableCustomSoundEffect { get; private set; }
    public static ConfigEntry<bool> EnableCustomDecorations { get; private set; }
    public static ConfigEntry<bool> SwitchVanilla { get; private set; }

    // Debug
    public static ConfigEntry<bool> VersionCheat { get; private set; }
    public static bool IsHostVersionCheating {get; set;} = false;
    public static ConfigEntry<bool> GodMode { get; private set; }
    public static ConfigEntry<bool> AutoRehost { get; private set; }

    public static Dictionary<int, PlayerVersion> PlayerVersions {get; set;} = [];
    public static BAUPlayersData BAUPlayers {get; set;} = new();
    //Preset Name Options
    public static ConfigEntry<string> Preset1 { get; private set; }
    public static ConfigEntry<string> Preset2 { get; private set; }
    public static ConfigEntry<string> Preset3 { get; private set; }
    public static ConfigEntry<string> Preset4 { get; private set; }
    public static ConfigEntry<string> Preset5 { get; private set; }
    //Other Configs
    public static ConfigEntry<string> WebhookURL { get; private set; }
    public static ConfigEntry<string> BetaBuildURL { get; private set; }
    public static ConfigEntry<float> LastKillCooldown { get; private set; }
    public static ConfigEntry<float> LastShapeshifterCooldown { get; private set; }
    public static ConfigEntry<float> LastGuardianAngelCooldown { get; private set; }
    public static ConfigEntry<float> PlayerSpawnTimeOutCooldown { get; private set; }

    public static OptionBackupData RealOptionsData {get; set;}

    public static Dictionary<byte, PlayerState> PlayerStates {get; set;} = [];
    public static readonly Dictionary<byte, string> AllPlayerNames = [];
    public static readonly Dictionary<int, string> AllClientRealNames = [];
    public static readonly Dictionary<byte, CustomRoles> AllPlayerCustomRoles = [];
    public static readonly Dictionary<(byte, byte), string> LastNotifyNames = [];
    public static readonly Dictionary<byte, Action> LateOutfits = [];
    public static readonly Dictionary<byte, Color32> PlayerColors = [];
    public static readonly Dictionary<byte, PlayerState.DeathReason> AfterMeetingDeathPlayers = [];
    public static readonly Dictionary<CustomRoles, string> roleColors = [];

    public static readonly string LANGUAGE_FOLDER_NAME = OperatingSystem.IsAndroid() ? Path.Combine(Application.persistentDataPath, DATA_FOLDER, "Language") : Path.Combine(DATA_FOLDER, "Language");

    public static readonly string DataPath = OperatingSystem.IsAndroid() ? Application.persistentDataPath : ".";

    // Cache
    public static Type[] AllTypes { get; } = Assembly.GetExecutingAssembly().GetTypes();
    public static CustomRoles[] CustomRoleValues { get; } = Enum.GetValues<CustomRoles>();

    public static bool IsFixedCooldown => CustomRoles.Vampire.IsEnable() || CustomRoles.Poisoner.IsEnable();
    public static float RefixCooldownDelay {get; set;} = 0f;
    public static NetworkedPlayerInfo LastVotedPlayerInfo {get; set;}
    public static string LastVotedPlayer {get; set;}
    public static readonly HashSet<byte> winnerList = [];
    public static readonly HashSet<string> winnerNameList = [];
    public static readonly HashSet<int> clientIdList = [];
    public static readonly Dictionary<string, int> PlayerQuitTimes = [];
    public static bool IsChatCommand {get; set;} = false;
    public static bool MeetingIsStarted {get; set;} = false;
    public static string LastSummaryMessage {get; set;}
    public static bool CurrentServerIsVanilla {get; set;} = false;

    public static readonly HashSet<byte> DesyncPlayerList = [];
    public static readonly HashSet<byte> MurderedThisRound = [];
    public static readonly HashSet<byte> TasklessCrewmate = [];
    public static readonly HashSet<byte> OverDeadPlayerList = [];
    public static readonly HashSet<byte> UnreportableBodies = [];
    public static readonly Dictionary<byte, float> AllPlayerKillCooldown = [];
    public static readonly Dictionary<byte, Vent> LastEnteredVent = [];
    public static readonly Dictionary<byte, Vector2> LastEnteredVentLocation = [];
    public static readonly Dictionary<int, int> SayStartTimes = [];
    public static readonly Dictionary<int, int> SayBanwordsTimes = [];
    public static readonly Dictionary<byte, float> AllPlayerSpeed = [];
    public static readonly Dictionary<byte, float> LastAllPlayerSpeed = [];
    public static readonly HashSet<byte> PlayersDiedInMeeting = [];
    public static readonly Dictionary<byte, (NetworkedPlayerInfo.PlayerOutfit outfit, string name)> OvverideOutfit = [];
    public static readonly Dictionary<byte, bool> CheckShapeshift = [];
    public static readonly Dictionary<byte, byte> ShapeshiftTarget = [];
    public static readonly HashSet<byte> UnShapeShifter = [];
    public static readonly HashSet<byte> DeadPassedMeetingPlayers = [];

    public static bool GameIsLoaded { get; set; } = false;

    public static bool DoBlockNameChange {get; set;} = false;
    public static int updateTime {get; set;}
    public const float MinSpeed = 0.0001f;
    public static int AliveImpostorCount {get; set;}
    public static bool VisibleTasksCount {get; set;} = false;
    public static bool AssignRolesIsStarted {get; set;} = false;
    public static string HostRealName {get; set;} = "";
    public static bool IntroDestroyed {get; set;} = false;
    public static int DiscussionTime {get; set;}
    public static int VotingTime {get; set;}
    public static float DefaultCrewmateVision {get; set;}
    public static float DefaultImpostorVision {get; set;}
    public static readonly bool IsInitialRelease = DateTime.Now.Month == 9 && DateTime.Now.Day is 5;
    public static bool IsAprilFools
    {
        get
        {
            DateTime utcNow = DateTime.UtcNow;
            DateTime t = new(utcNow.Year, 4, 1, 7, 0, 0, 0, DateTimeKind.Utc);
            DateTime t2 = new(utcNow.Year, 4, 8, 7, 0, 0, 0, DateTimeKind.Utc);
            return utcNow >= t && utcNow <= t2;
        }
    }
    public static bool ResetOptions {get; set;} = true;
    public static string FirstDied {get; set;} = ""; //Store with hash puid so things can pass through different round
    public static string FirstDiedPrevious {get; set;} = "";
    public static int MadmateNum {get; set;} = 0;
    public static int MeetingsPassed {get; set;} = 0;
    public static long LastMeetingEnded {get; set;} = Utils.GetTimeStamp();
    public static bool Daybreak {get; set;}

    public static IReadOnlyList<PlayerControl> AllPlayerControls => [.. EnumeratePlayerControls()];
    public static IReadOnlyList<PlayerControl> AllAlivePlayerControls => [.. EnumerateAlivePlayerControls()];

    public static IEnumerable<PlayerControl> EnumeratePlayerControls()
    {
        foreach (var pc in PlayerControl.AllPlayerControls)
        {
            if (pc == null || pc.PlayerId >= 254) continue;
            yield return pc;
        }
    }

    public static IEnumerable<PlayerControl> EnumerateAlivePlayerControls()
    {
        return EnumeratePlayerControls()
            .Where(pc => pc.IsAlive()
                        && pc.Data != null
                        && (!pc.Data.Disconnected || !IntroDestroyed)
                        && !Pelican.IsEaten(pc.PlayerId));
    }

    public static Main Instance {get; private set;}

    public static string OverrideWelcomeMsg {get; set;} = "";
    public static int HostClientId {get; set;}
    public static Dictionary<byte, List<int>> GuessNumber {get; set;} = [];

    public static readonly List<string> TName_Snacks_CN = ["冰激凌", "奶茶", "巧克力", "蛋糕", "甜甜圈", "可乐", "柠檬水", "冰糖葫芦", "果冻", "糖果", "牛奶", "抹茶", "烧仙草", "菠萝包", "布丁", "椰子冻", "曲奇", "红豆土司", "三彩团子", "艾草团子", "泡芙", "可丽饼", "桃酥", "麻薯", "鸡蛋仔", "马卡龙", "雪梅娘", "炒酸奶", "蛋挞", "松饼", "西米露", "奶冻", "奶酥", "可颂", "奶糖"];
    public static readonly List<string> TName_Snacks_EN = ["Ice cream", "Milk tea", "Chocolate", "Cake", "Donut", "Coke", "Lemonade", "Candied haws", "Jelly", "Candy", "Milk", "Matcha", "Burning Grass Jelly", "Pineapple Bun", "Pudding", "Coconut Jelly", "Cookies", "Red Bean Toast", "Three Color Dumplings", "Wormwood Dumplings", "Puffs", "Can be Crepe", "Peach Crisp", "Mochi", "Egg Waffle", "Macaron", "Snow Plum Niang", "Fried Yogurt", "Egg Tart", "Muffin", "Sago Dew", "panna cotta", "soufflé", "croissant", "toffee"];

    public static readonly StringNames[] how2playN = [StringNames.HowToPlayText1, StringNames.HowToPlayText2, StringNames.HowToPlayText41, StringNames.HowToPlayText42, StringNames.HowToPlayText43, StringNames.HowToPlayText44, StringNames.HowToPlayText5, StringNames.HowToPlayText6, StringNames.HowToPlayText7, StringNames.HowToPlayText81, StringNames.HowToPlayText82];
    public static readonly StringNames[] how2playHnS = [StringNames.HideSeekHowToPlayCaptionOne, StringNames.HideSeekHowToPlayCaptionTwo, StringNames.HideSeekHowToPlayCaptionThree, StringNames.HideSeekHowToPlayPageOne, StringNames.HideSeekHowToPlaySubtextOne, StringNames.HideSeekHowToPlayCrewmateInfoOne, StringNames.HideSeekHowToPlayCrewmateInfoTwo, StringNames.HideSeekHowToPlayFlashlightConsoles, StringNames.HideSeekHowToPlayImpostorInfoOne, StringNames.HideSeekHowToPlayFinalHide, StringNames.HideSeekHowToPlayFlashlightDefault];
    public static readonly StringNames[] how2playEzHacked = [StringNames.ErrorAuthNonceFailure, StringNames.ErrorBanned, StringNames.ErrorClientTimeout, StringNames.ErrorClientTimeoutConsole, StringNames.ErrorCommunications, StringNames.ErrorCrossPlatformCommunication, StringNames.ErrorDuplicateConnection, StringNames.ErrorFullGame, StringNames.ErrorHacking, StringNames.ErrorInactivity, StringNames.ErrorIntentionalLeaving, StringNames.ErrorInvalidName, StringNames.ErrorKicked];
    public static string Get_TName_Snacks => TranslationController.Instance.currentLanguage.languageID is SupportedLangs.SChinese or SupportedLangs.TChinese
        ? TName_Snacks_CN.RandomElement()
        : TName_Snacks_EN.RandomElement();

    private static void CreateTemplateRoleColorFile()
    {
        var sb = new StringBuilder();
        foreach (var title in roleColors) sb.Append($"{title.Key}:\n");
        File.WriteAllText(Path.Combine(LANGUAGE_FOLDER_NAME, "templateRoleColor.dat"), sb.ToString());
    }
    public static void LoadCustomRoleColor()
    {
        const string filename = "RoleColor.dat";
        string path = Path.Combine(LANGUAGE_FOLDER_NAME, filename);
        if (File.Exists(path))
        {
            BHR.Logger.Info($"Load custom Role Color file：{filename}", "LoadCustomRoleColor");
            using StreamReader sr = new(path, Encoding.GetEncoding("UTF-8"));
            string text;

            while ((text = sr.ReadLine()) != null)
            {
                LoadRoleColor(text);
            }
        }
        else
        {
            BHR.Logger.Error($"File not found：{filename}", "LoadCustomTranslation");
        }
    }

    private static void LoadRoleColor(string text)
    {
        string[] tmp = text.Split(":");
        if (tmp.Length > 1 && tmp[1] != "")
        {
            try
            {
                if (Enum.TryParse(tmp[0], out CustomRoles role))
                {
                    var color = tmp[1].Trim().TrimStart('#');
                    if (Utils.CheckColorHex(color))
                    {
                        roleColors[role] = "#" + color;
                    }
                    else BHR.Logger.Error($"Invalid Hexcolor #{color}", "LoadCustomRoleColor");
                }
            }
            catch (KeyNotFoundException)
            {
                BHR.Logger.Warn($"Invalid Key：{tmp[0]}", "LoadCustomTranslation");
            }
        }
    }

    public Coroutine StartCoroutine(IEnumerator coroutine)
    {
        if (coroutine == null) return null;
        return Coroutines.StartCoroutine(coroutine.WrapToIl2Cpp());
    }

    public void StopCoroutine(IEnumerator coroutine)
    {
        if (coroutine == null)
        {
            return;
        }
        Coroutines.StopCoroutine(coroutine.WrapToIl2Cpp());
    }

    public void StopCoroutine(Coroutine coroutine)
    {
        if (coroutine == null) return;
        Coroutines.StopCoroutine(coroutine);
    }

    public void StopAllCoroutines()
    {
        Coroutines.StopAllCoroutines();
    }

    public static void LoadRoleColors()
    {
        try
        {
            roleColors.Clear();
            var assembly = Assembly.GetExecutingAssembly();
            string resourceName = "BHR.Resources.roleColor.json";
            using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream != null)
                {
                    using StreamReader reader = new(stream);

                    string jsonData = reader.ReadToEnd();
                    Dictionary<string, string> jsonDict = JsonSerializer.Deserialize<Dictionary<string, string>>(jsonData);
                    foreach (var kvp in jsonDict)
                    {
                        if (Enum.TryParse(kvp.Key, out CustomRoles role))
                        {
                            roleColors[role] = kvp.Value;
                        }
                        else
                        {
                            // Handle invalid or unrecognized enum keys
                            BHR.Logger.Error($"Invalid enum key: {kvp.Key}", "Reading Role Colors");
                        }
                    }
                }
                else
                {
                    BHR.Logger.Error($"Embedded resource not found.", "Reading Role Colors");
                }
            }

            foreach (var role in CustomRoleValues)
            {
                switch (role.GetCustomRoleTeam())
                {
                    case Custom_Team.Impostor:
                        roleColors.TryAdd(role, "#ff1919");
                        break;
                    case Custom_Team.Coven:
                        roleColors.TryAdd(role, "#ac42f2");
                        break;
                    default:
                        break;
                }
            }
            if (!Directory.Exists(LANGUAGE_FOLDER_NAME)) Directory.CreateDirectory(LANGUAGE_FOLDER_NAME);
            CreateTemplateRoleColorFile();
            if (File.Exists(Path.Combine(LANGUAGE_FOLDER_NAME, "RoleColor.dat")))
            {
                UpdateCustomTranslation();
                LoadCustomRoleColor();
            }
        }
        catch (ArgumentException ex)
        {
            BHR.Logger.Exception(ex, "LoadDictionary");
            HasArgumentException = true;
            ExceptionMessage = ex.Message;
            ExceptionMessageIsShown = false;
        }
    }
    public static void LoadRoleClasses()
    {
        BHR.Logger.Info("Loading All RoleClasses...", "LoadRoleClasses");
        try
        {
            var RoleTypes = Assembly.GetAssembly(typeof(RoleBase))
                .GetTypes()
                .Where(myType => myType.IsClass && !myType.IsAbstract && myType.IsSubclassOf(typeof(RoleBase)));

            var roleInstances = RoleTypes.Select(x => (RoleBase)Activator.CreateInstance(x)).ToList();

            CustomRolesHelper.DuplicatedRoles = new Dictionary<CustomRoles, Type>
            {
                { CustomRoles.NiceMini, typeof(Mini) },
                { CustomRoles.EvilMini, typeof(Mini) }
            };

            foreach (var role in CustomRolesHelper.AllRoles.Where(x => x < CustomRoles.NotAssigned))
            {
                if (!CustomRolesHelper.DuplicatedRoles.TryGetValue(role, out Type roleType))
                {
                    roleType = roleInstances.FirstOrDefault(x => x.Role == role)?.GetType() ?? typeof(DefaultSetup);
                }

                CustomRoleManager.RoleClass.Add(role, (RoleBase)Activator.CreateInstance(roleType));
            }

            BHR.Logger.Info("RoleClasses Loaded Successfully", "LoadRoleClasses");
        }
        catch (Exception err)
        {
            Utils.ThrowException(err);
        }
    }
    public static void LoadAddonClasses()
    {
        BHR.Logger.Info("Loading All AddonClasses...", "LoadAddonClasses");
        try
        {
            var IAddonType = typeof(IAddon);
            CustomRoleManager.AddonClasses.AddRange(Assembly
            .GetExecutingAssembly()
            .GetTypes()
            .Where(t => IAddonType.IsAssignableFrom(t) && !t.IsInterface)
            .Select(x => (IAddon)Activator.CreateInstance(x))
            .Where(x => x != null)
            .ToDictionary(x => x.Role, x => x));

            BHR.Logger.Info("AddonClasses Loaded Successfully", "LoadAddonClasses");
        }
        catch (Exception err)
        {
            Utils.ThrowException(err);
        }
    }
    static void UpdateCustomTranslation()
    {
        string path = Path.Combine(LANGUAGE_FOLDER_NAME, "RoleColor.dat");
        if (File.Exists(path))
        {
            BHR.Logger.Info("Updating Custom Role Colors", "UpdateRoleColors");
            try
            {
                List<string> roleList = [];
                using (StreamReader reader = new(path, Encoding.GetEncoding("UTF-8")))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        // Split the line by ':' to get the first part
                        string[] parts = line.Split(':');

                        // Check if there is at least one part before ':'
                        if (parts.Length >= 1)
                        {
                            // Trim any leading or trailing spaces and add it to the list
                            string role = parts[0].Trim();
                            roleList.Add(role);
                        }
                    }
                }
                var sb = new StringBuilder();
                roleColors.Keys.Where(x => !roleList.Contains(x.ToString())).Do(x => sb.Append($"{x}:\n"));
                using FileStream fileStream = new(path, FileMode.Append, FileAccess.Write);
                using StreamWriter writer = new(fileStream);
                writer.WriteLine(sb.ToString());

            }
            catch (Exception e)
            {
                BHR.Logger.Error("An error occurred: " + e.Message, "UpdateRoleColors");
            }
        }
    }

    public static void ExportCustomRoleColors()
    {
        var sb = new StringBuilder();
        foreach (var kvp in roleColors)
        {
            sb.Append($"{kvp.Key.ToString()}:{kvp.Value}\n");
        }
        File.WriteAllText(Path.Combine(LANGUAGE_FOLDER_NAME, "export_RoleColor.dat"), sb.ToString());
    }

    private static void InitializeFileHash()
    {
        var file = Assembly.GetExecutingAssembly();
        using var stream = file.Location != null ? File.OpenRead(file.Location) : null;
        if (stream != null)
        {
            using var sha256 = SHA256.Create();
            var hashBytes = sha256.ComputeHash(stream);
            FileHash = BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
            BHR.Logger.Msg("Assembly Hash: " + FileHash, "Plugin Load");
        }
    }

    private const string CLIENT_OPTIONS_SECTION = "Client Options";
    private void LoadClientOptions()
    {
        HideName = Config.Bind(CLIENT_OPTIONS_SECTION, "Hide Game Code Name", "BHR");
        HideColor = Config.Bind(CLIENT_OPTIONS_SECTION, "Hide Game Code Color", $"{ModColor}");
        DebugKeyInput = Config.Bind("Authentication", "Debug Key", "");

        UnlockFPS = Config.Bind(CLIENT_OPTIONS_SECTION, "UnlockFPS", false);
        ShowFPS = Config.Bind(CLIENT_OPTIONS_SECTION, "ShowFPS", false);
        EnableGM = Config.Bind(CLIENT_OPTIONS_SECTION, "EnableGM", false);
        AutoStart = Config.Bind(CLIENT_OPTIONS_SECTION, "AutoStart", false);
        DarkTheme = Config.Bind(CLIENT_OPTIONS_SECTION, "DarkTheme", false);
        DisableLobbyMusic = Config.Bind(CLIENT_OPTIONS_SECTION, "DisableLobbyMusic", false);
        ShowTextOverlay = Config.Bind(CLIENT_OPTIONS_SECTION, "ShowTextOverlay", false);
        ShowModdedClientText = Config.Bind(CLIENT_OPTIONS_SECTION, "ShowModdedClientText", true);
        HorseMode = Config.Bind(CLIENT_OPTIONS_SECTION, "HorseMode", false);
        LongMode = Config.Bind(CLIENT_OPTIONS_SECTION, "LongMode", false);
        EnableCommandHelper = Config.Bind(CLIENT_OPTIONS_SECTION, "EnableCommandHelper", true);
        ForceOwnLanguage = Config.Bind(CLIENT_OPTIONS_SECTION, "ForceOwnLanguage", false);
        ForceOwnLanguageRoleName = Config.Bind(CLIENT_OPTIONS_SECTION, "ForceOwnLanguageRoleName", false);
        EnableCustomButton = Config.Bind(CLIENT_OPTIONS_SECTION, "EnableCustomButton", true);
        EnableCustomSoundEffect = Config.Bind(CLIENT_OPTIONS_SECTION, "EnableCustomSoundEffect", true);
        EnableCustomDecorations = Config.Bind(CLIENT_OPTIONS_SECTION, "EnableCustomDecorations", true);
        SwitchVanilla = Config.Bind(CLIENT_OPTIONS_SECTION, "SwitchVanilla", false);

        LoadDebugOptions();
    }

    private void LoadDebugOptions()
    {
        VersionCheat = Config.Bind(CLIENT_OPTIONS_SECTION, "VersionCheat", false);
        GodMode = Config.Bind(CLIENT_OPTIONS_SECTION, "GodMode", false);
        AutoRehost = Config.Bind(CLIENT_OPTIONS_SECTION, "AutoRehost", false);
    }

    private static void SetupLogger()
    {
        Logger = BepInEx.Logging.Logger.CreateLogSource("BHR");

        BHR.Logger.Enable();
        //BHR.Logger.Disable("NotifyRoles");
        BHR.Logger.Disable("SwitchSystem");
        BHR.Logger.Disable("ModNews");
        BHR.Logger.Disable("RpcSetNamePrivate");
        // BHR.Logger.Disable("SendRPC");
        BHR.Logger.Disable("KnowRoleTarget");
        if (!DebugModeManager.AmDebugger)
        {
            BHR.Logger.Disable("2018k");
            BHR.Logger.Disable("Github");
            //BHR.Logger.Disable("ReceiveRPC");
            BHR.Logger.Disable("SetRole");
            BHR.Logger.Disable("Info.Role");
            BHR.Logger.Disable("TaskState.Init");
            //BHR.Logger.Disable("Vote");
            //BHR.Logger.Disable("SendChat");
            BHR.Logger.Disable("SetName");
            //BHR.Logger.Disable("AssignRoles");
            //BHR.Logger.Disable("RepairSystem");
            //BHR.Logger.Disable("MurderPlayer");
            //BHR.Logger.Disable("CheckMurder");
            BHR.Logger.Disable("PlayerControl.RpcSetRole");
            BHR.Logger.Disable("SyncCustomSettings");
            BHR.Logger.Disable("NR");
            BHR.Logger.Disable("RpcSetName");
            BHR.Logger.Disable("CustomRpcSender");
            // BHR.Logger.Disable("KnowRoleTarget");
        }
        //BHR.Logger.isDetail = true;
    }

    private const string PRESET_NAME_OPTIONS_SECTION = "Preset Name Options";
    private const string OTHER_SECTION = "Other";
    private void BindConfigs()
    {
        Preset1 = Config.Bind(PRESET_NAME_OPTIONS_SECTION, "Preset1", "Preset_1");
        Preset2 = Config.Bind(PRESET_NAME_OPTIONS_SECTION, "Preset2", "Preset_2");
        Preset3 = Config.Bind(PRESET_NAME_OPTIONS_SECTION, "Preset3", "Preset_3");
        Preset4 = Config.Bind(PRESET_NAME_OPTIONS_SECTION, "Preset4", "Preset_4");
        Preset5 = Config.Bind(PRESET_NAME_OPTIONS_SECTION, "Preset5", "Preset_5");
        WebhookURL = Config.Bind(OTHER_SECTION, "WebhookURL", "none");
        BetaBuildURL = Config.Bind(OTHER_SECTION, "BetaBuildURL", "");
        MessageWait = Config.Bind(OTHER_SECTION, "MessageWait", 1);
        LastKillCooldown = Config.Bind(OTHER_SECTION, "LastKillCooldown", (float)30);
        LastShapeshifterCooldown = Config.Bind(OTHER_SECTION, "LastShapeshifterCooldown", (float)30);
        LastGuardianAngelCooldown = Config.Bind(OTHER_SECTION, "LastGuardianAngelCooldown", (float)35);
        PlayerSpawnTimeOutCooldown = Config.Bind(OTHER_SECTION, "PlayerSpawnTimeOutCooldown", (float)3);
    }

    private static void LogGitInfo()
    {
        BHR.Logger.Info($" {Application.version}", "Among Us Version");

        var handler = BHR.Logger.Handler("GitVersion");
        handler.Info($"{nameof(ThisAssembly.Git.BaseTag)}: {ThisAssembly.Git.BaseTag}");
        handler.Info($"{nameof(ThisAssembly.Git.Commit)}: {ThisAssembly.Git.Commit}");
        handler.Info($"{nameof(ThisAssembly.Git.Commits)}: {ThisAssembly.Git.Commits}");
        handler.Info($"{nameof(ThisAssembly.Git.IsDirty)}: {ThisAssembly.Git.IsDirty}");
        handler.Info($"{nameof(ThisAssembly.Git.Sha)}: {ThisAssembly.Git.Sha}");
        handler.Info($"{nameof(ThisAssembly.Git.Tag)}: {ThisAssembly.Git.Tag}");
    }

    public override void Load()
    {
        Instance = this;

        LoadClientOptions();


        if (!DebugModeManager.AmDebugger)
        {
            HorseMode.Value = false;
            // Disable Horse Mode since it cause client crash
        }

        SetupLogger();

        Coroutines = AddComponent<Coroutines>();
        Dispatcher = AddComponent<Dispatcher>();

        DebugKeyAuth = new HashAuth(DebugKeyHash, DebugKeySalt);

        DebugModeManager.Auth(DebugKeyAuth, DebugKeyInput.Value);

        BindConfigs();

        HasArgumentException = false;
        ExceptionMessage = "";

        LoadRoleClasses();
        LoadAddonClasses();
        LoadRoleColors(); //loads all the role colors from default and then tries to load custom colors if any.

        CustomWinnerHolder.Reset();
        Translator.Init();
        BanManager.Init();
        TemplateManager.Init();
        TagManager.Init();
        DevManager.Init();
        Cloud.Init();

        ChatCommands.LoadCommands();

        IRandom.SetInstance(new NetRandomWrapper());

        LogGitInfo();

        ClassInjector.RegisterTypeInIl2Cpp<ErrorText>();
        ClassInjector.RegisterTypeInIl2Cpp<OptionShower>();
        ClassInjector.RegisterTypeInIl2Cpp<MeetingHudPagingBehaviour>();
        ClassInjector.RegisterTypeInIl2Cpp<ShapeShifterPagingBehaviour>();
        ClassInjector.RegisterTypeInIl2Cpp<VitalsPagingBehaviour>();

        NormalGameOptionsV12.RecommendedImpostors = NormalGameOptionsV12.MaxImpostors = Enumerable.Repeat(128, 128).ToArray();
        NormalGameOptionsV12.MinPlayers = Enumerable.Repeat(4, 128).ToArray();
        HideNSeekGameOptionsV12.MinPlayers = Enumerable.Repeat(4, 128).ToArray();
        DisconnectPopup.ErrorMessages[DisconnectReasons.Hacking] = StringNames.ErrorHacking;

        Harmony.PatchAll(Assembly.GetExecutingAssembly());

        if (!OperatingSystem.IsAndroid())
        {
            if (DebugModeManager.AmDebugger) ConsoleManager.CreateConsole();
            else ConsoleManager.DetachConsole();

            // Harmony.PatchAll(typeof(TextBoxPatch));
        }

        FileHash = "drafting_2025_09_09";
        BHR.Logger.Msg("========= BHR loaded! =========", "Plugin Load");
    }
}
[Obfuscation(Exclude = true)]
public enum CustomRoles
{
    // Crewmate(Vanilla)
    Crewmate = 0,
    Engineer,
    GuardianAngel,
    Noisemaker,
    Scientist,
    Tracker,
    Detective,
    Judge,

    // Impostor(Vanilla)
    Impostor,
    Phantom,
    Shapeshifter,
    Viper,

    // Crewmate Vanilla Remakes
    CrewmateBHR,
    EngineerBHR,
    GuardianAngelBHR,
    NoisemakerBHR,
    ScientistBHR,
    TrackerBHR,
    DetectiveBHR,
    JudgeBHR,

    // Impostor Vanilla Remakes
    ImpostorBHR,
    PhantomBHR,
    ShapeshifterBHR,
    ViperBHR,

    // Impostor Ghost
    Bloodmoon,
    Minion,
    Possessor,

    //Impostor
    Abyssbringer,
    Anonymous,
    AntiAdminer,
    Arrogance,
    Bard,
    Blackmailer,
    Bomber,
    BountyHunter,
    Butcher,
    Camouflager,
    Chronomancer,
    Cleaner,
    Consigliere,
    Councillor,
    Crewpostor,
    CursedWolf,
    Dazzler,
    Deathpact,
    Devourer,
    Disperser,
    DollMaster,
    DoubleAgent,
    Eraser,
    Escapist,
    EvilGuesser,
    EvilHacker,
    EvilMini,
    EvilTracker,
    Exorcist,
    Fireworker,
    Gangster,
    Godfather,
    Greedy,
    Hangman,
    Inhibitor,
    Instigator,
    Kamikaze,
    KillingMachine,
    Lightning,
    Ludopath,
    Lurker,
    Mastermind,
    Mercenary,
    Miner,
    Morphling,
    Nemesis,
    Ninja,
    Parasite,
    Penguin,
    Pitfall,
    Puppeteer,
    QuickShooter,
    Refugee,
    RiftMaker,
    Saboteur,
    Scavenger,
    ShapeMaster,
    Sniper,
    SoulCatcher,
    Stealth,
    YinYanger,
    Swooper,
    TimeThief,
    Trapster,
    Trickster,
    Twister,
    Underdog,
    Undertaker,
    Vampire,
    Vindicator,
    Visionary,
    Warlock,
    Wildling,
    Witch,
    Zombie,

    //Crewmate Ghost
    Ghastly,
    Hawk,
    Warden,

    //Crewmate
    Car,
    Addict,
    Admirer,
    Alchemist,
    Altruist,
    Bastion,
    Benefactor,
    Bodyguard,
    Captain,
    Catalyst,
    Celebrity,
    Chameleon,
    ChiefOfPolice,
    Cleanser,
    CopyCat,
    Coroner,
    Crusader,
    Deceiver,
    Deputy,
    Forensic,
    Dictator,
    Doctor,
    Enigma,
    FortuneTeller,
    Grenadier,
    Goose,
    Guardian,
    GuessMaster,
    Inspector,
    Investigator,
    Jailer,
    Prosecutor,
    Keeper,
    Knight,
    LazyGuy,
    Lighter,
    Lookout,
    Marshall,
    Mayor,
    Mechanic,
    Medic,
    Medium,
    Merchant,
    Mole,
    Monarch,
    Mortician,
    NiceGuesser,
    NiceMini,
    Observer,
    Oracle,
    Overseer,
    Pacifist,
    President,
    Psychic,
    Randomizer,
    Requiter,
    Retributionist,
    Reverie,
    Sheriff,
    Snitch,
    Socialite,
    SpeedBooster,
    SpiritGuide,
    Spiritualist,
    Spy,
    SuperStar,
    Swapper,
    TaskManager,
    Telecommunication,
    TimeManager,
    TimeMaster,
    Tracefinder,
    Transporter,
    Ventguard,
    Veteran,
    Vigilante,
    Witness,

    //Neutral
    Agitater,
    Amnesiac,
    Apocalypse,
    Arsonist,
    Baker,
    Bandit,
    Berserker,
    BloodKnight,
    Collector,
    Cultist,
    Cupid,
    CursedSoul,
    Death,
    Demon,
    Doomsayer,
    Doppelganger,
    Executioner,
    Famine,
    Follower,
    Glitch,
    God,
    Hater,
    Huntsman,
    Imitator,
    Infectious,
    Innocent,
    Inquisitor,
    Jackal,
    Jester,
    Juggernaut,
    Lawyer,
    Lich,
    Maverick,
    Opportunist,
    Pariah,
    Pelican,
    Pestilence,
    Pickpocket,
    Pirate,
    Pixie,
    PlagueBearer,
    PlagueDoctor,
    Provocateur,
    PunchingBag,
    Pursuer,
    Pyromaniac,
    Quizmaster,
    Revenant,
    Revolutionist,
    Romantic,
    RuthlessRomantic,
    SchrodingersCat,
    Seeker,
    SerialKiller,
    Shaman,
    Shocker,
    Shroud,
    Sidekick,
    Solsticer,
    SoulCollector,
    Specter,
    Spiritcaller,
    Stalker,
    Starspawn,
    Sunnyboy,
    Taskinator,
    Terrorist,
    Traitor,
    Troller,
    Vector,
    VengefulRomantic,
    Virus,
    Vulture,
    War,
    Werewolf,
    Workaholic,
    Wraith,

    //Coven
    Coven,
    Conjurer,
    CovenLeader,
    Harvester,
    Dreamweaver,
    HexMaster,
    Illusionist,
    Jinx,
    Medusa,
    MoonDancer,
    Necromancer,
    Poisoner,
    PotionMaster,
    Ritualist,
    Sacrifist,
    Summoner,
    Summoned,
    Sorceress,
    VoodooMaster,

    //two-way camp
    Mini,

    //FFA
    Killer,

    //GM
    GM,

    // Speed run
    Runner,

    // Crewmate Ghost / vanilla SpiritGuide implementation.
    // EHR's corresponding CustomRoles enum value is 490.
    Influencer = 490,

    // New roles use reserved values so existing implicit role IDs do not shift.
    RCXD = 498,
    Stoner = 499,

    // Sub-role after 500
    NotAssigned = 500,

    // Add-ons
    Admired,
    Antidote,
    Autopsy,
    Avanger,
    Aware,
    Bait,
    Bewilder,
    Bloodthirst,
    Burst,
    Charmed,
    Circumvent,
    Cleansed,
    Clumsy,
    Contagious,
    Cyber,
    Diseased,
    DoubleShot,
    Eavesdropper,
    Egoist,
    Enchanted,
    Evader,
    EvilSpirit,
    Flash,
    Fool,
    Fragile,
    Ghoul,
    Glow,
    Gravestone,
    Guesser,
    Hurried,
    Infected,
    Influenced,
    Knighted,
    LastImpostor,
    Lazy,
    Lovers,
    Loyal,
    Lucky,
    Madmate,
    Mare,
    Rat,
    Rebirth,
    Mimic,
    Mundane,
    Narc,
    Necroview,
    Nimble,
    Oblivious,
    Oiiai,
    Onbound,
    Overclocked,
    Paranoia,
    Prohibited,
    Radar,
    Rainbow,
    Rascal,
    Reach,
    Rebound,
    Spurt,
    Recruit,
    Seer,
    Silent,
    Sleuth,
    Sloth,
    Soulless,
    Statue,
    Stubborn,
    Susceptible,
    Swift,
    Tiebreaker,
    Stealer,
    Torch,
    Trapper,
    Tricky,
    Tired,
    Unlucky,
    Unreportable, //disregarded
    VoidBallot,
    Watcher,
    Workhorse,
    Youtuber
}
//WinData
[Obfuscation(Exclude = true)]
public enum CustomWinner
{
    Draw = -1,
    Default = -2,
    None = -3,
    Error = -4,
    Neutrals = -5,
    Impostor = CustomRoles.Impostor,
    Crewmate = CustomRoles.Crewmate,
    Jester = CustomRoles.Jester,
    Terrorist = CustomRoles.Terrorist,
    Lovers = CustomRoles.Lovers,
    Executioner = CustomRoles.Executioner,
    Arsonist = CustomRoles.Arsonist,
    Pyromaniac = CustomRoles.Pyromaniac,
    Agitater = CustomRoles.Agitater,
    Revolutionist = CustomRoles.Revolutionist,
    Jackal = CustomRoles.Jackal,
    Sidekick = CustomRoles.Sidekick,
    God = CustomRoles.God,
    Vector = CustomRoles.Vector,
    Innocent = CustomRoles.Innocent,
    Inquisitor = CustomRoles.Inquisitor,
    Pelican = CustomRoles.Pelican,
    Youtuber = CustomRoles.Youtuber,
    Egoist = CustomRoles.Egoist,
    Demon = CustomRoles.Demon,
    Stalker = CustomRoles.Stalker,
    Workaholic = CustomRoles.Workaholic,
    Collector = CustomRoles.Collector,
    BloodKnight = CustomRoles.BloodKnight,
    Poisoner = CustomRoles.Poisoner,
    HexMaster = CustomRoles.HexMaster,
    Quizmaster = CustomRoles.Quizmaster,
    Cultist = CustomRoles.Cultist,
    Wraith = CustomRoles.Wraith,
    Bandit = CustomRoles.Bandit,
    Pirate = CustomRoles.Pirate,
    SerialKiller = CustomRoles.SerialKiller,
    Werewolf = CustomRoles.Werewolf,
    Necromancer = CustomRoles.Necromancer,
    Huntsman = CustomRoles.Huntsman,
    Juggernaut = CustomRoles.Juggernaut,
    Infectious = CustomRoles.Infectious,
    Virus = CustomRoles.Virus,
    Specter = CustomRoles.Specter,
    Jinx = CustomRoles.Jinx,
    CursedSoul = CustomRoles.CursedSoul,
    PotionMaster = CustomRoles.PotionMaster,
    Pickpocket = CustomRoles.Pickpocket,
    Traitor = CustomRoles.Traitor,
    Vulture = CustomRoles.Vulture,
    Medusa = CustomRoles.Medusa,
    Spiritcaller = CustomRoles.Spiritcaller,
    Glitch = CustomRoles.Glitch,
    PlagueDoctor = CustomRoles.PlagueDoctor,
    PunchingBag = CustomRoles.PunchingBag,
    Doomsayer = CustomRoles.Doomsayer,
    Shroud = CustomRoles.Shroud,
    Seeker = CustomRoles.Seeker,
    SoulCollector = CustomRoles.SoulCollector,
    RuthlessRomantic = CustomRoles.RuthlessRomantic,
    NiceMini = CustomRoles.Mini,
    Doppelganger = CustomRoles.Doppelganger,
    Solsticer = CustomRoles.Solsticer,
    Shocker = CustomRoles.Shocker,
    Apocalypse = CustomRoles.Apocalypse,
    Coven = CustomRoles.Coven,
}
[Obfuscation(Exclude = true)]
public enum AdditionalWinners
{
    None = -1,
    NeutralPariah = CustomRoles.Pariah,
    Lovers = CustomRoles.Lovers,
    Cupid = CustomRoles.Cupid,
    Opportunist = CustomRoles.Opportunist,
    Summoned = CustomRoles.Summoned,
    Randomizer = CustomRoles.Randomizer,
    Executioner = CustomRoles.Executioner,
    Lawyer = CustomRoles.Lawyer,
    Hater = CustomRoles.Hater,
    Provocateur = CustomRoles.Provocateur,
    Sunnyboy = CustomRoles.Sunnyboy,
    Follower = CustomRoles.Follower,
    Romantic = CustomRoles.Romantic,
    VengefulRomantic = CustomRoles.VengefulRomantic,
    RuthlessRomantic = CustomRoles.RuthlessRomantic,
    Jackal = CustomRoles.Jackal,
    Sidekick = CustomRoles.Sidekick,
    Pursuer = CustomRoles.Pursuer,
    Specter = CustomRoles.Specter,
    Maverick = CustomRoles.Maverick,
    Shaman = CustomRoles.Shaman,
    Pixie = CustomRoles.Pixie,
    Quizmaster = CustomRoles.Quizmaster,
    SchrodingersCat = CustomRoles.SchrodingersCat,
    Troller = CustomRoles.Troller,
}
[Obfuscation(Exclude = true)]
public enum SuffixModes
{
    None = 0,
    BHR,
    Streaming,
    Recording,
    RoomHost,
    OriginalName,
    DoNotKillMe,
    NoAndroidPlz,
    AutoHost
}
[Obfuscation(Exclude = true)]
public enum VoteMode
{
    Default,
    Suicide,
    SelfVote,
    Skip
}
[Obfuscation(Exclude = true)]
public enum TieMode
{
    Default,
    All,
    Random
}

[Obfuscation(Exclude = true, Feature = "renaming", ApplyToMembers = true)]
public class Coroutines : MonoBehaviour
{
}
