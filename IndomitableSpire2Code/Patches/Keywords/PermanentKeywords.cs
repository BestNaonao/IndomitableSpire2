using BaseLib.Utils;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Keywords;

/// <summary>每个永久来源占一个固定存档位，与原版和模组的 CardKeyword 枚举值无关。</summary>
[Flags]
public enum PermanentKeywordGrant
{
    None = 0,
    AircraftEthereal = 1 << 0,
    StoneEternal = 1 << 1
}

[HarmonyPatch(typeof(CardModel))]
internal static class PermanentKeywords
{
    private const string PropertyName = nameof(IndomitableSpire2Card.IndomitableSpire2KeywordGrants);
    
    private static readonly (PermanentKeywordGrant Source, CardKeyword Keyword)[] Grants =
    [
        (PermanentKeywordGrant.AircraftEthereal, CardKeyword.Ethereal),
        (PermanentKeywordGrant.StoneEternal, CardKeyword.Eternal)
    ];
    
    // 不挠的卡牌由原版保存和克隆属性。原版及其他模组的牌按实例附加同一组标记。
    private static readonly SpireField<CardModel, PermanentKeywordGrant> ExternalGrants =
        new SpireField<CardModel, PermanentKeywordGrant>(() => PermanentKeywordGrant.None).CopyOnClone();
    
    private static PermanentKeywordGrant GetGrants(CardModel card) =>
        card is IndomitableSpire2Card own ? own.IndomitableSpire2KeywordGrants : ExternalGrants.Get(card);
    
    /// <summary>对牌组原件显式记录来源。即使当前已自带同名关键词，升级移除后也应恢复。</summary>
    internal static void GrantPermanentKeyword(this CardModel card, PermanentKeywordGrant source)
    {
        card.AssertMutable();
        if (card is IndomitableSpire2Card own)
            own.IndomitableSpire2KeywordGrants |= source;
        else
            ExternalGrants[card] |= source;
        ApplyMissing(card, source, refreshVisuals: true);
    }
    
    private static void ApplyMissing(CardModel card, PermanentKeywordGrant sources, bool refreshVisuals = false)
    {
        if (sources == PermanentKeywordGrant.None) return;
        var local = card.GetKeywordsWithSources(KeywordSources.Local);
        foreach (var (source, keyword) in Grants)
        {
            if ((sources & source) == 0 || local.Contains(keyword)) continue;
            if (refreshVisuals) CardCmd.ApplyKeyword(card, keyword);
            else card.AddKeyword(keyword);
        }
    }
    
    [HarmonyPostfix, HarmonyPatch(nameof(CardModel.ToSerializable))]
    private static void SaveExternalGrants(CardModel __instance, SerializableCard __result)
    {
        if (__instance is IndomitableSpire2Card) return;
        var sources = ExternalGrants.Get(__instance);
        if (sources == PermanentKeywordGrant.None) return;
        var props = __result.Props ??= new SavedProperties();
        (props.ints ??= []).Add(new SavedProperties.SavedProperty<int>(PropertyName, (int)sources));
    }
    
    // LocalKeywords 不随卡牌存档。原版还原附魔和升级后，按来源补回缺失的关键词。
    [HarmonyPostfix, HarmonyPatch(nameof(CardModel.FromSerializable))]
    private static void RestoreFromSave(SerializableCard save, CardModel __result)
    {
        if (__result is not IndomitableSpire2Card)
        {
            var flags = save.Props?.ints?.Find(p => p.name == PropertyName).value ?? 0;
            if (flags == 0) return;
            ExternalGrants.Set(__result, (PermanentKeywordGrant)flags);
        }
        ApplyMissing(__result, GetGrants(__result));
    }
    
    // 部分牌升级时移除虚无，升级预览也会调用 UpgradeInternal，但不一定执行 FinalizeUpgradeInternal。
    [HarmonyPostfix, HarmonyPatch(nameof(CardModel.UpgradeInternal))]
    private static void AfterUpgrade(CardModel __instance) => ApplyMissing(__instance, GetGrants(__instance));
    
    [HarmonyPostfix, HarmonyPatch(nameof(CardModel.DowngradeInternal))]
    private static void AfterDowngrade(CardModel __instance) => ApplyMissing(__instance, GetGrants(__instance));
}