using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using IndomitableSpire2.IndomitableSpire2Code.Enchantments;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

[HarmonyPatch]
public static class EndlessConveyorPatch
{
    private const string Pages = "ENDLESS_CONVEYOR.pages.";
    private const string Dishes = Pages + "ALL.options.";
    private const string Taste = Dishes + "INDOMITABLE_TASTE";
    private const string Sample = Dishes + "INDOMITABLE_SAMPLE";
    private const string Jackpot = "GOLDEN_FYSH";
    private const string Eel = "FRIED_EEL";
    private const string Salad = "SEAPUNK_SALAD";
    
    // Dish 是原版的私有值类型。只在选中试吃1后读取已抽好的效果，不重抽菜品或维护菜谱副本。
    private static readonly FieldInfo CurrentDish = AccessTools.Field(typeof(EndlessConveyor), "_currentDish");
    private static readonly FieldInfo DishAction = AccessTools.Field(CurrentDish.FieldType, "action");
    
    // 同一局中每位玩家各有一个事件实例。只在尚未支付双倍价格时持有原价。
    private sealed record Bill(int Price);
    private static readonly ConditionalWeakTable<EndlessConveyor, Bill> PendingBills = new();
    
    // 只有首轮走 GenerateInitialOptions。后续轮次直接 SetEventState，须在界面收到 StateChanged 前补齐选项。
    [HarmonyPrefix, HarmonyPatch(typeof(EventModel), "SetEventState")]
    private static void AddChoices(EventModel __instance, ref IEnumerable<EventOption> eventOptions)
    {
        if (__instance is not EndlessConveyor { Owner.Character: Indomitable } belt) return;
        var options = eventOptions.ToList();
        var dishIndex = options.FindIndex(o => o.TextKey.StartsWith(Dishes, StringComparison.Ordinal));
        if (dishIndex < 0) return;
        var dish = options[dishIndex];
        var mustPay = PendingBills.TryGetValue(belt, out _);
        if (dish.IsLocked && !mustPay) return;
        // 菜品未被上锁或者必须支付账单时才添加额外选项
        // 破产时原版用 LOCKED 遮住了菜名。若仍需付款，保留对应的试吃锁定提示。
        var id = dish.IsLocked ? LastDishId(belt) : dish.TextKey[Dishes.Length..];
        if (id == Jackpot) return;
        var taste = mustPay
            ? EventOptionHelper.Locked(belt, Taste)
            : new EventOption(belt, () => TryDish(belt, dish, id, false), Taste, dish.HoverTips);
        taste.Description.Add("NextPrice", belt.DynamicVars.Gold.IntValue * 2);
        // 试吃紧跟本轮菜品，锁定时也保持顺序，让「观察主厨」或「离开」留在后面。
        options.Insert(dishIndex + 1, taste);
        if (id is Eel or Salad)
        {
            var key = Sample + "_" + id;
            options.Insert(dishIndex + 2, mustPay
                ? EventOptionHelper.Locked(belt, key)
                : new EventOption(belt, () => TryDish(belt, dish, id, true), key,
                    dish.HoverTips.Concat(HoverTipFactory.FromEnchantment<SampleEnchantment>())));
        }
        eventOptions = options;
    }
    
    private static async Task TryDish(EndlessConveyor belt, EventOption dish, string id, bool sampleCard)
    {
        if (belt.IsFinished || !belt.CurrentOptions.Contains(dish) || PendingBills.TryGetValue(belt, out _)) return;
        var price = belt.DynamicVars.Gold.IntValue;
        if (sampleCard)
            await GiveSample(belt.Owner!, id);
        else
        {
            var action = (Func<Task>)DishAction.GetValue(CurrentDish.GetValue(belt))!; // 获取当前菜品的行动
            await action();
        }
        // 与 GrabSomethingOffTheBelt 一样先记录当前菜品再 Roll 新菜品，并且只换一次菜。CalculateVars 调用 RollDish 并填入新菜名。
        var vars = belt.DynamicVars;
        ((StringVar)vars["LastDishTitle"]).StringValue = ((StringVar)vars["CurrentDishTitle"]).StringValue;
        belt.CalculateVars();
        if (!sampleCard)
        {
            PendingBills.Add(belt, new Bill(price));
            vars.Gold.BaseValue = price * 2; // 下一道菜品价格翻倍
        }
        var key = sampleCard ? "INDOMITABLE_SAMPLE" : "INDOMITABLE_TASTE";
        EventOptionHelper.SetEventState(belt, new LocString(belt.LocTable, Pages + key + ".description"),
        [
            GrabOption(belt),
            new EventOption(belt, () => Leave(belt), Pages + "GRAB_SOMETHING_OFF_THE_BELT.options.LEAVE")
        ]);
    }
    
    // 原版付款及菜品效果已结算，新菜还未生成。金色异鱼只送金币，不抵消一次待付款。
    [HarmonyPrefix, HarmonyPatch(typeof(EndlessConveyor), "RollDish")]
    private static void RestorePrice(EndlessConveyor __instance, string ____lastDishId)
    {
        if (____lastDishId == Jackpot || !PendingBills.TryGetValue(__instance, out var bill)) return;
        __instance.DynamicVars.Gold.BaseValue = bill.Price;
        PendingBills.Remove(__instance);
    }
    
    // 和 FriedEel 使用相同的卡池、稀有度及奖励随机流。按创建参数的对象身份标记这一次奖励的“字条”，避免其他模组在奖励钩子里额外创建的牌误领试吃。
    [ThreadStatic] private static CardCreationOptions? _sampleOptions;
    
    private static CardModel FriedEelSample(Player owner)
    {
        var previous = _sampleOptions;
        try
        {
            _sampleOptions = CardCreationOptions.ForNonCombatWithDefaultOdds([ModelDb.CardPool<ColorlessCardPool>()]);
            return CardFactory.CreateForReward(owner, 1, _sampleOptions).First().Card;
        }
        finally
        {
            _sampleOptions = previous;
        }
    }
    
    // 在 CreateForReward 中，在亮片等遗物检查附魔栏位之前附魔，保留原版的升级等其他奖励修改。
    [HarmonyPrefix, HarmonyPatch(typeof(Hook), nameof(Hook.TryModifyCardRewardOptions))]
    private static void EnchantSample(CardCreationOptions creationOptions, List<CardCreationResult> cardRewardOptions)
    {
        if (_sampleOptions == null || !ReferenceEquals(creationOptions, _sampleOptions)) return;
        _sampleOptions = null; // 消耗记录的“字条”
        CardCmd.Enchant<SampleEnchantment>(cardRewardOptions[0].Card, 1);
    }
    
    private static async Task GiveSample(Player owner, string id)
    {
        var card = id == Eel ? FriedEelSample(owner) : owner.RunState.CreateCard<FeedingFrenzy>(owner);
        if (id == Salad) CardCmd.Enchant<SampleEnchantment>(card, 1);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck), 1.2f, CardPreviewStyle.EventLayout);
    }
    
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GenerateGrabSomethingOffTheBeltOption")]
    private static extern EventOption GrabOption(EndlessConveyor belt);
    
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Leave")]
    private static extern Task Leave(EndlessConveyor belt);
    
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_lastDishId")]
    private static extern ref string LastDishId(EndlessConveyor belt);
}