using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Abstracts;

/// <summary>由玩家持有的遗物实现。查询可重复执行，只有实际入组成功赋予附魔后才会扣次。</summary>
public interface IFiniteEnchantmentProvider
{
    /// <summary>仍有授予机会时参与已打开候选的刷新。</summary>
    bool HasAvailableUses { get; }
    
    /// <summary>对真实候选牌给出附魔原型与正整数层数。无次数或条件不符时返回 null；查询不得改变状态或推进 RNG。</summary>
    EnchantmentOffer? GetEnchantmentOffer(CardModel card);
    
    /// <summary>从本遗物扣除一次机会。card 是实际获得附魔的入组牌。</summary>
    void ConsumeEnchantmentUse(CardModel card);
}

/// <summary>Enchantment 为原型。仅当这张牌及附魔可由源牌的动态变量、升级、费用、关键词、重放与挂载状态还原时，才指定 CachePreview。</summary>
public readonly record struct EnchantmentOffer(EnchantmentModel Enchantment, int Amount = 1, bool CachePreview = false);