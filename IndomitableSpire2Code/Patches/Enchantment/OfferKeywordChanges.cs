using System.Collections.Concurrent;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Enchantment;

// 原版清除附魔只清栏位。对只写关键词的自动附魔，记录没有该附魔时关键词应有的状态。
[HarmonyPatch]
internal sealed class OfferKeywordChanges
{
    private enum Effect { Passive, Keywords, Other }
    private static readonly ConcurrentDictionary<Type, Effect> Effects = new();
    private static readonly ConditionalWeakTable<EnchantmentModel, OfferKeywordChanges> Changes = new();
    private static readonly MethodInfo OnEnchant = AccessTools.Method(typeof(EnchantmentModel), "OnEnchant");
    private static readonly Action<EnchantmentModel> NativeOnEnchant = AccessTools.MethodDelegate<Action<EnchantmentModel>>(OnEnchant);
    private static readonly AccessTools.FieldRef<CardModel, HashSet<CardKeyword>> Added =
        AccessTools.FieldRefAccess<CardModel, HashSet<CardKeyword>>("_keywordsAddedFromOutside");
    private static readonly AccessTools.FieldRef<CardModel, HashSet<CardKeyword>> Removed =
        AccessTools.FieldRefAccess<CardModel, HashSet<CardKeyword>>("_keywordsRemovedFromOutside");
    [ThreadStatic] private static EnchantmentModel? _writer;
    
    // 仅接受可证明为 Card.AddKeyword/RemoveKeyword(常量) 的直线方法。未知费用、数值或其他副作用保留原版结果。
    // 按实际实现分类一次，无需知道哪个遗物或哪种附魔调用了原版命令。
    private static Effect Classify(Type type)
    {
        var onEnchant = AccessTools.Method(type, "OnEnchant", Type.EmptyTypes);
        var recalculate = AccessTools.Method(type, nameof(EnchantmentModel.RecalculateValues), Type.EmptyTypes);
        if (recalculate.DeclaringType != typeof(EnchantmentModel) || Harmony.GetPatchInfo(recalculate) != null ||
            Harmony.GetPatchInfo(onEnchant) != null) return Effect.Other;
        if (onEnchant.DeclaringType == typeof(EnchantmentModel)) return Effect.Passive;
        if (onEnchant.GetMethodBody() == null) return Effect.Other;
        var body = PatchProcessor.GetOriginalInstructions(onEnchant).Where(i => i.opcode != OpCodes.Nop).ToArray();
        if (body.Length % 4 != 1 || body[^1].opcode != OpCodes.Ret) return Effect.Other;
        var getCard = AccessTools.PropertyGetter(typeof(EnchantmentModel), nameof(EnchantmentModel.Card));
        var add = AccessTools.Method(typeof(CardModel), nameof(CardModel.AddKeyword));
        var remove = AccessTools.Method(typeof(CardModel), nameof(CardModel.RemoveKeyword));
        for (var i = 0; i < body.Length - 1; i += 4)
            if (body[i].opcode != OpCodes.Ldarg_0 || !body[i + 1].Calls(getCard) ||
                body[i + 2].opcode.Name?.StartsWith("ldc.i4", StringComparison.Ordinal) != true ||
                !(body[i + 3].Calls(add) || body[i + 3].Calls(remove))) return Effect.Other;
        return body.Length == 1 ? Effect.Passive : Effect.Keywords;
    }
    
    internal static void BeginGrant(EnchantmentModel enchantment)
    {
        if (Effects.GetOrAdd(enchantment.GetType(), Classify) == Effect.Keywords)
            Changes.GetOrCreateValue(enchantment);
    }
    
    internal static bool CanReplace(EnchantmentModel enchantment) =>
        Effects.GetOrAdd(enchantment.GetType(), Classify) == Effect.Passive || Changes.TryGetValue(enchantment, out _);
    
    internal static OfferKeywordChanges? For(EnchantmentModel enchantment) =>
        Changes.TryGetValue(enchantment, out var changes) ? changes : null;
    
    internal static void Forget(EnchantmentModel enchantment) => Changes.Remove(enchantment);
    
    internal static void Inherit(EnchantmentModel copy, EnchantmentModel source)
    {
        if (For(source) is {} changes)
            Changes.Add(copy, new OfferKeywordChanges { _states = [.. changes._states] });
    }
    
    private readonly record struct State(CardKeyword Keyword, bool Present, bool AddedOutside, bool RemovedOutside);
    private List<State> _states = [];
    
