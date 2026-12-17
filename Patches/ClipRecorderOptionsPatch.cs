using System;
using BHR.Modules;

namespace BHR.Patches;

/// <summary>
/// Creates the local clip option immediately before the normal option saver loads.
/// Because this runs at the end of Options.CoLoadOptions, the option appears at
/// the very bottom of the Mod Settings list without requiring changes to the large
/// OptionHolder file.
/// </summary>
[HarmonyPatch(typeof(OptionSaver), nameof(OptionSaver.Load))]
internal static class ClipRecorderOptionsPatch
{
    internal static BooleanOptionItem ClipRecorderEnabled { get; private set; }
    internal static IntegerOptionItem ClipBufferLength { get; private set; }
    internal static IntegerOptionItem ClipFps { get; private set; }

    [HarmonyPrefix]
    private static void Prefix()
    {
        if (ClipRecorderEnabled != null) return;

        ClipRecorderEnabled = BooleanOptionItem.Create(
                60909,
                "Enable Clip Recorder",
                false,
                TabGroup.ModSettings,
                false)
            .SetGameMode(CustomGameMode.Standard)
            .SetHidden(OperatingSystem.IsAndroid()) as BooleanOptionItem;

        ClipBufferLength = IntegerOptionItem.Create(
                60910,
                "Clip Buffer Length",
                new(30, 60, 5),
                30,
                TabGroup.ModSettings,
                false)
            .SetGameMode(CustomGameMode.Standard)
            .SetValueFormat(OptionFormat.Seconds)
            .SetHidden(OperatingSystem.IsAndroid()) as IntegerOptionItem;

        ClipFps = IntegerOptionItem.Create(
                60911,
                "Clip FPS",
                new(30, 60, 5),
                30,
                TabGroup.ModSettings,
                false)
            .SetGameMode(CustomGameMode.Standard)
            .SetHidden(OperatingSystem.IsAndroid()) as IntegerOptionItem;
    }
}
