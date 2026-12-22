using AmongUs.GameOptions;
using System;
using BHR.Roles.AddOns;
using BHR.Roles.AddOns.Common;
using BHR.Roles.AddOns.Crewmate;
using BHR.Roles.AddOns.Impostor;
using BHR.Roles.Core;
using BHR.Roles.Core.AssignManager;
using BHR.Roles.Core.DraftAssign;
using BHR.Roles.Coven;
using BHR.Roles.Crewmate;
using BHR.Roles.Double;
using BHR.Roles.Impostor;
using BHR.Roles.Neutral;
using static BHR.Roles.Core.CustomRoleManager;
using Rewired;

namespace BHR;

public static class CustomRolesHelper
{
    public static CustomRoles[] AllRoles { get; } = EnumHelper.GetAllValues<CustomRoles>();
    public static Dictionary<CustomRoles, Type> DuplicatedRoles { get; set; } // currently only handles mini (good-mini and evil-mini)
    public static Custom_Team[] AllRoleTypes { get; } = EnumHelper.GetAllValues<Custom_Team>();
    public static CustomRoles GetVNRole(this CustomRoles role) // RoleBase: Impostor, Shapeshifter, Crewmate, Engineer, Scientist
    {
        // Vanilla roles
        if (role.IsVanilla()) return role;
        if (role is CustomRoles.GM) return CustomRoles.Crewmate;
        if (role is CustomRoles.Killer) return CustomRoles.Impostor;

        // Role base
        if (role.GetStaticRoleClass() is not DefaultSetup) return role.GetStaticRoleClass().ThisRoleBase;

        //Default
        return role switch
        {
            CustomRoles.ShapeshifterBHR => CustomRoles.Shapeshifter,
            CustomRoles.PhantomBHR => CustomRoles.Phantom,
            CustomRoles.ScientistBHR => CustomRoles.Scientist,
            CustomRoles.EngineerBHR => CustomRoles.Engineer,
            CustomRoles.NoisemakerBHR => CustomRoles.Noisemaker,
            CustomRoles.TrackerBHR => CustomRoles.Tracker,
            CustomRoles.DetectiveBHR => CustomRoles.Detective,
            CustomRoles.ViperBHR => CustomRoles.Viper,
            CustomRoles.JudgeBHR => CustomRoles.Judge,

            _ => role.IsImpostor() ? CustomRoles.Impostor : CustomRoles.Crewmate,
        };
    }

    public static RoleTypes GetDYRole(this CustomRoles role) // Role has a kill button (Non-Impostor)
    {
        if (role is CustomRoles.Killer) return RoleTypes.Impostor; // FFA
        if (role.IsImpostor() && NarcManager.IsNarcAssigned()) // When Narc is in a game,make all Impostor roles desync roles so imps will be able to kill each other
            return role.GetStaticRoleClass().ThisRoleBase.GetRoleTypes();

        return (role.HasImpBasis(ForDesyncRole: false)) && !role.IsImpostor()
            ? role.GetStaticRoleClass().ThisRoleBase.GetRoleTypes()
            : RoleTypes.GuardianAngel;
    }

    public static bool HasImpKillButton(this PlayerControl player, bool considerVanillaShift = false)
    {
        if (player == null) return false;

        if (Options.CurrentGameMode is CustomGameMode.SpeedRun) return true;

        return player.GetCustomRole().HasImpBasis();
    }
    //This is a overall check for vanilla clients to see if they are imp basis 
    public static bool IsGhostRole(this CustomRoles role)
    {
        if (role.GetStaticRoleClass().ThisRoleType is
            Custom_RoleType.CrewmateGhosts or
            Custom_RoleType.CrewmateVanillaGhosts or
            Custom_RoleType.ImpostorGhosts)
            return true;

        return role is
        CustomRoles.EvilSpirit;

    }
    public static bool UsesCNOs(this CustomRoles role) => role.GetStaticRoleClass().UsesCNOs;
    public static bool IsBucketableRole(this CustomRoles role)
        => !role.IsGhostRole() && !role.IsVanilla() && !(role is CustomRoles.GM
                    or CustomRoles.SpeedBooster
                    or CustomRoles.NotAssigned
                    or CustomRoles.SuperStar
                    or CustomRoles.Killer
                    or CustomRoles.Mini
                    or CustomRoles.Apocalypse
                    or CustomRoles.Pariah
                    or CustomRoles.Coven)
            && !role.IsTNA() && !role.IsAdditionRole();

    public static bool HasGhostRole(this PlayerControl player) => player.GetCustomRole().IsGhostRole() || player.IsAnySubRole(x => x.IsGhostRole());

    // Role's basis role is an Impostor (regular imp,shapeshifter,phantom) role
    public static bool HasImpBasis(this CustomRoles role, bool ForDesyncRole = true)
        => role.GetVNRole() is CustomRoles.Impostor
            or CustomRoles.Shapeshifter
            or CustomRoles.Phantom or CustomRoles.ViperBHR
            || (ForDesyncRole && role.GetDYRole() is RoleTypes.Impostor
                or RoleTypes.Shapeshifter
                or RoleTypes.Phantom or RoleTypes.Viper);

    // Add-ons
    public static bool IsAdditionRole(this CustomRoles role) => role > CustomRoles.NotAssigned;

