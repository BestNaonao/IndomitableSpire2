using BaseLib.Utils;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.RelicPools;

namespace IndomitableSpire2.IndomitableSpire2Code.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class ForLoveAndPeace : IndomitableSpire2Relic
{
    private CombatId? _activatedIn;
    
    public override RelicRarity Rarity => RelicRarity.Event;
    
    protected override IEnumerable<DynamicVar> CanonicalVars => [new("DamageDecrease", SeaOfPrayerPower.Multiplier)];
    
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<SeaOfPrayerPower>()];
    
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner || cardPlay.Card.Type != CardType.Attack ||
            CombatManager.Instance is not { IsInProgress: true, CurrentCombatId: { } id } || _activatedIn == id ||
            Owner.Creature.CombatState is not { } combat) return;
        _activatedIn = id;
        Flash();
        foreach (var target in combat.PlayerCreatures)
        {
            // 其他持有者已提供保护时，本件遗物仍消耗本场的触发机会。
            if (target.IsAlive && !target.HasPower<SeaOfPrayerPower>())
                await PowerCmd.Apply<SeaOfPrayerPower>(choiceContext, target, 1, Owner.Creature, null);
        }
    }
}