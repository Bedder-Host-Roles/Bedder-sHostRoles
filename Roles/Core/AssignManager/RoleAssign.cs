using AmongUs.GameOptions;
using BHR.Modules;
using BHR.Roles.Crewmate;
using BHR.Roles.Double;
using BHR.Roles.Impostor;
using BHR.Roles.Neutral;

namespace BHR.Roles.Core.AssignManager;

public class RoleAssign
{
    public static Dictionary<byte, CustomRoles> SetRoles = [];
    public static Dictionary<byte, CustomRoles> RoleResult = [];
    public static Dictionary<byte, CustomRoles> PrevRoleResult = [];
    public static Dictionary<byte, int> PrevRolePreventAttempts = [];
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

    private sealed class ImpostorRoleAssignmentState
    {
        public Dictionary<RoleAssignType, List<RoleAssignInfo>> Roles = [];
        public int PlayerCount;
        public int MaxImpostorCount;
        public int ReadyRoleCount;
        public int ReadyImpostorCount;
        public List<CustomRoles> FinalRolesList = [];
        public Dictionary<CustomRoles, int> PreventPreviousRoleAttempts = [];
        public RoleAssignInfo[] RoleCounts = [];
    }

    public static void GetNeutralCounts(int NKmaxOpt, int NKminOpt, int NNKmaxOpt, int NNKminOpt, int NAmaxOpt, int NAminOpt, ref int ResultNKnum, ref int ResultNNKnum, ref int ResultNAnum)
    {
        var rd = IRandom.Instance;

        if (NNKmaxOpt > 0 && NNKmaxOpt >= NNKminOpt)
        {
            ResultNNKnum = rd.Next(NNKminOpt, NNKmaxOpt + 1);
        }

        if (NKmaxOpt > 0 && NKmaxOpt >= NKminOpt)
        {
            ResultNKnum = rd.Next(NKminOpt, NKmaxOpt + 1);
        }

        if (NAmaxOpt > 0 && NAmaxOpt >= NAminOpt)
        {
            ResultNAnum = rd.Next(NAminOpt, NAmaxOpt + 1);
        }
    }
    public static void GetCovenCounts(int CVmaxOpt, int CVminOpt, ref int ResultCVnum)
    {
        var rd = IRandom.Instance;

        if (CVmaxOpt > 0 && CVmaxOpt >= CVminOpt)
        {
            ResultCVnum = rd.Next(CVminOpt, CVmaxOpt + 1);
        }
    }

    public static void GetImpCounts(int ImpmaxOpt, int ImpminOpt, ref int ResultImpnum)
    {
        if (!Options.UseVariableImp.GetBool())
        {
            ResultImpnum = Main.RealOptionsData.GetInt(Int32OptionNames.NumImpostors);
            return;
        }
        var rd = IRandom.Instance;

        if (ImpmaxOpt > 0 && ImpmaxOpt >= ImpminOpt)
        {
            ResultImpnum = rd.Next(ImpminOpt, ImpmaxOpt + 1);
        }
    }

