using BaseLib.Utils;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Rooms;

namespace IndomitableSpire2.IndomitableSpire2Code.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class LadysHallmarkPerhaps : IndomitableSpire2Relic
{
    private bool _strengthPending;
    
    public override RelicRarity Rarity => RelicRarity.Event;
    
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<DexterityPower>(2),
        new("DexterityLoss", 1),
        new PowerVar<StrengthPower>(1)
    ];
    
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DexterityPower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];
    
    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not CombatRoom) return;
        _strengthPending = false;
        Flash();
        await PowerCmd.Apply<DexterityPower>(new ThrowingPlayerChoiceContext(), Owner.Creature,
            DynamicVars.Dexterity.BaseValue, Owner.Creature, null);
    }
    
    // 让普通回合结束效果先按当前敏捷结算格挡和护盾，避免遗物排列影响数值。
    public override async Task AfterSideTurnEndLate(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants)
    {
        var player = Owner.Creature;
        if (side != CombatSide.Player || !participants.Contains(player) || player.IsDead ||
            player.GetPower<DexterityPower>() is not { Amount: > 0 } dexterity) return;
        Flash();
        await PowerCmd.ModifyAmount(choiceContext, dexterity, -DynamicVars["DexterityLoss"].BaseValue, player, null);
        _strengthPending = true;
    }
    
    public override async Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        // 本人的额外回合也算下一回合，其他人的额外回合不能提前兑现。
        if (!_strengthPending || side != CombatSide.Player || !participants.Contains(Owner.Creature)) return;
        _strengthPending = false;
        Flash();
        await PowerCmd.Apply<LadysResolvePower>(choiceContext, Owner.Creature, DynamicVars.Strength.BaseValue,
            Owner.Creature, null);
    }
}