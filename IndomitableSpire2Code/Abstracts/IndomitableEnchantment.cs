using BaseLib.Abstracts;
using BaseLib.Extensions;
using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Abstracts;

public abstract class IndomitableEnchantment : CustomEnchantmentModel
{
    protected override string CustomIconPath => 
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".EnchantmentImagePath();
    
    protected async Task ApplyPowerToHitEnemies<TPower>(PlayerChoiceContext context, CardPlay? cardPlay, int amount)
        where TPower : PowerModel
    {
        if (Status != EnchantmentStatus.Normal || cardPlay == null) return;
        var targets = Card is CarrierAircraftCard aircraft
            ? aircraft.LastAttackTargets
            : CombatManager.Instance.History.Entries
                .SkipWhile(entry => entry is not CardPlayStartedEntry start || start.CardPlay != cardPlay)
                .OfType<DamageReceivedEntry>()
                .Where(hit => hit.CardSource == Card)
                .Select(hit => hit.Receiver);
        // 施加能力也会写入战斗历史，先固定本次命中名单。
        foreach (var target in targets.Distinct().ToList())
            if (target is { IsEnemy: true, IsAlive: true })
                await PowerCmd.Apply<TPower>(context, target, amount, Card.Owner.Creature, Card);
    }
}