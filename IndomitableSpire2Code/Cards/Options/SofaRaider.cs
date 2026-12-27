using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Localization.DynamicVars;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Cards.Options;

public sealed class SofaRaider() : VersatileCardOption(OptionId)
{
    public const string OptionId = "sofa_raider";
    
    public override IEnumerable<DynamicVar> CreateVars() =>
    [
        new ThresholdVar(SofaRaiderPower.BaseThreshold),
        new PowerVar<SofaRaiderPower>(3M)
    ];
    
    public override void Upgrade(CardModel source) =>
        source.DynamicVars[nameof(SofaRaiderPower)].UpgradeValueBy(2M);
    
    public override async Task Execute(CardModel source, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<SofaRaiderPower>(choiceContext, source.Owner.Creature,
            source.DynamicVars[nameof(SofaRaiderPower)].BaseValue, source.Owner.Creature, source);
    }
}