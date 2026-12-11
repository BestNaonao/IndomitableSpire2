using System.Reflection;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Hooks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Enchantment;

// 原版用同一个循环闪烁遗物栏和卡面。只替换三个预览界面的读取点，保留生成记录供其他钩子使用。
[HarmonyPatch]
internal static class EnchantmentOfferFlash
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(NCardRewardSelectionScreen), nameof(NCardRewardSelectionScreen.RefreshOptions));
        yield return AccessTools.AsyncMoveNext(AccessTools.Method(typeof(NSimpleCardSelectScreen), "FlashRelicsOnModifiedCards"));
        yield return AccessTools.Method(typeof(NMerchantCard), nameof(NMerchantCard.OnInventoryOpened));
        yield return AccessTools.AsyncMoveNext(AccessTools.Method(typeof(NMerchantCard), "DoRelicFlash"));
    }
    
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
        instructions.MethodReplacer(AccessTools.PropertyGetter(typeof(CardCreationResult), nameof(CardCreationResult.HasBeenModified)),
                AccessTools.Method(typeof(EnchantmentOfferFlash), nameof(ShouldFlash)))
            .MethodReplacer(AccessTools.PropertyGetter(typeof(CardCreationResult), nameof(CardCreationResult.ModifyingRelics)),
                AccessTools.Method(typeof(EnchantmentOfferFlash), nameof(RelicsToFlash)));
    
    // 即使原牌没有任何修改者，单独持有余薪也应走原版动画。
    private static bool ShouldFlash(CardCreationResult result) =>
        result.HasBeenModified || EnchantmentOfferPreview.FlashProvider(result) != null;
    
    internal static IEnumerable<RelicModel> RelicsToFlash(CardCreationResult? result)
    {
        // 商店在延迟结束后才读取当前货位，此时可能已经售空、补货或用尽机会。
        if (result == null) return [];
        if (EnchantmentOfferPreview.FlashProvider(result) is not {} winner)
            return result.ModifyingRelics;
        var source = FiniteEnchantmentHooks.FallbackSource(result.Card);
        List<RelicModel> relics = [];
        bool included = false;
        foreach (var relic in result.ModifyingRelics)
        {
            if (relic == source || relic == winner)
            {
                if (!included) relics.Add(winner);
                included = true;
            }
            else relics.Add(relic); // 保留蛋等其他修改者及其原有顺序。
        }
        if (!included) relics.Add(winner);
        return relics;
    }
}