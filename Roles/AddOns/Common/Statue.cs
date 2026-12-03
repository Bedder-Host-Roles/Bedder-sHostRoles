using System;
using AmongUs.GameOptions;

namespace BHR.Roles.AddOns.Common;

public class Statue : IAddon
{
    public CustomRoles Role => CustomRoles.Statue;
    private const int Id = 13800;
    public AddonTypes Type => AddonTypes.Harmful;
    public static bool IsEnable {get; private set;} = false;

    private static OptionItem SlowDown {get; set;}
    private static OptionItem PeopleAmount {get; set;}

    private static bool Active {get; set;}
    private static readonly HashSet<byte> CountNearplr = [];
    private static readonly Dictionary<byte, float> TempSpeed = [];

    public void SetupCustomOption()
    {
        Options.SetupAdtRoleOptions(Id, CustomRoles.Statue, canSetNum: true, tab: TabGroup.Addons, teamSpawnOptions: true);
        SlowDown = FloatOptionItem.Create(Id + 10, "StatueSlow", new(0f, 1.25f, 0.25f), 0f, TabGroup.Addons, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Statue])
             .SetValueFormat(OptionFormat.Multiplier);
        PeopleAmount = IntegerOptionItem.Create(Id + 11, "StatuePeopleToSlow", new(1, 5, 1), 3, TabGroup.Addons, false).SetParent(Options.CustomRoleSpawnChances[CustomRoles.Statue])
             .SetValueFormat(OptionFormat.Times);
    }

    public void Init()
    {
        IsEnable = false;
        CountNearplr.Clear();
        TempSpeed.Clear();
        Active = true;
    }

    public void Add(byte playerId, bool gameIsLoading = true)
    {
        var speed = Main.AllPlayerSpeed[playerId];
        TempSpeed[playerId] = speed;
        IsEnable = true;
    }
    public void Remove(byte playerId)
    {
        if (Math.Abs(Main.AllPlayerSpeed[playerId] - SlowDown.GetFloat()) <= 0.01)
        {
            Main.AllPlayerSpeed[playerId] = Main.AllPlayerSpeed[playerId] - SlowDown.GetFloat() + TempSpeed[playerId];
            playerId.GetPlayer()?.MarkDirtySettings();
        }
        TempSpeed.Remove(playerId);

        if (!TempSpeed.Any())
            IsEnable = false;
    }

    public static void AfterMeetingTasks()
    {
        foreach (var (statue, speed) in TempSpeed)
        {
            Main.AllPlayerSpeed[statue] = speed;
            statue.GetPlayer()?.MarkDirtySettings();
        }
        Active = false;
        CountNearplr.Clear();
        _ = new LateTask(() =>
        {
            Active = true;
        }, 6f);
    }

    private static void DoSlowdown(PlayerControl pc)
    {
        if (Active)
        {
            foreach (var plr in Main.EnumerateAlivePlayerControls().Where(p => Utils.GetDistance(p.transform.position, pc.transform.position) < 2f && p != pc && !CountNearplr.Contains(p.PlayerId)))
            {
                CountNearplr.Add(plr.PlayerId);
            }

            if (CountNearplr.Count >= PeopleAmount.GetInt())
            {
                if (Math.Abs(Main.AllPlayerSpeed[pc.PlayerId] - SlowDown.GetFloat()) > 0.01)
                {
                    Main.AllPlayerSpeed[pc.PlayerId] = SlowDown.GetFloat();
                    pc.MarkDirtySettings();
                }
            }
            else if (Math.Abs(Main.AllPlayerSpeed[pc.PlayerId] - SlowDown.GetFloat()) <= 0.01)
            {
                float tmpFloat = TempSpeed[pc.PlayerId];
                Main.AllPlayerSpeed[pc.PlayerId] = Main.AllPlayerSpeed[pc.PlayerId] - SlowDown.GetFloat() + tmpFloat;
                pc.MarkDirtySettings();
            }
        }
    }

    public void OnFixedUpdate(PlayerControl pc)
    {
        if (!pc.Is(CustomRoles.Statue)) return;
        if (!pc.IsAlive() && pc != null)
        {
            var currentSpeed = Main.AllPlayerSpeed[pc.PlayerId];
            var normalSpeed = Main.RealOptionsData.GetFloat(FloatOptionNames.PlayerSpeedMod);
            if (Math.Abs(currentSpeed - normalSpeed) > 0.01)
            {
                Main.AllPlayerSpeed[pc.PlayerId] = normalSpeed;
                pc.MarkDirtySettings();
            }
            return;
        }

        foreach (var PVC in Main.EnumeratePlayerControls())
        {
            if (!PVC.IsAlive())
            {
                CountNearplr.Remove(PVC.PlayerId);
            }
            if (CountNearplr.Contains(PVC.PlayerId) && Utils.GetDistance(PVC.transform.position, pc.transform.position) > 2f)
            {
                CountNearplr.Remove(PVC.PlayerId);
            }
        }

        DoSlowdown(pc);
    }
}
