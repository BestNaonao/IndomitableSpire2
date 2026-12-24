using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using IndomitableSpire2.IndomitableSpire2Code.Localization.DynamicVars;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Cards.Uncommons;

public sealed class Witherer() : IndomitableCard(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    // 单人模式基础伤害门槛
    public const decimal InitialThreshold = 20M;
    
    private const int CostReductionPerThreshold = 1;
    
    public static int DealtDotDamage(Player? player) =>
        (player?.PlayerCombatState?.GetTotalPowerDamage<OnFirePower>() ?? 0) + 
        (player?.PlayerCombatState?.GetTotalPowerDamage<FloodingPower>() ?? 0);
    
    // 牌组中的牌可能在战斗前就已初始化，显示和结算时再按玩家人数计算门槛。
    private decimal DamageThreshold =>
        InitialThreshold * Math.Max(1, CombatState?.Players.Count ?? RunState?.Players.Count ?? 1);
    
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<WithererPower>(1M)];
    
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add(ThresholdVar.DefaultName, DamageThreshold);
        description.Add("CostReduction", CostReductionPerThreshold);
    }
    
    // 起火和进水伤害合计，每满一个门槛减费一次。中途加入的牌也计入之前的伤害。
    private decimal TotalCostReduction => CombatState == null
        ? 0M : Math.Floor(DealtDotDamage(Owner) / DamageThreshold) * CostReductionPerThreshold;
    
    protected override bool ShouldGlowGoldInternal => TotalCostReduction > 0M;
    
    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card != this || originalCost <= 0M) return false;
        modifiedCost = Math.Max(0M, originalCost - TotalCostReduction);
        return modifiedCost != originalCost;
    }
    
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        
        await PowerCmd.Apply<WithererPower>(
            choiceContext, 
            Owner.Creature, 
            DynamicVars["WithererPower"].BaseValue, 
            Owner.Creature, 
            this
        );
    }
    
    protected override void OnUpgrade()
    {
        DynamicVars["WithererPower"].UpgradeValueBy(1M);
    }
}