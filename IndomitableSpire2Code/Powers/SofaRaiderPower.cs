using BaseLib.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using IndomitableSpire2.IndomitableSpire2Code.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace IndomitableSpire2.IndomitableSpire2Code.Powers;

public sealed class SofaRaiderPower : IndomitablePower, IHasSecondAmount, IOnResourceOverflowSubscriber
{
    public const int BaseThreshold = 20;
    
    public override PowerType Type => PowerType.Buff;
    
    public override PowerStackType StackType => PowerStackType.Counter;
    
    // 允许有多个实例与内部独立数据
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    
    protected override object InitInternalData() => new BurstData();
    
    protected override IEnumerable<DynamicVar> CanonicalVars => [new ThresholdVar(BaseThreshold)];
    
    // 主数字显示距下次转化还差多少溢出干劲，副数字显示单次获得的活力。
    public override int DisplayAmount =>
        DynamicVars.Threshold().IntValue - GetInternalData<BurstData>().OverflowAccumulated % DynamicVars.Threshold().IntValue;
    
    public string GetSecondAmount() => Amount.ToString();
    
    public async Task AfterResourceOverflowed(
        PlayerChoiceContext choiceContext, 
        Creature target, 
        AbstractModel sourceModel, 
        decimal overflowAmount, 
        Creature? applier, 
        CardModel? cardSource)
    {
        // 【精准拦截】：只响应拥有者自身的溢出，且溢出源必须是干劲系统（MotivationPower）
        if (target != Owner || sourceModel is not MotivationPower) return;
        // 一次溢出可以跨过多个阈值。
        var data = GetInternalData<BurstData>();
        data.OverflowAccumulated += (int)overflowAmount;
        var triggers = data.OverflowAccumulated / DynamicVars.Threshold().IntValue - data.TriggerCount;
        if (triggers > 0)
        {
            Flash(); // 闪烁本能力图标
            // 每次触发给予等同于当前能力层数的活力
            await PowerCmd.Apply<VigorPower>(choiceContext, Owner, Amount * triggers, applier, cardSource);
            data.TriggerCount += triggers;
        }
        InvokeDisplayAmountChanged();
    }
    
    // 内部数据类：记录累积的溢出量和已触发的次数
    private class BurstData
    {
        public int OverflowAccumulated;
        public int TriggerCount;
    }
}