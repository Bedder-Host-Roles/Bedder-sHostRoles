using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using AmongUs.GameOptions;
using Cpp2IL.Core.Extensions;
using Rewired;
using BHR.Modules;
using BHR.Patches;
using BHR.Roles.Core.AssignManager;
using BHR.Roles.Crewmate;
using BHR.Roles.Double;
using BHR.Roles.Impostor;
using BHR.Roles.Neutral;
using BHR.Roles.Vanilla;

using static BHR.Translator;

namespace BHR.Roles.Core.DraftAssign;

public static class DraftAssign
{
    public static readonly List<RoleDeck.RoleDeckModifier> Modifiers = [];
    private static List<RoleSlot> UnassignedSlots = [];
    public static readonly Dictionary<byte, RoleSlot> AssignedSlots = [];
    public static readonly List<RoleAssign.RoleAssignInfo> Roles = [];
    public static readonly Dictionary<byte, List<CustomRoles>> DraftPools = [];
    public static readonly List<KeyValuePair<RoleSlot, List<CustomRoles>>> UnassignedDraftPools = [];
    public static readonly Dictionary<byte, CustomRoles> DraftedRoles = [];
    private static List<CustomRoles>[] PoolLookup = [];

    public static bool DraftActive => AssignedSlots.Any();
    public static bool CanStartWithDraft => PoolLookup.Length >= Main.AllAlivePlayerControls.Count && Main.EnumerateAlivePlayerControls().All(x => x.PlayerId < PoolLookup.Length && PoolLookup[x.PlayerId] != null && PoolLookup[x.PlayerId].Any());

    private static Dictionary<byte, CustomRoles> RoleResult => RoleAssign.RoleResult;

    private static void PopulateRoles()
    {
        foreach (var role in Main.CustomRoleValues)
        {
            int chance = role.GetMode();

            if (role.IsVanilla() || chance == 0 || role.IsAdditionRole() || role.IsGhostRole()) continue;
            if (role.UsesCNOs() && GameStates.IsVanillaServer) continue;
            switch (role)
            {
                case CustomRoles.Stalker when GameStates.FungleIsActive:
                case CustomRoles.Doctor when Options.EveryoneCanSeeDeathReason.GetBool():
                case CustomRoles.VengefulRomantic:
                case CustomRoles.RuthlessRomantic:
                case CustomRoles.GM:
                case CustomRoles.NotAssigned:
                case CustomRoles.NiceMini:
                case CustomRoles.EvilMini:
                case CustomRoles.Runner:
                case CustomRoles.PhantomBHR when NarcManager.IsNarcAssigned():
                    continue;
            }

            int count = role.GetCount();
            RoleAssign.RoleAssignInfo info = new(role, chance, count);

            if (role is CustomRoles.Mini)
            {
                if (Mini.CheckSpawnEvilMini())
                {
                    info.Role = CustomRoles.EvilMini;
                }
                else
                {
                    info.Role = CustomRoles.NiceMini;
                }
            }

            Roles.Add(info);
            Logger.Info($"Added {info.Role} with chance {info.SpawnChance} and count {info.MaxCount}", "LoadDraftRoles");
        }
    }

    private static void FilterOutHiddenRoles()
    {
        if (!Options.DisableHiddenRoles.GetBool())
        {
            var roleInfo = Roles.FirstOrDefault(x => x.Role == CustomRoles.Jester);
            while (Sunnyboy.CheckSpawn() && Roles.Remove(roleInfo)) Roles.Add(new(CustomRoles.Sunnyboy, roleInfo.SpawnChance, roleInfo.MaxCount));
            roleInfo = Roles.FirstOrDefault(x => x.Role == CustomRoles.Arrogance);
            while (Bard.CheckSpawn() && Roles.Remove(roleInfo)) Roles.Add(new(CustomRoles.Bard, roleInfo.SpawnChance, roleInfo.MaxCount));
            roleInfo = Roles.FirstOrDefault(x => x.Role == CustomRoles.Knight);
            while (Requiter.CheckSpawn() && Roles.Remove(roleInfo)) Roles.Add(new(CustomRoles.Requiter, roleInfo.SpawnChance, roleInfo.MaxCount));
        }
    }

    private static void RemoveLoversIfRomanticEnabled()
    {
        if (Romantic.HasEnabled)
        {
            var roleInfo = Roles.FirstOrDefault(x => x.Role == CustomRoles.Romantic);
            var roleInfo2 = Roles.FirstOrDefault(x => x.Role == CustomRoles.Lovers);
            if (Roles.Contains(roleInfo) && Roles.Contains(roleInfo2))
                Roles.Remove(roleInfo2);
        }
    }

