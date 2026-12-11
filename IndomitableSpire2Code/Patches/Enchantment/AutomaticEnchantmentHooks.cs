using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Hooks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Enchantment;

// 原版总分发器与打开的奖励页分别调用虚方法。包住调用点即可覆盖以后加载的遗物及其继承的实现。
[HarmonyPatch]
internal static class AutomaticEnchantmentHooks
{
    [ThreadStatic] private static bool _listening;
    [ThreadStatic] private static HashSet<EnchantmentModel>? _granted;
    
    private readonly struct GrantScope : IDisposable
    {
        private readonly bool _previousListening = _listening;
        private readonly HashSet<EnchantmentModel>? _previousGrants = _granted;

        public GrantScope(AbstractModel listener)
        {
            _listening = listener is RelicModel;
            _granted = null;
        }

        public void Dispose()
        {
            _listening = _previousListening;
            _granted = _previousGrants;
        }
    }
    
    [HarmonyPrefix, HarmonyPatch(typeof(CardCmd), nameof(CardCmd.Enchant), typeof(EnchantmentModel), typeof(CardModel), typeof(decimal))]
    private static void BeforeEnchant(EnchantmentModel enchantment, CardModel card, out bool __state)
    {
        __state = false;
        if (card.Enchantment != null || enchantment.Card != null) return;
        // 其他模组可能再使用一个已经取下的实例，其来源属于这一次赋予。
        FiniteEnchantmentHooks.ForgetFallback(enchantment);
        __state = _listening;
        if (__state) OfferKeywordChanges.BeginGrant(enchantment);
    }
    
    [HarmonyPostfix, HarmonyPatch(typeof(CardCmd), nameof(CardCmd.Enchant), typeof(EnchantmentModel), typeof(CardModel), typeof(decimal))]
    private static void AfterEnchant(EnchantmentModel enchantment, EnchantmentModel? __result, bool __state)
    {
        // 叠层返回原有实例。仅登记本次回调实际新赋予的附魔，原有或事件指定的同名附魔仍受保护。
        if (__state && ReferenceEquals(enchantment, __result)) (_granted ??= []).Add(enchantment);
    }
    
    internal static void InheritGrant(EnchantmentModel copy, EnchantmentModel? source)
    {
        if (source != null && _granted?.Contains(source) == true) _granted.Add(copy);
    }
    
    private static void Accept(AbstractModel listener, CardModel card)
    {
        if (listener is not RelicModel relic || card.Owner != relic.Owner ||
            card.Enchantment is not {} enchantment || _granted?.Contains(enchantment) != true) return;
        if (OfferKeywordChanges.CanReplace(enchantment))
            FiniteEnchantmentHooks.RememberFallback(enchantment, relic);
    }
    
    private static void Accept(AbstractModel listener, List<CardCreationResult> options)
    {
        if (_granted == null) return;
        foreach (var option in options) Accept(listener, option.Card);
    }
    
    private static bool Reward(AbstractModel listener, Player player, List<CardCreationResult> cards, CardCreationOptions options) =>
        ModifyReward(listener, player, cards, options, late: false);
    
    private static bool LateReward(AbstractModel listener, Player player, List<CardCreationResult> cards, CardCreationOptions options) =>
        ModifyReward(listener, player, cards, options, late: true);
    
    private static bool ModifyReward(AbstractModel listener, Player player, List<CardCreationResult> cards, CardCreationOptions options, bool late)
    {
        using var scope = new GrantScope(listener);
        bool changed = late ? listener.TryModifyCardRewardOptionsLate(player, cards, options)
                            : listener.TryModifyCardRewardOptions(player, cards, options);
        if (changed)
        {
            Accept(listener, cards);
            EnchantmentOfferPreview.RewardModified(player);
        }
        return changed;
    }
    
    private static readonly ConditionalWeakTable<Type, MethodInfo> MerchantMethods = new();
    
