using System.Runtime.CompilerServices;
using BaseLib.Abstracts;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using IndomitableSpire2.IndomitableSpire2Code.Enchantments;
using IndomitableSpire2.IndomitableSpire2Code.Multiplayer;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

[HarmonyPatch]
public static class WelcomeToWongosPatch
{
    private const string Pages = "WELCOME_TO_WONGOS.pages.";
    private const string Options = Pages + "INITIAL.options.";
    private const string Leave = Options + "LEAVE";
    private const string Sing = Options + "INDOMITABLE_SING";
    private const string Quiet = Options + "INDOMITABLE_QUIET_LEAVE";
    private const string Chorus = Pages + "INDOMITABLE_CHORUS.description";
    private const int Limit = 3;
    
    // 保存本房间的原始回调，处理「已经离开」与「刚刚吟唱」在网络中交错的情况。
    private static readonly ConditionalWeakTable<WelcomeToWongos, EventOption> OriginalLeaves = new();
    
    [HarmonyPostfix, HarmonyPatch(typeof(WelcomeToWongos), "GenerateInitialOptions")]
    private static void ReplaceLeave(WelcomeToWongos __instance, ref IReadOnlyList<EventOption> __result)
    {
        if (__instance.Owner is not { Character: Indomitable } owner) return;
        EventOptionHelper.ReplaceFirst(ref __result, o => o is { IsLocked: false, TextKey: Leave }, _ =>
        {
            var option = new EventOption(__instance, () => Lullaby(__instance, owner), Sing,
                HoverTipFactory.FromEnchantment<HypnoticEnchantment>());
            option.Description.Add("Cards", Limit);
            return option;
        });
    }
    
