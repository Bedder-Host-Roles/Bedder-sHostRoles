using System;
using BHR.Modules;
using UnityEngine;

namespace BHR.Patches;

[HarmonyPatch(typeof(ControllerManager), nameof(ControllerManager.Update))]
internal static class ClipRecorderPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        try
        {
            ClipRecorder.Tick();
        }
        catch (Exception ex)
        {
            Logger.Error(ex.ToString(), "ClipRecorderPatch");
        }
    }
}
