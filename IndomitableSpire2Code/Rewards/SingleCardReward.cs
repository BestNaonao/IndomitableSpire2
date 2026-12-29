using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Rewards;

/// <summary>
/// 固定一张指定牌，沿用 CardReward 的选牌、跳过、历史记录和联机选择同步。
/// 原版指定卡牌构造器不支持直接序列化，不能把本类当成可保存的战斗中途额外奖励使用。
/// </summary>
public class SingleCardReward<TCard>(Player player) : CardReward(
    [player.RunState.CreateCard<TCard>(player)], CardCreationSource.Other, player,
    new CardCreationOptions([], CardCreationSource.Other, CardRarityOddsType.Uniform)
    ) where TCard : CardModel
{
    // 借用原版 SpecialCardReward 的具名奖励文案，点开后仍可在选牌界面跳过。
    protected virtual string DescriptionKey => "COMBAT_REWARD_ADD_SPECIAL_CARD";
    
    public override LocString Description
    {
        get
        {
            var description = new LocString("gameplay_ui", DescriptionKey);
            description.Add("Card", ModelDb.Card<TCard>().Title);
            return description;
        }
    }
    
    // 悬浮提示使用实际候选，包含子类在发放前添加的附魔。
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        Cards.SelectMany(card => new[] { HoverTipFactory.FromCard(card) }.Concat(card.HoverTips));
    
    // 固定赠品已在构造时生成，不让普通奖励钩子改写候选或追加随机牌。
    public override void Populate() { }
    
    protected override Task<bool> OnSelect()
    {
        // 浮木的 late 钩子会为所有 CardReward 开启重抽。打开界面前关闭重抽，保留跳过和其他替代奖励。
        CanReroll = false;
        return base.OnSelect();
    }
}