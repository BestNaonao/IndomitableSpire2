using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches;

[HarmonyPatch(typeof(MerchantSynchronizer), "PurchaseEntry")]
public static class MerchantTransactionSyncPatch
{
    [HarmonyPrefix]
    private static bool Prefix(MerchantSynchronizer __instance, Player player, uint entryId, ref Task<bool> __result)
    {
        __result = MerchantTransactionQueue.Purchase(__instance, __instance.GetInventoryFor(player), entryId);
        return false; // 真正的购买仍由 Execute 内同一个原版非同步购买方法执行，只是多了串行链。
    }
}

[HarmonyPatch(typeof(MerchantSynchronizer), nameof(MerchantSynchronizer.OnMerchantEntered))]
public static class MerchantTransactionResetPatch
{
    [HarmonyPrefix]
    private static void Prefix(MerchantSynchronizer __instance) => MerchantTransactionQueue.Reset(__instance);
}

[HarmonyPatch(typeof(MerchantRoom), nameof(MerchantRoom.BeforeExit))]
public static class MerchantTransactionExitPatch
{
    [HarmonyPrefix]
    private static void Prefix(out MerchantSynchronizer __state)
    {
        __state = RunManager.Instance.MerchantSynchronizer;
        MerchantTransactionQueue.BeginExit(__state);
    }
    
    [HarmonyPostfix]
    private static async Task Postfix(Task __result, MerchantSynchronizer __state)
    {
        // 所有方的最后一笔购买先于各自的离店消息到达，此时才确定完整的购买队列。
        await __result;
        await MerchantTransactionQueue.DrainForExit(__state);
    }
}