    private static void ForceBannedHostIntoSpectator(List<PlayerControl> AllPlayers)
    {
        if (BanManager.CheckEACList(PlayerControl.LocalPlayer.FriendCode, PlayerControl.LocalPlayer.GetClient().GetHashedPuid()))
        {
            Logger.Warn("Host presets in BanManager.CheckEACList", "EAC");
            Main.EnableGM.Value = true;
            DraftedRoles[PlayerControl.LocalPlayer.PlayerId] = CustomRoles.GM;
            RoleAssign.SetRoles.Remove(PlayerControl.LocalPlayer.PlayerId);
            AllPlayers.Remove(PlayerControl.LocalPlayer);
        }
    }

    private static void AssignGMToAssignedAndHost(List<PlayerControl> AllPlayers)
    {
        foreach (var player in Main.EnumeratePlayerControls().Where(x => x != null))
        {
            if (TagManager.AssignGameMaster(player.FriendCode))
            {
                Logger.Info($"Assign Game Master due to tag for [{player.PlayerId}]{player.name}", "TagManager");
                DraftedRoles[player.PlayerId] = CustomRoles.GM;
                RoleAssign.SetRoles.Remove(player.PlayerId);
                AllPlayers.Remove(player);
            }
            else if (Main.EnableGM.Value && player.IsHost())
            {
                DraftedRoles[PlayerControl.LocalPlayer.PlayerId] = CustomRoles.GM;
                RoleAssign.SetRoles.Remove(PlayerControl.LocalPlayer.PlayerId);
                AllPlayers.Remove(PlayerControl.LocalPlayer);
            }
        }
    }

    private static void AssignAssignedRoles(List<PlayerControl> AllPlayers)
    {
        // Pre-Assigned Roles By Host Are Selected First
        foreach (var item in RoleAssign.SetRoles)
        {
            PlayerControl pc = Utils.GetPlayerById(item.Key);
            if (pc == null) continue;

            DraftedRoles[item.Key] = item.Value;
            AllPlayers.Remove(pc);

            Logger.Warn($"Pre-Set Role Assigned: {pc.name} => {item.Value}", "RoleAssign");
        }
    }

    private static void PopulateAlwaysAndChanceRoles(List<CustomRoles> AlwaysRoles, List<CustomRoles> ChanceRoles)
    {
        for (int i = 0; i < Roles.Count; i++)
        {
            RoleAssign.RoleAssignInfo item = Roles[i];

            if (item.SpawnChance == 100)
            {
                for (int j = 0; j < item.MaxCount; j++)
                {
                    AlwaysRoles.Add(item.Role);
                }
            }
            else
            {
                for (int k = 0; k < item.MaxCount; k++)
                {
                    // Make "Spawn Chance ÷ 5 = x" (Example: 65 ÷ 5 = 13)
                    for (int j = 0; j < item.SpawnChance / 5; j++)
                    {
                        // Add roles 'x' times (13)
                        ChanceRoles.Add(item.Role);
                    }
                }
            }
        }
    }

    private static int maxDraftRoles;

    // Deals roles round-robin into every pool until each pool holds maxDraftRoles,
    // or until a full pass hands out nothing (no enabled role fits any remaining slot).
    private static void DealRoles(List<CustomRoles> source, bool isAlways, List<int> PoolIds, RoleSlot[] SlotLookup)
    {
        bool progress = true;
        while (progress && source.Any() && !PoolsFull(PoolIds))
        {
            progress = FillPoolOnce(source, isAlways, PoolIds, SlotLookup);
        }
    }

    private static bool FillPoolOnce(List<CustomRoles> source, bool isAlways, List<int> PoolIds, RoleSlot[] SlotLookup)
    {
        bool progress = false;
        foreach (var id in PoolIds)
        {
            if (!source.Any()) break;

            var pool = GetPool(id);
            if (pool.Count >= maxDraftRoles) continue;

            var slot = GetSlot(SlotLookup, id);
            if (slot == null) continue;

            // Never offer the same role twice in one pool
            var slotRole = GetRoleFromSlot([.. source.Where(x => !pool.Contains(x))], slot);
            if (slotRole == CustomRoles.NotAssigned) continue;

            var info = Roles.FirstOrDefault(x => x.Role == slotRole);
            pool.Add(slotRole);
            progress = true;

            if (isAlways) source.Remove(slotRole);
            else for (int j = 0; j < info.SpawnChance / 5; j++) source.Remove(slotRole);

            info.AssignedCount++;
            if (info.AssignedCount >= info.MaxCount) source.RemoveAll(x => x == slotRole);
        }
        return progress;
    }

    private static bool PoolsFull(List<int> PoolIds) => PoolIds.All(id => GetPool(id).Count >= maxDraftRoles);

    private static List<CustomRoles> GetPool(int index)
    {
        return PoolLookup[index];
    }

    private static RoleSlot GetSlot(RoleSlot[] SlotLookup, int index)
    {
        return SlotLookup[index];
    }

