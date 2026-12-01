using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Configuration;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches;

/// <summary>进入新局或续局时记录实际生效的设置。此时房主同步或存档恢复已完成。</summary>
[HarmonyPatch]
internal static class RunSettingsGoldTrace
{
    [HarmonyPrefix, HarmonyPatch(typeof(NGame), "StartRun")]
    private static void OnNewRun(RunState runState) => Write("new", runState);
    
    [HarmonyPrefix, HarmonyPatch(typeof(NGame), nameof(NGame.LoadRun))]
    private static void OnLoadRun(RunState runState) => Write("load", runState);
    
    private static void Write(string entry, RunState run)
    {
        var settings = RunSettings.For(run, out var hasSnapshot);
        var snapshot = hasSnapshot ? "attached" : "defaults";
        MainFile.Logger.Info($"[RunSettingsGoldTrace] entry={entry} role={RunManager.Instance.NetService.Type} " +
            $"seed={run.Rng.StringSeed} snapshot={snapshot} " +
            $"ImplacableEnabled={settings.ImplacableEnabled} " +
            $"HydrangeaTeaPartyEnabled={settings.HydrangeaTeaPartyEnabled}");
    }
}