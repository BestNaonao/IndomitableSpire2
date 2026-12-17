using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Enchantments;

public sealed class HypnoticEnchantment : IndomitableEnchantment
{
    public override bool IsStackable => false;
    
    public override bool HasExtraCardText => true;
    
    public override bool ShowAmount => false;
    
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<HypnotizedPower>(1)];
    
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<HypnotizedPower>()];
    
    // 此附魔需要一个由玩家指定的敌人。
    public override bool CanEnchant(CardModel card) => base.CanEnchant(card) && card.TargetType == TargetType.AnyEnemy;
    
    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        if (Status != EnchantmentStatus.Normal || cardPlay?.Target is not { IsEnemy: true, IsAlive: true } target) 
            return;
        await PowerCmd.Apply<HypnotizedPower>(choiceContext, target,
            DynamicVars.Hypnotized().BaseValue, Card.Owner.Creature, Card);
    }
}