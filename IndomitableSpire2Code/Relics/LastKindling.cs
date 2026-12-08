using BaseLib.Utils;
using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Enchantments;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class LastKindling : IndomitableSpire2Relic, IFiniteEnchantmentProvider
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool HasUponPickupEffect => true;
    public override bool IsUsedUp => Spent;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Spent ? 0 : 1;
    
    private bool _spent;
    
    [SavedProperty]
    public bool Spent
    {
        get => _spent;
        private set
        {
            AssertMutable();
            _spent = value;
            Status = value ? RelicStatus.Disabled : RelicStatus.Normal;
            InvokeDisplayAmountChanged();
        }
    }
    
    protected override IEnumerable<IHoverTip> ExtraHoverTips => HoverTipFactory.FromEnchantment<OldwoodEmberEnchantment>();
    
    // 接口新增的检测方法
    public bool HasAvailableUses => !Spent;
    
    // 与有限附魔预览补丁解耦，实现接口方法只负责提供提案，具体资格、竞争、显示等交由框架处理
    public EnchantmentOffer? GetEnchantmentOffer(CardModel card) => Spent
        ? null // 已经花费次数，不提供附魔预览的提案
        : new EnchantmentOffer(ModelDb.Enchantment<OldwoodEmberEnchantment>(),
            CachePreview: card is CarrierAircraftCard); // 允许继承舰载机牌类的卡牌上的附魔显示副本缓存跨帧复用
    
    public void ConsumeEnchantmentUse(CardModel card) => Spent = true;
    
    public override async Task AfterObtained()
    {
        var enchantment = ModelDb.Enchantment<OldwoodEmberEnchantment>();
        if (!Owner.Deck.Cards.Any(enchantment.CanEnchant)) return;
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.EnchantSelectionPrompt, 1);
        foreach (var card in await CardSelectCmd.FromDeckForEnchantment(Owner, enchantment, 1, prefs))
        {
            CardCmd.Enchant<OldwoodEmberEnchantment>(card, 1);
            CardCmd.Preview(card);
        }
    }
}