    public static bool IsAmneMaverick(this CustomRoles role) // ROLE ASSIGNING, NOT NEUTRAL TYPE
    {
        return role is
            CustomRoles.Jester or
            CustomRoles.Terrorist or
            CustomRoles.Opportunist or
            CustomRoles.PunchingBag or
            CustomRoles.Huntsman or
            CustomRoles.Executioner or
            CustomRoles.Vector or
            CustomRoles.Shaman or
            CustomRoles.Crewpostor or
            CustomRoles.Lawyer or
            CustomRoles.God or
            CustomRoles.Amnesiac or
            CustomRoles.Glitch or
            CustomRoles.Imitator or
            CustomRoles.Bandit or
            CustomRoles.Pestilence or
            CustomRoles.PlagueBearer or
            CustomRoles.Agitater or
            CustomRoles.Innocent or
            CustomRoles.Vulture or
            CustomRoles.Taskinator or
            CustomRoles.Starspawn or
            CustomRoles.Pursuer or
            CustomRoles.Revolutionist or
            CustomRoles.Provocateur or
            CustomRoles.Demon or
            CustomRoles.Hater or
            CustomRoles.Workaholic or
            CustomRoles.Solsticer or
            CustomRoles.Collector or
            CustomRoles.Sunnyboy or
            CustomRoles.Arsonist or
            CustomRoles.Maverick or
            CustomRoles.CursedSoul or
            CustomRoles.Specter or
            CustomRoles.Stalker or
            CustomRoles.Doomsayer or
            CustomRoles.SoulCollector or
            CustomRoles.Lich or
            CustomRoles.Death or
            CustomRoles.Berserker or
            CustomRoles.War or
            CustomRoles.Baker or
            CustomRoles.Famine or
            CustomRoles.Pirate or
            CustomRoles.Seeker or
            CustomRoles.Pixie or
            CustomRoles.Romantic or
            CustomRoles.RuthlessRomantic or
            CustomRoles.VengefulRomantic or
            CustomRoles.Doppelganger or
            CustomRoles.SchrodingersCat or
            CustomRoles.Follower;
    }
    public static bool IsAmneCrew(this PlayerControl target)
    {
        return target.IsCrewVenter()
                || target.GetCustomRole() is
                CustomRoles.Sheriff or
                CustomRoles.ChiefOfPolice or
                CustomRoles.LazyGuy or
                CustomRoles.SuperStar or
                CustomRoles.Celebrity or
                CustomRoles.Mayor or
                CustomRoles.Dictator or
                CustomRoles.NiceGuesser or
                CustomRoles.Bodyguard or
                CustomRoles.Observer or
                CustomRoles.Retributionist or
                CustomRoles.Lookout or
                CustomRoles.Admirer or
                CustomRoles.Cleanser or
                CustomRoles.CopyCat or
                CustomRoles.Deceiver or
                CustomRoles.Crusader or
                CustomRoles.Overseer or
                CustomRoles.Jailer or
                CustomRoles.Prosecutor or
                CustomRoles.Medic or
                CustomRoles.Medium or
                CustomRoles.Monarch or
                CustomRoles.Telecommunication or
                CustomRoles.Swapper or
                CustomRoles.Mechanic;
    }
    public static bool IsAmneNK(this CustomRoles role)
    {
        return role is
            CustomRoles.Sidekick or
            CustomRoles.Infectious or
            CustomRoles.Pyromaniac or
            CustomRoles.Wraith or
            CustomRoles.Shroud or
            CustomRoles.Pelican or
            CustomRoles.Refugee or
            CustomRoles.Parasite or
            CustomRoles.PlagueDoctor or
            CustomRoles.SerialKiller or
            CustomRoles.Werewolf or
            CustomRoles.Pickpocket or
            CustomRoles.Traitor or
            CustomRoles.Virus or
            CustomRoles.Spiritcaller or
            CustomRoles.Jackal or
            CustomRoles.Juggernaut or
            CustomRoles.BloodKnight or
            CustomRoles.Cultist;
    }
    public static bool IsTasklessCrewmate(this CustomRoles role)
    {
        // Based on Imp but counted as crewmate
        return role.HasImpBasis() && role.IsCrewmate();
    }
    public static bool IsTaskBasedCrewmate(this CustomRoles role)
    {
        return role is
            CustomRoles.Snitch or
            CustomRoles.FortuneTeller or
            CustomRoles.Marshall or
            CustomRoles.TimeManager or
            CustomRoles.Guardian or
            CustomRoles.Merchant or
            CustomRoles.Mayor or
            CustomRoles.Captain or
            CustomRoles.Transporter or
            CustomRoles.Retributionist or
            CustomRoles.Benefactor or
            CustomRoles.Alchemist;
    }
    public static bool IsCrewKiller(this CustomRoles role)
    {
        return role.GetStaticRoleClass().ThisRoleType is Custom_RoleType.CrewmateKilling;
    }
    public static bool IsCrewVenter(this PlayerControl target)
    {
        return target.Is(CustomRoles.EngineerBHR)
            || target.Is(CustomRoles.Mechanic)
            || target.Is(CustomRoles.CopyCat)
            || target.Is(CustomRoles.Telecommunication) && Telecommunication.CanUseVent()
            || Knight.CheckCanUseVent(target)
            || Vigilante.CheckCanUseVent(target)
            || target.Is(CustomRoles.Nimble);
    }
    public static bool IsNeutral(this CustomRoles role)
    {
        if (role is
            //FFA
            CustomRoles.Killer) return true;

        return role.IsNK() || role.IsNonNK() || role.IsNA() || role.IsMadmate();
    }
    public static bool IsNK(this CustomRoles role)
    {
        return role.GetStaticRoleClass().ThisRoleType is Custom_RoleType.NeutralKilling;
    }
    public static bool IsNonNK(this CustomRoles role) // ROLE ASSIGNING, NOT NEUTRAL TYPE
    {
        return role.IsNB() || role.IsNE() || role.IsNC() || role.IsNP();
    }
    public static bool IsNA(this CustomRoles role)
    {
        return role.GetStaticRoleClass().ThisRoleType is Custom_RoleType.NeutralApocalypse;
    }
    public static bool IsTNA(this CustomRoles role) // Transformed Neutral Apocalypse
    {
        return role is
            CustomRoles.Pestilence or
            CustomRoles.War or
            CustomRoles.Death or
            CustomRoles.Famine;
    }
    public static bool IsNB(this CustomRoles role)
    {
        return role.GetStaticRoleClass().ThisRoleType
            is Custom_RoleType.NeutralBenign;
    }
    public static bool IsNE(this CustomRoles role)
    {
        return role.GetStaticRoleClass().ThisRoleType
            is Custom_RoleType.NeutralEvil;
    }
    public static bool IsNC(this CustomRoles role)
    {
        return role.GetStaticRoleClass().ThisRoleType
            is Custom_RoleType.NeutralChaos;
    }
    public static bool IsNP(this CustomRoles role)
    {
        return role.GetStaticRoleClass().ThisRoleType
            is Custom_RoleType.NeutralPariah;
    }
    public static bool IsImpostor(this CustomRoles role) // IsImp
    {
        if (role.GetStaticRoleClass().ThisRoleType is
            Custom_RoleType.ImpostorVanilla or
            Custom_RoleType.ImpostorKilling or
            Custom_RoleType.ImpostorSupport or
            Custom_RoleType.ImpostorConcealing or
            Custom_RoleType.ImpostorHindering or
            Custom_RoleType.ImpostorGhosts) return true;

        return role is
            CustomRoles.Impostor or
            CustomRoles.Shapeshifter or
            CustomRoles.Phantom or
            CustomRoles.Viper;
    }
    public static bool IsCoven(this CustomRoles role)
    {
        return role.GetStaticRoleClass().ThisRoleType is
            Custom_RoleType.CovenKilling or
            Custom_RoleType.CovenPower or
            Custom_RoleType.CovenTrickery or
            Custom_RoleType.CovenUtility;
    }
    public static bool IsAbleToBeSidekicked(this CustomRoles role)
        => role.GetDYRole() == RoleTypes.Impostor && !role.IsImpostor() && !role.IsRecruitingRole();

    public static bool IsRecruitingRole(this CustomRoles role)
        => role is
            //Crewmate
            CustomRoles.Admirer or
            CustomRoles.ChiefOfPolice or

            //Impostor
            CustomRoles.Gangster or
            CustomRoles.Godfather or

            //Neutral
            CustomRoles.Cultist or
            CustomRoles.Infectious or
            CustomRoles.Jackal or
            CustomRoles.Virus or
            CustomRoles.Spiritcaller or

            //Coven
            CustomRoles.Ritualist;

    public static bool IsMadmate(this CustomRoles role)
    {
        return role.GetStaticRoleClass().ThisRoleType is Custom_RoleType.Madmate;
    }
    /// <summary>
    /// Role Changes the Crewmates Team, Including changing to Impostor.
    /// </summary>

    public static bool IsConverted(this CustomRoles role) => (role is CustomRoles.Egoist && Egoist.EgoistCountAsConverted.GetBool())
        || role is
            CustomRoles.Charmed or
            CustomRoles.Recruit or
            CustomRoles.Infected or
            CustomRoles.Contagious or
            CustomRoles.Soulless or
            CustomRoles.Madmate or
            CustomRoles.Enchanted;

    public static bool IsNotKnightable(this CustomRoles role)
    {
        return role is
            CustomRoles.Mayor or
            CustomRoles.Vindicator or
            CustomRoles.Dictator or
            CustomRoles.Knighted or
            CustomRoles.Glitch or
            CustomRoles.Pickpocket or
            CustomRoles.Stubborn or
            CustomRoles.Stealer;
    }
    public static bool IsSpeedRole(this CustomRoles role)
    {
        return role is
            CustomRoles.Flash or
            CustomRoles.Spurt or
            CustomRoles.Statue or
            CustomRoles.Alchemist or
            CustomRoles.Tired or
            CustomRoles.Sloth or
            CustomRoles.Zombie;
    }
    public static bool IsRevealingRole(this CustomRoles role, PlayerControl target)
    {
        return (role is CustomRoles.Mayor && Mayor.VisibleToEveryone(target))
            || (role is CustomRoles.SuperStar && SuperStar.VisibleToEveryone(target))
            || (role is CustomRoles.Marshall && target.AllTasksCompleted())
            || (role is CustomRoles.Workaholic && Workaholic.WorkaholicVisibleToEveryone.GetBool())
            || (role is CustomRoles.Doctor && Doctor.VisibleToEveryone(target))
            || (role is CustomRoles.Bait && Bait.BaitNotification.GetBool() && Inspector.CheckBaitCountType)
            || (role is CustomRoles.President && President.CheckReveal(target.PlayerId))
            || (role is CustomRoles.Captain && Captain.CrewCanFindCaptain());
    }
    public static bool IsBetrayalAddon(this CustomRoles role)
    {
        return role is CustomRoles.Madmate
            or CustomRoles.Egoist
            or CustomRoles.Charmed
            or CustomRoles.Recruit
            or CustomRoles.Infected
            or CustomRoles.Contagious
            or CustomRoles.Rascal
            or CustomRoles.Soulless
            or CustomRoles.Enchanted
            or CustomRoles.Narc;
    }

    public static bool IsBetrayalAddonV2(this CustomRoles role)
        => (role.IsBetrayalAddon() && role is not CustomRoles.Rascal)
            || role is CustomRoles.Admired;

    // This is not only used to check if an add-on is assigned mid-game
    // It can also be used to check if an add-on should never be removed
    public static bool IsAddonAssignedMidGame(this CustomRoles role)
        => role.IsBetrayalAddonV2()
        || role is CustomRoles.Knighted
                or CustomRoles.Cleansed
                or CustomRoles.Workhorse
                or CustomRoles.LastImpostor;

    public static bool IsImpOnlyAddon(this CustomRoles role)
    {
        return role is CustomRoles.Mare or
            CustomRoles.LastImpostor or
            CustomRoles.Tricky or
            CustomRoles.Mare or
            CustomRoles.Clumsy or
            CustomRoles.Mimic or
            CustomRoles.Stealer or
            CustomRoles.Circumvent or
            CustomRoles.Swift;
    }

