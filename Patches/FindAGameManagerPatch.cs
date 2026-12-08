using System;
using System.Text.Json.Serialization;
using AmongUs.Matchmaking;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.Injection;
using InnerNet;

namespace BHR.Patches;

[Serializable]
public class ModFilter
{
    public Guid AcceptedValues;

    public string FilterType { get; } = "mod";
}

[HarmonyPatch(typeof(FindAGameManager), nameof(FindAGameManager.Start))]
internal static class FindAGameManagerStartPatch
{
    public static void Postfix(FindAGameManager __instance)
    {
        // TODO: See notes on how to implement this
        // See EHR for implementation reference
        // Guid guid = new(Main.PluginGuid4);

        // var filter = new BHRFilter()
        // {
        //     AcceptedValues = guid,
        // };
        // __instance.classicFilterSet.Filters.Add(new GameFilter("mod", Il2CppHelper.CastFast<ISubFilter>(filter)));

        // __instance.RefreshList();
    }
}