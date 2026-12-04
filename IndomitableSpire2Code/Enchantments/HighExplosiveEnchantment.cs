using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;

namespace IndomitableSpire2.IndomitableSpire2Code.Enchantments;

public sealed class HighExplosiveEnchantment : IndomitableEnchantment
{
    // 是否在卡牌上显示数值
    public override bool ShowAmount => true;
    
    // 是否会添加额外的卡牌描述文本
    public override bool HasExtraCardText => true;
    
    // 默认可以堆叠（允许反复附魔叠加层数）
    public override bool IsStackable => true;
    
    // 限制：只能附魔给可以指定敌人的卡牌（或者至少是攻击牌）
    public override bool CanEnchantCardType(CardType cardType) => cardType == CardType.Attack;
    
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<OnFirePower>()];
    
    public override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay) =>
        ApplyPowerToHitEnemies<OnFirePower>(choiceContext, cardPlay, Amount);
}