    private static HashSet<CardKeyword> Local(CardModel card) => (HashSet<CardKeyword>)card.GetKeywordsWithSources(KeywordSources.Local);
    
    private static State Read(CardModel card, CardKeyword k) => new(k, Local(card).Contains(k), Added(card).Contains(k), Removed(card).Contains(k));
    
    private static void Set(HashSet<CardKeyword> set, CardKeyword k, bool value)
    {
        if (value) set.Add(k);
        else set.Remove(k);
    }
    
    // 交换而非拷贝集合。资格查询和缓存未命中时的克隆都在同一同步作用域内；退出即可还原候选。
    internal void Swap(CardModel card)
    {
        var local = Local(card);
        var added = Added(card);
        var removed = Removed(card);
        for (int i = 0; i < _states.Count; i++)
        {
            var state = _states[i];
            var keyword = state.Keyword;
            _states[i] = new State(keyword, local.Contains(keyword), added.Contains(keyword), removed.Contains(keyword));
            Set(local, keyword, state.Present);
            Set(added, keyword, state.AddedOutside);
            Set(removed, keyword, state.RemovedOutside);
        }
    }
    
    // ModifyCard 还会调用卡牌自身的数值重算。只包住 OnEnchant，避免把随后发生的独立写入算给候补。
    [HarmonyTranspiler, HarmonyPatch(typeof(EnchantmentModel), nameof(EnchantmentModel.ModifyCard))]
    private static IEnumerable<CodeInstruction> TrackKeywordSource(IEnumerable<CodeInstruction> instructions) =>
        instructions.MethodReplacer(OnEnchant, AccessTools.Method(typeof(OfferKeywordChanges), nameof(Apply)));
    
    private static void Apply(EnchantmentModel enchantment)
    {
        var previous = _writer;
        _writer = enchantment;
        try { NativeOnEnchant(enchantment); }
        finally { _writer = previous; }
    }
    
    [HarmonyPrefix, HarmonyPatch(typeof(CardModel), nameof(CardModel.AddKeyword))]
    private static void BeforeAdd(CardModel __instance, CardKeyword keyword, bool ____isUpgrading, out EnchantmentModel? __state) =>
        Record(__instance, keyword, true, ____isUpgrading, out __state);
    
    [HarmonyPrefix, HarmonyPatch(typeof(CardModel), nameof(CardModel.RemoveKeyword))]
    private static void BeforeRemove(CardModel __instance, CardKeyword keyword, bool ____isUpgrading, out EnchantmentModel? __state) =>
        Record(__instance, keyword, false, ____isUpgrading, out __state);
    
    private static void Record(CardModel card, CardKeyword keyword, bool add, bool upgrading, out EnchantmentModel? writer)
    {
        writer = _writer;
        _writer = null; // KeywordsChanged 订阅者的重复添加也属于独立来源。
        if (card.Enchantment is not {} enchantment || For(enchantment) is not {} changes) return;
        var states = changes._states;
        for (int i = 0; i < states.Count; i++)
        {
            var state = states[i];
            if (state.Keyword != keyword) continue;
            if (writer != enchantment)
                states[i] = upgrading ? state with { Present = add } : new State(keyword, add, add, !add);
            return;
        }
        if (writer == enchantment) states.Add(Read(card, keyword));
    }
    
    [HarmonyFinalizer, HarmonyPatch(typeof(CardModel), nameof(CardModel.AddKeyword))]
    private static void AfterAdd(EnchantmentModel? __state) => _writer = __state;
    
    [HarmonyFinalizer, HarmonyPatch(typeof(CardModel), nameof(CardModel.RemoveKeyword))]
    private static void AfterRemove(EnchantmentModel? __state) => _writer = __state;
    
    [HarmonyPrefix, HarmonyPatch(typeof(CardModel), nameof(CardModel.DowngradeInternal))]
    private static void BeforeDowngrade(CardModel __instance)
    {
        if (__instance.Enchantment is not {} enchantment || For(enchantment) is not {} changes) return;
        var canonical = __instance.CanonicalInstance.GetKeywordsWithSources(KeywordSources.Local);
        for (int i = 0; i < changes._states.Count; i++)
        {
            var state = changes._states[i];
            changes._states[i] = state with { Present = (canonical.Contains(state.Keyword) || state.AddedOutside) && !state.RemovedOutside };
        }
    }
}