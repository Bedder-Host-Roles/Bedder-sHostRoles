using System;
using System.Reflection;
using AmongUs.GameOptions;
using BHR.Modules;
using HarmonyLib;
using BHR.Roles.Core;
using static BHR.Options;
using static BHR.Translator;
using static BHR.Utils;

namespace BHR.Roles.Crewmate;

internal class Cheese : RoleBase
{
    public override CustomRoles Role => CustomRoles.Cheese;
    private const int Id = 21420;
    public override CustomRoles ThisRoleBase => CustomRoles.Crewmate;
    public override Custom_RoleType ThisRoleType => Custom_RoleType.CrewmateBasic;

    private enum TransformationMode
    {
        ChiefOfPolice,
        Sheriff,
        Archangel,
        Invincible
    }

    private static OptionItem TransformationOption { get; set; }
    private static readonly HashSet<byte> Transformed = [];

    // A host-forced task completion is sent back through the normal Among Us
    // task RPC so the Cheese player's task UI/state is completed as well.
    // The guard prevents that forced RPC from being counted as a second task.
    private static readonly HashSet<string> ForcedCompletions = [];

    public override void SetupCustomOption()
    {
        SetupRoleOptions(Id, TabGroup.CrewmateRoles, CustomRoles.Cheese);

        TransformationOption = StringOptionItem.Create(
            Id + 2,
            "CheeseTransformationMode",
            EnumHelper.GetAllNames<TransformationMode>(),
            0,
            TabGroup.CrewmateRoles,
            false
        ).SetParent(CustomRoleSpawnChances[CustomRoles.Cheese]);

    }

    public override void Init()
    {
        Transformed.Clear();
        ForcedCompletions.Clear();
    }

    public static bool ConsumeForcedCompletion(byte playerId, uint taskId)
        => ForcedCompletions.Remove(MakeCompletionKey(playerId, taskId));

    private static string MakeCompletionKey(byte playerId, uint taskId)
        => $"{playerId}:{taskId}";

    public override bool OnTaskComplete(PlayerControl player, int completedTaskCount, int totalTaskCount)
    {
        if (!AmongUsClient.Instance.AmHost || player == null || !player.IsAlive())
            return true;

        if (Transformed.Contains(player.PlayerId))
            return true;

        if (totalTaskCount <= 0 || completedTaskCount < totalTaskCount)
            return true;

        Transform(player);
        return true;
    }

    public static bool ShouldShortcutTask(PlayerTask task)
    {
        if (task == null) return false;

        // Long and multi-section tasks across the current Among Us maps.
        // Cheese completes the whole task after the first section/interaction.
        return task.TaskType.ToString() switch
        {
            "SubmitScan" or "StartReactor" or "AlignEngineOutput" or
            "InspectSample" or "EmptyChute" or "ClearAsteroids" or
            "FixWiring" or "FuelEngines" or "DivertPower" or "EmptyGarbage" or
            "WaterPlants" or "OpenWaterways" or "ReplaceWaterJug" or "RebootWifi" or
            "UnlockSafe" or "CalibrateDistributor" or "ResetBreakers" or
            "DevelopPhotos" or "RewindTapes" or "StartFans" or
            "BuildSandcastle" or "CrankGenerator" or "MonitorMushroom" or
            "PlayVideogame" or "TuneRadio" or "TestFrisbee" or
            "LiftWeights" or "CollectShells" or
            "DownloadData" or "UploadData" or "ExtractFuel" or
            "CollectSamples" or "RoastMarshmallow" or "HelpCritter" or
            "ReplaceParts" or "FixWeatherNode" or "HoistSupplies" or "FixAntenna" => true,
            _ => false
        };
    }