    /// <summary>
    /// Adjusts the role slot distribution to match the set of currently connected players.
    /// Ensures that slots marked as always evil are assigned to existing player IDs and that
    /// non-always-evil slots are not reserved for non-existent players by swapping entries
    /// in <c>SlotLookup</c> and <c>PoolLookup</c> until a consistent assignment is reached.
    /// </summary>
    private static void FixSlotDistribution(RoleSlot[] SlotLookup)
    {
        var allPlayerIds = Main.EnumeratePlayerControls().Select(x => x.PlayerId).ToList();
        var allSlotIds = SlotLookup.Select((value, index) => new { Value = value, Index = index })
            .Where(item => item.Value != null).Select(item => item.Index).ToList();

        List<byte> slotsToReassignFrom = [];
        List<byte> slotsToReassignTo = [];

        foreach (var id in allSlotIds)
        {
            if (!allPlayerIds.Contains((byte)id))
            {
                if (GetSlot(SlotLookup, id).IsEvil() == RoleSlot.Evil.ALWAYS) slotsToReassignFrom.Add((byte)id);
            }
            else
            {
                if (GetSlot(SlotLookup, id).IsEvil() != RoleSlot.Evil.ALWAYS) slotsToReassignTo.Add((byte)id);
            }
        }

        while (slotsToReassignFrom.Count > 0 && slotsToReassignTo.Count > 0)
        {
            slotsToReassignFrom.Shuffle();
            slotsToReassignTo.Shuffle();

            // Swaps Slots and Pools at the From/To Locations
            (SlotLookup[slotsToReassignFrom[0]], SlotLookup[slotsToReassignTo[0]]) = (SlotLookup[slotsToReassignTo[0]], SlotLookup[slotsToReassignFrom[0]]);
            (PoolLookup[slotsToReassignFrom[0]], PoolLookup[slotsToReassignTo[0]]) = (PoolLookup[slotsToReassignTo[0]], PoolLookup[slotsToReassignFrom[0]]);

            slotsToReassignTo.RemoveAt(0);
            slotsToReassignFrom.RemoveAt(0);
        }
    }

    private static CustomRoles GetRoleFromSlot(List<CustomRoles> roles, RoleSlot slot)
    {
        var rolesFound = roles.Where(x => x.IsInRoleSlot(slot)).ToList();
        return rolesFound.FirstOrDefault(defaultValue: CustomRoles.NotAssigned);
    }

