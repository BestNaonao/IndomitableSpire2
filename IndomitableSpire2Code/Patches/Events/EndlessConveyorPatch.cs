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
    private const string Taste = "INDOMITABLE_TASTE";
    private const string Sample = "INDOMITABLE_SAMPLE";
    private const string Picky = "INDOMITABLE_PICKY";
    private const string Jackpot = "GOLDEN_FYSH";
    private const string Eel = "FRIED_EEL";
    private const string Salad = "SEAPUNK_SALAD";
    
    // Dish 是原版的私有值类型。只在选中试吃1后读取已抽好的效果，不重抽菜品或维护菜谱副本。
    private static readonly FieldInfo CurrentDish = AccessTools.Field(typeof(EndlessConveyor), "_currentDish");
    private static readonly FieldInfo DishAction = AccessTools.Field(CurrentDish.FieldType, "action");
    
    // 每位玩家各有一个事件实例。首道菜没有账单，也没有上一次挑食记录。
    private sealed class Meal
    {
        // 原始价格，相当于账单
        public int? OriginalPrice;
        
        public bool SkippedLastDish;
        
        public bool MustPay => OriginalPrice.HasValue;
        
        public bool CanSkip => !MustPay && !SkippedLastDish;
    }
    
    // 记录每个传送带事件（玩家）的用餐情况的弱表。只在玩家是不挠时，设置事件状态和执行品尝、试吃或挑食时添加记录。根据事件生命周期回收记录。
    private static readonly ConditionalWeakTable<EndlessConveyor, Meal> Meals = new();
    
    // 只有首轮走 GenerateInitialOptions。后续轮次直接 SetEventState，须在界面收到 StateChanged 前补齐选项。
    [HarmonyPrefix, HarmonyPatch(typeof(EventModel), "SetEventState")]
    private static void AddChoices(EventModel __instance, ref IEnumerable<EventOption> eventOptions)
    {
        if (__instance is not EndlessConveyor { Owner.Character: Indomitable } belt) return;
        var options = eventOptions.ToList();
        var dishIndex = options.FindIndex(o => o.TextKey.StartsWith(Dishes, StringComparison.Ordinal));
        if (dishIndex < 0) return;
        var dish = options[dishIndex];
        var meal = Meals.GetOrCreateValue(belt);
        // 破产时原版用 LOCKED 遮住了菜名。若仍需付款，保留对应的试吃和挑食锁定提示。
        if (dish.IsLocked && !meal.MustPay) return;
        var id = dish.IsLocked ? LastDishId(belt) : dish.TextKey[Dishes.Length..];
        if (id == Jackpot) return;
        var taste = meal.MustPay
            ? EventOptionHelper.Locked(belt, Dishes + Taste)
            : new EventOption(belt, () => ChooseDish(belt, dish, id, Taste), Dishes + Taste, dish.HoverTips);
        taste.Description.Add("NextPrice", belt.DynamicVars.Gold.IntValue * 2);
        // 试吃、挑食紧跟本轮菜品，锁定时也保持顺序，让「观察主厨」或「离开」留在后面。
        var index = dishIndex + 1;
        options.Insert(index++, taste);
        if (id is Eel or Salad)
        {
            var key = Dishes + Sample + "_" + id;
            options.Insert(index++, meal.MustPay
                ? EventOptionHelper.Locked(belt, key)
                : new EventOption(belt, () => ChooseDish(belt, dish, id, Sample), key,
                    dish.HoverTips.Concat(HoverTipFactory.FromEnchantment<SampleEnchantment>())));
        }
        var picky = meal.CanSkip
            ? new EventOption(belt, () => ChooseDish(belt, dish, id, Picky), Dishes + Picky)
            : EventOptionHelper.Locked(belt, Dishes + Picky);
        if (picky.IsLocked) picky.Description.Add("MustPay", meal.MustPay);
        options.Insert(index, picky);
        eventOptions = options;
    }
    
    // 选项执行的真正逻辑。按照键值分为品尝、试吃和挑食，分别有不同的逻辑。
    private static async Task ChooseDish(EndlessConveyor belt, EventOption dish, string id, string choice)
    {
        if (belt.IsFinished || !belt.CurrentOptions.Contains(dish)) return;
        var meal = Meals.GetOrCreateValue(belt);
        if (choice == Picky ? !meal.CanSkip : meal.MustPay) return;
        var price = belt.DynamicVars.Gold.IntValue;
        if (choice == Sample) // 试吃
            await GiveSample(belt.Owner!, id);
        else if (choice == Taste) // 品尝
        {
            var action = (Func<Task>)DishAction.GetValue(CurrentDish.GetValue(belt))!; // 获取当前菜品的行动
            await action();
        }
        // 挑食只让传送带前进一格，不执行菜品效果，也不抽取卡牌奖励。先记下当前菜名，CalculateVars 调用一次原版 RollDish 并填入新菜名。
        var vars = belt.DynamicVars;
        ((StringVar)vars["LastDishTitle"]).StringValue = ((StringVar)vars["CurrentDishTitle"]).StringValue;
        belt.CalculateVars();
        meal.SkippedLastDish = choice == Picky;
        if (choice == Taste)
        {
            meal.OriginalPrice = price;
            vars.Gold.BaseValue = price * 2; // 下一道菜品价格翻倍
        }
        EventOptionHelper.SetEventState(belt, new LocString(belt.LocTable, Pages + choice + ".description"),
        [
            GrabOption(belt),
            new EventOption(belt, () => Leave(belt), Pages + "GRAB_SOMETHING_OFF_THE_BELT.options.LEAVE")
        ]);
    }
    
    // 原版和新增选项都经此换菜。先清除上一轮的挑食记录，本轮挑食在换菜后再记下。
    // 原版付款及菜品效果已结算，新菜还未生成。金色异鱼只送金币，不抵消一次待付款。
    [HarmonyPrefix, HarmonyPatch(typeof(EndlessConveyor), "RollDish")]
    private static void BeforeRollDish(EndlessConveyor __instance, string ____lastDishId)
    {
        if (!Meals.TryGetValue(__instance, out var meal)) return;
        meal.SkippedLastDish = false;
        if (____lastDishId == Jackpot || meal.OriginalPrice is not { } price) return;
        __instance.DynamicVars.Gold.BaseValue = price;
        meal.OriginalPrice = null;
    }
    
    private static async Task GiveSample(Player owner, string id)
    {
        var card = id == Eel ? FriedEelSample(owner) : owner.RunState.CreateCard<FeedingFrenzy>(owner);
        if (id == Salad) CardCmd.Enchant<SampleEnchantment>(card, 1);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck), 1.2f, CardPreviewStyle.EventLayout);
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
    
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GenerateGrabSomethingOffTheBeltOption")]
    private static extern EventOption GrabOption(EndlessConveyor belt);
    
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Leave")]
    private static extern Task Leave(EndlessConveyor belt);
    
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_lastDishId")]
    private static extern ref string LastDishId(EndlessConveyor belt);
}