    public static bool CheckImpCanSeeAllies(this PlayerControl pc, bool CheckAsSeer = false, bool CheckAsTarget = false)
    {
        if (pc.Is(CustomRoles.Narc) && CheckAsSeer) return false; // Narc cannot see Impostors
        if (Main.PlayerStates[pc.PlayerId].IsFalseRole) return false; // Necromancer or Randomizer

        //bool OnlyOneImp = Main.AliveImpostorCount < 2;
        return pc.GetCustomRole() switch
        {
            var r when r.IsImpostor() => true,
            CustomRoles.Refugee => true,
            CustomRoles.Crewpostor => (CheckAsSeer && Crewpostor.KnowsAllies.GetBool()) || (CheckAsTarget && Crewpostor.AlliesKnowCrewpostor.GetBool()),
            //CustomRoles.Parasite => OnlyOneImp,
            _ => false
        };
    }

    public static CustomRoles GetBetrayalAddon(this PlayerControl pc, bool forRecruiter = false)
    {
        //Soulless and Egoist are excluded because they don't actually change player's team.
        List<CustomRoles> BTAddonList = pc.GetCustomSubRoles().Where(x => x.IsBetrayalAddonV2() && x is not CustomRoles.Soulless and not CustomRoles.Egoist).ToList();

        //Get player's betrayal add-on,NotAssigned if player doesn't have betrayal addon
        var addon = BTAddonList.Any() ? BTAddonList.FirstOrDefault() : CustomRoles.NotAssigned;

        //for recruiting roles to get their respective betrayal add-on
        if (forRecruiter)
        {
            if (addon is CustomRoles.Narc) return CustomRoles.Admired;
            if (addon is CustomRoles.NotAssigned)
                return pc.GetCustomRole() switch //default addon for recruiting roles
                {
                    CustomRoles.Admirer => CustomRoles.Admired,
                    CustomRoles.Gangster or CustomRoles.Godfather => CustomRoles.Madmate,
                    CustomRoles.CursedSoul => CustomRoles.Soulless,
                    CustomRoles.Cultist => CustomRoles.Charmed,
                    CustomRoles.Infectious => CustomRoles.Infected,
                    CustomRoles.Jackal => CustomRoles.Recruit,
                    CustomRoles.Virus => CustomRoles.Contagious,
                    CustomRoles.Ritualist => CustomRoles.Enchanted,
                    _ => addon
                };
        }

        return addon;
    }

    public static bool CanBeRecruitedBy(this PlayerControl target, PlayerControl recruiter)
    {
        var addon = recruiter.GetBetrayalAddon(forRecruiter: true);
        //Mini shouldn't be recruited
        if (target.GetCustomRole() is CustomRoles.NiceMini or CustomRoles.EvilMini && Mini.Age < 18) return false;

        //loyal can't be recruited
        if (target.Is(CustomRoles.Loyal)) return false;

        //target already has this addon
        else if (target.Is(addon)) return false;

        //settings disabled,hurried cant be recruited
        else if (target.Is(CustomRoles.Hurried) && !Hurried.CanBeConverted.GetBool()) return false;

        //Coven Leader cant be recruited when they have the necronomicon
        else if (CovenManager.HasNecronomicon(target.PlayerId) && target.Is(CustomRoles.CovenLeader)) return false;

        return addon switch
        {
            CustomRoles.Charmed => Cultist.CanBeCharmed(target),
            CustomRoles.Madmate => recruiter.Is(CustomRoles.Gangster) ? target.CanBeMadmate(forGangster: true) : target.CanBeMadmate(forAdmirer: true),
            CustomRoles.Admired => Admirer.CanBeAdmired(target, recruiter),
            CustomRoles.Enchanted => Ritualist.CanBeConverted(target),
            CustomRoles.Recruit => Jackal.CanBeSidekick(target),
            CustomRoles.Infected => Infectious.CanBeBitten(target),
            CustomRoles.Contagious => target.CanBeInfected(),
            CustomRoles.Soulless => CursedSoul.CanBeSoulless(target),//Cursed Soul recruits players to Soulless by default
            _ => false
        };
    }

    public static bool IsPlayerImpostorTeam(this PlayerControl player, bool onlyMainRole = false) => Main.PlayerStates.TryGetValue(player.PlayerId, out var state) && state.IsPlayerImpostorTeam(onlyMainRole);
    public static bool IsPlayerImpostorTeam(this PlayerState player, bool onlyMainRole = false)
    {
        if (!onlyMainRole)
        {
            if (player.SubRoles.Contains(CustomRoles.Madmate)) return true;
            if (player.SubRoles.Any(x => (x.IsConverted() || x is CustomRoles.Admired or CustomRoles.Narc) && x is not CustomRoles.Madmate)) return false;
        }

        return (player.MainRole.IsImpostor() || player.MainRole.GetCustomRoleType() is Custom_RoleType.Madmate) && !player.IsNecromancer;
    }

    public static bool IsPlayerCrewmateTeam(this PlayerControl player, bool onlyMainRole = false) => Main.PlayerStates.TryGetValue(player.PlayerId, out var state) && state.IsPlayerCrewmateTeam(onlyMainRole);
    public static bool IsPlayerCrewmateTeam(this PlayerState player, bool onlyMainRole = false)
    {
        if (!onlyMainRole)
        {
            if (player.SubRoles.Contains(CustomRoles.Admired) || player.SubRoles.Contains(CustomRoles.Narc))
                return true;
            if (player.SubRoles.Any(x => (x.IsConverted()))) return false;
        }

        return player.MainRole.IsCrewmate() && !player.IsNecromancer;
    }

    public static bool IsPlayerNeutralTeam(this PlayerControl player, bool onlyMainRole = false) => Main.PlayerStates.TryGetValue(player.PlayerId, out var state) && state.IsPlayerNeutralTeam(onlyMainRole);
    public static bool IsPlayerNeutralTeam(this PlayerState player, bool onlyMainRole = false)
    {
        if (!onlyMainRole)
        {
            if (player.SubRoles.Any(x => x is CustomRoles.Admired or CustomRoles.Madmate or CustomRoles.Enchanted or CustomRoles.Narc)) return false;
            if (player.SubRoles.Any(x => (x.IsConverted() && x is not CustomRoles.Madmate or CustomRoles.Enchanted))) return true;
        }

        // Imp roles like crewposter and parasite is counted as netural, but should be treated as impostor team in general
        return player.MainRole.IsNeutral() && player.MainRole.GetCustomRoleType() is not Custom_RoleType.Madmate && !player.IsNecromancer;
    }

    public static bool IsPlayerCovenTeam(this PlayerControl player, bool onlyMainRole = false) => Main.PlayerStates.TryGetValue(player.PlayerId, out var state) && state.IsPlayerCovenTeam(onlyMainRole);
    public static bool IsPlayerCovenTeam(this PlayerState player, bool onlyMainRole = false)
    {
        if (!onlyMainRole)
        {
            if (player.SubRoles.Contains(CustomRoles.Enchanted)) return true;
            if (player.SubRoles.Contains(CustomRoles.Admired) || player.SubRoles.Contains(CustomRoles.Narc)) return false;
            if (player.SubRoles.Any(x => (x.IsConverted() && x is not CustomRoles.Enchanted))) return false;
        }

        return player.MainRole.IsCoven() || player.IsNecromancer;
    }
    public static Dictionary<PlayerControl, List<CustomRoles>> GetAssignableAddons(this List<PlayerControl> players, List<CustomRoles> addons, bool includeCrew = true, bool includeImps = true, bool includeNeutral = true, bool includeCoven = true)
    {
        return players.ToDictionary(player => player,
                pc => (!pc.Is(CustomRoles.Stubborn) &&
                        (!Cleanser.CantGetAddon() || (Cleanser.CantGetAddon() && !pc.Is(CustomRoles.Cleansed))) &&
                        (
                            (includeCrew && pc.GetCustomRole().IsCrewmate())
                            ||
                            (includeImps && pc.GetCustomRole().IsImpostor())
                            ||
                            (includeNeutral && pc.GetCustomRole().IsNeutral())
                            ||
                            (includeCoven && pc.GetCustomRole().IsCoven())
                        ) // Only check addon conflicts if player can get addons
                ) ? addons.Where(
                    a => a.IsAdditionRole() &&
                        !a.IsConverted() &&
                        CheckAddonConfilct(a, pc, checkLimitAddons: false)
                    ).ToList()
                : []
            );
    }

    private static bool IsAddonExcludedRole(PlayerControl pc) => pc.Is(CustomRoles.GM) || pc.Is(CustomRoles.LazyGuy);

    private static bool CheckAddonCanBeSettings(CustomRoles role, PlayerControl pc)
    {
        if (Options.AddonCanBeSettings.TryGetValue(role, out var o) && ((!o.Imp.GetBool() && pc.GetCustomRole().IsImpostor()) || (!o.Neutral.GetBool() && pc.GetCustomRole().IsNeutral()) || (!o.Crew.GetBool() && pc.GetCustomRole().IsCrewmate()) || (!o.Coven.GetBool() && pc.GetCustomRole().IsCoven())))
            return false;

        if (pc.Is(role)) return false;

        if ((pc.IsAnySubRole(x => x.IsSpeedRole()) || pc.GetCustomRole().IsSpeedRole()) && role.IsSpeedRole())
            return false;

        return true;
    }

