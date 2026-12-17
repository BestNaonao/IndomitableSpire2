using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Events;

/// <summary>供原版事件补丁增改选项、刷新初始页和展示结尾。</summary>
internal static class EventOptionHelper
{
    /// <summary>保留已有选项的顺序和实例，将新选项追加到末尾。</summary>
    internal static void Append(ref IReadOnlyList<EventOption> options, EventOption option) =>
        options = [.. options, option];
    
    /// <summary>保留选项标题与悬浮提示，用锁定原因替换效果说明。</summary>
    internal static EventOption Locked(EventModel instance, string key, params IEnumerable<IHoverTip> hoverTips) =>
        new(instance, null, new LocString(instance.LocTable, key + ".title"),
            new LocString(instance.LocTable, key + ".locked"), key, hoverTips);
    
    /// <summary>只替换首个匹配项。未命中时保留原列表，也不执行可能消耗事件随机数的创建逻辑。</summary>
    internal static void ReplaceFirst(ref IReadOnlyList<EventOption> options, Predicate<EventOption> match,
        Func<EventOption, EventOption> create)
    {
        for (var i = 0; i < options.Count; i++)
        {
            var original = options[i];
            if (!match(original)) continue;
            var updated = options.ToArray();
            updated[i] = create(original);
            options = updated;
            return;
        }
    }
    
    /// <summary>选择目标失效时，按当前条件重新生成初始页及其选项。</summary>
    internal static void RefreshInitialOptions(EventModel instance) =>
        SetInitialEventState(instance, isPreFinished: false);
    
    /// <summary>
    /// 选项效果结算完毕后，按传入的本地化键依次展示结尾。各端使用相同的页序，每位玩家独立翻页。
    /// </summary>
    internal static void ShowEnding(EventModel instance, string firstPageKey, params string[] followingPageKeys)
    {
        ShowPage(firstPageKey, 0);
        return;
        
        void ShowPage(string key, int nextIndex)
        {
            var description = new LocString(instance.LocTable, key);
            if (nextIndex == followingPageKeys.Length)
            {
                SetEventFinished(instance, description);
                return;
            }
            
            // 复用原版「继续」文案。IsProceed 会绕过事件同步，只有末页由原版创建真正的“离开”按钮。
            var next = new EventOption(instance, () =>
            {
                ShowPage(followingPageKeys[nextIndex], nextIndex + 1);
                return Task.CompletedTask;
            }, "PROCEED", isProceed: false).ThatWontSaveToChoiceHistory();
            SetEventState(instance, description, [next]);
        }
    }
    
    // 集中访问 EventModel 的受保护方法，沿用原版的状态通知和事件清理流程。
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetInitialEventState")]
    internal static extern void SetInitialEventState(EventModel instance, bool isPreFinished);
    
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetEventState")]
    internal static extern void SetEventState(EventModel instance, LocString description, IEnumerable<EventOption> eventOptions);
    
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetEventFinished")]
    internal static extern void SetEventFinished(EventModel instance, LocString description);
}