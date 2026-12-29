using IndomitableSpire2.IndomitableSpire2Code.Enchantments;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Rewards;

/// <summary>
/// 送餐啾提供的试吃卡牌，读档时随普通奖励重新生成。
/// </summary>
public sealed class SampleCardReward<TCard> : SingleCardReward<TCard> where TCard : CardModel
{
    public SampleCardReward(Player player) : base(player)
    {
        CardCmd.Enchant<SampleEnchantment>(Cards.Single(), 1);
    }
    
    protected override string DescriptionKey => "INDOMITABLESPIRE2-SAMPLE_CARD_REWARD";
}