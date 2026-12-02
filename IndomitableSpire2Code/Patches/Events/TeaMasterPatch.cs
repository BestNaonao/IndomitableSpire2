using System.Runtime.CompilerServices;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.ValueProps;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

[HarmonyPatch(typeof(TeaMaster), "GenerateInitialOptions")]
public static class TeaMasterPatch
{
    private const string OptionKey = "TEA_MASTER.pages.INITIAL.options.INDOMITABLE_ROYAL_TEA";
    private const string EndingKey = "TEA_MASTER.pages.INDOMITABLE_ROYAL_TEA.description";
    private const int HpCost = 1;
    private const int MinGold = 40;
    private const int GoldLimit = 50;
    
    [HarmonyPostfix]
    private static void Postfix(TeaMaster __instance, ref IReadOnlyList<EventOption> __result)
    {
        // 非共享事件在每台客户端上都为每位玩家生成选项。
        if (__instance.Owner is not { Character: Indomitable } owner) return;
        var options = __result.ToList();
        var index = options.FindIndex(option => option.TextKey == "TEA_MASTER.pages.INITIAL.options.TEA_OF_DISCOURTESY");
        if (index < 0) return;
        // 先用原版自带的随机数获取金币，再添加到描述变量中。
        var gold = __instance.Rng.NextInt(MinGold, GoldLimit);
        var option = new EventOption(__instance, () => ServeTea(__instance, owner, gold), OptionKey)
            .ThatDoesDamage(HpCost);
        option.Description.Add("HpCost", HpCost);
        option.Description.Add("Gold", gold);
        options[index] = option;
        __result = options;
    }
    
    private static async Task ServeTea(TeaMaster teaMaster, Player owner, int gold)
    {
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), owner.Creature, HpCost,
            ValueProp.Unblockable | ValueProp.Unpowered, null, null, null);
        var card = teaMaster.Rng.NextItem(owner.Deck.Cards.Where(card => card.IsUpgradable));
        if (card != null) CardCmd.Upgrade(card);
        await PlayerCmd.GainGold(gold, owner);
        SetEventFinished(teaMaster, new LocString(teaMaster.LocTable, EndingKey));
    }
    
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetEventFinished")] // 高性能地获取私有方法
    private static extern void SetEventFinished(EventModel instance, LocString description);
}