    private static void SetMinAssignTypes(RoleSlot[] SlotLookup, List<int> PoolIds)
    {
        // Only operate on real assigned role slots. SlotLookup is indexed by PlayerId,
        // so unused PlayerId indexes are null and must not participate in the min/max checks.
        // Initialize every real slot before applying the min/max checks. Some RoleSlot
        // instances can arrive with an uninitialized Types list after role-deck assignment.
        foreach (var slot in SlotLookup.Where(x => x != null))
        {
            slot.Types ??= [];
            slot.SetupTypes();
        }

        // SlotLookup is indexed by PlayerId, so unused indexes are null and must not
        // participate in the min/max checks.
        var AssignSlots = SlotLookup.Where(x => x?.Types != null).ToList();

        if (Modifiers.Contains(RoleDeck.RoleDeckModifier.TrueAllAny))
        {
            return;
        }

        int maxImpostors = Options.ImpRolesMaxPlayer.GetInt(), minImpostors = Options.ImpRolesMinPlayer.GetInt();
        if (!Options.UseVariableImp.GetBool())
        {
            maxImpostors = Main.RealOptionsData.GetInt(Int32OptionNames.NumImpostors);
        }

        int maxNKNeutrals = Options.NonNeutralKillingRolesMaxPlayer.GetInt(), minNKNeutrals = Options.NonNeutralKillingRolesMinPlayer.GetInt();
        int maxKNeutrals = Options.NeutralKillingRolesMaxPlayer.GetInt(), minKNeutrals = Options.NeutralKillingRolesMinPlayer.GetInt();
        int maxNApoc = Options.NeutralApocalypseRolesMaxPlayer.GetInt(), minNApoc = Options.NeutralApocalypseRolesMinPlayer.GetInt();
        int maxCoven = Options.CovenRolesMaxPlayer.GetInt(), minCoven = Options.CovenRolesMinPlayer.GetInt();

        // Assign RoleTypes until mins met
        while (minImpostors > 0)
        {
            var slot = AssignSlots.Where(x => x.Types?.Contains(RoleAssign.RoleAssignType.Impostor) == true).RandomElement();

            if (slot == null)
            {
                Logger.SendInGame("Not enough Impostor Buckets to reach min Impostors");
                break;
            }

            slot.Types = [RoleAssign.RoleAssignType.Impostor];

            AssignSlots.Remove(slot);
            minImpostors--;
            maxImpostors--;
        }
        while (minCoven > 0)
        {
            var slot = AssignSlots.Where(x => x.Types?.Contains(RoleAssign.RoleAssignType.Coven) == true).RandomElement();

            if (slot == null)
            {
                Logger.SendInGame("Not enough Coven Buckets to reach min Coven");
                break;
            }

            slot.Types = [RoleAssign.RoleAssignType.Coven];

            AssignSlots.Remove(slot);
            minCoven--;
            maxCoven--;
        }
        while (minKNeutrals > 0)
        {
            var slot = AssignSlots.Where(x => x.Types?.Contains(RoleAssign.RoleAssignType.NeutralKilling) == true).RandomElement();

            if (slot == null)
            {
                Logger.SendInGame("Not enough Neutral Killing Buckets to reach min Neutral Killing");
                break;
            }

            slot.Types = [RoleAssign.RoleAssignType.NeutralKilling];

            AssignSlots.Remove(slot);
            minKNeutrals--;
            maxKNeutrals--;
        }
        while (minNApoc > 0)
        {
            var slot = AssignSlots.Where(x => x.Types?.Contains(RoleAssign.RoleAssignType.NeutralApocalypse) == true).RandomElement();

            if (slot == null)
            {
                Logger.SendInGame("Not enough Neutral Apocalypse Buckets to reach min Neutral Apocalypse");
                break;
            }

            slot.Types = [RoleAssign.RoleAssignType.NeutralApocalypse];

            AssignSlots.Remove(slot);
            minNApoc--;
            maxNApoc--;
        }
        while (minNKNeutrals > 0)
        {
            var slot = AssignSlots.Where(x => x.Types?.Contains(RoleAssign.RoleAssignType.NonKillingNeutral) == true).RandomElement();

            if (slot == null)
            {
                Logger.SendInGame("Not enough NonKilling Neutral Buckets to reach min NonKilling Neutral");
                break;
            }

            slot.Types = [RoleAssign.RoleAssignType.NonKillingNeutral];

            AssignSlots.Remove(slot);
            minNKNeutrals--;
            maxNKNeutrals--;
        }

        // Remove assign role types until maxs are met
        while (AssignSlots.Count(x => x.Types?.Contains(RoleAssign.RoleAssignType.Impostor) == true) > maxImpostors)
        {
            var slot = AssignSlots.Where(x => x.Types?.Contains(RoleAssign.RoleAssignType.Impostor) == true).RandomElement();

            if (slot == null) break;

            slot.Types.Remove(RoleAssign.RoleAssignType.Impostor);
        }
        while (AssignSlots.Count(x => x.Types?.Contains(RoleAssign.RoleAssignType.Coven) == true) > maxCoven)
        {
            var slot = AssignSlots.Where(x => x.Types?.Contains(RoleAssign.RoleAssignType.Coven) == true).RandomElement();

            if (slot == null)
            {
                break;
            }

            slot.Types.Remove(RoleAssign.RoleAssignType.Coven);
        }
        while (AssignSlots.Count(x => x.Types?.Contains(RoleAssign.RoleAssignType.NeutralKilling) == true) > maxKNeutrals)
        {
            var slot = AssignSlots.Where(x => x.Types?.Contains(RoleAssign.RoleAssignType.NeutralKilling) == true).RandomElement();

            if (slot == null) break;

            slot.Types.Remove(RoleAssign.RoleAssignType.NeutralKilling);
        }
        while (AssignSlots.Count(x => x.Types?.Contains(RoleAssign.RoleAssignType.NeutralApocalypse) == true) > maxNApoc)
        {
            var slot = AssignSlots.Where(x => x.Types?.Contains(RoleAssign.RoleAssignType.NeutralApocalypse) == true).RandomElement();

            if (slot == null) break;

            slot.Types.Remove(RoleAssign.RoleAssignType.NeutralApocalypse);
        }
        while (AssignSlots.Count(x => x.Types?.Contains(RoleAssign.RoleAssignType.NonKillingNeutral) == true) > maxNKNeutrals)
        {
            var slot = AssignSlots.Where(x => x.Types?.Contains(RoleAssign.RoleAssignType.NonKillingNeutral) == true).RandomElement();

            if (slot == null) break;

            slot.Types.Remove(RoleAssign.RoleAssignType.NonKillingNeutral);
        }
    }

