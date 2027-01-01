using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace IndomitableSpire2.IndomitableSpire2Code.Powers;

public sealed class SunbreakPower : IndomitableTemporaryPower<StrengthPower>
{
    public override AbstractModel OriginModel => ModelDb.Relic<SplendidAsSkyAndSea>();
    
    // 效果限于触发的这个回合。即使只有一人获得额外回合并在这个回合给全队提供这个能力，全队的临时力量也同时到期。
    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants) => base.AfterSideTurnEnd(choiceContext, side, [Owner]);
}