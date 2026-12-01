using BaseLib.Abstracts;
using BaseLib.Patches.Content;
using BaseLib.Utils;
using IndomitableSpire2.IndomitableSpire2Code.Configuration;
using IndomitableSpire2.IndomitableSpire2Code.Relics.Ancients;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Events.Ancients;

/// <summary>
/// 怨仇可在启用她的对局中作为 Hive 或 Glory 的先古之民出现。
/// </summary>
public sealed class Implacable : CustomAncientModel
{
    private static readonly string[] ScenePaths =
    [
        "res://IndomitableSpire2/scenes/events/implacable.tscn",
        "res://IndomitableSpire2/scenes/events/implacable_ol.tscn"
    ];
    
    public override bool IsValidForAct(ActModel act) => 
        (act.Id == ModelDb.Act<Hive>().Id || act.Id == ModelDb.Act<Glory>().Id) &&
        (CurrentGeneratingRunState.State is not { } run || RunSettings.For(run).ImplacableEnabled);
    
    protected override OptionPools MakeOptionPools => 
        new(MakePool(ModelDb.RelicPool<ImplacableRelicPool>().AllRelics.ToArray()));
    
    // 单池构造器会将同一个池用于三次不放回抽取；目前先展示已实现的全部遗物选项。
    public override IEnumerable<EventOption> AllPossibleOptions => 
        ModelDb.RelicPool<ImplacableRelicPool>().AllRelics.Select(relic => RelicOption(relic.ToMutable()));
    
    protected override IReadOnlyList<EventOption> GenerateInitialOptions() => AllowedOptions(AllPossibleOptions);
    
    // TODO:占位阶段无需音频文件；完整对话未来再设计。
    protected override AncientDialogueSet DefineDialogues() => new()
    {
        FirstVisitEverDialogue = new AncientDialogue(""),
        AgnosticDialogues = [new AncientDialogue("")],
        CharacterDialogues = new Dictionary<string, IReadOnlyList<AncientDialogue>>()
    };
    
    // 预载发生在 canonical 模型上，此时尚无 Owner；提前预载全部候选，不在 getter 中抽取。
    public override IEnumerable<string> GetAssetPaths(IRunState runState) => ScenePaths;
    
    public override string CustomScenePath => ScenePaths[new Random().Next(0, ScenePaths.Length)];
    public override string CustomMapIconPath => "res://IndomitableSpire2/images/ancients/ancient_node_implacable.png";
    public override string CustomMapIconOutlinePath => "res://IndomitableSpire2/images/ancients/ancient_node_implacable_outline.png";
    public override string CustomRunHistoryIconPath => "res://IndomitableSpire2/images/ancients/run_history_implacable_icon.png";
    public override string CustomRunHistoryIconOutlinePath => "res://IndomitableSpire2/images/ancients/run_history_implacable_outline.png";
}