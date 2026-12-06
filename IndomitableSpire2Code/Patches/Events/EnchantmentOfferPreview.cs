using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Commands;
using IndomitableSpire2.IndomitableSpire2Code.Hooks;
using IndomitableSpire2.IndomitableSpire2Code.Services;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Rewards;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

// 候选牌始终保持原版模型身份。只在画牌面和查询悬浮提示期间使用附魔的显示副本。
[HarmonyPatch]
internal static class EnchantmentOfferPreview
{
    // 候选牌登记表，记录候选牌属于哪名玩家
    private static readonly ConditionalWeakTable<CardModel, Player> Offers = new();
    // 每名玩家缓存预览
    private static readonly ConditionalWeakTable<Player, EnchantmentPreviewCache> Previews = new();
    // 记录某个卡面节点在上一次渲染中属于谁、处于什么预览模式的快照
    private sealed record View(Player Owner, CardPreviewMode Mode);
    // 卡面节点记录表，用于让 Refresh 知道该重绘哪些节点、用什么参数重绘
    private static readonly ConditionalWeakTable<NCard, View> Views = new();
    
    static EnchantmentOfferPreview() => FiniteEnchantmentHooks.OffersChanged += Refresh;
    
    // 通用批量登记入口
    private static void Observe(IEnumerable<CardCreationResult> offers)
    {
        foreach (var offer in offers)
            ObserveCard(offer.Card);
    }
    
    // 构造卡牌奖励时登记为候选。登记 ≠ 有附魔资质，与渲染的实时判断分离，先有卡牌奖励、再获取遗物也能正确渲染。
    [HarmonyPostfix, HarmonyPatch(typeof(SpecialCardReward), MethodType.Constructor, typeof(CardModel), typeof(Player))]
    private static void ObserveCard(CardModel card)
    {
        if (card is { IsMutable: true, Owner: {} player })
            Offers.AddOrUpdate(card, player);
    }
    
    // 覆盖战斗卡牌奖励和商店卡牌奖励，后置处理也让步于修改卡牌奖励和商品的原版遗物
    [HarmonyPostfix, HarmonyPatch(typeof(Hook), nameof(Hook.TryModifyCardRewardOptions))]
    private static void AfterReward(List<CardCreationResult> cardRewardOptions) => Observe(cardRewardOptions);
    
    [HarmonyPostfix, HarmonyPatch(typeof(Hook), nameof(Hook.ModifyMerchantCardCreationResults))]
    private static void AfterMerchant(List<CardCreationResult> cards) => Observe(cards);
    
    // 已生成的卡奖在持有者新获得遗物后只通知该遗物，不经过总分发器。监听此方法可以让先看卡牌奖励、再拿遗物的情况也能正常预览。
    [HarmonyPostfix, HarmonyPatch(typeof(CardReward), "OnRelicObtained")]
    private static void AfterRewardChanged(List<CardCreationResult> ____cards) => Observe(____cards);
    
    // 选择卡牌时再登记一次，兜底覆盖"构造后才赋 Owner / 卡片被重建"等情形。
    [HarmonyPrefix, HarmonyPatch(typeof(CardReward), "OnSelect")]
    private static void BeforeRewardShown(List<CardCreationResult> ____cards) => Observe(____cards);
    