    public static DraftCmdResult StartDraft()
    {
        if (Options.CurrentGameMode != CustomGameMode.Standard) return DraftCmdResult.NoCurrentDraft;

        Reset();

        var rd = IRandom.Instance;

        PopulateRoles();
        FilterOutHiddenRoles();
        RemoveLoversIfRomanticEnabled();

        LoadRoleBuckets();

        Logger.Msg("======================================================", "DraftBucketsLoaded");
        Logger.Info(string.Join(", ", UnassignedSlots), "LoadedSlots");
        Logger.Msg("======================================================", "DraftBucketsLoaded");

        var AllPlayers = Main.AllPlayerControls.ToList();

        ForceBannedHostIntoSpectator(AllPlayers);
        AssignGMToAssignedAndHost(AllPlayers);
        AssignAssignedRoles(AllPlayers);

        AssignRoleSlots(AllPlayers, rd);

        List<CustomRoles> AlwaysRoles = [];
        List<CustomRoles> ChanceRoles = [];

        PopulateAlwaysAndChanceRoles(AlwaysRoles, ChanceRoles);

        AlwaysRoles = [.. AlwaysRoles.Shuffle(rd)];
        ChanceRoles = [.. ChanceRoles.Shuffle(rd)];

        Logger.Info($"{string.Join(", ", Roles.Select(x => x.Role))} {Roles.Count}", "Roles");
        Logger.Info($"{string.Join(", ", AlwaysRoles)} {AlwaysRoles.Count}", "AlwaysRoles");
        Logger.Info($"{string.Join(", ", ChanceRoles)} {ChanceRoles.Count}", "ChanceRoles");

        maxDraftRoles = Options.DraftableCount.GetInt();

        // PlayerId is a byte and is not guaranteed to be contiguous. Keep the
        // lookup indexed by the actual PlayerId, but only create pools/slots for
        // players that are actually participating in this draft.
        const int PlayerIdLookupSize = byte.MaxValue + 1;
        PoolLookup = new List<CustomRoles>[PlayerIdLookupSize];

        foreach (var player in AllPlayers)
        {
            if (DraftPools.TryGetValue(player.PlayerId, out var pool))
                PoolLookup[player.PlayerId] = pool;
        }

        int pL = 0;
        foreach (var player in AllPlayers.Where(x => PoolLookup[x.PlayerId] == null))
        {
            if (pL >= UnassignedDraftPools.Count) break;
            PoolLookup[player.PlayerId] = UnassignedDraftPools[pL++].Value;
        }

        RoleSlot[] SlotLookup = new RoleSlot[PlayerIdLookupSize];

        foreach (var player in AllPlayers)
        {
            if (AssignedSlots.TryGetValue(player.PlayerId, out var slot))
                SlotLookup[player.PlayerId] = slot;
        }

        int sL = 0;
        foreach (var player in AllPlayers.Where(x => SlotLookup[x.PlayerId] == null))
        {
            if (sL >= UnassignedSlots.Count) break;
            SlotLookup[player.PlayerId] = UnassignedSlots[sL++];
        }

        // Only real participating players can receive a draft pool.
        List<int> PoolIds = [.. AllPlayers
            .Select(player => (int)player.PlayerId)
            .Where(id => SlotLookup[id] != null && PoolLookup[id] != null)];

        PoolIds = [.. PoolIds.Shuffle(rd)];

        SetMinAssignTypes(SlotLookup, PoolIds);

        Logger.Info("Always Roles Assign Started", "StartDraft");
        DealRoles(AlwaysRoles, true, PoolIds, SlotLookup);
        Logger.Info("Always Roles Assign Finished", "StartDraft");
        DealRoles(ChanceRoles, false, PoolIds, SlotLookup);

        foreach (var id in PoolIds.Where(id => GetPool(id).Count < maxDraftRoles))
        {
            Logger.SendInGame($"Slot {GetSlot(SlotLookup, id)} only got {GetPool(id).Count}/{maxDraftRoles} roles: not enough enabled roles fit it.");
        }

        FixSlotDistribution(SlotLookup);

        Logger.Info("================================================", "PoolsAssigned");
        foreach (var id in PoolIds)
        {
            Logger.Info($"Pool {id} [{string.Join(", ", PoolLookup[id])}] assigned to {((byte)id).GetPlayer()?.GetRealName() ?? "None"}", "PoolAssigned");
        }
        Logger.Info("================================================", "PoolsAssigned");

        return DraftCmdResult.Success;
    }

    private static readonly string ROLEDECK_FOLDER_NAME = Path.Combine(Main.DataPath, Main.DATA_FOLDER, "RoleDecks");
    public static void LoadRoleDecks()
    {
        RoleDecks.Clear();
        if (!Directory.Exists(ROLEDECK_FOLDER_NAME)) Directory.CreateDirectory(ROLEDECK_FOLDER_NAME);
        DirectoryInfo deckDir = new(ROLEDECK_FOLDER_NAME);

        foreach (var deck in PremadeDecks)
        {
            string fileName = string.Concat(string.Join("_", deck.Key.Split(Path.GetInvalidFileNameChars())), ".roledeck");
            string filePath = Path.Combine(ROLEDECK_FOLDER_NAME, fileName);
            if (!File.Exists(filePath))
            {
                File.WriteAllText(filePath, deck.Value ?? string.Empty);
            }
        }

        var buckets = EnumHelper.GetAllValues<RoleBucket>().Select(x => x.ToString().ToLower());
        Logger.Info($"Buckets: {string.Join(",", buckets)}", "LoadRoleDecks");

        foreach (var deck in deckDir.GetFiles("*.roledeck"))
        {
            LoadRoleDeck(deck.Name, deck.FullName);
        }
    }

