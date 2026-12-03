using BHR.Roles.Core;
using BHR.Roles.Coven;
using BHR.Roles.Neutral;
using static BHR.Options;
using static BHR.Translator;

namespace BHR.Roles.Crewmate;

internal class CopyCat : RoleBase
{
    //===========================SETUP================================\\
    public override CustomRoles Role => CustomRoles.CopyCat;
    private const int Id = 11500;
    public static readonly HashSet<byte> playerIdList = [];

    public override bool IsDesyncRole => true;
    public override CustomRoles ThisRoleBase => CustomRoles.Impostor;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.CrewmatePower;
    //==================================================================\\

    private static OptionItem KillCooldown {get; set;}
    private static OptionItem CopyCrewVar {get; set;}
    private static OptionItem CopyTeamChangingAddon {get; set;}
    private static OptionItem CopyOnlyEnabledRoles {get; set;}

    private static float CurrentKillCooldown {get; set;} = new();
    public static readonly Dictionary<byte, List<CustomRoles>> OldAddons = [];

    public static readonly Dictionary<CustomRoles, List<CustomRoles>> BackwardsRoleMap = new() //TODO: add a command that explains the role mapping; add a command to configure it as well
    {
        {CustomRoles.Grenadier, [CustomRoles.Stealth, CustomRoles.Medusa]},
        {CustomRoles.TimeManager, [CustomRoles.TimeThief]},
        {CustomRoles.Doctor, [CustomRoles.Sunnyboy]},
        {CustomRoles.ScientistBHR, [CustomRoles.Sunnyboy]},
        {CustomRoles.Overseer, [CustomRoles.Consigliere]},
        {CustomRoles.Addict, [CustomRoles.Mercenary]},
        {CustomRoles.Mole, [CustomRoles.Miner]},
        {CustomRoles.ChiefOfPolice, [CustomRoles.Godfather, CustomRoles.Jackal]},
        {CustomRoles.TimeMaster, [CustomRoles.Twister]},
        {CustomRoles.Transporter, [CustomRoles.Disperser]},
        {CustomRoles.Cleanser, [CustomRoles.Eraser, CustomRoles.Bandit]},
        {CustomRoles.Oracle, [CustomRoles.Visionary]},
        {CustomRoles.Snitch, [CustomRoles.Workaholic]},
        {CustomRoles.Prosecutor, [CustomRoles.Councillor]},
        {CustomRoles.Benefactor, [CustomRoles.Taskinator]},
        {CustomRoles.TrackerBHR, [CustomRoles.EvilTracker]},
        {CustomRoles.Telecommunication, [CustomRoles.AntiAdminer]},
        {CustomRoles.Deceiver, [CustomRoles.Pursuer]},
        {CustomRoles.Veteran, [CustomRoles.CursedWolf]},
        {CustomRoles.Chameleon, [CustomRoles.Swooper, CustomRoles.Wraith]},
        {CustomRoles.Mayor, [CustomRoles.Vindicator, CustomRoles.Pickpocket]},
        {CustomRoles.Guardian, [CustomRoles.Opportunist, CustomRoles.BloodKnight, CustomRoles.Wildling]},
        {CustomRoles.Admirer, [CustomRoles.Cultist, CustomRoles.Virus, CustomRoles.Gangster, CustomRoles.Ritualist]},
        {CustomRoles.Reverie, [CustomRoles.Arrogance, CustomRoles.Juggernaut, CustomRoles.Berserker]},
        {CustomRoles.Alchemist, [CustomRoles.Sacrifist]},
        {CustomRoles.Merchant, [CustomRoles.MoonDancer, CustomRoles.Harvester]},
        {CustomRoles.Crusader, [CustomRoles.Jinx]},
        {CustomRoles.Requiter, [CustomRoles.Instigator]},
        {CustomRoles.Sheriff, [CustomRoles.Sidekick, CustomRoles.SerialKiller]},
        {CustomRoles.Socialite, [CustomRoles.Starspawn, CustomRoles.PlagueBearer]},
        {CustomRoles.Spy, [CustomRoles.Demon]},
        {CustomRoles.Vigilante, [CustomRoles.Maverick]}

    };

