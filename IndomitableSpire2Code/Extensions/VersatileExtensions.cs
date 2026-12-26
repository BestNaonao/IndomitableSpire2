using IndomitableSpire2.IndomitableSpire2Code.Cards.Abstracts;
using IndomitableSpire2.IndomitableSpire2Code.Enums;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Extensions;

public static class VersatileExtensions
{
    /// <summary>按声明顺序检查当前可选的效果。预先指定了选项时，只检查该选项。</summary>
    public static IEnumerable<VersatileCardOption> GetAvailableOptions(this IVersatileCard versatileCard)
    {
        var selectedId = versatileCard.SelectedOptionId;
        foreach (var option in versatileCard.CreateVersatileOptions())
            if ((selectedId == null || option.Id == selectedId) && option.CanChoose(versatileCard.CardModel))
                yield return option;
    }
    
    public static bool HasAvailableOption(this IVersatileCard versatileCard) => versatileCard.GetAvailableOptions().Any();
    
    /// <summary>尚未选择时检查所有可能的效果，选定后只检查母卡和当前效果。</summary>
    public static bool HasPotentialVar(this CardModel card, Func<DynamicVar, bool> predicate) =>
        card is IVersatileCard { SelectedOptionId: null }
            ? card.DynamicVars.Values.Any(predicate)
            : card.HasActiveVar(predicate);
    
    /// <summary>检查母卡自身和已选效果的变量是否有满足条件的，未选中的效果不参与联动。</summary>
    public static bool HasActiveVar(this CardModel card, Func<DynamicVar, bool> predicate)
    {
        if (card is not IVersatileCard versatile) return card.DynamicVars.Values.Any(predicate);
        var options = versatile.CreateVersatileOptions();
        // 排除未选中选项的变量，保留母卡自身及已选中选项的变量。
        return card.DynamicVars.Values.Any(variable =>
            predicate(variable) && !options.Any(option =>
                option.Id != versatile.SelectedOptionId && option.VariableNames.Contains(variable.Name)));
    }
    
    /// <summary>为无法打出的提示检查是否每个候选效果都包含符合条件的变量。</summary>
    public static bool EveryOptionHasVar(this CardModel card, Func<DynamicVar, bool> predicate)
    {
        if (card is not IVersatileCard { SelectedOptionId: null } versatile) return false;
        var options = versatile.CreateVersatileOptions();
        return options.Count > 0 && options.All(option => option.VariableNames.Any(name => predicate(card.DynamicVars[name])));
    }
    
    public static VersatileCardOption? FindVersatileOption(this IVersatileCard versatileCard, string? optionId) => 
        optionId == null ? null : versatileCard.CreateVersatileOptions().FirstOrDefault(option => option.Id == optionId);
    
    public static VersatileCardOption? SelectedOption(this IVersatileCard versatileCard) => 
        versatileCard.FindVersatileOption(versatileCard.SelectedOptionId);
    
    public static void SelectVersatileOption(this IVersatileCard versatileCard, string? optionId)
    {
        versatileCard.CardModel.AssertMutable();
        if (optionId != null && versatileCard.FindVersatileOption(optionId) == null)
            throw new ArgumentException("Unknown versatile option.", nameof(optionId));
        versatileCard.SelectedOptionId = optionId;
        // 相同 ID 也要重新应用：降级会重建关键词，预览需要恢复对应形态。
        versatileCard.OnVersatileOptionSelected();
    }
    
    public static void AddVersatileDescriptionArgs(this IVersatileCard versatileCard, LocString description)
    {
        var option = versatileCard.SelectedOption();
        description.Add("HasOption", option != null);
        option?.AddDescriptionArgs(versatileCard.CardModel, description);
    }
    
    public static IEnumerable<IHoverTip> GetVersatileHoverTips(this IVersatileCard versatile, params IHoverTip[] additionalTips)
    {
        yield return HoverTipFactory.FromKeyword(IndomitableKeywords.Versatile);
        foreach (var tip in additionalTips) yield return tip;
        if (versatile.SelectedOption() != null) yield break;
        foreach (var option in versatile.CreateVersatileOptions()) yield return option.CreateHoverTip(versatile.CardModel);
    }
    
    // 汇总全部选项新建的变量，交由母卡注册；不受当前选择影响。实际变量归母卡所有，共享选项对象不得缓存这些变量。
    public static IEnumerable<DynamicVar> CreateVersatileVars(this IVersatileCard versatileCard) =>
        versatileCard.CreateVersatileOptions().SelectMany(option => option.CreateVarsForCard());
}