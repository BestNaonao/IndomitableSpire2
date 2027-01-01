using BaseLib.Utils;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.RelicPools;

namespace IndomitableSpire2.IndomitableSpire2Code.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class SplendidAsSkyAndSea : IndomitableSpire2Relic
{
    private CombatId? _activatedIn;
    
    public override RelicRarity Rarity => RelicRarity.Event;
    
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<StrengthPower>(2)];
    
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];
    
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner || cardPlay.Card.Type != CardType.Attack ||
            CombatManager.Instance is not { IsInProgress: true, CurrentCombatId: { } id } || _activatedIn == id ||
            Owner.Creature.CombatState is not { } combat) return;
        _activatedIn = id;
        Flash();
        foreach (var target in combat.PlayerCreatures)
        {
            if (target.IsAlive)
                await PowerCmd.Apply<SunbreakPower>(choiceContext, target, DynamicVars.Strength.BaseValue,
                    Owner.Creature, null);
        }
    }
}