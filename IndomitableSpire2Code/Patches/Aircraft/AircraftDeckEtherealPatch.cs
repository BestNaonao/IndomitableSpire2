using BaseLib.Utils;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Extensions;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Aircraft;

public static class AircraftDeckEtherealSave
{
    internal const string PropertyName = nameof(IndomitableSpire2Card.CardModelIndomitableSpire2AircraftGrantedEthereal);
    
    /// <summary>
    /// 记录卡牌是否被舰载机战后机制永久赋予过虚无。
    /// 仅用 SpireField 记录实例和克隆的运行时状态，存档的持久化和网络 Id 由原版 SavedProperty 和下方跨角色补丁负责。
    /// </summary>
    public static readonly SpireField<CardModel, bool> AircraftGrantedEtherealField =
        new SpireField<CardModel, bool>(() => false).CopyOnClone();
    
    /// <summary>
    /// 为牌组卡牌永久添加由舰载机战后机制赋予的虚无。
    /// </summary>
    public static void ApplyAircraftGrantedEthereal(this CardModel card)
    {
        AircraftGrantedEtherealField.Set(card, true);
        CardCmd.ApplyKeyword(card, CardKeyword.Ethereal);
    }
    
    /// <summary>
    /// 卡牌从存档或联机数据重建后，根据持久化来源恢复虚无关键词。
    /// </summary>
    public static void RestoreAircraftGrantedEthereal(this CardModel card)
    {
        if (!AircraftGrantedEtherealField.Get(card) || 
            card.GetKeywordsWithSources(KeywordSources.Local).Contains(CardKeyword.Ethereal))
            return;
        // 此时卡牌尚未进入牌堆，也没有需要刷新的 NCard，直接修改模型即可。
        card.AddKeyword(CardKeyword.Ethereal);
    }
}

/// <summary>
/// 战斗结束时，为消耗牌堆中所有舰载机对应的牌组版本添加虚无。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCombatEnd))]
public static class AircraftDeckEtherealPatch
{
    [HarmonyPostfix]
    public static void Postfix(ICombatState combatState, ref Task __result)
    {
        // 保持在原版战斗结束流程的 await 链中，并在战斗牌堆清空和战后存档之前修改 Deck。
        __result = ApplyEtherealAfterHooks(__result, combatState);
    }
    
    private static async Task ApplyEtherealAfterHooks(Task originalTask, ICombatState combatState)
    {
        await originalTask;
        var deckCards = combatState.Players
            .SelectMany(player => player.PlayerCombatState?.ExhaustPile.Cards ?? [])
            .Where(card => card.IsCarrierAircraft())
            .Select(card => card.DeckVersion)
            .OfType<CardModel>()
            .Where(card => card.Pile?.Type == PileType.Deck)
            .Distinct()
            .ToList();
        foreach (var deckCard in deckCards) deckCard.ApplyAircraftGrantedEthereal();
    }
}

/// <summary>
/// 改装打击也能让其他角色的牌成为舰载机。它们没有不挠的属性，只在被赋予虚无时补写同名标记。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.ToSerializable))]
internal static class SaveAircraftGrantedEtherealPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, SerializableCard __result)
    {
        if (__instance is IndomitableSpire2Card || !AircraftDeckEtherealSave.AircraftGrantedEtherealField.Get(__instance))
            return;
        var props = __result.Props ??= new SavedProperties();
        (props.bools ??= []).Add(new SavedProperties.SavedProperty<bool>(AircraftDeckEtherealSave.PropertyName, true));
    }
}

/// <summary>
/// SerializableCard 不保存 LocalKeywords，在原版恢复附魔和升级后按来源标记恢复虚无。
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.FromSerializable))]
public static class RestoreAircraftGrantedEtherealPatch
{
    [HarmonyPostfix]
    public static void Postfix(SerializableCard save, CardModel __result)
    {
        if (__result is not IndomitableSpire2Card && save.Props?.bools?
                .Any(p => p is { name: AircraftDeckEtherealSave.PropertyName, value: true }) == true)
            AircraftDeckEtherealSave.AircraftGrantedEtherealField.Set(__result, true);
        __result.RestoreAircraftGrantedEthereal();
    }
}