    public static readonly Dictionary<string, RoleDeck> RoleDecks = [];
    private static void LoadRoleDeck(string fileName, string path)
    {
        string deckName = fileName.Replace(".roledeck", "");
        RoleDeck deck = new();
        using StreamReader reader = new(path, Encoding.GetEncoding("UTF-8"));
        string line;

        while ((line = reader.ReadLine()) != null)
        {
            if (line.StartsWith('#') || string.IsNullOrWhiteSpace(line))
                continue;

            if (line.StartsWith('$'))
            {
                string modifier = line[1..].Trim();
                if (Enum.TryParse<RoleDeck.RoleDeckModifier>(modifier, out var parsedModifier))
                {
                    deck.Modifiers.Add(parsedModifier);
                }
                else
                {
                    Logger.Warn($"Unknown role deck modifier: {modifier}", "LoadRoleDeck");
                }
                continue;
            }

            string[] parts = line.Split('|');
            RoleSlot slot = new([], []);
            foreach (var part in parts)
            {
                string p = part.Trim().ToLower().Replace(" ", "");
                RoleBucket bucket = EnumHelper.GetAllValues<RoleBucket>().FirstOrDefault(x => x.ToString().ToLower() == p, RoleBucket.None);
                if (bucket != RoleBucket.None)
                {
                    slot.Buckets.Add(bucket);
                    continue;
                }

                CustomRoles role = ChatCommands.ParseRole(p);
                if (role != CustomRoles.NotAssigned)
                {
                    slot.Roles.Add(role);
                    continue;
                }
                Logger.Warn($"No bucket or role found for: {part}", "LoadRoleDeck");
            }
            deck.Slots.Add(slot);
        }

        RoleDecks[deckName] = deck;
    }

    private static void LoadRoleBuckets()
    {
        Modifiers.Clear();
        UnassignedSlots.Clear();

        string deck = Options.DraftDeck.GetString();

        var slots = RoleDecks[deck].Slots;

        if (slots.Any(x => !x.Buckets.Any() && !x.Roles.Any()))
        {
            Logger.SendInGame($"One or more lines of deck {deck} are empty or have a typo.");
            return;
        }

        UnassignedSlots.AddRange(slots);
        Modifiers.AddRange(RoleDecks[deck].Modifiers);
    }

    public static string ToColoredString(this RoleBucket bucket)
        => bucket switch
        {
            RoleBucket.ImpostorCommon or RoleBucket.ImpostorRandom or RoleBucket.ImpostorHindering
                or RoleBucket.ImpostorConcealing or RoleBucket.ImpostorSupport or RoleBucket.ImpostorKilling
                    => CustomRoles.Impostor.GetColoredTextByRole(GetString($"RoleBucket.{bucket}")),

            RoleBucket.CrewmateBasic or RoleBucket.CrewmateCommon or RoleBucket.CrewmateKilling
                or RoleBucket.CrewmatePower or RoleBucket.CrewmateRandom or RoleBucket.CrewmateSupport
                    => CustomRoles.Crewmate.GetColoredTextByRole(GetString($"RoleBucket.{bucket}")),

            RoleBucket.CovenCommon or RoleBucket.CovenKilling or RoleBucket.CovenPower
                or RoleBucket.CovenRandom or RoleBucket.CovenTrickery or RoleBucket.CovenUtility
                    => CustomRoles.Coven.GetColoredTextByRole(GetString($"RoleBucket.{bucket}")),

            RoleBucket.NeutralBenign => CustomRoles.Amnesiac.GetColoredTextByRole(GetString($"RoleBucket.{bucket}")),
            RoleBucket.NeutralPariah => CustomRoles.Pariah.GetColoredTextByRole(GetString($"RoleBucket.{bucket}")),
            RoleBucket.NeutralChaos => CustomRoles.Pirate.GetColoredTextByRole(GetString($"RoleBucket.{bucket}")),
            RoleBucket.NeutralApocalypse => CustomRoles.Apocalypse.GetColoredTextByRole(GetString($"RoleBucket.{bucket}")),
            RoleBucket.NeutralEvil => CustomRoles.Jester.GetColoredTextByRole(GetString($"RoleBucket.{bucket}")),
            RoleBucket.NeutralKilling => CustomRoles.Traitor.GetColoredTextByRole(GetString($"RoleBucket.{bucket}")),
            RoleBucket.NeutralRandom => CustomRoles.Executioner.GetColoredTextByRole(GetString($"RoleBucket.{bucket}")),

            _ => CustomRoles.Crewmate.GetColoredTextByRole(GetString($"RoleBucket.{bucket}"))
        };