    private static bool IsAddonXorConflict(CustomRoles addon, CustomRoles role)
    {
        // XOR conflict means the addon and role cannot coexist
        Options.AddonXorConflicts.TryGetValue(addon, out var conflicts);
        return conflicts != null && conflicts.Contains(role);
    }

    public static bool AddonXorConflicts(CustomRoles first, CustomRoles second)
        => first != second && (IsAddonXorConflict(first, second) || IsAddonXorConflict(second, first));

    private static bool IsNonGuessableBait(PlayerControl pc, CustomRoles role) => role == CustomRoles.Bait && ((pc.Is(CustomRoles.Onbound) && Bait.BaitNotification.GetBool()) || (pc.Is(CustomRoles.Rebound) && Bait.BaitNotification.GetBool()));

    private static bool FactionCannotBeGuesser(PlayerControl pc) => Options.GuesserMode.GetBool() && ((pc.GetCustomRole().IsCrewmate() && !Guesser.CrewCanBeGuesser.GetBool()) || (pc.GetCustomRole().IsNeutral() && !Guesser.NeutralCanBeGuesser.GetBool()) || (pc.GetCustomRole().IsImpostor() && !Guesser.ImpCanBeGuesser.GetBool()) || (pc.GetCustomRole().IsCoven() && !Guesser.CovenCanBeGuesser.GetBool()));
    private static bool RoleCannotBeGuesser(PlayerControl pc)
    {
        return (pc.Is(CustomRoles.Specter) && !Specter.CanGuess.GetBool())
            || (pc.Is(CustomRoles.Terrorist) && (!Terrorist.TerroristCanGuess.GetBool() || Terrorist.CanTerroristSuicideWin.GetBool()))
            || (pc.Is(CustomRoles.Workaholic) && !Workaholic.WorkaholicCanGuess.GetBool())
            || (pc.Is(CustomRoles.Solsticer) && !Solsticer.SolsticerCanGuess.GetBool())
            || (pc.Is(CustomRoles.God) && !God.CanGuess.GetBool());
    }
    private static bool CanBeGuesser(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Guesser) return true;

        if (FactionCannotBeGuesser(pc) || RoleCannotBeGuesser(pc))
            return false;
        if ((pc.GetCustomRole().IsCrewmate() && !Guesser.CrewCanBeGuesser.GetBool()) || (pc.GetCustomRole().IsNeutral() && !Guesser.NeutralCanBeGuesser.GetBool()) || (pc.GetCustomRole().IsImpostor() && !Guesser.ImpCanBeGuesser.GetBool()) || (pc.GetCustomRole().IsCoven() && !Guesser.CovenCanBeGuesser.GetBool()))
            return false;

