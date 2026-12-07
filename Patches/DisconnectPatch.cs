namespace BHR;

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnDisconnected))]
class OnDisconnectedPatch
{
    public static void Postfix(/*AmongUsClient __instance*/)
    {
        Main.VisibleTasksCount = false;
        Patches.EnterCodeManagerPatch.tempRegion = null;
        Patches.EnterCodeManagerPatch.tempGameId = 0;
    }
}