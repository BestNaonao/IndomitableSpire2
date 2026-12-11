using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Services;

/// <summary>纯优化层。回答怎么拿到那张显示副本。</summary>
internal sealed class EnchantmentPreviewCache
{
    // 事件有八张候选牌各有普通和升级视图时也能同时保留。离开界面后仍由 RunState 持有的旧候选不会无限积累。
    private readonly Entry?[] _entries = new Entry?[16];
    private int _nextSlot; // 轮转游标，无需 LRU，刻意从简。
    
    public CardModel Get(CardModel card, EnchantmentOffer offer)
    {
        // 提供者按牌与附魔选择是否复用。苦难、临时费用、X费等状态仍沿用原版的完整复制。
        if (!offer.CachePreview || card.Affliction != null || card.EnergyCost.HasLocalModifiers ||
            card.TemporaryStarCost != null || card.EnergyCost.CostsX || card.HasStarCostX)
            return CreateCopy(card, offer);
        // 遍历缓存数组，跳过空位和不同卡牌位，提案和状态相同时返回同一个 Copy 实例跨帧复用，否则更新该栏位
        for (var i = 0; i < _entries.Length; i++)
        {
            if (_entries[i] is not {} entry || entry.Source != card) continue;
            if (entry.Offer == offer && entry.IsCurrent()) return entry.Copy;
            var updated = new Entry(card, offer);
            _entries[i] = updated;
            return updated.Copy;
        }
        // 环形插入
        var added = new Entry(card, offer);
        _entries[_nextSlot] = added;
        _nextSlot = (_nextSlot + 1) % _entries.Length;
        return added.Copy;
    }
    
    /// <summary>副本工厂</summary>
    private static CardModel CreateCopy(CardModel card, EnchantmentOffer offer)
    {
        var copy = (CardModel)card.ClonePreservingMutability();
        // 调用方已投影未附魔状态，克隆只需复制本次实际展示的升级、数值和关键词。
        // 多用途牌的 AfterCloned 会卸载挂载，选项预览需要恢复实际展示的形态。
        if (card is VersatileAircraftCard { SelectedOptionId: {} option } && copy is VersatileAircraftCard versatile)
            versatile.SelectVersatileOption(option);
        var enchantment = offer.Enchantment.ToMutable();
        copy.EnchantInternal(enchantment, offer.Amount);
        enchantment.ModifyCard();
        return copy;
    }
    
    // 只比较模型持久值。原版 NCard 在每次绘制时都会针对当前目标、预览模式重算 PreviewValue。
    private readonly record struct VarState(DynamicVar Var, decimal BaseValue, bool Upgraded, string? Text)
    {
        public bool IsCurrent => Var.BaseValue == BaseValue && Var.WasJustUpgraded == Upgraded &&
                                 (Var as StringVar)?.StringValue == Text;
    }
    
    // 十维标量快照。附魔本身可以改变费用、关键词或重放次数；失效判断始终与附魔前的源牌状态比较。
    private readonly record struct CardState(int Level, string? Loadout, CardUpgradePreviewType PreviewType,
        bool EnchantmentPreview, int Energy, bool EnergyUpgraded, int Stars, bool StarsUpgraded, int Replays, int ExtraReplays)
    {
        public static CardState Read(CardModel card) => new(card.CurrentUpgradeLevel,
            (card as VersatileAircraftCard)?.SelectedOptionId, card.UpgradePreviewType, card.IsEnchantmentPreview,
            card.EnergyCost.GetWithModifiers(CostModifiers.None), card.EnergyCost.WasJustUpgraded,
            card.BaseStarCost, card.WasStarCostJustUpgraded, card.BaseReplayCount, card.ExtraReplayThisTurn);
    }
    
    // 缓存记录的条目
    private sealed class Entry(CardModel card, EnchantmentOffer offer)
    {
        public CardModel Source { get; } = card;
        public EnchantmentOffer Offer { get; } = offer;
        public CardModel Copy { get; } = CreateCopy(card, offer);
        private readonly CardState _state = CardState.Read(card);
        private readonly HashSet<CardKeyword> _keywords = [..card.GetKeywordsWithSources(KeywordSources.Local)];
        private readonly DynamicVarSet _vars = card.DynamicVars;
        private readonly VarState[] _values = card.DynamicVars.Values.Select(v =>
            new VarState(v, v.BaseValue, v.WasJustUpgraded, (v as StringVar)?.StringValue)).ToArray();
        
        public bool IsCurrent()
        {
            if (Source.DynamicVars != _vars || CardState.Read(Source) != _state ||
                !_keywords.SetEquals(Source.GetKeywordsWithSources(KeywordSources.Local)))
                return false;
            foreach (var value in _values)
                if (!value.IsCurrent) return false;
            return true;
        }
    }
}