    internal static bool ModifiesStock(RelicModel relic) => MerchantMethods.GetValue(relic.GetType(),
        static t => AccessTools.Method(t, nameof(AbstractModel.ModifyMerchantCardCreationResults), [typeof(Player), typeof(List<CardCreationResult>)]))
        .DeclaringType != typeof(AbstractModel);
    
    internal static void Merchant(AbstractModel listener, Player player, List<CardCreationResult> cards)
    {
        using var scope = new GrantScope(listener);
        // 在进入回调前登记，防止遗物在自己的回调中授予另一件遗物，导致同一货位被重复处理。
        if (listener is RelicModel relic && relic.Owner == player && ModifiesStock(relic))
            foreach (var result in cards) EnchantmentOfferPreview.RememberVisit(result, relic);
        listener.ModifyMerchantCardCreationResults(player, cards);
        Accept(listener, cards);
    }
    
    private static bool Admission(AbstractModel listener, CardModel card, out CardModel? newCard) =>
        ModifyAdmission(listener, card, out newCard, late: false);
    
    private static bool LateAdmission(AbstractModel listener, CardModel card, out CardModel? newCard) =>
        ModifyAdmission(listener, card, out newCard, late: true);
    
    private static bool ModifyAdmission(AbstractModel listener, CardModel card, out CardModel? newCard, bool late)
    {
        using var scope = new GrantScope(listener);
        bool changed = late ? listener.TryModifyCardBeingAddedToDeckLate(card, out newCard)
                            : listener.TryModifyCardBeingAddedToDeck(card, out newCard);
        if (changed && newCard != null) Accept(listener, newCard);
        return changed;
    }
    
    [HarmonyTranspiler, HarmonyPatch(typeof(Hook), nameof(Hook.TryModifyCardRewardOptions))]
    private static IEnumerable<CodeInstruction> RewardHooks(IEnumerable<CodeInstruction> instructions) => WrapListeners(instructions);
    
    [HarmonyTranspiler, HarmonyPatch(typeof(CardReward), "OnRelicObtained")]
    private static IEnumerable<CodeInstruction> OpenRewardHooks(IEnumerable<CodeInstruction> instructions) => WrapListeners(instructions);
    
    [HarmonyTranspiler, HarmonyPatch(typeof(Hook), nameof(Hook.ModifyMerchantCardCreationResults))]
    private static IEnumerable<CodeInstruction> MerchantHooks(IEnumerable<CodeInstruction> instructions) => WrapListeners(instructions);
    
    [HarmonyTranspiler, HarmonyPatch(typeof(Hook), nameof(Hook.ModifyCardBeingAddedToDeck))]
    private static IEnumerable<CodeInstruction> AdmissionHooks(IEnumerable<CodeInstruction> instructions) => WrapListeners(instructions);
    
    private static IEnumerable<CodeInstruction> WrapListeners(IEnumerable<CodeInstruction> instructions)
    {
        var replacements = new Dictionary<MethodInfo, MethodInfo>();
        void Replace(string original, string wrapper) => replacements.Add(AccessTools.Method(typeof(AbstractModel), original),
            AccessTools.Method(typeof(AutomaticEnchantmentHooks), wrapper));
        Replace(nameof(AbstractModel.TryModifyCardRewardOptions), nameof(Reward));
        Replace(nameof(AbstractModel.TryModifyCardRewardOptionsLate), nameof(LateReward));
        Replace(nameof(AbstractModel.ModifyMerchantCardCreationResults), nameof(Merchant));
        Replace(nameof(AbstractModel.TryModifyCardBeingAddedToDeck), nameof(Admission));
        Replace(nameof(AbstractModel.TryModifyCardBeingAddedToDeckLate), nameof(LateAdmission));
        foreach (var instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Callvirt && instruction.operand is MethodInfo method &&
                replacements.TryGetValue(method.GetBaseDefinition(), out var wrapper))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = wrapper;
            }
            yield return instruction;
        }
    }
}