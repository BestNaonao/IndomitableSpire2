using System.Runtime.CompilerServices;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Patches.Enchantment;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Hooks;

public static class FiniteEnchantmentHooks
{
    internal static event Action<Player>? OffersChanged;
    
    // 以附魔实例区分自动授予和事件明确赋予的同名附魔。进入永久牌组后即结束候选身份。
    private static readonly ConditionalWeakTable<EnchantmentModel, RelicModel> Fallbacks = new();
    private static readonly AccessTools.FieldRef<CardModel, EnchantmentModel?> Slot =
        AccessTools.FieldRefAccess<CardModel, EnchantmentModel?>("<Enchantment>k__BackingField");
    
    internal static void RememberFallback(EnchantmentModel enchantment, RelicModel relic) =>
        Fallbacks.AddOrUpdate(enchantment, relic);
    
    internal static RelicModel? FallbackSource(CardModel card) =>
        card.Enchantment is {} enchantment && Fallbacks.TryGetValue(enchantment, out var relic) ? relic : null;
    
    internal static void ForgetFallback(EnchantmentModel enchantment)
    {
        Fallbacks.Remove(enchantment);
        OfferKeywordChanges.Forget(enchantment);
    }
    
    internal static void InheritFallback(EnchantmentModel copy, EnchantmentModel? source)
    {
        if (source == null) return;
        OfferKeywordChanges.Inherit(copy, source);
        if (Fallbacks.TryGetValue(source, out var relic)) RememberFallback(copy, relic);
    }
    
    // 只在同步资格查询和显示副本构造期间投影未附魔状态。不触发真实卡牌的变更事件。
    internal readonly struct WithoutFallback : IDisposable
    {
        private readonly CardModel _card;
        private readonly EnchantmentModel? _fallback;
        private readonly OfferKeywordChanges? _keywords;
        
        internal WithoutFallback(CardModel card)
        {
            _card = card;
            if (card.Enchantment is not {} fallback || !Fallbacks.TryGetValue(fallback, out var relic) ||
                relic.Owner != card.Owner) return;
            _keywords = OfferKeywordChanges.For(fallback);
            if (_keywords != null && !HasActiveProvider(relic.Owner)) return;
            _fallback = fallback;
            _keywords?.Swap(card);
            Slot(card) = null;
        }
        
        public void Dispose()
        {
            if (_fallback == null) return;
            _keywords?.Swap(_card);
            Slot(_card) = _fallback;
        }
    }
    
    private static bool IsAvailable(RelicModel relic) => !relic.IsMelted && !relic.HasBeenRemovedFromState &&
        relic is IFiniteEnchantmentProvider { HasAvailableUses: true };
    
    internal static bool HasActiveProvider(Player owner)
    {
        if (!owner.IsActiveForHooks) return false;
        var relics = owner.Relics;
        for (int i = 0; i < relics.Count; i++)
            if (IsAvailable(relics[i])) return true;
        return false;
    }
    
    /// <summary>提案变更通知当前玩家的预览重新查询。包含遗物获取、移除、熔毁和卡牌入组扣次四条常规路径，以及手动调用的第五条逃生路径。</summary>
    public static void NotifyOffersChanged(Player owner) => OffersChanged?.Invoke(owner);
    
    /// <summary>
    /// 指定玩家和卡牌的全局唯一的提案裁决点。
    /// owner.Relics 的顺序与游戏钩子分发器 IterateHookListeners(null) 中该玩家的遗物段的顺序一致。
    /// 预览时只扫描这一段，避免每次绘制都构造整局监听列表，可以节约分配。统一检验提案的资质——是否可以附魔卡牌。
    /// </summary>
    /// <returns>胜者遗物和他的提案。为 null 时代表无提案。</returns>
    internal static (RelicModel Relic, EnchantmentOffer Offer)? Resolve(Player owner, CardModel card)
    {
        using var scope = new WithoutFallback(card);
        return FirstOffer(owner, card);
    }
    
    internal static (RelicModel Relic, EnchantmentOffer Offer)? FirstOffer(Player owner, CardModel card)
    {
        if (!owner.IsActiveForHooks || card.Owner != owner || card.Enchantment != null) return null;
        var relics = owner.Relics;
        for (var i = 0; i < relics.Count; i++)
        {
            var relic = relics[i];
            if (!IsAvailable(relic)) continue;
            var provider = (IFiniteEnchantmentProvider)relic;
            if (provider.GetEnchantmentOffer(card) is { Amount: > 0 } offer && offer.Enchantment.CanEnchant(card))
                return (relic, offer);
        }
        return null;
    }
    
    internal static bool ApplyToDeckCard(CardModel card, List<AbstractModel> modifyingModels)
    {
        var owner = card.Owner;
        var proposal = Resolve(owner, card); // 入组时重新裁决
        var fallback = card.Enchantment;
        RelicModel? native = null;
        if (fallback != null && Fallbacks.TryGetValue(fallback, out native) && proposal == null)
        {
            ForgetFallback(fallback);
            return false;
        }
        if (proposal is not {} winner) return false;
        var (relic, offer) = winner;
        var enchantment = offer.Enchantment.ToMutable();
        var keywords = fallback == null ? null : OfferKeywordChanges.For(fallback);
        bool applied = false;
        try
        {
            keywords?.Swap(card);
            if (fallback != null) CardCmd.ClearEnchantment(card);
            applied = CardCmd.Enchant(enchantment, card, offer.Amount) == enchantment && card.Enchantment == enchantment;
        }
        finally
        {
            // 若命令被拦截，恢复实际附魔和原版关键词来源；扣次发生在命令成功之后。
            if (!applied)
            {
                if (card.Enchantment == enchantment) CardCmd.ClearEnchantment(card);
                keywords?.Swap(card);
                if (fallback != null && card.Enchantment == null) card.EnchantInternal(fallback, fallback.Amount);
            }
        }
        if (fallback != null) ForgetFallback(fallback);
        if (!applied) return false;
        if (native != null) modifyingModels.Remove(native);
        modifyingModels.Add(relic);
        ((IFiniteEnchantmentProvider)relic).ConsumeEnchantmentUse(card); // 安全强转类型后调用消耗次数的接口方法
        return true;
    }
}