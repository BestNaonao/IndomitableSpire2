using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Commands;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace IndomitableSpire2.IndomitableSpire2Code.Enchantments;

public sealed class OldwoodEmberEnchantment : IndomitableEnchantment
{
    // 本模组舰载机基类固定注册通用机种标签和两个耐久变量，多用途牌无需为此构造挂载选项与标签集。
    public static bool IsDurableAircraft(CardModel card) =>
        card is CarrierAircraftCard || (card.HasDurability() && card.IsCarrierAircraft());
    
    public override bool CanEnchant(CardModel card) => base.CanEnchant(card) && IsDurableAircraft(card);
    
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<OnFirePower>()];
    
    public override bool HasExtraCardText => true;
    
    public override Task BeforeCombatStart()
    {
        if (Card.Pile?.IsCombatPile != true) return Task.CompletedTask;
        var loss = (int)(Card.DynamicVars.Durability().IntValue * 0.4m);
        return DurabilityCmd.LoseDurability(new ThrowingPlayerChoiceContext(), Card, loss);
    }
    
    public override decimal EnchantDamageAdditive(decimal originalDamage, ValueProp props) =>
        Status == EnchantmentStatus.Normal && props.IsPoweredAttack() ? 1m : 0m;
    
    public override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay) =>
        ApplyPowerToHitEnemies<OnFirePower>(choiceContext, cardPlay, 2);
}