    private static bool AssignImpostorRoles(ImpostorRoleAssignmentState state)
    {
        List<CustomRoles> alwaysRoles = [];
        List<CustomRoles> chanceRoles = [];
        for (int i = 0; i < state.Roles[RoleAssignType.Impostor].Count; i++)
        {
            RoleAssignInfo item = state.Roles[RoleAssignType.Impostor][i];

            if (item.SpawnChance == 100)
            {
                for (int j = 0; j < item.MaxCount; j++)
                {
                    if (RemoveHostAssignedRole(item.Role)) continue;
                    alwaysRoles.Add(item.Role);
                }
            }
            else
            {
                for (int k = 0; k < item.MaxCount; k++)
                {
                    if (RemoveHostAssignedRole(item.Role)) continue;

                    for (int j = 0; j < item.SpawnChance / 5; j++)
                    {
                        chanceRoles.Add(item.Role);
                    }
                }
            }
        }

        RoleAssignInfo[] roleCounts = alwaysRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role)).ToArray()
            .AddRangeToArray(chanceRoles.Distinct().Select(role => FindRoleAssignInfo(state.Roles, role)).ToArray());
        state.RoleCounts = roleCounts;

        if (state.ReadyImpostorCount < state.MaxImpostorCount)
        {
            while (alwaysRoles.Any())
            {
                var selected = alwaysRoles.RandomElement();
                var info = roleCounts.FirstOrDefault(x => x.Role == selected);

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

        if (state.ReadyRoleCount < state.PlayerCount && state.ReadyImpostorCount < state.MaxImpostorCount)
        {
            while (chanceRoles.Any())
            {
                var selected = chanceRoles.RandomElement();
                var info = roleCounts.FirstOrDefault(x => x.Role == selected);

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

    private static bool RemoveHostAssignedRole(CustomRoles role)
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
        int playerCount = Main.AllAlivePlayerControls.Count;
        int optImpNum = 0;
        int optNonNeutralKillingNum = 0;
        int optNeutralKillingNum = 0;
        int optNeutralApocalypseNum = 0;
        int optCovenNum = 0;

        GetNeutralCounts(Options.NeutralKillingRolesMaxPlayer.GetInt(), Options.NeutralKillingRolesMinPlayer.GetInt(), Options.NonNeutralKillingRolesMaxPlayer.GetInt(), Options.NonNeutralKillingRolesMinPlayer.GetInt(), Options.NeutralApocalypseRolesMaxPlayer.GetInt(), Options.NeutralApocalypseRolesMinPlayer.GetInt(), ref optNeutralKillingNum, ref optNonNeutralKillingNum, ref optNeutralApocalypseNum);
        GetCovenCounts(Options.CovenRolesMaxPlayer.GetInt(), Options.CovenRolesMinPlayer.GetInt(), ref optCovenNum);
        GetImpCounts(Options.ImpRolesMaxPlayer.GetInt(), Options.ImpRolesMinPlayer.GetInt(), ref optImpNum);

        int readyRoleNum = 0;
        int readyImpNum = 0;
        int readyNonNeutralKillingNum = 0;
        int readyNeutralKillingNum = 0;
        int readyNeutralApocalypseNum = 0;
        int readyCovenNum = 0;

        List<CustomRoles> FinalRolesList = [];
        Dictionary<CustomRoles, int> PreventPrevRolesAttempts = [];

        foreach (var role in PrevRoleResult.Values)
        {
            PreventPrevRolesAttempts.TryAdd(role, 0);
        }

        Dictionary<RoleAssignType, List<RoleAssignInfo>> Roles = BuildRoleOptions();

        foreach (var id in SetRoles.Keys.Where(id => Utils.GetPlayerById(id) == null).ToArray()) SetRoles.Remove(id);

        //if (Roles[RoleAssignType.Impostor].Count == 0 && !SetRoles.Values.Any(x => x.IsImpostor()))
        //{
        //    Roles[RoleAssignType.Impostor].Add(new(CustomRoles.ImpostorBHR, 100, optImpNum));
        //    Logger.Warn("Adding Vanilla Impostor", "CustomRoleSelector");
        //}

        Logger.Info($"Number of NKs: {optNeutralKillingNum}, Number of NonNKs: {optNonNeutralKillingNum}", "NeutralNum");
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

        Roles[RoleAssignType.Impostor] = Roles[RoleAssignType.Impostor].Shuffle(rd).Shuffle(rd).Take(optImpNum).ToList();
        Roles[RoleAssignType.NeutralKilling] = Roles[RoleAssignType.NeutralKilling].Shuffle(rd).Shuffle(rd).Take(optNeutralKillingNum).ToList();
        Roles[RoleAssignType.NeutralApocalypse] = Roles[RoleAssignType.NeutralApocalypse].Shuffle(rd).Shuffle(rd).Take(optNeutralApocalypseNum).ToList();
        Roles[RoleAssignType.NonKillingNeutral] = Roles[RoleAssignType.NonKillingNeutral].Shuffle(rd).Shuffle(rd).Take(optNonNeutralKillingNum).ToList();
        Roles[RoleAssignType.Coven] = Roles[RoleAssignType.Coven].Shuffle(rd).Shuffle(rd).Take(optCovenNum).ToList();
        Roles[RoleAssignType.Crewmate] = Roles[RoleAssignType.Crewmate].Shuffle(rd).Shuffle(rd).Take(playerCount).ToList();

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
                readyImpNum++;
            }
            else if (item.Value.IsNK())
            {
                Roles[RoleAssignType.NeutralKilling].Where(x => x.Role == item.Value).Do(x => x.AssignedCount++);
                readyNeutralKillingNum++;
            }
            else if (item.Value.IsNA())
            {
                Roles[RoleAssignType.NeutralApocalypse].Where(x => x.Role == item.Value).Do(x => x.AssignedCount++);
                readyNeutralApocalypseNum++;
            }
            else if (item.Value.IsCoven())
            {
                Roles[RoleAssignType.Coven].Where(x => x.Role == item.Value).Do(x => x.AssignedCount++);
                readyCovenNum++;
            }
            else if (item.Value.IsNonNK())
            {
                Roles[RoleAssignType.NonKillingNeutral].Where(x => x.Role == item.Value).Do(x => x.AssignedCount++);
                readyNonNeutralKillingNum++;
            }

            //readyRoleNum++;

            Logger.Warn($"Pre-Set Role Assigned: {pc.GetRealName()} => {item.Value}", "RoleAssign");
        }

        RoleAssignInfo[] Imps;
        RoleAssignInfo[] NNKs = [];
        RoleAssignInfo[] NKs = [];
        RoleAssignInfo[] NAs = [];
        RoleAssignInfo[] Covs = [];
        RoleAssignInfo[] Crews = [];

        List<RoleAssignType> KillingFractions = [];

        bool spawnNK = false;
        bool spawnNA = false;
        bool spawnCoven = false;

        if (Roles[RoleAssignType.NeutralKilling].Count > 0)
        {
            KillingFractions.Add(RoleAssignType.NeutralKilling);
        }
        if (Roles[RoleAssignType.NeutralApocalypse].Count > 0)
        {
            KillingFractions.Add(RoleAssignType.NeutralApocalypse);
        }
        if (Roles[RoleAssignType.Coven].Count > 0)
        {
            KillingFractions.Add(RoleAssignType.Coven);
        }

        var randomType = Options.SpawnOneRandomKillingFraction.GetBool()
            ? KillingFractions.RandomElement() : RoleAssignType.None;

        switch (randomType)
        {
            case RoleAssignType.NeutralKilling:
                spawnNK = true;
                break;
            case RoleAssignType.NeutralApocalypse:
                spawnNA = true;
                break;
            case RoleAssignType.Coven:
                spawnCoven = true;
                break;
            default:
                spawnNK = true;
                spawnNA = true;
                spawnCoven = true;
                break;
        }

        Logger.Info($"Spawn NK: {spawnNK}, Spawn NA: {spawnNA}, Spawn Coven: {spawnCoven}", "SpawnKillingFractions");

        playerCount = AllPlayers.Count;

        // Impostor Roles
        var impostorState = new ImpostorRoleAssignmentState
        {
            Roles = Roles,
            PlayerCount = playerCount,
            MaxImpostorCount = optImpNum,
            ReadyRoleCount = readyRoleNum,
            ReadyImpostorCount = readyImpNum,
            FinalRolesList = FinalRolesList,
            PreventPreviousRoleAttempts = PreventPrevRolesAttempts
        };
        bool continueAssignment = AssignImpostorRoles(impostorState);
        Imps = impostorState.RoleCounts;
        readyRoleNum = impostorState.ReadyRoleCount;
        if (!continueAssignment) goto EndOfAssign;

        // Neutral Roles
        {
            // Neutral Non-Killing Roles
            {
                List<CustomRoles> AlwaysNonNKRoles = [];
                List<CustomRoles> ChanceNonNKRoles = [];
                for (int i = 0; i < Roles[RoleAssignType.NonKillingNeutral].Count; i++)
                {
                    RoleAssignInfo item = Roles[RoleAssignType.NonKillingNeutral][i];

                    if (item.SpawnChance == 100)
                    {
                        for (int j = 0; j < item.MaxCount; j++)
                        {
                            // Don't add if Host has assigned this role by using '/up'
                            if (SetRoles.ContainsValue(item.Role))
                            {
                                var playerId = SetRoles.FirstOrDefault(x => x.Value == item.Role).Key;
                                SetRoles.Remove(playerId);
                                continue;
                            }

                            AlwaysNonNKRoles.Add(item.Role);
                        }
                    }
                    else
                    {
                        // Add 'MaxCount' (1) times
                        for (int k = 0; k < item.MaxCount; k++)
                        {
                            // Don't add if Host has assigned this role by using '/up'
                            if (SetRoles.ContainsValue(item.Role))
                            {
                                var playerId = SetRoles.FirstOrDefault(x => x.Value == item.Role).Key;
                                SetRoles.Remove(playerId);
                                continue;
                            }

                            // Make "Spawn Chance ÷ 5 = x" (Example: 65 ÷ 5 = 13)
                            for (int j = 0; j < item.SpawnChance / 5; j++)
                            {
                                // Add Non-NK roles 'x' times (13)
                                ChanceNonNKRoles.Add(item.Role);
                            }
                        }
                    }
                }

                RoleAssignInfo[] NonNKRoleCounts = AlwaysNonNKRoles.Distinct().Select(GetAssignInfo).ToArray().AddRangeToArray([.. ChanceNonNKRoles.Distinct().Select(GetAssignInfo)]);
                NNKs = NonNKRoleCounts;

                // Assign roles set to 100%
                if (readyNonNeutralKillingNum < optNonNeutralKillingNum)
                {
                    while (AlwaysNonNKRoles.Any() && optNonNeutralKillingNum > 0)
                    {
                        var selected = AlwaysNonNKRoles.RandomElement();
                        var info = NonNKRoleCounts.FirstOrDefault(x => x.Role == selected);
                        if (PreventPrevRolesAttempts.ContainsKey(selected))
                        {
                            if (++PreventPrevRolesAttempts[selected] >= PREVENT_REPEAT_STR)
                                PreventPrevRolesAttempts.Remove(selected);
                            continue;
                        }
                        AlwaysNonNKRoles.Remove(selected);
                        if (info.AssignedCount >= info.MaxCount) continue;

                        FinalRolesList.Add(selected);
                        info.AssignedCount++;
                        readyRoleNum++;
                        readyNonNeutralKillingNum++;

                        NNKs = NonNKRoleCounts;

                        if (readyRoleNum >= playerCount) goto EndOfAssign;
                        if (readyNonNeutralKillingNum >= optNonNeutralKillingNum) break;
                    }
                }

                // Assign other roles when needed
                if (readyRoleNum < playerCount && readyNonNeutralKillingNum < optNonNeutralKillingNum)
                {
                    while (ChanceNonNKRoles.Any() && optNonNeutralKillingNum > 0)
                    {
                        var selected = ChanceNonNKRoles.RandomElement();
                        var info = NonNKRoleCounts.FirstOrDefault(x => x.Role == selected);
                        if (PreventPrevRolesAttempts.ContainsKey(selected))
                        {
                            if (++PreventPrevRolesAttempts[selected] >= PREVENT_REPEAT_STR)
                                PreventPrevRolesAttempts.Remove(selected);
                            continue;
                        }
                        // Remove 'x' times
                        for (int j = 0; j < info.SpawnChance / 5; j++)
                            ChanceNonNKRoles.Remove(selected);

                        FinalRolesList.Add(selected);
                        info.AssignedCount++;
                        readyRoleNum++;
                        readyNonNeutralKillingNum++;

                        NNKs = NonNKRoleCounts;

                        if (info.AssignedCount >= info.MaxCount)
                            while (ChanceNonNKRoles.Contains(selected))
                                ChanceNonNKRoles.Remove(selected);

                        if (readyRoleNum >= playerCount) goto EndOfAssign;
                        if (readyNonNeutralKillingNum >= optNonNeutralKillingNum) break;
                    }
                }
            }

            // Neutral Killing Roles
            if (spawnNK)
            {
                List<CustomRoles> AlwaysNKRoles = [];
                List<CustomRoles> ChanceNKRoles = [];
                for (int i = 0; i < Roles[RoleAssignType.NeutralKilling].Count; i++)
                {
                    RoleAssignInfo item = Roles[RoleAssignType.NeutralKilling][i];

                    if (item.SpawnChance == 100)
                    {
                        for (int j = 0; j < item.MaxCount; j++)
                        {
                            // Don't add if Host has assigned this role by using '/up'
                            if (SetRoles.ContainsValue(item.Role))
                            {
                                var playerId = SetRoles.FirstOrDefault(x => x.Value == item.Role).Key;
                                SetRoles.Remove(playerId);
                                continue;
                            }

                            AlwaysNKRoles.Add(item.Role);
                        }
                    }
                    else
                    {
                        // Add 'MaxCount' (1) times
                        for (int k = 0; k < item.MaxCount; k++)
                        {
                            // Don't add if Host has assigned this role by using '/up'
                            if (SetRoles.ContainsValue(item.Role))
                            {
                                var playerId = SetRoles.FirstOrDefault(x => x.Value == item.Role).Key;
                                SetRoles.Remove(playerId);
                                continue;
                            }

                            // Make "Spawn Chance ÷ 5 = x" (Example: 65 ÷ 5 = 13)
                            for (int j = 0; j < item.SpawnChance / 5; j++)
                            {
                                // Add NK roles 'x' times (13)
                                ChanceNKRoles.Add(item.Role);
                            }
                        }
                    }
                }

                RoleAssignInfo[] NKRoleCounts = AlwaysNKRoles.Distinct().Select(GetAssignInfo).ToArray().AddRangeToArray([.. ChanceNKRoles.Distinct().Select(GetAssignInfo)]);
                NKs = NKRoleCounts;

                // Assign roles set to 100%
                if (readyNeutralKillingNum < optNeutralKillingNum)
                {
                    while (AlwaysNKRoles.Any() && optNeutralKillingNum > 0)
                    {
                        var selected = AlwaysNKRoles.RandomElement();
                        var info = NKRoleCounts.FirstOrDefault(x => x.Role == selected);
                        if (PreventPrevRolesAttempts.ContainsKey(selected))
                        {
                            if (++PreventPrevRolesAttempts[selected] >= PREVENT_REPEAT_STR)
                                PreventPrevRolesAttempts.Remove(selected);
                            continue;
                        }
                        AlwaysNKRoles.Remove(selected);
                        if (info.AssignedCount >= info.MaxCount) continue;

                        FinalRolesList.Add(selected);
                        info.AssignedCount++;
                        readyRoleNum++;
                        readyNeutralKillingNum++;

                        NKs = NKRoleCounts;

                        if (readyRoleNum >= playerCount) goto EndOfAssign;
                        if (readyNeutralKillingNum >= optNeutralKillingNum) break;
                    }
                }

                // Assign other roles when needed
                if (readyRoleNum < playerCount && readyNeutralKillingNum < optNeutralKillingNum)
                {
                    while (ChanceNKRoles.Any() && optNeutralKillingNum > 0)
                    {
                        var selected = ChanceNKRoles.RandomElement();
                        var info = NKRoleCounts.FirstOrDefault(x => x.Role == selected);
                        if (PreventPrevRolesAttempts.ContainsKey(selected))
                        {
                            if (++PreventPrevRolesAttempts[selected] >= PREVENT_REPEAT_STR)
                                PreventPrevRolesAttempts.Remove(selected);
                            continue;
                        }
                        // Remove 'x' times
                        for (int j = 0; j < info.SpawnChance / 5; j++)
                            ChanceNKRoles.Remove(selected);

                        FinalRolesList.Add(selected);
                        info.AssignedCount++;
                        readyRoleNum++;
                        readyNeutralKillingNum++;

                        NKs = NKRoleCounts;

                        if (info.AssignedCount >= info.MaxCount) while (ChanceNKRoles.Contains(selected)) ChanceNKRoles.Remove(selected);

                        if (readyRoleNum >= playerCount) goto EndOfAssign;
                        if (readyNeutralKillingNum >= optNeutralKillingNum) break;
                    }
                }
            }

            // Neutral Apocalypse Roles
            if (spawnNA)
            {
                List<CustomRoles> AlwaysNARoles = [];
                List<CustomRoles> ChanceNARoles = [];
                for (int i = 0; i < Roles[RoleAssignType.NeutralApocalypse].Count; i++)
                {
                    RoleAssignInfo item = Roles[RoleAssignType.NeutralApocalypse][i];

                    if (item.SpawnChance == 100)
                    {
                        for (int j = 0; j < item.MaxCount; j++)
                        {
                            // Don't add if Host has assigned this role by using '/up'
                            if (SetRoles.ContainsValue(item.Role))
                            {
                                var playerId = SetRoles.FirstOrDefault(x => x.Value == item.Role).Key;
                                SetRoles.Remove(playerId);
                                continue;
                            }

                            AlwaysNARoles.Add(item.Role);
                        }
                    }
                    else
                    {
                        // Add 'MaxCount' (1) times
                        for (int k = 0; k < item.MaxCount; k++)
                        {
                            // Don't add if Host has assigned this role by using '/up'
                            if (SetRoles.ContainsValue(item.Role))
                            {
                                var playerId = SetRoles.FirstOrDefault(x => x.Value == item.Role).Key;
                                SetRoles.Remove(playerId);
                                continue;
                            }

                            // Make "Spawn Chance ÷ 5 = x" (Example: 65 ÷ 5 = 13)
                            for (int j = 0; j < item.SpawnChance / 5; j++)
                            {
                                // Add NA roles 'x' times (13)
                                ChanceNARoles.Add(item.Role);
                            }
                        }
                    }
                }

                RoleAssignInfo[] NARoleCounts = AlwaysNARoles.Distinct().Select(GetAssignInfo).ToArray().AddRangeToArray(ChanceNARoles.Distinct().Select(GetAssignInfo).ToArray());
                NAs = NARoleCounts;

                // Assign roles set to 100%
                if (readyNeutralApocalypseNum < optNeutralApocalypseNum)
                {
                    while (AlwaysNARoles.Any() && optNeutralApocalypseNum > 0)
                    {
                        var selected = AlwaysNARoles[rd.Next(0, AlwaysNARoles.Count)];
                        var info = NARoleCounts.FirstOrDefault(x => x.Role == selected);
                        if (PreventPrevRolesAttempts.ContainsKey(selected))
                        {
                            if (++PreventPrevRolesAttempts[selected] >= PREVENT_REPEAT_STR)
                                PreventPrevRolesAttempts.Remove(selected);
                            continue;
                        }
                        AlwaysNARoles.Remove(selected);
                        if (info.AssignedCount >= info.MaxCount) continue;

                        FinalRolesList.Add(selected);
                        info.AssignedCount++;
                        readyRoleNum++;
                        readyNeutralApocalypseNum++;

                        NAs = NARoleCounts;

                        if (readyRoleNum >= playerCount) goto EndOfAssign;
                        if (readyNeutralApocalypseNum >= optNeutralApocalypseNum) break;
                    }
                }

                // Assign other roles when needed
                if (readyRoleNum < playerCount && readyNeutralApocalypseNum < optNeutralApocalypseNum)
                {
                    while (ChanceNARoles.Any() && optNeutralApocalypseNum > 0)
                    {
                        var selectesItem = rd.Next(0, ChanceNARoles.Count);
                        var selected = ChanceNARoles[selectesItem];
                        var info = NARoleCounts.FirstOrDefault(x => x.Role == selected);

                        if (PreventPrevRolesAttempts.ContainsKey(selected))
                        {
                            if (++PreventPrevRolesAttempts[selected] >= PREVENT_REPEAT_STR)
                                PreventPrevRolesAttempts.Remove(selected);
                            continue;
                        }
                        // Remove 'x' times
                        for (int j = 0; j < info.SpawnChance / 5; j++)
                            ChanceNARoles.Remove(selected);

                        FinalRolesList.Add(selected);
                        info.AssignedCount++;
                        readyRoleNum++;
                        readyNeutralApocalypseNum++;

                        NAs = NARoleCounts;

                        if (info.AssignedCount >= info.MaxCount) while (ChanceNARoles.Contains(selected)) ChanceNARoles.Remove(selected);

                        if (readyRoleNum >= playerCount) goto EndOfAssign;
                        if (readyNeutralApocalypseNum >= optNeutralApocalypseNum) break;
                    }
                }
            }
        }

        // Coven Roles
        {
            if (spawnCoven)
            {
                List<CustomRoles> AlwaysCVRoles = [];
                List<CustomRoles> ChanceCVRoles = [];
                for (int i = 0; i < Roles[RoleAssignType.Coven].Count; i++)
                {
                    RoleAssignInfo item = Roles[RoleAssignType.Coven][i];

                    if (item.SpawnChance == 100)
                    {
                        for (int j = 0; j < item.MaxCount; j++)
                        {
                            // Don't add if Host has assigned this role by using '/up'
                            if (SetRoles.ContainsValue(item.Role))
                            {
                                var playerId = SetRoles.FirstOrDefault(x => x.Value == item.Role).Key;
                                SetRoles.Remove(playerId);
                                continue;
                            }

                            AlwaysCVRoles.Add(item.Role);
                        }
                    }
                    else
                    {
                        // Add 'MaxCount' (1) times
                        for (int k = 0; k < item.MaxCount; k++)
                        {
                            // Don't add if Host has assigned this role by using '/up'
                            if (SetRoles.ContainsValue(item.Role))
                            {
                                var playerId = SetRoles.FirstOrDefault(x => x.Value == item.Role).Key;
                                SetRoles.Remove(playerId);
                                continue;
                            }

                            // Make "Spawn Chance ÷ 5 = x" (Example: 65 ÷ 5 = 13)
                            for (int j = 0; j < item.SpawnChance / 5; j++)
                            {
                                // Add coven roles 'x' times (13)
                                ChanceCVRoles.Add(item.Role);
                            }
                        }
                    }
                }

                RoleAssignInfo[] CVRoleCounts = AlwaysCVRoles.Distinct().Select(GetAssignInfo).ToArray().AddRangeToArray([.. ChanceCVRoles.Distinct().Select(GetAssignInfo)]);
                Covs = CVRoleCounts;

                // Assign roles set to 100%
                if (readyCovenNum < optCovenNum)
                {
                    while (AlwaysCVRoles.Any() && optCovenNum > 0)
                    {
                        var selected = AlwaysCVRoles[rd.Next(0, AlwaysCVRoles.Count)];
                        var info = CVRoleCounts.FirstOrDefault(x => x.Role == selected);
                        if (PreventPrevRolesAttempts.ContainsKey(selected))
                        {
                            if (++PreventPrevRolesAttempts[selected] >= PREVENT_REPEAT_STR)
                                PreventPrevRolesAttempts.Remove(selected);
                            continue;
                        }
                        AlwaysCVRoles.Remove(selected);
                        if (info.AssignedCount >= info.MaxCount) continue;

                        FinalRolesList.Add(selected);
                        info.AssignedCount++;
                        readyRoleNum++;
                        readyCovenNum++;

                        Covs = CVRoleCounts;

                        if (readyRoleNum >= playerCount) goto EndOfAssign;
                        if (readyCovenNum >= optCovenNum) break;
                    }
                }

                // Assign other roles when needed
                if (readyRoleNum < playerCount && readyCovenNum < optCovenNum)
                {
                    while (ChanceCVRoles.Any() && optCovenNum > 0)
                    {
                        var selectesItem = rd.Next(0, ChanceCVRoles.Count);
                        var selected = ChanceCVRoles[selectesItem];
                        var info = CVRoleCounts.FirstOrDefault(x => x.Role == selected);
                        if (PreventPrevRolesAttempts.ContainsKey(selected))
                        {
                            if (++PreventPrevRolesAttempts[selected] >= PREVENT_REPEAT_STR)
                                PreventPrevRolesAttempts.Remove(selected);
                            continue;
                        }
                        // Remove 'x' times
                        for (int j = 0; j < info.SpawnChance / 5; j++)
                            ChanceCVRoles.Remove(selected);

                        FinalRolesList.Add(selected);
                        info.AssignedCount++;
                        readyRoleNum++;
                        readyCovenNum++;

                        Covs = CVRoleCounts;

                        if (info.AssignedCount >= info.MaxCount)
                            while (ChanceCVRoles.Contains(selected))
                                ChanceCVRoles.Remove(selected);

                        if (readyRoleNum >= playerCount) goto EndOfAssign;
                        if (readyCovenNum >= optCovenNum) break;
                    }
                }
            }
        }

        // Crewmate Roles
        {
            List<CustomRoles> AlwaysCrewRoles = [];
            List<CustomRoles> ChanceCrewRoles = [];
            for (int i = 0; i < Roles[RoleAssignType.Crewmate].Count; i++)
            {
                RoleAssignInfo item = Roles[RoleAssignType.Crewmate][i];

                if (item.SpawnChance == 100)
                {
                    for (int j = 0; j < item.MaxCount; j++)
                    {
                        // Don't add if Host has assigned this role by using '/up'
                        if (SetRoles.ContainsValue(item.Role))
                        {
                            var playerId = SetRoles.FirstOrDefault(x => x.Value == item.Role).Key;
                            SetRoles.Remove(playerId);
                            continue;
                        }

                        AlwaysCrewRoles.Add(item.Role);
                    }
                }
                else
                {
                    // Add 'MaxCount' (1) times
                    for (int k = 0; k < item.MaxCount; k++)
                    {
                        // Don't add if Host has assigned this role by using '/up'
                        if (SetRoles.ContainsValue(item.Role))
                        {
                            var playerId = SetRoles.FirstOrDefault(x => x.Value == item.Role).Key;
                            SetRoles.Remove(playerId);
                            continue;
                        }

                        // Make "Spawn Chance ÷ 5 = x" (Example: 65 ÷ 5 = 13)
                        for (int j = 0; j < item.SpawnChance / 5; j++)
                        {
                            // Add Crew roles 'x' times (13)
                            ChanceCrewRoles.Add(item.Role);
                        }
                    }
                }
            }

            RoleAssignInfo[] CrewRoleCounts = AlwaysCrewRoles.Distinct().Select(GetAssignInfo).ToArray().AddRangeToArray([.. ChanceCrewRoles.Distinct().Select(GetAssignInfo)]);
            Crews = CrewRoleCounts;

            // Assign roles set to 100%
            if (readyRoleNum < playerCount)
            {
                while (AlwaysCrewRoles.Any())
                {
                    var selected = AlwaysCrewRoles.RandomElement();
                    var info = CrewRoleCounts.FirstOrDefault(x => x.Role == selected);
                    if (PreventPrevRolesAttempts.ContainsKey(selected))
                    {
                        if (++PreventPrevRolesAttempts[selected] >= PREVENT_REPEAT_STR)
                            PreventPrevRolesAttempts.Remove(selected);
                        continue;
                    }
                    AlwaysCrewRoles.Remove(selected);
                    if (info.AssignedCount >= info.MaxCount) continue;

                    FinalRolesList.Add(selected);
                    info.AssignedCount++;
                    readyRoleNum++;

                    Crews = CrewRoleCounts;

                    if (readyRoleNum >= playerCount) goto EndOfAssign;
                }
            }

            // Assign other roles when needed
            if (readyRoleNum < playerCount)
            {
                while (ChanceCrewRoles.Any())
                {
                    var selected = ChanceCrewRoles.RandomElement();
                    var info = CrewRoleCounts.FirstOrDefault(x => x.Role == selected);
                    if (PreventPrevRolesAttempts.ContainsKey(selected))
                    {
                        if (++PreventPrevRolesAttempts[selected] >= PREVENT_REPEAT_STR)
                            PreventPrevRolesAttempts.Remove(selected);
                        continue;
                    }
                    // Remove 'x' times
                    for (int j = 0; j < info.SpawnChance / 5; j++)
                        ChanceCrewRoles.Remove(selected);

                    FinalRolesList.Add(selected);
                    info.AssignedCount++;
                    readyRoleNum++;

                    Crews = CrewRoleCounts;

                    if (info.AssignedCount >= info.MaxCount) while (ChanceCrewRoles.Contains(selected)) ChanceCrewRoles.Remove(selected);

                    if (readyRoleNum >= playerCount) goto EndOfAssign;
                }
            }
        }

    EndOfAssign:

        if (Imps.Any()) Logger.Info(string.Join(", ", Imps.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "ImpRoleResult");
        if (NNKs.Any()) Logger.Info(string.Join(", ", NNKs.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "NNKRoleResult");
        if (NKs.Any()) Logger.Info(string.Join(", ", NKs.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "NKRoleResult");
        if (NAs.Any()) Logger.Info(string.Join(", ", NAs.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "NARoleResult");
        if (Covs.Any()) Logger.Info(string.Join(", ", Covs.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "CovRoleResult");
        if (Crews.Any()) Logger.Info(string.Join(", ", Crews.Select(x => $"{x.Role} - {x.AssignedCount}/{x.MaxCount} ({x.SpawnChance}%)")), "CrewRoleResult");

        if (!Options.DisableHiddenRoles.GetBool())
        {
            while (Sunnyboy.CheckSpawn() && FinalRolesList.Remove(CustomRoles.Jester)) FinalRolesList.Add(CustomRoles.Sunnyboy);
            while (Bard.CheckSpawn() && FinalRolesList.Remove(CustomRoles.Arrogance)) FinalRolesList.Add(CustomRoles.Bard);
            while (Requiter.CheckSpawn() && FinalRolesList.Remove(CustomRoles.Knight)) FinalRolesList.Add(CustomRoles.Requiter);
        }

        if (Romantic.HasEnabled)
        {
            if (FinalRolesList.Contains(CustomRoles.Romantic) && FinalRolesList.Contains(CustomRoles.Lovers))
                FinalRolesList.Remove(CustomRoles.Lovers);
        }

        // if roles are very few, add vanilla сrewmate roles
        if (AllPlayers.Count > FinalRolesList.Count)
        {
            while (FinalRolesList.Count < AllPlayers.Count)
            {
                FinalRolesList.Add(CustomRoles.CrewmateBHR);
            }
        }

        Logger.Info(string.Join(", ", FinalRolesList.Select(x => x.ToString())), "RoleResults");

        while (AllPlayers.Any() && FinalRolesList.Any())
        {
            // Shuffle all players list
            if (AllPlayers.Count > 2)
                AllPlayers = [.. AllPlayers.Shuffle(rd).Shuffle(rd)];

            // Shuffle final roles list
            if (FinalRolesList.Count > 2)
                FinalRolesList = [.. FinalRolesList.Shuffle(rd).Shuffle(rd)];

            // Select random role and player from list
            var randomPlayer = AllPlayers.RandomElement();
            var assignedRole = FinalRolesList.RandomElement();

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
            Logger.Info($"Player: {randomPlayer.GetRealName()} => {assignedRole}", "RoleAssign");

            // Remove random role and player from list
            AllPlayers.Remove(randomPlayer);
            FinalRolesList.Remove(assignedRole);
        }

        if (AllPlayers.Any())
            Logger.Warn("Role assignment warirng: There are players who have not been assigned a role", "RoleAssign");
        if (FinalRolesList.Any())
            Logger.Warn("Team assignment warirng: There is an unassigned team", "RoleAssign");
        return;

        RoleAssignInfo GetAssignInfo(CustomRoles role) => Roles.Values.FirstOrDefault(x => x.Any(y => y.Role == role))?.FirstOrDefault(x => x.Role == role);
    }

    public static int AddScientistNum;
    public static int AddEngineerNum;
    public static int AddShapeshifterNum;
    public static int AddNoisemakerNum;
    public static int AddPhantomNum;
    public static int AddTrackerNum;
    public static int AddDetectiveNum;
    public static int AddViperNum;
    public static int AddJudgeNum;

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
