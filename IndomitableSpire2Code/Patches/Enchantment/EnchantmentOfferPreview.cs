using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Commands;
using IndomitableSpire2.IndomitableSpire2Code.Hooks;
using IndomitableSpire2.IndomitableSpire2Code.Services;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Enchantment;

// 候选牌始终保持原版模型身份。只在画牌面和查询悬浮提示期间使用附魔的显示副本。
[HarmonyPatch]
internal static class EnchantmentOfferPreview
{
    // 一个货位或奖励选项只有一份状态。原版负责写 Result.Card，旧卡面仍可沿引用找到最终模型。
    private sealed class Candidate(CardCreationResult result, Player owner)
    {
        public CardCreationResult Result { get; } = result;
        public Player Owner { get; } = owner;
        public HashSet<RelicModel>? MerchantListeners;
        public bool Retired;
    }
    private static readonly ConditionalWeakTable<CardModel, Candidate> Candidates = new();
    private static readonly ConditionalWeakTable<MerchantRoom, ConditionalWeakTable<Player, List<MerchantCardEntry>>> Stock = new();
    private static readonly Action<NInspectCardScreen> UpdateInspection =
        AccessTools.MethodDelegate<Action<NInspectCardScreen>>(AccessTools.Method(typeof(NInspectCardScreen), "UpdateCardDisplay"));
    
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
            Register(offer);
    }
    
    private static Candidate? Register(CardCreationResult result)
    {
        if (result.Card is not { IsMutable: true, Owner: {} owner }) return null;
        if (!Candidates.TryGetValue(result.originalCard, out var candidate) || candidate.Result != result)
        {
            candidate = new Candidate(result, owner);
            Candidates.AddOrUpdate(result.originalCard, candidate);
        }
        if (result.Card != result.originalCard) Candidates.AddOrUpdate(result.Card, candidate);
        return candidate;
    }
    
    internal static void RememberVisit(CardCreationResult result, RelicModel relic)
    {
        if (Register(result) is {} candidate) (candidate.MerchantListeners ??= []).Add(relic);
    }
    
    // 蛋的升级或升级查看器会再克隆一次；这里只沿真实附魔的克隆关系传递来源。
    [HarmonyPrefix, HarmonyPatch(typeof(EnchantmentModel), "DeepCloneFields")]
    private static void TrackClonedEnchantment(EnchantmentModel __instance)
    {
        var source = __instance.Card?.Enchantment;
        AutomaticEnchantmentHooks.InheritGrant(__instance, source);
        FiniteEnchantmentHooks.InheritFallback(__instance, source);
    }
    
    // 构造卡牌奖励时登记为候选。登记 ≠ 有附魔资质，与渲染的实时判断分离，先有卡牌奖励、再获取遗物也能正确渲染。
    [HarmonyPostfix, HarmonyPatch(typeof(SpecialCardReward), MethodType.Constructor, typeof(CardModel), typeof(Player))]
    private static void ObserveCard(CardModel card)
    {
        if (card is { IsMutable: true } && !Candidates.TryGetValue(card, out _))
            Register(new CardCreationResult(card));
    }
    
    // 在原版分发前登记选项；分发后绑定原版选出的最终模型。次数变化只重查有限提案，不重跑遗物。
    [HarmonyPrefix, HarmonyPatch(typeof(Hook), nameof(Hook.TryModifyCardRewardOptions))]
    private static void BeforeReward(List<CardCreationResult> cardRewardOptions) => Observe(cardRewardOptions);
    
    [HarmonyPostfix, HarmonyPatch(typeof(Hook), nameof(Hook.TryModifyCardRewardOptions))]
    private static void AfterReward(List<CardCreationResult> cardRewardOptions) => Observe(cardRewardOptions);
    
    [HarmonyPrefix, HarmonyPatch(typeof(Hook), nameof(Hook.ModifyMerchantCardCreationResults))]
    private static void BeforeMerchant(List<CardCreationResult> cards) => Observe(cards);
    
    [HarmonyPostfix, HarmonyPatch(typeof(Hook), nameof(Hook.ModifyMerchantCardCreationResults))]
    private static void AfterMerchant(List<CardCreationResult> cards) => Observe(cards);
    
    [HarmonyPostfix, HarmonyPatch(typeof(MerchantCardEntry), nameof(MerchantCardEntry.Populate))]
    private static void RememberStock(MerchantCardEntry __instance)
    {
        var owner = __instance.CreationResult?.Card.Owner;
        if (owner?.RunState.CurrentRoom is not MerchantRoom room) return;
        var entries = Stock.GetOrCreateValue(room).GetOrCreateValue(owner);
        if (!entries.Contains(__instance)) entries.Add(__instance);
    }
    
    // 打开的奖励页只调用新取得的遗物。沿用原回调的返回值，两轮结束后再刷新一次；
    // 即使只重复写入同一关键词，仍能察觉来源变化，无需为整页制作比较快照。
    [ThreadStatic] private static (Player? Owner, bool Changed) _openReward;
    internal static void RewardModified(Player owner)
    {
        if (_openReward.Owner == owner) _openReward.Changed = true;
    }
    
    [HarmonyPrefix, HarmonyPatch(typeof(CardReward), "OnRelicObtained")]
    private static void BeforeRewardChanged(List<CardCreationResult> ____cards, RelicModel relic, out (Player?, bool) __state)
    {
        __state = _openReward;
        _openReward = (____cards.Count > 0 && FiniteEnchantmentHooks.HasActiveProvider(relic.Owner) ? relic.Owner : null, false);
        Observe(____cards);
    }
    
    [HarmonyPostfix, HarmonyPatch(typeof(CardReward), "OnRelicObtained")]
    private static void AfterRewardChanged(List<CardCreationResult> ____cards)
    {
        // 同一实例可以被原地附魔，蛋也可能替换成一个新的升级模型。
        Observe(____cards);
        if (_openReward is ({} owner, true)) FiniteEnchantmentHooks.NotifyOffersChanged(owner);
    }
    
    [HarmonyFinalizer, HarmonyPatch(typeof(CardReward), "OnRelicObtained")]
    private static void RestoreRewardListener((Player?, bool) __state) => _openReward = __state;
    
    // 选择卡牌时再登记一次，兜底覆盖"构造后才赋 Owner / 卡片被重建"等情形。
    [HarmonyPrefix, HarmonyPatch(typeof(CardReward), "OnSelect")]
    private static void BeforeRewardShown(List<CardCreationResult> ____cards) => Observe(____cards);
    
    // 事件给牌走的是简单网格选择命令而非 CardReward，这里补上最后一条展示路径。
    [HarmonyPrefix, HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromSimpleGridForRewards))]
    private static void BeforeEventOffers(List<CardCreationResult> cards) => Observe(cards);
    
    internal static CardModel? DisplayCopy(CardModel card)
    {
        var source = CustomCardPileCmd.GetPreviewSource(card);
        return Candidates.TryGetValue(source, out var candidate) ? GetEligiblePreview(card, source, candidate) : null;
    }
    
    // 闪烁只需要提供者实例。与卡面共用源牌裁定，无需构造显示副本。
    internal static RelicModel? FlashProvider(CardCreationResult result)
    {
        var card = result.Card;
        if (!Candidates.TryGetValue(card, out var candidate) || candidate.Retired ||
            candidate.Result.Card != card || card.HasBeenRemovedFromState || card.Pile != null) return null;
        return FiniteEnchantmentHooks.Resolve(candidate.Owner, card)?.Relic;
    }
    
    private static CardModel? GetEligiblePreview(CardModel card, CardModel source, Candidate candidate)
    {
        var owner = candidate.Owner;
        var current = candidate.Result.Card;
        if (candidate.Retired || card.Owner != owner || current.HasBeenRemovedFromState) return null;
        if (source == card) card = current;
        using var baseScope = new FiniteEnchantmentHooks.WithoutFallback(current);
        if (FiniteEnchantmentHooks.FirstOffer(owner, current) is not {} winner || current.Pile != null) return null;
        // 放大或升级视图沿用源牌的胜者。缓存也比较去掉候补后的关键词，能识别其他来源重复给予的「保留」。
        using var viewScope = current == card ? default : new FiniteEnchantmentHooks.WithoutFallback(card);
        if (current != card && (card.Enchantment != null || !winner.Offer.Enchantment.CanEnchant(card))) return null;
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
        if (source == null || !Candidates.TryGetValue(source, out var candidate) || candidate.Retired)
        {
            Views.Remove(__instance);
            return;
        }
        var owner = candidate.Owner;
        if (!Views.TryGetValue(__instance, out var view) || view.Owner != owner || view.Mode != previewMode)
            Views.AddOrUpdate(__instance, new View(owner, previewMode)); // 仅在 Owner 或 Mode 实际变化时更新
        if (GetEligiblePreview(____model!, source, candidate) is not {} copy) return;
        __state = ____model;
        ____model = copy;
    }
    
    // 即使原版渲染抛错也恢复真实模型；点击、购买、选择索引和序列化始终使用原卡。
    [HarmonyPostfix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
    private static void RestoreAfterDraw(ref CardModel? ____model, CardModel? __state) => EndDraw(ref ____model, __state);
    
    // 原版构造升级副本时，DeepCloneFields 先复制附魔，AfterCloned 随后才清掉继承的订阅。
    // 源卡实际仍是同一附魔，这个来自副本的通知若重画源卡标签，会盖掉刚绘制的有限预览。
    [HarmonyPrefix, HarmonyPatch(typeof(NCard), "OnEnchantmentChanged")]
    private static bool HasEnchantmentChanged(NCard __instance, EnchantmentModel? ____subscribedEnchantment) =>
        __instance.Model?.Enchantment != ____subscribedEnchantment ||
        !Views.TryGetValue(__instance, out var view) || !FiniteEnchantmentHooks.HasActiveProvider(view.Owner);
    
    [HarmonyFinalizer, HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
    private static void EndDraw(ref CardModel? ____model, CardModel? __state)
    {
        if (__state != null) ____model = __state;
    }
    
    // 弥补遗物获取/移除/熔毁时的缺口，触发刷新重绘
    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.AddRelicInternal))]
    private static void AfterRelicAdded(Player __instance, RelicModel relic)
    {
        if (!FiniteEnchantmentHooks.HasActiveProvider(__instance)) return;
        bool redraw = relic is IFiniteEnchantmentProvider;
        if (!redraw && !AutomaticEnchantmentHooks.ModifiesStock(relic)) return;
        // 原版已运行的商品回调有可能消耗次数或随机数。只补发该实际商品尚未收到的回调，
        // 保持遗物监听顺序及货位顺序，送货员补入的新商品有自己的处理记录。
        if (__instance.RunState?.CurrentRoom is MerchantRoom room && Stock.TryGetValue(room, out var players) &&
            players.TryGetValue(__instance, out var entries))
        {
            foreach (var modifier in __instance.Relics.ToArray())
            {
                if (modifier.IsMelted || modifier.HasBeenRemovedFromState || !AutomaticEnchantmentHooks.ModifiesStock(modifier)) continue;
                foreach (var entry in entries.ToArray())
                {
                    if (entry.CreationResult is not {} result || Register(result)?.MerchantListeners?.Contains(modifier) == true ||
                        result.Card.Enchantment != null ||
                        FiniteEnchantmentHooks.Resolve(__instance, result.Card) == null) continue;
                    List<CardCreationResult> cards = [result];
                    AutomaticEnchantmentHooks.Merchant(modifier, __instance, cards);
                    Observe(cards);
                    redraw = true;
                }
            }
        }
        if (redraw) FiniteEnchantmentHooks.NotifyOffersChanged(__instance);
    }
    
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
                RefreshView(node, view);
    }
    
    private static void RefreshView(NCard node, View view)
    {
        if (node.Model == null) return;
        var source = CustomCardPileCmd.GetPreviewSource(node.Model);
        if (source != node.Model)
            for (var parent = node.GetParent(); parent != null; parent = parent.GetParent())
                if (parent is NInspectCardScreen inspector)
                {
                    UpdateInspection(inspector);
                    return;
                }
        if (Candidates.TryGetValue(source, out var candidate) && !candidate.Retired && candidate.Result.Card != source)
        {
            var result = candidate.Result;
            if (node.GetParent() is NGridCardHolder holder && holder.CardNode == node)
            {
                if (!result.Card.IsUpgradable) holder.SetIsPreviewingUpgrade(false);
                holder.ReassignToCard(result.Card, node.DisplayingPile, null, node.Visibility);
                OpenHoverTips.Refresh(node);
                return;
            }
            node.Model = result.Card;
        }
        node.UpdateVisuals(node.DisplayingPile, view.Mode);
        OpenHoverTips.Refresh(node);
    }
    
    // 原版悬浮框在打开时一次性生成。只重建已经显示的那个，保留鼠标/手柄的焦点和原版的对齐方式。
    private static class OpenHoverTips
    {
        private static readonly Dictionary<Control, NHoverTipSet> Active =
            (Dictionary<Control, NHoverTipSet>)AccessTools.Field(typeof(NHoverTipSet), "_activeHoverTips").GetValue(null)!;
        private static readonly Action<NCardHolder> ShowCard =
            AccessTools.MethodDelegate<Action<NCardHolder>>(AccessTools.Method(typeof(NCardHolder), "CreateHoverTips"));
        private static readonly Action<NMerchantCard> ShowStock =
            AccessTools.MethodDelegate<Action<NMerchantCard>>(AccessTools.Method(typeof(NMerchantCard), "CreateHoverTip"));
        
        public static void Refresh(NCard node)
        {
            if (Active.Count == 0) return;
            for (var parent = node.GetParent(); parent != null; parent = parent.GetParent())
            {
                if (parent is not Control control || !Active.ContainsKey(control)) continue;
                if (control is NCardHolder holder) ShowCard(holder);
                else if (control is NMerchantCard stock) ShowStock(stock);
                return;
            }
        }
    }
    
    [HarmonyPrefix, HarmonyPatch(typeof(NInspectCardScreen), "UpdateCardDisplay")]
    private static void BeforeInspection(List<CardModel> ____cards, int ____index)
    {
        var source = CustomCardPileCmd.GetPreviewSource(____cards[____index]);
        if (Candidates.TryGetValue(source, out var candidate) && !candidate.Retired && candidate.Result.Card != source &&
            FiniteEnchantmentHooks.HasActiveProvider(source.Owner))
            ____cards[____index] = candidate.Result.Card;
    }
    
    // 原版已通过 ShouldAddToDeck，并依次处理完普通及 Late 钩子；下一步同步插入永久牌组。
    [HarmonyPostfix, HarmonyPriority(Priority.Last), HarmonyPatch(typeof(Hook), nameof(Hook.ModifyCardBeingAddedToDeck))]
    private static void FinishAdmission(CardModel card, CardModel __result, List<AbstractModel> modifyingModels)
    {
        Candidates.TryGetValue(card, out var candidate);
        if (candidate != null) candidate.Retired = true; // 清理和赋予会同步通知卡面，此时已结束选择。
        bool applied;
        try { applied = FiniteEnchantmentHooks.ApplyToDeckCard(__result, modifyingModels); }
        catch
        {
            if (candidate != null) candidate.Retired = false;
            throw;
        }
        if (candidate != null)
        {
            Candidates.Remove(candidate.Result.originalCard);
            Candidates.Remove(candidate.Result.Card);
            if (applied && card != __result && candidate.Result.Card == card)
                candidate.Result.ModifyCard(__result); // 原版卡奖按实际入组实例移除选项。
        }
        Candidates.Remove(card);
        Candidates.Remove(__result);
        if (applied) FiniteEnchantmentHooks.NotifyOffersChanged(__result.Owner);
    }
}