    private static bool SetTaskComplete(PlayerTask task)
    {
        try
        {
            var type = task.GetType();

            // In the current Among Us game libraries Complete is a method, not
            // a bool property. Invoke it through reflection so this code remains
            // compatible with builds where it was exposed differently.
            var method = type.GetMethod("Complete", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (method != null)
            {
                method.Invoke(task, null);
                return true;
            }

            var property = type.GetProperty("Complete", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property?.CanWrite == true)
            {
                property.SetValue(task, true);
                return true;
            }

            var field = type.GetField("Complete", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null)
            {
                field.SetValue(task, true);
                return true;
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"Unable to mark Cheese task complete: {ex.Message}", "Cheese");
        }

        return false;
    }

    public static void ShortcutTask(PlayerControl player, PlayerTask task)
    {
        if (player == null || task == null)
            return;

        try
        {
            // Mark the host copy complete immediately so Cheese's task count
            // advances on the same task completion event. Use reflection here
            // because the generated IL2CPP PlayerTask API can expose Complete
            // as either a property or a field between game builds.
            if (!SetTaskComplete(task))
                Logger.Warn($"Could not set Cheese task {task.Id} complete locally", "Cheese");

            // Complete the same task through the normal RPC path as well.
            // This is important for host-only BHR: the Cheese player's local
            // task list must receive the completion instead of only the host's
            // copy of GameData being changed.
            var key = MakeCompletionKey(player.PlayerId, task.Id);
            ForcedCompletions.Add(key);
            player.RpcCompleteTask(task.Id);
        }
        catch (Exception ex)
        {
            Logger.Warn($"Unable to shortcut Cheese task: {ex.Message}", "Cheese");
        }
    }

    public static bool IsCheeseTask(PlayerTask task)
    {
        if (task == null) return false;

        try
        {
            var ownerField = typeof(PlayerTask).GetField("Owner", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (ownerField?.GetValue(task) is PlayerControl owner)
                return owner.Is(CustomRoles.Cheese);
        }
        catch { }

        // On builds where PlayerTask.Owner is not exposed, identify the local owner
        // from the task list. This is sufficient for the player's own task UI.
        var localPlayer = PlayerControl.LocalPlayer;
        return localPlayer != null && localPlayer.Is(CustomRoles.Cheese) &&
               localPlayer.myTasks != null && localPlayer.myTasks.Contains(task);
    }

    /// <summary>
    /// NormalPlayerTask.NextStep is called when the player finishes one section of
    /// a multi-section task. PlayerControl.CompleteTask is too late to implement
    /// Cheese's one-section rule because it is only reached after the task has
    /// already reached its normal final section.
    /// </summary>
    public static bool CompleteAfterFirstSection(NormalPlayerTask task)
    {
        if (task == null || !IsCheeseTask(task) || !ShouldShortcutTask(task))
            return true;

        try
        {
            // Complete the local task immediately so the task list disappears on
            // the Cheese player's screen instead of requiring the remaining steps.
            task.Complete();

            var ownerField = typeof(PlayerTask).GetField("Owner", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var owner = ownerField?.GetValue(task) as PlayerControl ?? PlayerControl.LocalPlayer;
            if (owner != null && owner.Is(CustomRoles.Cheese))
                owner.RpcCompleteTask(task.Id);
        }
        catch (Exception ex)
        {
            Logger.Warn($"Unable to complete Cheese task after first section: {ex.Message}", "Cheese");
        }

        // Skip the game's original NextStep(), which would otherwise advance to
        // the next section and force Cheese to finish the entire task.
        return false;
    }

    [HarmonyPatch(typeof(NormalPlayerTask), nameof(NormalPlayerTask.NextStep))]
    private static class CheeseNextStepPatch
    {
        public static bool Prefix(NormalPlayerTask __instance)
            => CompleteAfterFirstSection(__instance);
    }

    private static void Transform(PlayerControl player)
    {
        Transformed.Add(player.PlayerId);

        var mode = (TransformationMode)TransformationOption.GetValue();

        CustomRoles targetRole = mode switch
        {
            TransformationMode.ChiefOfPolice => CustomRoles.ChiefOfPolice,
            TransformationMode.Sheriff => CustomRoles.Sheriff,
            TransformationMode.Archangel => CustomRoles.Archangel,
            TransformationMode.Invincible => CustomRoles.Invincible,
            _ => CustomRoles.Sheriff
        };

        player.RpcSetCustomRole(targetRole, false, false);
        player.GetRoleClass()?.OnAdd(player.PlayerId);

        if (targetRole == CustomRoles.Sheriff)
            player.ResetKillCooldown();
        else
            player.SetKillCooldown();

        player.Notify(GetString($"CheeseTransformed_{targetRole}"), time: 3f);
        player.MarkDirtySettings();
        NotifyRoles(SpecifySeer: player);
        NotifyRoles(SpecifyTarget: player);
    }
}