    private static void AssignRoleSlots(List<PlayerControl> AllPlayers, IRandom rnd)
    {
        int playerCount = AllPlayers.Count;

        if (playerCount > UnassignedSlots.Count)
        {
            Logger.Warn("Not enough role slots set, adding crewmates.", "AssignRoleSlots");

            while (playerCount > UnassignedSlots.Count)
            {
                UnassignedSlots.Add(new([], [CustomRoles.CrewmateBHR]));
            }
        }

        AllPlayers = [.. AllPlayers.Shuffle(rnd).Shuffle(rnd)];
        UnassignedSlots = [.. UnassignedSlots.Shuffle(rnd).Shuffle(rnd)];

        foreach (var playerId in AllPlayers.Select(p => p.PlayerId))
        {
            if (UnassignedSlots.Any())
            {
                var slot = UnassignedSlots[0];

                AssignedSlots.Add(playerId, slot);
                DraftPools.Add(playerId, []);

                UnassignedSlots.RemoveAt(0);
            }
            else
            {
                Logger.Error("Not enough role slots to give some to all players.", "AssignRoleSlots");
            }
        }

        foreach (var slot in UnassignedSlots)
        {
            UnassignedDraftPools.Add(new(slot, []));
        }
    }

    public static void StartSelect()
    {
        switch (Options.CurrentGameMode)
        {
            case CustomGameMode.FFA:
                foreach (PlayerControl pc in Main.EnumeratePlayerControls())
                {
                    if (Main.EnableGM.Value && pc.IsHost())
                    {
                        RoleResult[pc.PlayerId] = CustomRoles.GM;
                        continue;
                    }
                    else if (TagManager.AssignGameMaster(pc.FriendCode))
                    {
                        RoleResult[pc.PlayerId] = CustomRoles.GM;
                        Logger.Info($"Assign Game Master due to tag for [{pc.PlayerId}]{pc.name}", "TagManager");
                        continue;
                    }
                    RoleResult[pc.PlayerId] = CustomRoles.Killer;
                }
                return;

            case CustomGameMode.SpeedRun:
                foreach (PlayerControl pc in Main.EnumeratePlayerControls())
                {
                    if (Main.EnableGM.Value && pc.IsHost())
                    {
                        RoleResult[pc.PlayerId] = CustomRoles.GM;
                        continue;
                    }
                    else if (TagManager.AssignGameMaster(pc.FriendCode))
                    {
                        RoleResult[pc.PlayerId] = CustomRoles.GM;
                        Logger.Info($"Assign Game Master due to tag for [{pc.PlayerId}]{pc.name}", "TagManager");
                        continue;
                    }
                    RoleResult[pc.PlayerId] = CustomRoles.Runner;
                }
                return;
        }

        if (!CanStartWithDraft)
        {
            RoleAssign.StartSelect();
            return;
        }
        Logger.Info("Started draft assign roles.", "DraftAssign");
        var rd = IRandom.Instance;

        foreach (var id in DraftedRoles.Keys.Where(id => Utils.GetPlayerById(id) == null).ToArray()) DraftedRoles.Remove(id);

        foreach (var id in AssignedSlots.Keys.Where(id => Utils.GetPlayerById(id) == null).ToArray())
        {
            var pool = DraftPools[id];
            UnassignedDraftPools.Add(new(AssignedSlots[id], pool));
            DraftPools.Remove(id);

            UnassignedSlots.Add(AssignedSlots[id]);
            AssignedSlots.Remove(id);
        }

        foreach (var playerId in Main.EnumerateAlivePlayerControls().Select(player => player.PlayerId))
        {
            // Assign Role if drafted
            if (DraftedRoles.TryGetValue(playerId, out CustomRoles drafted))
            {
                RoleResult[playerId] = drafted;
            }
            // Assign role if not drafted
            else if (PoolLookup[playerId] != null && PoolLookup[playerId].Any())
            {
                List<CustomRoles> pool = [.. PoolLookup[playerId].Shuffle(rd)];

                RoleResult[playerId] = pool.FirstOrDefault(CustomRoles.CrewmateBHR);
            }
            else
            {
                RoleResult[playerId] = CustomRoles.CrewmateBHR;
            }
        }

        return;
    }

    public static void Reset()
    {
        UnassignedSlots.Clear();
        AssignedSlots.Clear();
        Roles.Clear();
        DraftPools.Clear();
        UnassignedDraftPools.Clear();
        DraftedRoles.Clear();
        PoolLookup = [];
    }

    public static List<CustomRoles> GetDraftPool(this PlayerControl player) => PoolLookup[player.PlayerId];

    public static string GetFormattedDraftPool(this PlayerControl player)
    {
        StringBuilder sb = new();

        int i = 1;
        foreach (var role in player.GetDraftPool())
        {
            sb.Append('\n');
            sb.Append(i++).Append(". ");
            sb.Append(role.ToColoredString());
        }

        return sb.ToString();
    }

    public static void ResendDraftPoolMsg()
    {
        foreach (var pc in Main.EnumeratePlayerControls())
        {
            Utils.SendMessage(string.Format(GetString("DraftPoolMessage"), pc.GetFormattedDraftPool()), pc.PlayerId);
        }
    }

