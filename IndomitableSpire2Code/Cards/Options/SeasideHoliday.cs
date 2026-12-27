using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using IndomitableSpire2.IndomitableSpire2Code.Localization.DynamicVars;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace IndomitableSpire2.IndomitableSpire2Code.Cards.Options;

public sealed class SeasideHoliday() : VersatileCardOption(OptionId)
{
    public const string OptionId = "seaside_holiday";
    public const string RequirementName = "SeasideHolidayMotivationRequire";
    
    public override IEnumerable<DynamicVar> CreateVars() =>
    [
        new MotivationRequireVar(RequirementName, 25M),
        new CustomPowerVar<VigorPower>(1M),
        new PowerVar<SeasideHolidayPower>(3M)
    ];
    
    public override bool CanChoose(CardModel source) => source.MeetsMotivationRequirement(RequirementName);
    
    public override CardModel CreatePreview(CardModel source)
    {
        // 干劲修正存在母卡的 SpireField 中。预览副本显示实际需求，放大查看时再次克隆也能保留它。
        var preview = base.CreatePreview(source);
        var requirement = preview.DynamicVars.MotivationRequire(RequirementName);
        requirement.BaseValue = source.GetActualMotivationCost(requirement.IntValue);
        return preview;
    }
    
    public override void Upgrade(CardModel source) =>
        source.DynamicVars[nameof(SeasideHolidayPower)].UpgradeValueBy(1M);
    
    public override async Task Execute(CardModel source, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<SeasideHolidayPower>(choiceContext, source.Owner.Creature,
            source.DynamicVars[nameof(SeasideHolidayPower)].BaseValue, source.Owner.Creature, source);
    }
}