        return true;
    }

    private static bool IsTaskless(PlayerControl pc) => pc.HasImpKillButton() || !Utils.HasTasks(pc.Data, false) || pc.GetCustomRole().IsTasklessCrewmate() || pc.Is(Custom_Team.Impostor) || pc.Is(Custom_Team.Coven);
    private static bool IsValidAlignmentForMundane(PlayerControl pc) => (pc.GetCustomRole().IsCrewmate() && !Mundane.CanBeOnCrew.GetBool()) || (pc.GetCustomRole().IsNeutral() && !Mundane.CanBeOnNeutral.GetBool());

    private static bool CanBeMundane(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Mundane) return true;

        if (IsTaskless(pc))
            return false;
        if (IsValidAlignmentForMundane(pc))
            return false;
        if (RoleCannotBeGuesser(pc))
            return false;

        // return true only when its a guesser, NG, guesser mode on with crew can guess (if crew role) and nnk can guess (if nnk)
        if (pc.Is(CustomRoles.Guesser) || pc.Is(CustomRoles.NiceGuesser)) return true;
        if (Options.GuesserMode.GetBool())
        {
            if (pc.GetCustomRole().IsNonNK() && Options.PassiveNeutralsCanGuess.GetBool())
                return true;
            if (pc.GetCustomRole().IsCrewmate() && Options.CrewmatesCanGuess.GetBool())
                return true;
        }

        return false;
    }

    private static bool CantGetBoundAddons(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Onbound && role != CustomRoles.Rebound)
            return false;

        return Doctor.VisibleToEveryone(pc)
            || (pc.Is(CustomRoles.Bait) && Bait.BaitNotification.GetBool())
            || pc.Is(CustomRoles.Workaholic) && Workaholic.WorkaholicVisibleToEveryone.GetBool();
    }

    private static bool AlignmentCantBeDoubleShot(PlayerControl pc)
    {
        if (Options.GuesserMode.GetBool())
        {
            if (DoubleShot.ImpCanBeDoubleShot.GetBool() && !pc.Is(CustomRoles.Guesser) && !pc.Is(CustomRoles.EvilGuesser) && (pc.Is(Custom_Team.Impostor) || pc.GetCustomRole().IsMadmate()) && !Options.ImpostorsCanGuess.GetBool())
                return true;
            if (DoubleShot.CrewCanBeDoubleShot.GetBool() && !pc.Is(CustomRoles.Guesser) && !pc.Is(CustomRoles.NiceGuesser) && (pc.Is(Custom_Team.Crewmate) && !Options.CrewmatesCanGuess.GetBool()))
                return true;
            if (DoubleShot.NeutralCanBeDoubleShot.GetBool() && !pc.Is(CustomRoles.Guesser) && !pc.Is(CustomRoles.Doomsayer) && ((pc.GetCustomRole().IsNonNK() && !Options.PassiveNeutralsCanGuess.GetBool()) || (pc.GetCustomRole().IsNK() && !Options.NeutralKillersCanGuess.GetBool()) || (pc.GetCustomRole().IsNA() && !Options.NeutralApocalypseCanGuess.GetBool())))
                return true;
            if (DoubleShot.CovenCanBeDoubleShot.GetBool() && !pc.Is(CustomRoles.Guesser) && (pc.Is(Custom_Team.Coven) && !Options.CovenCanGuess.GetBool()))
                return true;
        }

        return (pc.Is(Custom_Team.Impostor) && !DoubleShot.ImpCanBeDoubleShot.GetBool()) || (pc.Is(Custom_Team.Crewmate) && !DoubleShot.CrewCanBeDoubleShot.GetBool()) || (pc.Is(Custom_Team.Neutral) && !DoubleShot.NeutralCanBeDoubleShot.GetBool()) || (pc.Is(Custom_Team.Coven) && !DoubleShot.CovenCanBeDoubleShot.GetBool());
    }

    private static bool CanGetDoubleShot(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.DoubleShot) return true;

        //Guesser roles when not guesser mode
        if (!Options.GuesserMode.GetBool() && !pc.Is(CustomRoles.EvilGuesser) && !pc.Is(CustomRoles.NiceGuesser) && !pc.Is(CustomRoles.Doomsayer) && !pc.Is(CustomRoles.Guesser))
            return false;

        //If guesser mode but doomsayer can't die anyways
        if (pc.Is(CustomRoles.Doomsayer) && Doomsayer.DoesNotSuicideWhenMisguessing.GetBool())
            return false;

        if (pc.Is(CustomRoles.Workaholic) && !Workaholic.WorkaholicCanGuess.GetBool()
            || pc.Is(CustomRoles.Terrorist) && (!Terrorist.TerroristCanGuess.GetBool() || Terrorist.CanTerroristSuicideWin.GetBool())
            || (pc.Is(CustomRoles.Specter) && !Specter.CanGuess.GetBool())
            || (pc.Is(CustomRoles.Solsticer) && !Solsticer.SolsticerCanGuess.GetBool())
            || (pc.Is(CustomRoles.God) && !God.CanGuess.GetBool()))
            return false;

        if (AlignmentCantBeDoubleShot(pc))
            return false;

        return true;
    }

    private static bool CanGetKillAbilityAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Reach && role != CustomRoles.Overclocked)
            return true;

        return pc.CanUseKillButton() || pc.Is(CustomRoles.Narc);
    }

    private static bool CanGetLazyAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Lazy)
            return true;

        return Lazy.CheckConflicts(pc);
    }

    private static bool CanGetGhoulAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Ghoul)
            return true;

        return !pc.GetCustomRole().IsNeutral() && !pc.GetCustomRole().IsImpostor() && !pc.GetCustomRole().IsCoven() && !pc.GetCustomRole().IsTasklessCrewmate() && !pc.GetCustomRole().IsTaskBasedCrewmate();
    }

    private static bool CanGetBloodthirstAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Bloodthirst)
            return true;

        return pc.GetCustomRole().IsCrewmate() && !pc.GetCustomRole().IsTasklessCrewmate();
    }

    private static bool CanGetTorchAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Torch)
            return true;

        return pc.GetCustomRole().IsCrewmate() || pc.Is(CustomRoles.Narc);
    }

    private static bool CanGetFragileAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Fragile)
            return true;

        return (!pc.Is(CustomRoles.Opportunist) || !Opportunist.OppoImmuneToAttacksWhenTasksDone.GetBool()) && !pc.IsNeutralApocalypse();
    }

    private static bool CanGetUnluckyAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Unlucky)
            return true;

        return !pc.IsTransformedNeutralApocalypse();
    }

    private static bool CanGetMadmateAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Madmate)
            return true;

        return pc.CanBeMadmate() && !pc.IsAnySubRole(sub => sub.IsConverted());
    }

    private static bool CanGetRebirthAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Rebirth)
            return true;

        return !pc.IsNeutralApocalypse();
    }

    private static bool CanGetCrewOnlyAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Youtuber && role != CustomRoles.Rascal)
            return true;

        return pc.GetCustomRole().IsCrewmate();
    }

    private static bool CanGetEgoistAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Egoist)
            return true;

        return !pc.GetCustomRole().IsNeutral() && !pc.GetCustomRole().IsMadmate() && !pc.IsAnySubRole(sub => sub.IsConverted()) && !pc.GetCustomRole().IsCoven() && ((pc.GetCustomRole().IsImpostor() && Egoist.ImpCanBeEgoist.GetBool()) || (pc.GetCustomRole().IsCrewmate() && Egoist.CrewCanBeEgoist.GetBool()));
    }

    private static bool CanGetImpostorOnlyAddon(PlayerControl pc, CustomRoles role)
    {
        if (!new List<CustomRoles> { CustomRoles.Mimic, CustomRoles.Mare, CustomRoles.Stealer, CustomRoles.Tricky, CustomRoles.Swift, CustomRoles.Clumsy }.Contains(role))
            return true;

        return pc.GetCustomRole().IsImpostor();
    }

    private static bool CanGetNimbleAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Nimble)
            return true;

        return Knight.CheckCanUseVent(pc) || Vigilante.CheckCanUseVent(pc) || !pc.GetCustomRole().IsTasklessCrewmate();
    }

    private static bool CanGetCircumventAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Circumvent)
            return true;

        return !(pc.GetCustomRole() is CustomRoles.Vampire && !Vampire.CheckCanUseVent()) && !(pc.Is(CustomRoles.Witch) && Witch.ModeSwitchActionOpt.GetValue() == 1) && pc.Is(Custom_Team.Impostor);
    }

    private static bool CanGetParanoidAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Paranoia)
            return true;

        if (!pc.GetCustomRole().IsImpostor() && !pc.GetCustomRole().IsCrewmate() && !pc.GetCustomRole().IsCoven())
            return false;

        if ((pc.GetCustomRole().IsImpostor() && !Paranoia.CanBeImp.GetBool()) || (pc.GetCustomRole().IsCrewmate() && !Paranoia.CanBeCrew.GetBool()) || (pc.GetCustomRole().IsCoven() && !Paranoia.CanBeCov.GetBool()))
            return false;
        if (pc.GetCustomRole().IsNotKnightable() && Paranoia.DualVotes.GetBool())
            return false;
        return true;
    }

    private static bool CanGetLoyalAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Loyal)
            return true;

        if (pc.Is(CustomRoles.CopyCat) && CopyCat.CanCopyTeamChangingAddon())
            return false;
        if (!pc.GetCustomRole().IsImpostor() && !pc.GetCustomRole().IsCrewmate() && !pc.GetCustomRole().IsCoven())
            return false;
        if ((pc.GetCustomRole().IsImpostor() && !Loyal.ImpCanBeLoyal.GetBool()) || (pc.GetCustomRole().IsCrewmate() && !Loyal.CrewCanBeLoyal.GetBool()) || (pc.GetCustomRole().IsCoven() && !Loyal.CovenCanBeLoyal.GetBool()))
            return false;
        return true;
    }

    private static bool CanGetProhibitedAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Prohibited)
            return true;

        if (Prohibited.GetCountBlokedVents() <= 0 || !pc.CanUseVents())
            return false;
        if (pc.Is(CustomRoles.Jester) && Jester.CantMoveInVents.GetBool())
            return false;
        return true;
    }

    private static bool CanGetHurriedAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Hurried)
            return true;

        if (pc.Is(CustomRoles.Madmate) && !Hurried.CanBeOnMadMate.GetBool()) return false;
        if (!pc.GetCustomRole().IsCrewmate() && !pc.Is(CustomRoles.Madmate)) return false;
        if (pc.GetCustomRole().IsTasklessCrewmate()) return false;
        if (pc.GetCustomRole().IsTaskBasedCrewmate() && !Hurried.CanBeOnTaskBasedCrew.GetBool()) return false;
        return true;
    }

    private static bool CanGetEvaderAddon(PlayerControl pc, CustomRoles role)
    {
        if (role != CustomRoles.Evader)
            return true;

        return !pc.IsNeutralApocalypse();
    }

    public static bool CheckAddonConfilct(CustomRoles role, PlayerControl pc, bool checkLimitAddons = true, bool checkConditions = true)
    {
        // Only add-ons
        if (!role.IsAdditionRole() || pc == null) return false;

        if (IsAddonExcludedRole(pc)) return false;

        if (checkConditions && !CheckAddonCanBeSettings(role, pc)) return false;

        if (checkLimitAddons)
        {
            if (pc.HasSubRole() && pc.GetCustomSubRoles().Count >= Options.NoLimitAddonsNumMax.GetInt()) return false;
            if (Options.NoLimitAddonsNumMax.GetInt() == 0) return false;
        }

        // Check conflicts against existing add-ons as well as the main role.
        // Previously XOR conflicts only considered the main role, so two
        // mutually-exclusive add-ons could coexist on the same player.
        if (pc.GetCustomSubRoles().Any(existing => AddonXorConflicts(role, existing)) ||
            IsAddonXorConflict(role, pc.GetCustomRole()) ||
            IsNonGuessableBait(pc, role) ||
            !CanBeGuesser(pc, role) ||
            !CanBeMundane(pc, role) ||
            CantGetBoundAddons(pc, role) ||
            !CanGetDoubleShot(pc, role) ||
            !CanGetKillAbilityAddon(pc, role) ||
            !CanGetLazyAddon(pc, role) ||
            !CanGetGhoulAddon(pc, role) ||
            !CanGetBloodthirstAddon(pc, role) ||
            !CanGetTorchAddon(pc, role) ||
            !CanGetFragileAddon(pc, role) ||
            !CanGetUnluckyAddon(pc, role) ||
            !CanGetMadmateAddon(pc, role) ||
            !CanGetRebirthAddon(pc, role) ||
            !CanGetCrewOnlyAddon(pc, role) ||
            !CanGetEgoistAddon(pc, role) ||
            !CanGetImpostorOnlyAddon(pc, role) ||
            !CanGetNimbleAddon(pc, role) ||
            !CanGetCircumventAddon(pc, role) ||
            !CanGetParanoidAddon(pc, role) ||
            !CanGetLoyalAddon(pc, role) ||
            !CanGetProhibitedAddon(pc, role) ||
            !CanGetHurriedAddon(pc, role) ||
            !CanGetEvaderAddon(pc, role)
        )
            return false;

        return true;
    }
    public static RoleTypes GetRoleTypes(this CustomRoles role)
        => GetVNRole(role) switch // Dog Shit
        {
            CustomRoles.Crewmate => RoleTypes.Crewmate,
            CustomRoles.Impostor => RoleTypes.Impostor,
            CustomRoles.Scientist => RoleTypes.Scientist,
            CustomRoles.Engineer => RoleTypes.Engineer,
            CustomRoles.GuardianAngel => RoleTypes.GuardianAngel,
            CustomRoles.Shapeshifter => RoleTypes.Shapeshifter,
            CustomRoles.Noisemaker => RoleTypes.Noisemaker,
            CustomRoles.Phantom => RoleTypes.Phantom,
            CustomRoles.Tracker => RoleTypes.Tracker,
            CustomRoles.Detective => RoleTypes.Detective,
            CustomRoles.Viper => RoleTypes.Viper,
            CustomRoles.Judge => RoleTypes.Judge,
            _ => role.IsImpostor() ? RoleTypes.Impostor : RoleTypes.Crewmate,
        };

    public static RoleTypes GetRoleTypesDirect(this CustomRoles role)
    {
        return role switch
        {
            CustomRoles.Crewmate => RoleTypes.Crewmate,
            CustomRoles.Impostor => RoleTypes.Impostor,
            CustomRoles.Scientist => RoleTypes.Scientist,
            CustomRoles.Engineer => RoleTypes.Engineer,
            CustomRoles.GuardianAngel => RoleTypes.GuardianAngel,
            CustomRoles.Shapeshifter => RoleTypes.Shapeshifter,
            CustomRoles.Noisemaker => RoleTypes.Noisemaker,
            CustomRoles.Phantom => RoleTypes.Phantom,
            CustomRoles.Tracker => RoleTypes.Tracker,
            CustomRoles.Detective => RoleTypes.Detective,
            CustomRoles.Viper => RoleTypes.Viper,
            CustomRoles.Judge => RoleTypes.Judge,
            _ => role.IsImpostor() ? RoleTypes.Impostor : RoleTypes.Crewmate,
        };
    }
    public static bool IsDesyncRole(this CustomRoles role) => role.GetDYRole() != RoleTypes.GuardianAngel;
    /// <summary>
    /// Role is Madmate Or Impostor
    /// </summary>
    public static bool IsImpostorTeam(this CustomRoles role) => role.IsImpostor() || role == CustomRoles.Madmate;
    /// <summary>
    /// Role Is Not Impostor nor Madmate Nor Neutral nor Coven nor an Add-on
    /// </summary>
    public static bool IsCrewmate(this CustomRoles role) => !role.IsImpostor() && !role.IsNeutral() && !role.IsMadmate() && !role.IsCoven() && !role.IsAdditionRole();
    /// <summary>
    /// Role is Rascal or Madmate and not trickster.
    /// </summary>
    public static bool IsImpostorTeamV2(this CustomRoles role) => role == CustomRoles.Rascal || role == CustomRoles.Madmate || (role.IsImpostorTeamV3() && role != CustomRoles.Trickster && (!role.IsConverted() || role is CustomRoles.Madmate));
    /// <summary>
    /// Role Is Converting or neutral.
    /// </summary>
    public static bool IsNeutralTeamV2(this CustomRoles role) => (role.IsConverted() && role != CustomRoles.Madmate || role.IsNeutral()) && role != CustomRoles.Madmate;
    /// <summary>
    /// Role is not impostor nor rascal nor madmate nor converting nor neutral or role is trickster.
    /// </summary>
    public static bool IsCrewmateTeamV2(this CustomRoles role) => !(role.IsImpostorTeamV2() || role.IsNeutralTeamV2() || role.IsCovenTeam()) || role == CustomRoles.Trickster;
    /// <summary>
    /// Role is Enchanted Or Coven
    /// </summary>
    public static bool IsCovenTeam(this CustomRoles role) => role.IsCoven() || role == CustomRoles.Enchanted;
    public static bool IsImpostorTeamV3(this CustomRoles role) => role.IsImpostor() || role.IsMadmate();
    public static bool IsNeutralKillerTeam(this CustomRoles role) => role.IsNK() && !role.IsMadmate();
    public static bool IsPassiveNeutralTeam(this CustomRoles role) => role.IsNonNK() && !role.IsMadmate();
    public static bool IsNNK(this CustomRoles role) => role.IsNeutral() && !role.IsNK();
    public static bool IsVanilla(this CustomRoles role)
    {
        return role is
            CustomRoles.Crewmate or
            CustomRoles.Impostor or
            CustomRoles.Scientist or
            CustomRoles.Engineer or
            CustomRoles.GuardianAngel or
            CustomRoles.Shapeshifter or
            CustomRoles.Noisemaker or
            CustomRoles.Phantom or
            CustomRoles.Tracker or
            CustomRoles.Detective or
            CustomRoles.Viper or
            CustomRoles.Judge;
    }
    public static Custom_Team GetCustomRoleTeam(this CustomRoles role)
    {
        Custom_Team team = Custom_Team.Crewmate;
        if (role.IsImpostor()) team = Custom_Team.Impostor;
        if (role.IsNeutral()) team = Custom_Team.Neutral;
        if (role.IsCoven()) team = Custom_Team.Coven;
        if (role.IsAdditionRole()) team = Custom_Team.Addon;
        return team;
    }
    public static Custom_RoleType GetCustomRoleType(this CustomRoles role)
    {
        return role.GetStaticRoleClass().ThisRoleType;
    }
    public static bool RoleExist(this CustomRoles role, bool countDead = false) => Main.EnumeratePlayerControls().Any(x => x.Is(role) && (x.IsAlive() || countDead));
    public static int GetCount(this CustomRoles role)
    {
        if (role.IsVanilla())
        {
            if (Options.DisableVanillaRoles.GetBool()) return 0;
            var roleOpt = Main.NormalOptions.RoleOptions;
            return role switch
            {
                CustomRoles.Crewmate => roleOpt.GetNumPerGame(RoleTypes.Crewmate),
                CustomRoles.Scientist => roleOpt.GetNumPerGame(RoleTypes.Scientist),
                CustomRoles.Engineer => roleOpt.GetNumPerGame(RoleTypes.Engineer),
                CustomRoles.GuardianAngel => roleOpt.GetNumPerGame(RoleTypes.GuardianAngel),
                CustomRoles.Shapeshifter => roleOpt.GetNumPerGame(RoleTypes.Shapeshifter),
                CustomRoles.Noisemaker => roleOpt.GetNumPerGame(RoleTypes.Noisemaker),
                CustomRoles.Phantom => roleOpt.GetNumPerGame(RoleTypes.Phantom),
                CustomRoles.Tracker => roleOpt.GetNumPerGame(RoleTypes.Tracker),
                CustomRoles.Detective => roleOpt.GetNumPerGame(RoleTypes.Detective),
                CustomRoles.Viper => roleOpt.GetNumPerGame(RoleTypes.Viper),
                CustomRoles.Judge => roleOpt.GetNumPerGame(RoleTypes.Judge),
                _ => 0
            };
        }
        else
        {
            return Options.GetRoleCount(role);
        }
    }
    public static int GetMode(this CustomRoles role) => Options.GetRoleSpawnMode(role);
    public static float GetChance(this CustomRoles role)
    {
        if (role.IsVanilla())
        {
            var roleOpt = Main.NormalOptions.RoleOptions;
            return role switch
            {
                CustomRoles.Crewmate => roleOpt.GetChancePerGame(RoleTypes.Crewmate),
                CustomRoles.Scientist => roleOpt.GetChancePerGame(RoleTypes.Scientist),
                CustomRoles.Engineer => roleOpt.GetChancePerGame(RoleTypes.Engineer),
                CustomRoles.GuardianAngel => roleOpt.GetChancePerGame(RoleTypes.GuardianAngel),
                CustomRoles.Shapeshifter => roleOpt.GetChancePerGame(RoleTypes.Shapeshifter),
                CustomRoles.Noisemaker => roleOpt.GetChancePerGame(RoleTypes.Noisemaker),
                CustomRoles.Phantom => roleOpt.GetChancePerGame(RoleTypes.Phantom),
                CustomRoles.Tracker => roleOpt.GetChancePerGame(RoleTypes.Tracker),
                CustomRoles.Detective => roleOpt.GetChancePerGame(RoleTypes.Detective),
                CustomRoles.Viper => roleOpt.GetChancePerGame(RoleTypes.Viper),
                CustomRoles.Judge => roleOpt.GetChancePerGame(RoleTypes.Judge),
                _ => 0
            } / 100f;
        }
        else
        {
            return Options.GetRoleChance(role);
        }
    }
    public static bool IsEnable(this CustomRoles role) => role.GetCount() > 0;
    public static CountTypes GetCountTypes(this CustomRoles role)
       => role switch
       {
           CustomRoles.GM => CountTypes.OutOfGame,
           CustomRoles.Runner => CountTypes.OutOfGame,
           CustomRoles.Jackal => CountTypes.Jackal,
           CustomRoles.Sidekick => CountTypes.Jackal,
           CustomRoles.Doppelganger => CountTypes.Doppelganger,
           CustomRoles.Bandit => CountTypes.Bandit,
           CustomRoles.Pelican => CountTypes.Pelican,
           CustomRoles.Minion => CountTypes.Impostor,
           CustomRoles.Bloodmoon => CountTypes.Impostor,
           CustomRoles.Possessor => CountTypes.Impostor,
           CustomRoles.Demon => CountTypes.Demon,
           CustomRoles.BloodKnight => CountTypes.BloodKnight,
           CustomRoles.Cultist => CountTypes.Cultist,
           CustomRoles.Stalker => Stalker.SnatchesWins ? CountTypes.Crew : CountTypes.Stalker,
           CustomRoles.Arsonist => Arsonist.CanIgniteAnytime() ? CountTypes.Arsonist : CountTypes.Crew,
           CustomRoles.Shroud => CountTypes.Shroud,
           CustomRoles.Werewolf => CountTypes.Werewolf,
           CustomRoles.Wraith => CountTypes.Wraith,
           var r when r.IsNA() => CountTypes.Apocalypse,
           var r when r.IsCoven() => CountTypes.Coven,
           CustomRoles.Enchanted => CountTypes.Coven,
           CustomRoles.Summoner => CountTypes.Coven,
           CustomRoles.Summoned => CountTypes.None,
           CustomRoles.Agitater => CountTypes.Agitater,
           CustomRoles.Parasite => CountTypes.Impostor,
           CustomRoles.SerialKiller => CountTypes.SerialKiller,
           CustomRoles.Quizmaster => Quizmaster.CanKillsAfterMark() ? CountTypes.Quizmaster : CountTypes.Crew,
           CustomRoles.Juggernaut => CountTypes.Juggernaut,
           CustomRoles.Infectious or CustomRoles.Infected => CountTypes.Infectious,
           CustomRoles.Crewpostor => CountTypes.Impostor,
           CustomRoles.Pyromaniac => CountTypes.Pyromaniac,
           CustomRoles.PlagueDoctor => CountTypes.PlagueDoctor,
           CustomRoles.Virus => CountTypes.Virus,
           CustomRoles.Pickpocket => CountTypes.Pickpocket,
           CustomRoles.Traitor => CountTypes.Traitor,
           CustomRoles.Refugee => CountTypes.Impostor,
           CustomRoles.Huntsman => CountTypes.Huntsman,
           CustomRoles.Glitch => CountTypes.Glitch,
           CustomRoles.Spiritcaller => CountTypes.Spiritcaller,
           CustomRoles.RuthlessRomantic => CountTypes.RuthlessRomantic,
           CustomRoles.Shocker => CountTypes.Shocker,
           CustomRoles.SchrodingersCat => CountTypes.None,
           var p when p.IsNP() => CountTypes.None,
           CustomRoles.Solsticer => CountTypes.None,
           CustomRoles.Revenant => CountTypes.None,
           _ => role.IsImpostorTeam() ? CountTypes.Impostor : CountTypes.Crew,

           // CustomRoles.Phantom => CountTypes.OutOfGame,
           //   CustomRoles.CursedSoul => CountTypes.OutOfGame, // if they count as OutOfGame, it prevents them from winning lmao
       };
    public static CustomWinner GetNeutralCustomWinnerFromRole(this CustomRoles role) // only to be used for Neutrals
        => role switch
        {
            CustomRoles.Jester => CustomWinner.Jester,
            CustomRoles.Terrorist => CustomWinner.Terrorist,
            CustomRoles.Lovers => CustomWinner.Lovers,
            CustomRoles.Executioner => CustomWinner.Executioner,
            CustomRoles.Arsonist => CustomWinner.Arsonist,
            CustomRoles.Pyromaniac => CustomWinner.Pyromaniac,
            CustomRoles.Agitater => CustomWinner.Agitater,
            CustomRoles.Revolutionist => CustomWinner.Revolutionist,
            CustomRoles.Jackal => CustomWinner.Jackal,
            CustomRoles.Sidekick => CustomWinner.Sidekick,
            CustomRoles.God => CustomWinner.God,
            CustomRoles.Vector => CustomWinner.Vector,
            CustomRoles.Innocent => CustomWinner.Innocent,
            CustomRoles.Inquisitor => CustomWinner.Inquisitor,
            CustomRoles.Pelican => CustomWinner.Pelican,
            CustomRoles.Youtuber => CustomWinner.Youtuber,
            CustomRoles.Egoist => CustomWinner.Egoist,
            CustomRoles.Demon => CustomWinner.Demon,
            CustomRoles.Stalker => CustomWinner.Stalker,
            CustomRoles.Workaholic => CustomWinner.Workaholic,
            CustomRoles.Solsticer => CustomWinner.Solsticer,
            CustomRoles.Collector => CustomWinner.Collector,
            CustomRoles.BloodKnight => CustomWinner.BloodKnight,
            CustomRoles.Cultist => CustomWinner.Cultist,
            CustomRoles.Wraith => CustomWinner.Wraith,
            CustomRoles.Bandit => CustomWinner.Bandit,
            CustomRoles.Pirate => CustomWinner.Pirate,
            CustomRoles.SerialKiller => CustomWinner.SerialKiller,
            CustomRoles.Quizmaster => CustomWinner.Quizmaster,
            CustomRoles.Werewolf => CustomWinner.Werewolf,
            CustomRoles.Huntsman => CustomWinner.Huntsman,
            CustomRoles.Juggernaut => CustomWinner.Juggernaut,
            CustomRoles.Infectious => CustomWinner.Infectious,
            CustomRoles.Virus => CustomWinner.Virus,
            CustomRoles.Specter => CustomWinner.Specter,
            CustomRoles.CursedSoul => CustomWinner.CursedSoul,
            CustomRoles.Pickpocket => CustomWinner.Pickpocket,
            CustomRoles.Traitor => CustomWinner.Traitor,
            CustomRoles.Vulture => CustomWinner.Vulture,
            CustomRoles.Apocalypse => CustomWinner.Apocalypse,
            CustomRoles.Spiritcaller => CustomWinner.Spiritcaller,
            CustomRoles.Glitch => CustomWinner.Glitch,
            CustomRoles.PunchingBag => CustomWinner.PunchingBag,
            CustomRoles.Doomsayer => CustomWinner.Doomsayer,
            CustomRoles.Shroud => CustomWinner.Shroud,
            CustomRoles.Seeker => CustomWinner.Seeker,
            CustomRoles.SoulCollector => CustomWinner.SoulCollector,
            CustomRoles.RuthlessRomantic => CustomWinner.RuthlessRomantic,
            CustomRoles.Mini => CustomWinner.NiceMini,
            CustomRoles.Doppelganger => CustomWinner.Doppelganger,
            CustomRoles.Shocker => CustomWinner.Shocker,
            _ => throw new NotImplementedException()

        };
    public static CustomRoles GetNeutralCustomRoleFromCountType(this CountTypes type) //only to be used for NKs
        => type switch
        {
            CountTypes.OutOfGame => CustomRoles.GM,
            CountTypes.Jackal => CustomRoles.Jackal,
            CountTypes.Doppelganger => CustomRoles.Doppelganger,
            CountTypes.Bandit => CustomRoles.Bandit,
            CountTypes.Pelican => CustomRoles.Pelican,
            CountTypes.Demon => CustomRoles.Demon,
            CountTypes.BloodKnight => CustomRoles.BloodKnight,
            CountTypes.Cultist => CustomRoles.Cultist,
            CountTypes.Shroud => CustomRoles.Shroud,
            CountTypes.Werewolf => CustomRoles.Werewolf,
            CountTypes.Wraith => CustomRoles.Wraith,
            CountTypes.Apocalypse => CustomRoles.Apocalypse,
            CountTypes.Agitater => CustomRoles.Agitater,
            CountTypes.SerialKiller => CustomRoles.SerialKiller,
            CountTypes.Quizmaster => CustomRoles.Quizmaster,
            CountTypes.Juggernaut => CustomRoles.Juggernaut,
            CountTypes.Infectious => CustomRoles.Infectious,
            CountTypes.Pyromaniac => CustomRoles.Pyromaniac,
            CountTypes.Virus => CustomRoles.Virus,
            CountTypes.Pickpocket => CustomRoles.Pickpocket,
            CountTypes.Traitor => CustomRoles.Traitor,
            CountTypes.Huntsman => CustomRoles.Huntsman,
            CountTypes.Glitch => CustomRoles.Glitch,
            CountTypes.Stalker => CustomRoles.Stalker,
            CountTypes.Spiritcaller => CustomRoles.Spiritcaller,
            CountTypes.Arsonist => CustomRoles.Arsonist,
            CountTypes.RuthlessRomantic => CustomRoles.RuthlessRomantic,
            CountTypes.Shocker => CustomRoles.Shocker,
            _ => throw new NotImplementedException()
        };
    public static bool HasSubRole(this PlayerControl pc) => Main.PlayerStates[pc.PlayerId].SubRoles.Any();

    public static bool IsInRoleSlot(this CustomRoles role, RoleSlot slot)
    {
        if (!slot.Types.Any(x => role.IsRoleAssignType(x))) return false;

        if (slot.Roles.Contains(role)) return true;

        return slot.Buckets.Any(bucket => role.IsInRoleBucket(bucket));
    }

    /// <summary>
    /// Whether the role is in the given role bucket
    /// </summary>
    public static bool IsInRoleBucket(this CustomRoles role, RoleBucket bucket)
    {
        var roleType = role.GetStaticRoleClass().ThisRoleType;

        return bucket switch
        {
            RoleBucket.ImpostorKilling => roleType is Custom_RoleType.ImpostorKilling,
            RoleBucket.ImpostorSupport => roleType is Custom_RoleType.ImpostorSupport,
            RoleBucket.ImpostorConcealing => roleType is Custom_RoleType.ImpostorConcealing,
            RoleBucket.ImpostorHindering => roleType is Custom_RoleType.ImpostorHindering,
            RoleBucket.ImpostorCommon => roleType is Custom_RoleType.ImpostorSupport or Custom_RoleType.ImpostorConcealing or Custom_RoleType.ImpostorHindering,
            RoleBucket.ImpostorRandom => roleType is Custom_RoleType.ImpostorKilling or Custom_RoleType.ImpostorSupport or Custom_RoleType.ImpostorConcealing or Custom_RoleType.ImpostorHindering,

            RoleBucket.CrewmateBasic => roleType is Custom_RoleType.CrewmateBasic,
            RoleBucket.CrewmateSupport => roleType is Custom_RoleType.CrewmateSupport,
            RoleBucket.CrewmateKilling => roleType is Custom_RoleType.CrewmateKilling,
            RoleBucket.CrewmatePower => roleType is Custom_RoleType.CrewmatePower,
            RoleBucket.CrewmateInvestigative => roleType is Custom_RoleType.CrewmateInvestigative,
            RoleBucket.CrewmateCommon => roleType is Custom_RoleType.CrewmateBasic or Custom_RoleType.CrewmateSupport or Custom_RoleType.CrewmateKilling or Custom_RoleType.CrewmateInvestigative,
            RoleBucket.CrewmateRandom => roleType is Custom_RoleType.CrewmatePower or Custom_RoleType.CrewmateBasic or Custom_RoleType.CrewmateSupport or Custom_RoleType.CrewmateKilling or Custom_RoleType.CrewmateInvestigative,

            RoleBucket.NeutralBenign => roleType is Custom_RoleType.NeutralBenign,
            RoleBucket.NeutralEvil => roleType is Custom_RoleType.NeutralEvil,
            RoleBucket.NeutralChaos => roleType is Custom_RoleType.NeutralChaos,
            RoleBucket.NeutralKilling => roleType is Custom_RoleType.NeutralKilling,
            RoleBucket.NeutralApocalypse => roleType is Custom_RoleType.NeutralApocalypse,
            RoleBucket.NeutralPariah => roleType is Custom_RoleType.NeutralPariah,
            RoleBucket.NeutralRandom => roleType is Custom_RoleType.NeutralBenign or Custom_RoleType.NeutralEvil or Custom_RoleType.NeutralChaos or Custom_RoleType.NeutralKilling or Custom_RoleType.NeutralApocalypse or Custom_RoleType.NeutralPariah,

            RoleBucket.CovenPower => roleType is Custom_RoleType.CovenPower,
            RoleBucket.CovenKilling => roleType is Custom_RoleType.CovenKilling,
            RoleBucket.CovenTrickery => roleType is Custom_RoleType.CovenTrickery,
            RoleBucket.CovenUtility => roleType is Custom_RoleType.CovenUtility,
            RoleBucket.CovenCommon => roleType is Custom_RoleType.CovenTrickery or Custom_RoleType.CovenUtility,
            RoleBucket.CovenRandom => roleType is Custom_RoleType.CovenPower or Custom_RoleType.CovenKilling or Custom_RoleType.CovenTrickery or Custom_RoleType.CovenUtility,

            RoleBucket.Any => true,
            _ => false
        };
    }

    public static List<RoleAssign.RoleAssignType> RoleAssignTypes(this RoleBucket bucket)
    {
        return bucket switch
        {
            RoleBucket.ImpostorKilling or
            RoleBucket.ImpostorSupport or
            RoleBucket.ImpostorConcealing or
            RoleBucket.ImpostorHindering or
            RoleBucket.ImpostorCommon or
            RoleBucket.ImpostorRandom => [RoleAssign.RoleAssignType.Impostor],

            RoleBucket.CrewmateBasic or
            RoleBucket.CrewmateSupport or
            RoleBucket.CrewmateKilling or
            RoleBucket.CrewmatePower or
            RoleBucket.CrewmateCommon or
            RoleBucket.CrewmateRandom => [RoleAssign.RoleAssignType.Crewmate],

            RoleBucket.NeutralPariah or
            RoleBucket.NeutralBenign or
            RoleBucket.NeutralChaos or
            RoleBucket.NeutralEvil => [RoleAssign.RoleAssignType.NonKillingNeutral],
            RoleBucket.NeutralKilling => [RoleAssign.RoleAssignType.NeutralKilling],
            RoleBucket.NeutralApocalypse => [RoleAssign.RoleAssignType.NeutralApocalypse],
            RoleBucket.NeutralRandom => [RoleAssign.RoleAssignType.NonKillingNeutral, RoleAssign.RoleAssignType.NeutralKilling, RoleAssign.RoleAssignType.NeutralApocalypse],

            RoleBucket.CovenPower or
            RoleBucket.CovenKilling or
            RoleBucket.CovenTrickery or
            RoleBucket.CovenUtility or
            RoleBucket.CovenCommon or
            RoleBucket.CovenRandom => [RoleAssign.RoleAssignType.Coven],

            RoleBucket.Any => [RoleAssign.RoleAssignType.Impostor, RoleAssign.RoleAssignType.Crewmate, RoleAssign.RoleAssignType.NonKillingNeutral,
                RoleAssign.RoleAssignType.NeutralKilling, RoleAssign.RoleAssignType.NeutralApocalypse, RoleAssign.RoleAssignType.Coven],
            _ => []
        };
    }

    public static bool IsRoleAssignType(this CustomRoles role, RoleAssign.RoleAssignType type)
    {
        return type switch
        {
            RoleAssign.RoleAssignType.Impostor => role.IsImpostor(),
            RoleAssign.RoleAssignType.Crewmate => role.IsCrewmate(),
            RoleAssign.RoleAssignType.Coven => role.IsCoven(),
            RoleAssign.RoleAssignType.NeutralApocalypse => role.IsNA(),
            RoleAssign.RoleAssignType.NeutralKilling => role.IsNK(),
            RoleAssign.RoleAssignType.NonKillingNeutral => role.IsNonNK(),
            _ => false
        };
    }

    public static bool UsesJudgeAbilityAsTrigger(this CustomRoles role)
    {
        if (!Options.UseJudgeAbilityAsTrigger.GetBool()) return false;
        Type type = role.GetType();
        return type.GetMethod("OnJudge")?.DeclaringType == type;
    }
}
[Obfuscation(Exclude = true)]
public enum Custom_Team
{
    Crewmate,
    Impostor,
    Neutral,
    Coven,
    Addon,
}
[Obfuscation(Exclude = true)]
public enum Custom_RoleType
{
    // Impostors
    ImpostorVanilla,
    ImpostorKilling,
    ImpostorSupport,
    ImpostorConcealing,
    ImpostorHindering,
    ImpostorGhosts,
    Madmate,