    private static async Task Lullaby(WelcomeToWongos store, Player owner)
    {
        // 原版会在每端执行同一个吟唱回调。先让店员睡着，选牌所花的时间不影响队友。
        if (owner.RunState.Players.Count > 1)
        {
            foreach (var other in RunManager.Instance.EventSynchronizer.Events.OfType<WelcomeToWongos>())
            {
                if (other == store || other.Owner?.RunState != owner.RunState || !Pending(other)) continue;
                if (other.Owner.Character is not Indomitable)
                    SetLeave(other, true);
                else if (other.Description?.LocEntryKey != Chorus)
                    // 另一位不挠仍可接唱。SetEventState 会先清空列表，需保留全部原选项。
                    EventOptionHelper.SetEventState(other, new LocString(other.LocTable, Chorus),
                        other.CurrentOptions.ToArray());
            }
        }
        
        // 与木札、扭曲锤子一致，沿用原版附魔选牌提示和确认流程。
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.EnchantSelectionPrompt, 0, Limit)
        {
            Cancelable = false,
            RequireManualConfirmation = true
        };
        var enchantment = ModelDb.Enchantment<HypnoticEnchantment>();
        foreach (var card in await CardSelectCmd.FromDeckForEnchantment(owner, enchantment, 1, prefs))
        {
            CardCmd.Enchant(enchantment.ToMutable(), card, 1m);
            CardCmd.Preview(card);
        }
        EventOptionHelper.ShowEnding(store, Pages + "INDOMITABLE_SING.description");
    }
    
    // 是否处于待处理状态——事件未结束并且所有选项都未被选择
    private static bool Pending(WelcomeToWongos store) =>
        !store.IsFinished && !store.CurrentOptions.Any(o => o.WasChosen);
    
    private static void SetLeave(WelcomeToWongos store, bool quiet)
    {
        var options = store.CurrentOptions;
        if (quiet)
            EventOptionHelper.ReplaceFirst(ref options,
                o => o is { IsLocked: false, TextKey: Leave },
                original =>
                {
                    OriginalLeaves.AddOrUpdate(store, original); // 将原始选项存入弱表，以便日后恢复
                    return new EventOption(store, () =>
                    {
                        EventOptionHelper.ShowEnding(store, Pages + "INDOMITABLE_QUIET_LEAVE.description");
                        return Task.CompletedTask;
                    }, original.Title, new LocString(store.LocTable, Quiet + ".description"), Quiet, []);
                });
        else if (OriginalLeaves.TryGetValue(store, out var original))
            // 如果不是安静离开，并且弱表中有缓存，则将 Quiet 选项还原为原始选项
            EventOptionHelper.ReplaceFirst(ref options, o => o.TextKey == Quiet, _ => original);
        // 如果确实发生了改变，则重新设置事件状态。GenerateInitialOptions 会从遗物池再抽一件特选商品。只替换离开按钮并通知现有界面。
        if (!ReferenceEquals(options, store.CurrentOptions))
            EventOptionHelper.SetEventState(store, quiet
                ? new LocString(store.LocTable, Pages + "INDOMITABLE_ASLEEP.description")
                : store.InitialDescription, options);
    }
    
    // 判断是否是混合队伍——当前事件的拥有者不是不挠，而队友中有不挠角色
    private static bool MixedParty(WelcomeToWongos store) =>
        store.Owner is { Character: not Indomitable } owner && owner.RunState.Players.Any(p => p.Character is Indomitable);
    
    // 处理玩家点击本地选项。只有混合队伍里普通角色的离开存在歧义。其余选择（含吟唱）继续使用原版下标消息。
    [HarmonyPrefix, HarmonyPatch(typeof(EventSynchronizer), nameof(EventSynchronizer.ChooseLocalOption))]
    private static bool SendLeave(EventSynchronizer __instance, int index, EventModel? ____canonicalEvent,
        INetGameService ____netService, RunLocationTargetedMessageBuffer ____messageBuffer)
    {
        // 只处理旺购百货事件中，混合队伍中的非不挠角色点击未上锁的离开选项。
        if (____canonicalEvent is not WelcomeToWongos || __instance.GetLocalEvent() is not WelcomeToWongos store ||
            !MixedParty(store) || store.CurrentOptions.ElementAtOrDefault(index) is not
                { IsLocked: false, TextKey: Leave or Quiet } choice) return true;
        // 处于非待处理的状态下，则拦截原版处理逻辑，避免重复处理。
        if (!Pending(store)) return false;
        // 处于待处理状态下，发送自身的选择消息，将点击时看到的是“安静离开”还是普通“离开”的情况发送出去。原版只传下标可能产生歧义。
        var message = new WongoLeaveMessage { Location = ____messageBuffer.CurrentLocation, Quiet = choice.TextKey == Quiet };
        ChooseOptionForEvent(__instance, store.Owner!, index); // 先在本地记录选择的选项（复用原版逻辑）
        CustomTargetedMessageWrapper.Send(message, ____netService); // 发送消息广播给其他玩家
        return false;
    }
    
    internal static void ReceiveLeave(EventSynchronizer sync, ulong senderId, bool quiet)
    {
        if (sync.Events.FirstOrDefault(e => e.Owner?.NetId == senderId) is not WelcomeToWongos store ||
            store == sync.GetLocalEvent() || !MixedParty(store) || !Pending(store)) return;
        SetLeave(store, quiet); // 更新该远程玩家的事件状态（安静离开或者恢复原版离开）
        for (var i = 0; i < store.CurrentOptions.Count; i++)
        {
            var option = store.CurrentOptions[i];
            if (option.IsLocked || option.TextKey != (quiet ? Quiet : Leave)) continue;
            ChooseOptionForEvent(sync, store.Owner!, i); // 找到匹配 quiet 状态的选项后，模拟玩家选择了这个选项。
            return;
        }
    }
    
    // 沿用原版按玩家排队、历史记录和退房时等待未完成任务的逻辑。
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ChooseOptionForEvent")]
    private static extern void ChooseOptionForEvent(EventSynchronizer sync, Player player, int index);
}