using BaseLib.Utils;
using IndomitableSpire2.IndomitableSpire2Code.Localization.DynamicVars;
using IndomitableSpire2.IndomitableSpire2Code.Models;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Extensions;

public static class CardMotivationExtensions
{
    // 利用 SpireField 无侵入式挂载管理器。注意：初始化时先传 null，在 Get 时动态注入卡牌引用。
    public static readonly SpireField<CardModel, CardMotivationCost> MotivationCostField = new(() => null!);
    
    /// <summary>
    /// 获取该卡牌的干劲管理器（懒加载）
    /// </summary>
    public static CardMotivationCost GetMotivationCost(this CardModel card)
    {
        var cost = MotivationCostField.Get(card);
        if (cost != null) return cost;
        cost = new CardMotivationCost(card);
        MotivationCostField.Set(card, cost);
        return cost;
    }
    
    // 获取该卡牌的真实干劲需求或消耗
    public static int GetActualMotivationCost(this CardModel card, int amount) => 
        card.GetMotivationCost().GetWithModifiers(amount);
    
    // 将该卡牌的干劲消耗/需求设置为本回合免费
    public static void SetMotivationFreeThisTurn(this CardModel card)
    {
        card.GetMotivationCost().SetThisTurnOrUntilPlayed(0);
        // card.InvokeEnergyCostChanged(); // 强制踢引擎一脚，立刻刷新手牌UI
    }
    
    // 将该卡牌的干劲消耗/需求设置为本回合完全免费
    public static void SetMotivationFreeThisEntireTurn(this CardModel card)
    {
        card.GetMotivationCost().SetThisTurn(0);
    }
    
    // 将该卡牌的干劲消耗/需求设置为本场战斗免费
    public static void SetMotivationFreeThisCombat(this CardModel card)
    {
        card.GetMotivationCost().SetThisCombat(0);
        // card.InvokeEnergyCostChanged(); // 强制踢引擎一脚，立刻刷新手牌UI
    }
    
    // ====== 战斗逻辑扩展 ======
    // 只查询指定名称。默认名留给母卡，同一张牌上的其他需求、消耗使用各自的名称。
    public static bool RequiresMotivation(this CardModel card, string name = MotivationRequireVar.DefaultName) =>
        card.DynamicVars.TryGetValue(name, out var value) && value is MotivationRequireVar;
    
    public static bool ConsumesMotivation(this CardModel card, string name = MotivationConsumeVar.DefaultName) =>
        card.DynamicVars.TryGetValue(name, out var value) && value is MotivationConsumeVar;
    
    /// <summary>按指定变量支付修正后的实际消耗。需求只用于检查，不参与扣减。</summary>
    public static async Task SpendMotivationCost(this CardModel card, PlayerChoiceContext choiceContext,
        string name = MotivationConsumeVar.DefaultName)
    {
        if (!card.DynamicVars.TryGetValue(name, out var value) || value is not MotivationConsumeVar cost) return;
        var actualCost = card.GetActualMotivationCost(cost.IntValue);
        if (actualCost > 0)
            await PowerCmd.Apply<MotivationPower>(choiceContext,
                card.Owner.Creature, -actualCost, card.Owner.Creature, card);
    }
    
    // 纯粹的底层判断：是否有 X 点干劲
    public static bool HasEnoughMotivation(this CardModel card, int amount) =>
        card.CombatState != null && card.Owner.GetMotivationAmount() >= amount;
    
    // 是否满足“需求”变量的数值。普通牌可以没有默认变量。显式指定的自定义名缺失或变量类型不符时，仍然视为满足条件。
    public static bool MeetsMotivationRequirement(this CardModel card, string name = MotivationRequireVar.DefaultName) =>
        !card.RequiresMotivation(name) ||
        card.HasEnoughMotivation(card.GetActualMotivationCost(card.DynamicVars.MotivationRequire(name).IntValue));
    
    public static bool CanAffordMotivationCost(this CardModel card, string name = MotivationConsumeVar.DefaultName) =>
        !card.ConsumesMotivation(name) ||
        card.HasEnoughMotivation(card.GetActualMotivationCost(card.DynamicVars.MotivationConsume(name).IntValue));
    
    /// <summary>分别检查需求和消耗，传入 null 可跳过其中一项。</summary>
    public static bool ValidateMotivationConditions(this CardModel card,
        string? requireName = MotivationRequireVar.DefaultName, string? consumeName = MotivationConsumeVar.DefaultName) =>
        (requireName == null || card.MeetsMotivationRequirement(requireName)) &&
        (consumeName == null || card.CanAffordMotivationCost(consumeName));
}