    // Crewmate
    CrewmateVanilla,
    CrewmateVanillaGhosts,
    CrewmateBasic,
    CrewmateSupport,
    CrewmateKilling,
    CrewmatePower,
    CrewmateInvestigative,
    CrewmateGhosts,

    // Neutral
    NeutralBenign,
    NeutralEvil,
    NeutralChaos,
    NeutralKilling,
    NeutralApocalypse,
    NeutralPariah,

    // Coven
    CovenPower,
    CovenKilling,
    CovenTrickery,
    CovenUtility,

    None
}
[Obfuscation(Exclude = true)]
public enum CountTypes
{
    OutOfGame,
    None,
    Crew,
    Impostor,
    Jackal,
    Doppelganger,
    Bandit,
    Pelican,
    PlagueDoctor,
    Demon,
    BloodKnight,
    Poisoner,
    Charmed,
    Cultist,
    Wraith,
    SerialKiller,
    Juggernaut,
    Infectious,
    Virus,
    Stalker,
    Pickpocket,
    Traitor,
    Spiritcaller,
    Quizmaster,
    Apocalypse,
    Glitch,
    Arsonist,
    Huntsman,
    Pyromaniac,
    Shroud,
    Werewolf,
    Agitater,
    RuthlessRomantic,
    Shocker,
    Coven
}
[Obfuscation(Exclude = true)]
public enum RoleBucket
{
    Any,

    // Impostors
    ImpostorKilling,
    ImpostorSupport,
    ImpostorConcealing,
    ImpostorHindering,
    ImpostorCommon, // Common = All except Killing
    ImpostorRandom,

    // Crewmate
    CrewmateBasic,
    CrewmateSupport,
    CrewmateKilling,
    CrewmatePower,
    CrewmateInvestigative,
    CrewmateCommon, // Common = All except Power
    CrewmateRandom,

    // Neutral
    NeutralBenign,
    NeutralEvil,
    NeutralChaos,
    NeutralKilling,
    NeutralApocalypse,
    NeutralPariah,
    NeutralRandom,

    // Coven
    CovenPower,
    CovenKilling,
    CovenTrickery,
    CovenUtility,
    CovenCommon, // Common = All except Power and Killing
    CovenRandom,


    None
}