    // 事件给牌走的是简单网格选择命令而非 CardReward，这里补上最后一条展示路径。
    [HarmonyPrefix, HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromSimpleGridForRewards))]
    private static void BeforeEventOffers(List<CardCreationResult> cards) => Observe(cards);
    
    internal static CardModel? DisplayCopy(CardModel card)
    {
        var source = CustomCardPileCmd.GetPreviewSource(card);
        return Offers.TryGetValue(source, out var owner) ? GetEligiblePreview(card, source, owner) : null;
    }
    
    private static CardModel? GetEligiblePreview(CardModel card, CardModel source, Player owner)
    {
        // 守卫条件：实际所属玩家与登记的相同，未移除对局（如变化会将旧牌移除），对源卡牌有提案，并且未入堆（既是预览条件，也是入组条件）
        if (card.Owner != owner || source.HasBeenRemovedFromState ||
            FiniteEnchantmentHooks.Resolve(owner, source) is not {} winner || source.Pile != null) return null;
        // 放大或升级视图只显示源卡牌的真实候选的胜者，不为包装层另选一件遗物，避免副本嵌套。
        if (source != card && (card.Enchantment != null || !winner.Offer.Enchantment.CanEnchant(card))) return null;
        return Previews.GetValue(owner, static _ => new EnchantmentPreviewCache()).Get(card, winner.Offer);
    }
    
    // 悬浮提示替换
    [HarmonyPrefix, HarmonyPatch(typeof(CardModel), nameof(CardModel.HoverTips), MethodType.Getter)]
    private static bool Hover(CardModel __instance, ref IEnumerable<IHoverTip> __result)
    {
        if (DisplayCopy(__instance) is not {} copy) return true;
        // 卡面可能刚以其他目标绘制过；悬浮提示从当前基础数值开始。
        copy.DynamicVars.ClearPreview(); // 缓存副本跨绘制复用，残留上一次针对其他目标的预览值。
        __result = copy.HoverTips; // 副本不在候选册，第二次调用会落回原版调用，避免无限递归。
        return false;
    }
    
    [HarmonyPrefix, HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
    private static void BeginDraw(NCard __instance, CardPreviewMode previewMode, ref CardModel? ____model, out CardModel? __state)
    {
        __state = null;
        var source = ____model == null ? null : CustomCardPileCmd.GetPreviewSource(____model); // 查找源卡牌
        if (source == null || !Offers.TryGetValue(source, out var owner)) // 非候选则清除
        {
            Views.Remove(__instance);
            return;
        }
        if (!Views.TryGetValue(__instance, out var view) || view.Owner != owner || view.Mode != previewMode)
            Views.AddOrUpdate(__instance, new View(owner, previewMode)); // 仅在 Owner 或 Mode 实际变化时更新
        if (GetEligiblePreview(____model!, source, owner) is not {} copy) return;
        __state = ____model;
        ____model = copy;
    }
    
    // 即使原版渲染抛错也恢复真实模型；点击、购买、选择索引和序列化始终使用原卡。
    [HarmonyPostfix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
    private static void RestoreAfterDraw(ref CardModel? ____model, CardModel? __state) => EndDraw(ref ____model, __state);
    
    [HarmonyFinalizer, HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
    private static void EndDraw(ref CardModel? ____model, CardModel? __state)
    {
        if (__state != null) ____model = __state;
    }
    
    // 弥补遗物获取/移除/熔毁时的缺口，触发刷新重绘
    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.AddRelicInternal))]
    private static void AfterRelicAdded(Player __instance, RelicModel relic) => InventoryChanged(__instance, relic);
    
    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.RemoveRelicInternal))]
    private static void AfterRelicRemoved(Player __instance, RelicModel relic) => InventoryChanged(__instance, relic);
    
    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.MeltRelicInternal))]
    private static void AfterRelicMelted(Player __instance, RelicModel relic) => InventoryChanged(__instance, relic);
    
    private static void InventoryChanged(Player owner, RelicModel relic)
    {
        if (relic is IFiniteEnchantmentProvider) FiniteEnchantmentHooks.NotifyOffersChanged(owner);
    }
    
    // 先清理缓存，再遍历玩家的快照进行重绘
    private static void Refresh(Player player)
    {
        Previews.Remove(player);
        foreach (var (node, view) in Views.ToArray())
            if (view.Owner == player && GodotObject.IsInstanceValid(node) && node.IsInsideTree() && node.IsNodeReady())
                node.UpdateVisuals(node.DisplayingPile, view.Mode);
    }
    
    // 原版已通过 ShouldAddToDeck，并依次处理完普通及 Late 钩子；下一步同步插入永久牌组。
    [HarmonyPostfix, HarmonyPriority(Priority.Last), HarmonyPatch(typeof(Hook), nameof(Hook.ModifyCardBeingAddedToDeck))]
    private static void FinishAdmission(CardModel __result, List<AbstractModel> modifyingModels)
    {
        Offers.Remove(__result);
        FiniteEnchantmentHooks.ApplyToDeckCard(__result, modifyingModels);
    }
}
