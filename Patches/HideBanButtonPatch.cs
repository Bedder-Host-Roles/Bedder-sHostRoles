namespace BHR;

[HarmonyPatch(typeof(ChatController), nameof(ChatController.Toggle))]
internal static class CancelBanMenuStuckPatch
{
    public static void Prefix(ChatController __instance)
    {
        if (__instance.IsOpenOrOpening && !__instance.IsAnimating)
        {
            // BanButton
            __instance.banButton.SetVisible(false);
        }
    }
}