    [Obfuscation(Exclude = true)]
    public enum DraftCmdResult
    {
        Success,
        NoCurrentDraft,
        DraftRemoved
    }
    public static (DraftCmdResult, CustomRoles) DraftRole(this PlayerControl player, int index)
    {
        try
        {
            var pool = PoolLookup[player.PlayerId];
            if (pool.Count > index - 1 && index > 0)
            {
                DraftedRoles[player.PlayerId] = pool[index - 1];
                return (DraftCmdResult.Success, pool[index - 1]);
            }
            else
            {
                DraftedRoles.Remove(player.PlayerId);
                return (DraftCmdResult.DraftRemoved, CustomRoles.NotAssigned);
            }
        }
        catch
        {
            return (DraftCmdResult.NoCurrentDraft, CustomRoles.NotAssigned);
        }
    }

    public static void SendDraftDescription(this PlayerControl player, int index)
    {
        index--;
        byte playerId = player.PlayerId;
        var result = CustomRoles.NotAssigned;
        var pool = PoolLookup[player.PlayerId];
        if (index < pool.Count)
            result = pool[index];

        if (result == CustomRoles.NotAssigned)
            return;

        var Des = result.GetInfoLong();
        var title = "▲" + $"<color=#ffffff>" + result.GetRoleTitle() + "</color>\n";
        var Conf = new StringBuilder();
        string rlHex = Utils.GetRoleColorCode(result);
        if (Options.CustomRoleSpawnChances.ContainsKey(result))
        {
            Utils.ShowChildrenSettings(Options.CustomRoleSpawnChances[result], ref Conf);
            var cleared = Conf.ToString();
            var Setting = $"<color={rlHex}>{GetString(result.ToString())} {GetString("Settings:")}</color>\n";
            Conf.Clear().Append($"<color=#ffffff>" + $"<size={ChatCommands.Csize}>" + Setting + cleared + "</size>" + "</color>");

        }
        // Show role info
        Utils.SendMessage(Des, playerId, title, addToHistory: false);

        // Show role settings
        Utils.SendMessage("", playerId, Conf.ToString(), addToHistory: false);
    }

    public static void SendDeckList(this PlayerControl player)
    {
        string deckName = Options.DraftDeck.GetString();
        var deck = RoleDecks[deckName];

        var title = "▲" + $"<color=#ffffff>" + deckName + "</color>\n";

        string template = GetString("DraftDeckTemplate");

        var modifiers = deck.Modifiers;
        var modifiersFormatted = string.Join(", ", modifiers.Select(x => GetString($"DraftDeckModifier.{x}")));

        var slots = deck.Slots.Select(x => x.ToColoredString()).ToList();
        var slotsFormatted = string.Join("\n- ", slots);

        Utils.SendMessage(string.Format(template, modifiersFormatted, slotsFormatted), player.PlayerId, title, addToHistory: false);
    }

    private static readonly Dictionary<string, string> PremadeDecks = new()
    {
        ["TrueAnyAll"] = "$TrueAllAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny",
        ["AnyAll"] = "Any\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny\nAny",
    };
}

public class RoleDeck
{
    public List<RoleSlot> Slots { get; set; } = [];
    public List<RoleDeckModifier> Modifiers { get; set; } = [];

    public enum RoleDeckModifier
    {
        TrueAllAny
    }

    public bool HasModifier(RoleDeckModifier modifier) => Modifiers.Contains(modifier);
}

public class RoleSlot(HashSet<RoleBucket> buckets, HashSet<CustomRoles> roles)
{
    public HashSet<RoleBucket> Buckets { get; set; } = buckets;
    public HashSet<CustomRoles> Roles { get; set; } = roles;
    public List<RoleAssign.RoleAssignType> Types { get; set; } = [];

    public List<string> GetStrings()
    {
        List<string> result = [];
        Buckets.ForEach(x => result.Add(x.ToString()));
        Roles.ForEach(x => result.Add(x.ToString()));
        return result;
    }
    public List<string> GetColoredStrings()
    {
        List<string> result = [];
        Buckets.ForEach(x => result.Add(x.ToColoredString()));
        Roles.ForEach(x => result.Add(x.ToColoredString()));
        return result;
    }
    public override string ToString()
    {
        return string.Join("|", GetStrings());
    }
    public string ToColoredString()
    {
        return string.Join("|", GetColoredStrings());
    }

    public bool TryAddType(RoleAssign.RoleAssignType type)
    {
        if (Buckets.Any(x => x.RoleAssignTypes().Contains(type)) || Roles.Any(x => x.IsRoleAssignType(type)))
        {
            Types.Add(type);

            return true;
        }
        return false;
    }

    public void SetupTypes()
    {
        foreach (var type in EnumHelper.GetAllValues<RoleAssign.RoleAssignType>())
        {
            TryAddType(type);
        }
    }

    public enum Evil
    {
        ALWAYS,
        SOMETIMES,
        NEVER
    }

    public Evil IsEvil()
    {
        if (!Types.Contains(RoleAssign.RoleAssignType.Crewmate))
            return Evil.ALWAYS;

        return Types.Any(x => x != RoleAssign.RoleAssignType.Crewmate) ? Evil.SOMETIMES : Evil.NEVER;
    }
}
