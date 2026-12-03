using UnityEngine;
using static BHR.Options;

namespace BHR.Roles.AddOns.Common;

internal class Spurt : IAddon
{
    public CustomRoles Role => CustomRoles.Spurt;
    private static OptionItem MinSpeed {get; set;}
    private static OptionItem Modulator {get; set;}
    private static OptionItem MaxSpeed {get; set;}
    private static OptionItem DisplaysCharge {get; set;}

    private static readonly Dictionary<byte, Vector2> LastPos = [];
    public static readonly Dictionary<byte, float> StartingSpeed = [];
    private static readonly Dictionary<byte, int> LastNum = [];
    private static readonly Dictionary<byte, long> LastUpdate = [];
    public AddonTypes Type => AddonTypes.Helpful;

    public void SetupCustomOption()
    {
        const int id = 28800;
        SetupAdtRoleOptions(id, CustomRoles.Spurt, canSetNum: true, teamSpawnOptions: true);
        MinSpeed = FloatOptionItem.Create(id + 7, "SpurtMinSpeed", new(0f, 3f, 0.25f), 0.75f, TabGroup.Addons, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Spurt])
            .SetValueFormat(OptionFormat.Multiplier);
        MaxSpeed = FloatOptionItem.Create(id + 8, "SpurtMaxSpeed", new(1.5f, 3f, 0.25f), 3f, TabGroup.Addons, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Spurt])
            .SetValueFormat(OptionFormat.Multiplier);
        Modulator = FloatOptionItem.Create(id + 9, "SpurtModule", new(0.25f, 3f, 0.25f), 1.25f, TabGroup.Addons, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Spurt])
            .SetValueFormat(OptionFormat.Multiplier);
        DisplaysCharge = BooleanOptionItem.Create(id + 10, "EnableSpurtCharge", false, TabGroup.Addons, false)
            .SetParent(CustomRoleSpawnChances[CustomRoles.Spurt]);
    }
    public void Init()
    { }
    public void Add(byte playerId, bool gameIsLoading = true)
    {
        foreach ((PlayerControl pc, float speed) in Main.EnumerateAlivePlayerControls().Zip(Main.AllPlayerSpeed.Values))
        {
            if (pc.Is(CustomRoles.Spurt))
            {
                LastPos[pc.PlayerId] = pc.GetCustomPosition();
                LastNum[pc.PlayerId] = 0;
                LastUpdate[pc.PlayerId] = Utils.TimeStamp;
                StartingSpeed[pc.PlayerId] = speed;
            }
        }
    }
    public void Remove(byte playerId)
    {
        LastPos.Remove(playerId);
        LastNum.Remove(playerId);
        LastUpdate.Remove(playerId);
        Main.AllPlayerSpeed[playerId] = StartingSpeed[playerId];
        StartingSpeed.Remove(playerId);
        playerId.GetPlayer()?.MarkDirtySettings();
    }

    public static void DeathTask(PlayerControl player)
    {
        if (!player.Is(CustomRoles.Spurt)) return;

        Main.AllPlayerSpeed[player.PlayerId] = StartingSpeed[player.PlayerId];
        player.MarkDirtySettings();
    }

    private static int DetermineCharge(PlayerControl player)
    {
        float minSpeed = MinSpeed.GetFloat();
        float maxSpeed = MaxSpeed.GetFloat();

        if (Mathf.Approximately(minSpeed, maxSpeed))
            return 100;

        return (int)((Main.AllPlayerSpeed[player.PlayerId] - minSpeed) / (maxSpeed - minSpeed) * 100);
    }

    public static string GetSuffix(PlayerControl player, bool isforhud = false, bool isformeeting = false)
    {
        if (!player.Is(CustomRoles.Spurt) || !DisplaysCharge.GetBool() || GameStates.IsMeeting || isformeeting)
            return string.Empty;

        int fontsize = isforhud ? 100 : 55;

        return $"<size={fontsize}%>{string.Format(Translator.GetString("SpurtSuffix"), DetermineCharge(player))}</size>";
    }

    public void OnFixedUpdate(PlayerControl pc)
    {
        if (!pc.Is(CustomRoles.Spurt) || !pc.IsAlive()) return;

        var pos = pc.GetCustomPosition();
        bool moving = Utils.GetDistance(pos, LastPos[pc.PlayerId]) > 1f || pc.MyPhysics.Animations.IsPlayingRunAnimation();
        LastPos[pc.PlayerId] = pos;

        float modulator = Modulator.GetFloat();
        float ChargeBy = Mathf.Clamp(modulator / 20 * 1.5f, 0.05f, 0.6f);
        float Decreaseby = Mathf.Clamp(modulator / 20 * 0.5f, 0.01f, 0.3f);

        int charge = DetermineCharge(pc);
        if (DisplaysCharge.GetBool() && !pc.IsModded() && LastNum[pc.PlayerId] != charge)
        {
            LastNum[pc.PlayerId] = charge;
            long now = Utils.TimeStamp;
            if (now != LastUpdate[pc.PlayerId])
            {
                Utils.NotifyRoles(SpecifySeer: pc, SpecifyTarget: pc);
                LastUpdate[pc.PlayerId] = now;
            }
        }

        if (!moving)
        {
            Main.AllPlayerSpeed[pc.PlayerId] += Mathf.Clamp(ChargeBy, 0f, MaxSpeed.GetFloat() - Main.AllPlayerSpeed[pc.PlayerId]);
            return;
        }

        if (charge > 1)
        {
            Main.AllPlayerSpeed[pc.PlayerId] -= Mathf.Clamp(Decreaseby, 0f, Main.AllPlayerSpeed[pc.PlayerId] - MinSpeed.GetFloat());
            pc.MarkDirtySettings();
        }
    }
}
