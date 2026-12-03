using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Commands;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace IndomitableSpire2.IndomitableSpire2Code.Enchantments;

public sealed class OldwoodEmberEnchantment : IndomitableEnchantment
{
    public static bool IsDurableAircraft(CardModel card) => card.IsCarrierAircraft() && card.HasDurability();
    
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
    
    // 打出时触发效果，每次重放都能触发一次
    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        if (Status != EnchantmentStatus.Normal || cardPlay == null) return;
        // 舰载机可能群攻或在飞行中重新选敌。以本次实际命中的对象结算，每个敌人只点燃一次。
        var targets = Card is CarrierAircraftCard aircraft
            ? aircraft.LastAttackTargets
            : CombatManager.Instance.History.Entries
                .SkipWhile(entry => entry is not CardPlayStartedEntry start || start.CardPlay != cardPlay)
                .OfType<DamageReceivedEntry>()
                .Where(hit => hit.CardSource == Card)
                .Select(hit => hit.Receiver);
        foreach (var enemy in targets.Distinct()
                     .Where(enemy => enemy is { IsEnemy: true, IsAlive: true }).ToList())
            await PowerCmd.Apply<OnFirePower>(choiceContext, enemy, 2, Card.Owner.Creature, Card);
    }
}