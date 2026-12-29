using BHR.Roles.AddOns;
using static BHR.Options;
using static BHR.Translator;

namespace BHR.Roles.Crewmate;

internal class Merchant : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.Merchant;
    private const int Id = 8800;
    public override CustomRoles ThisRoleBase => CustomRoles.Crewmate;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.CrewmateSupport;
    //==================================================================\\

    private static List<CustomRoles> Addons {get;set;} = [];
    private static readonly Dictionary<byte, int> addonsSold = [];
    private static readonly Dictionary<byte, HashSet<byte>> bribedKiller = [];

    private static OptionItem OptionMaxSell {get;set;}
    private static OptionItem OptionMoneyPerSell {get;set;}
    private static OptionItem OptionMoneyRequiredToBribe {get;set;}
    private static OptionItem OptionNotifyBribery {get;set;}
    private static OptionItem OptionCanTargetCrew {get;set;}
    private static OptionItem OptionCanTargetImpostor {get;set;}
    private static OptionItem OptionCanTargetNeutral {get;set;}
    private static OptionItem OptionCanTargetCoven {get;set;}
    private static OptionItem OptionCanSellHelpful {get;set;}
    private static OptionItem OptionCanSellHarmful {get;set;}
    private static OptionItem OptionCanSellNeutral {get;set;}
    private static OptionItem OptionSellOnlyEnabledAddons {get;set;}
    private static int GetCurrentAmountOfMoney(byte playerId)
    {
        return (addonsSold[playerId] * OptionMoneyPerSell.GetInt()) - (bribedKiller[playerId].Count * OptionMoneyRequiredToBribe.GetInt());
    }

    public override void SetupCustomOption()
    {
        SetupRoleOptions(Id, TabGroup.CrewmateRoles, CustomRoles.Merchant);
        OptionMaxSell = IntegerOptionItem.Create(Id + 2, "MerchantMaxSell", new(1, 99, 1), 5, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]).SetValueFormat(OptionFormat.Times);
        OptionMoneyPerSell = IntegerOptionItem.Create(Id + 3, "MerchantMoneyPerSell", new(1, 99, 1), 1, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]).SetValueFormat(OptionFormat.Times);
        OptionMoneyRequiredToBribe = IntegerOptionItem.Create(Id + 4, "MerchantMoneyRequiredToBribe", new(1, 99, 1), 5, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]).SetValueFormat(OptionFormat.Times);
        OptionNotifyBribery = BooleanOptionItem.Create(Id + 5, "MerchantNotifyBribery", false, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]);
        OptionCanTargetCrew = BooleanOptionItem.Create(Id + 6, "MerchantTargetCrew", true, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]);
        OptionCanTargetImpostor = BooleanOptionItem.Create(Id + 7, "MerchantTargetImpostor", true, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]);
        OptionCanTargetNeutral = BooleanOptionItem.Create(Id + 8, "MerchantTargetNeutral", true, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]);
        OptionCanTargetCoven = BooleanOptionItem.Create(Id + 16, "MerchantTargetCoven", true, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]);
        OptionCanSellHelpful = BooleanOptionItem.Create(Id + 9, "MerchantSellHelpful", true, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]);
        OptionCanSellHarmful = BooleanOptionItem.Create(Id + 10, "MerchantSellHarmful", true, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]);
        OptionCanSellNeutral = BooleanOptionItem.Create(Id + 11, "MerchantSellMixed", true, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]);
        OptionSellOnlyEnabledAddons = BooleanOptionItem.Create(Id + 15, "MerchantSellOnlyEnabledAddons", false, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.Merchant]);

        OverrideTasksData.Create(Id + 17, TabGroup.CrewmateRoles, CustomRoles.Merchant);
    }
    public override void Init()
    {
        Addons.Clear();
        addonsSold.Clear();
        bribedKiller.Clear();

        if (OptionCanSellHelpful.GetBool())
        {
            Addons.AddRange(GroupedAddons[AddonTypes.Helpful]);
        }

        if (OptionCanSellHarmful.GetBool())
        {
            Addons.AddRange(GroupedAddons[AddonTypes.Harmful]);
        }

        if (OptionCanSellNeutral.GetBool())
        {
            Addons.AddRange(GroupedAddons[AddonTypes.Mixed]);
        }
        if (OptionSellOnlyEnabledAddons.GetBool())
        {
            Addons = Addons.Where(role => role.GetMode() != 0).ToList();
        }
    }

    public override void Add(byte playerId)
    {
        addonsSold[playerId] = 0;
        bribedKiller.TryAdd(playerId, []);
    }
    public override void Remove(byte playerId)
    {
        addonsSold.Remove(playerId);
        bribedKiller.Remove(playerId);
    }
    public override bool OnCheckMurderAsTarget(PlayerControl killer, PlayerControl target)
    {
        return !OnClientMurder(killer, target);
    }
    public override bool OnTaskComplete(PlayerControl player, int completedTaskCount, int totalTaskCount)
    {
        if (!player.IsAlive()) return true;

        if (addonsSold[player.PlayerId] >= OptionMaxSell.GetInt())
        {
            return true;
        }

        if (Addons.Count == 0)
        {
            player.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Merchant), GetString("MerchantAddonSellFail")));
            Logger.Info("No addons to sell.", "Merchant");
            return true;
        }

        // Nimble is restricted to Crewmates. Other addons continue to use
        // the Merchant target-faction settings and normal addon conflict rules.
        var AllAlivePlayer = Main.EnumerateAlivePlayerControls()
            .Where(x => x.PlayerId != player.PlayerId)
            .ToList()
            .GetAssignableAddons(
                Addons,
                OptionCanTargetCrew.GetBool(),
                OptionCanTargetImpostor.GetBool(),
                OptionCanTargetNeutral.GetBool(),
                OptionCanTargetCoven.GetBool())
            .Select(x => new
            {
                Player = x.Key,
                Addons = x.Value
                    .Where(addon => addon != CustomRoles.Nimble || x.Key.GetCustomRole().IsCrewmate())
                    .ToList()
            })
            .Where(x => x.Addons.Count > 0)
            .ToDictionary(x => x.Player, x => x.Addons);

        if (AllAlivePlayer.Count > 0)
        {
            var target = AllAlivePlayer.RandomElement();
            PlayerControl targetPlayer = target.Key;
            CustomRoles addon = target.Value.RandomElement();

            Logger.Info($"Merchant sold {addon} to {targetPlayer.GetRealName()}", "Merchant");

            targetPlayer.RpcSetCustomRole(addon, false, false);
            targetPlayer.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Merchant), GetString("MerchantAddonSell")));
            player.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Merchant), GetString("MerchantAddonDelivered")));

            addonsSold[player.PlayerId] += 1;
        }
        else
        {
            SellFail(player);
            return true;
        }

        static void SellFail(PlayerControl player)
        {
            player.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Merchant), GetString("MerchantAddonSellFail")));
            Logger.Info("All Alive Player Count = 0", "Merchant");
        }

        return true;
    }
    public override bool OnRoleGuess(bool isUI, PlayerControl target, PlayerControl guesser, CustomRoles role, ref bool guesserSuicide)
    {
        if (role != CustomRoles.Merchant) return false;
        if (IsBribedKiller(guesser, target))
        {
            guesser.ShowInfoMessage(isUI, GetString("BribedByMerchant2"));
            return true;
        }
        return false;
    }

    public static bool OnClientMurder(PlayerControl killer, PlayerControl target)
    {
        if (IsBribedKiller(killer, target))
        {
            NotifyBribery(killer, target);
            return true;
        }

        if (GetCurrentAmountOfMoney(target.PlayerId) >= OptionMoneyRequiredToBribe.GetInt())
        {
            NotifyBribery(killer, target);
            bribedKiller[target.PlayerId].Add(killer.PlayerId);
            return true;
        }

        return false;
    }

    public static bool IsBribedKiller(PlayerControl killer, PlayerControl target) => bribedKiller.TryGetValue(target.PlayerId, out var targets) && targets.Contains(killer.PlayerId);

    private static void NotifyBribery(PlayerControl killer, PlayerControl target)
    {
        killer.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Merchant), GetString("BribedByMerchant")));

        if (OptionNotifyBribery.GetBool())
        {
            target.Notify(Utils.ColorString(Utils.GetRoleColor(CustomRoles.Merchant), GetString("MerchantKillAttemptBribed")));
        }
    }
}
