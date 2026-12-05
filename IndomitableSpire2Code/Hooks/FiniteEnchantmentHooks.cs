using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Hooks;

public static class FiniteEnchantmentHooks
{
    internal static event Action<Player>? OffersChanged;
    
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
        if (!owner.IsActiveForHooks || card.Enchantment != null || card.Owner != owner) return null;
        var relics = owner.Relics;
        foreach (var relic in relics)
        {
            if (relic.IsMelted || relic.HasBeenRemovedFromState || relic is not IFiniteEnchantmentProvider provider)
                continue;
            if (provider.GetEnchantmentOffer(card) is { Amount: > 0 } offer && offer.Enchantment.CanEnchant(card))
                return (relic, offer);
        }
        return null;
    }
    
    internal static void ApplyToDeckCard(CardModel card, List<AbstractModel> modifyingModels)
    {
        var owner = card.Owner;
        if (Resolve(owner, card) is not {} winner) return; // 入组时重新裁决
        var (relic, offer) = winner;
        if (CardCmd.Enchant(offer.Enchantment.ToMutable(), card, offer.Amount) == null) return; // 附魔失败则早退，不扣次
        modifyingModels.Add(relic);
        ((IFiniteEnchantmentProvider)relic).ConsumeEnchantmentUse(card); // 安全强转类型后调用消耗次数的接口方法
        NotifyOffersChanged(owner);
    }
}