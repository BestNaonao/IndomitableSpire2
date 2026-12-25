using System.Runtime.CompilerServices;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches;

// 原版在 OnPlay 前就让能力牌飞离打出区。首次选择后由 VersatileCardCmd 刷新实牌并调用原动画。
// 此时已有选项，前置补丁会放行该调用，之后的重放也照常走原版流程。
[HarmonyPatch(typeof(CardModel), nameof(PlayPowerCardFlyVfx))]
internal static class VersatilePowerFlyPatch
{
    [HarmonyPrefix]
    private static bool Prefix(CardModel __instance, ref Task __result)
    {
        if (__instance is not IVersatileCard { SelectedOptionId: null }) return true;
        __result = Task.CompletedTask;
        return false;
    }
    
    [UnsafeAccessor(UnsafeAccessorKind.Method)]
    internal static extern Task PlayPowerCardFlyVfx(CardModel card);
}