    public override void SetupCustomOption()
    {
        SetupRoleOptions(Id, TabGroup.CrewmateRoles, CustomRoles.CopyCat);
        KillCooldown = FloatOptionItem.Create(Id + 10, "CopyCatCopyCooldown", new(0f, 180f, 1f), 15f, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.CopyCat])
            .SetValueFormat(OptionFormat.Seconds);
        CopyCrewVar = BooleanOptionItem.Create(Id + 13, "CopyCrewVar", true, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.CopyCat]);
        CopyTeamChangingAddon = BooleanOptionItem.Create(Id + 14, "CopyTeamChangingAddon", false, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.CopyCat]);
        CopyOnlyEnabledRoles = BooleanOptionItem.Create(Id + 15, "CopyOnlyEnabledRoles", false, TabGroup.CrewmateRoles, false).SetParent(CustomRoleSpawnChances[CustomRoles.CopyCat]);
    }

    public override void Init()
    {
        playerIdList.Clear();
        CurrentKillCooldown = new();
        OldAddons.Clear();
    }

    public override void Add(byte playerId)
    {
        if (!playerIdList.Contains(playerId))
            playerIdList.Add(playerId);
        CurrentKillCooldown = KillCooldown.GetFloat();
        OldAddons[playerId] = [];
    }
    public override void Remove(byte playerId) //only to be used when copycat's role is going to be changed permanently
    {
        // Copy cat role wont be removed for now i guess
        // playerIdList.Remove(playerId);
    }
    public static bool CanCopyTeamChangingAddon() => CopyTeamChangingAddon.GetBool();
    public static bool NoHaveTask(byte playerId, bool ForRecompute) => playerIdList.Contains(playerId) && (playerId.GetPlayer().GetCustomRole().IsDesyncRole() || ForRecompute);
    public override bool CanUseKillButton(PlayerControl pc) => true;
    public override bool CanUseImpostorVentButton(PlayerControl pc) => playerIdList.Contains(pc.PlayerId);
    public override void SetKillCooldown(byte id) => Main.AllPlayerKillCooldown[id] = Utils.GetPlayerById(id).IsAlive() ? CurrentKillCooldown : 300f;
    public static void UnAfterMeetingTasks()
    {
        foreach (var playerId in playerIdList.ToArray())
        {
            var pc = playerId.GetPlayer();
            if (pc == null) continue;

            if (!pc.IsAlive())
            {
                if (!pc.HasGhostRole())
                {
                    pc.RpcSetCustomRole(CustomRoles.CopyCat, false, false);
                }
                continue;
            }
            ////////////           /*remove the settings for current role*/             /////////////////////

            var pcRole = pc.GetCustomRole();
            if (pcRole is not CustomRoles.Sidekick and not CustomRoles.Jackal and not CustomRoles.Refugee && !(!pc.IsAlive() && pcRole is CustomRoles.Retributionist) && pcRole != CustomRoles.CopyCat)
            {
                pc.GetRoleClass()?.OnRemove(pc.PlayerId);
                pc.RpcChangeRoleBasis(CustomRoles.CopyCat);
                pc.RpcSetCustomRole(CustomRoles.CopyCat, false, false);
                foreach (var addon in OldAddons[pc.PlayerId])
                {
                    pc.RpcSetCustomRole(addon, false, false);
                }
            }
            pc.ResetKillCooldown();
            pc.SetKillCooldown();
            OldAddons[pc.PlayerId].Clear();
        }
    }

    private static bool BlackList(CustomRoles role)
    {
        return role is CustomRoles.CopyCat or
            CustomRoles.Doomsayer or // CopyCat cannot guessed roles because he can be know others roles players
            CustomRoles.EvilGuesser or
            CustomRoles.NiceGuesser or
            CustomRoles.Famine;
    }

    private static CustomRoles GetCrewVariant(CustomRoles role)
    {
        if (role is CustomRoles.Trickster or CustomRoles.Illusionist)
            return CustomRolesHelper.AllRoles.Where(r => r.IsEnable() && !r.IsAdditionRole() && r.IsCrewmate() && !BlackList(r)).RandomElement();

        if (role is CustomRoles.Baker)
        {
            switch (Baker.CurrentBread())
            {
                case 0:
                    return CustomRoles.Overseer;
                case 1:
                    return CustomRoles.Deputy;
                case 2:
                    return CustomRoles.Medic;
                default:
                    break;
            }
        }

        if (role is CustomRoles.PotionMaster)
        {
            switch (PotionMaster.CurrentPotion())
            {
                case 0:
                    return CustomRoles.Overseer;
                case 1:
                    return CustomRoles.Medic;
                default:
                    break;
            }
        }

        var crewVariants = BackwardsRoleMap.Where(x => x.Value.Contains(role)).Select(x => x.Key).ToList();
        if (crewVariants.Count > 0) return crewVariants.RandomElement();
        return role;
    }

    public override bool ForcedCheckMurderAsKiller(PlayerControl killer, PlayerControl target)
    {
        CustomRoles role = target.Is(CustomRoles.Narc) ? CustomRoles.Sheriff : target.GetCustomRole();
        if (BlackList(role))
        {
            killer.Notify(GetString("CopyCatCanNotCopy"));
            killer.ResetKillCooldown();
            killer.SetKillCooldown();
            return false;
        }
        if (CopyCrewVar.GetBool())
        {
            role = GetCrewVariant(role);
        }
        if (Lich.IsCursed(target)) role = CustomRoles.Lich;
        if (role.IsCrewmate() && (role.IsEnable() || !CopyOnlyEnabledRoles.GetBool()))
        {
            if (role != CustomRoles.CopyCat)
            {
                Dictionary<byte, List<CustomRoles>> CurrentAddons = new()
                {
                    [killer.PlayerId] = []
                };
                foreach (var addon in killer.GetCustomSubRoles())
                {
                    CurrentAddons[killer.PlayerId].Add(addon);
                }

                killer.RpcChangeRoleBasis(role);
                killer.RpcSetCustomRole(role, false, false);
                killer.GetRoleClass()?.OnAdd(killer.PlayerId);
                killer.SyncSettings();
                
                foreach (var addon in CurrentAddons[killer.PlayerId].Where(x => !CustomRolesHelper.CheckAddonConfilct(x, killer)))
                {
                    OldAddons[killer.PlayerId].Add(addon);
                    Main.PlayerStates[killer.PlayerId].RemoveSubRole(addon);
                    Logger.Info($"{killer.GetNameWithRole()} had incompatible addon {addon}, removing addon", "CopyCat");
                }
            }
            if (CopyTeamChangingAddon.GetBool())
            {
                if (target.Is(CustomRoles.Madmate) || target.Is(CustomRoles.Rascal)) killer.RpcSetCustomRole(CustomRoles.Madmate);
                if (target.Is(CustomRoles.Charmed)) killer.RpcSetCustomRole(CustomRoles.Charmed);
                if (target.Is(CustomRoles.Infected)) killer.RpcSetCustomRole(CustomRoles.Infected);
                if (target.Is(CustomRoles.Recruit)) killer.RpcSetCustomRole(CustomRoles.Recruit);
                if (target.Is(CustomRoles.Contagious)) killer.RpcSetCustomRole(CustomRoles.Contagious);
                if (target.Is(CustomRoles.Soulless)) killer.RpcSetCustomRole(CustomRoles.Soulless);
                if (target.Is(CustomRoles.Admired) || target.Is(CustomRoles.Narc)) killer.RpcSetCustomRole(CustomRoles.Admired);
                if (target.Is(CustomRoles.Enchanted)) killer.RpcSetCustomRole(CustomRoles.Enchanted);
            }
            killer.RpcGuardAndKill(killer);
            killer.Notify(string.Format(GetString("CopyCatRoleChange"), Utils.GetRoleName(role)));
            return false;

        }
        killer.Notify(GetString("CopyCatCanNotCopy"));
        killer.ResetKillCooldown();
        killer.SetKillCooldown();
        return false;
    }
    public static string CopycatReminder(PlayerControl seer, PlayerControl seen = null, bool isForMeeting = false, bool isForHud = false)
    {
        if (playerIdList.Contains(seen.PlayerId) && !seen.Is(CustomRoles.CopyCat) && !seer.IsAlive() && seen.IsAlive())
        {
            return $"<size=1.5><i>{CustomRoles.CopyCat.ToColoredString()}</i></size>";
        }
        return string.Empty;
    }

    public override void SetAbilityButtonText(HudManager hud, byte playerId)
    {
        hud.ReportButton.OverrideText(GetString("ReportButtonText"));
        hud.KillButton.OverrideText(GetString("CopyButtonText"));
    }

    public static bool HasAddon(byte id, CustomRoles addon) => OldAddons[id].Contains(addon);
}
