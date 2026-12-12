using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IndomitableSpire2.IndomitableSpire2Code.Character;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;

namespace IndomitableSpire2.IndomitableSpire2Code.Patches.Character.Skin;

/// <summary>
/// 各皮肤使用独立的 CharacterModel，以便大厅同步和存档保留外观。
/// 它们在玩法上仍是同一个角色，因此角色进度统一使用默认皮肤的 ModelId。
/// </summary>
[HarmonyPatch]
public static class IndomitableSharedProgressionPatch
{
	private static readonly FieldInfo? CharacterStatsField =
		AccessTools.Field(typeof(ProgressState), "_characterStats");
	private static readonly FieldInfo? LocalPlayerField =
		AccessTools.Field(typeof(NGameOverScreen), "_localPlayer");
	
	private static readonly ConditionalWeakTable<ProgressState, MigrationMarker> MigratedStates = new();
	private static readonly Lock MigrationLock = new();
	
	[HarmonyPatch(typeof(ProgressState), nameof(ProgressState.GetOrCreateCharacterStats))]
	[HarmonyPrefix]
	private static void RedirectMutableStats(ProgressState __instance, ref ModelId characterId)
	{
		EnsureExistingStatsAreUnified(__instance);
		characterId = GetProgressionId(characterId);
	}
	
	[HarmonyPatch(typeof(ProgressState), nameof(ProgressState.GetStatsForCharacter), typeof(ModelId))]
	[HarmonyPrefix]
	private static void RedirectStatsLookup(ProgressState __instance, ref ModelId characterId)
	{
		EnsureExistingStatsAreUnified(__instance);
		characterId = GetProgressionId(characterId);
	}
	
	[HarmonyPatch(typeof(ProgressState), nameof(ProgressState.ToSerializable))]
	[HarmonyPrefix]
	private static void MigrateBeforeSave(ProgressState __instance) => EnsureExistingStatsAreUnified(__instance);
	
	/// <summary>
	/// 游戏结算写入徽章时会直接以当前皮肤 ID 索引角色统计字典。
	/// 在这次同步调用期间临时设置别名，让徽章写入共享进度，并兼容修改同一索引的其他补丁。
	/// </summary>
	[HarmonyPatch(typeof(NGameOverScreen), "SaveBadgesToProgress")]
	[HarmonyPrefix]
	private static void AddTemporaryGameOverStatsAlias(
		NGameOverScreen __instance, out TemporaryStatsAlias? __state)
	{
		__state = null;
		if (LocalPlayerField?.GetValue(__instance) is not Player player)
		{
			MainFile.Logger.Error("Unable to access the game-over local player; Indomitable skin badges could not be redirected.");
			return;
		}
		
		var variantId = player.Character.Id;
		if (!IsVariantId(variantId))
			return;
		
		var progress = SaveManager.Instance.Progress;
		EnsureExistingStatsAreUnified(progress);
		if (CharacterStatsField?.GetValue(progress) is not Dictionary<ModelId, CharacterStats> stats)
		{
			MainFile.Logger.Error("Unable to access ProgressState character stats; Indomitable skin badges could not be redirected.");
			return;
		}
		
		var sharedId = GetProgressionId(variantId);
		if (!stats.TryGetValue(sharedId, out var sharedStats))
			sharedStats = progress.GetOrCreateCharacterStats(sharedId);
		
		var hadOriginal = stats.TryGetValue(variantId, out var originalStats);
		stats[variantId] = sharedStats;
		__state = new TemporaryStatsAlias(stats, variantId, hadOriginal, originalStats);
	}
	
	[HarmonyPatch(typeof(NGameOverScreen), "SaveBadgesToProgress")]
	[HarmonyFinalizer]
	private static Exception? RemoveTemporaryGameOverStatsAlias(
		Exception? __exception, TemporaryStatsAlias? __state)
	{
		if (__state is not null)
		{
			if (__state.HadOriginal && __state.OriginalStats is not null)
				__state.Stats[__state.VariantId] = __state.OriginalStats;
			else
				__state.Stats.Remove(__state.VariantId);
		}
		return __exception;
	}
	
	public static ModelId GetProgressionId(ModelId characterId)
	{
		var defaultId = ModelDb.GetId<IndomitableDefault>();
		return IsVariantId(characterId) ? defaultId : characterId;
	}
	
	private static bool IsVariantId(ModelId characterId)
	{
		return characterId == ModelDb.GetId<IndomitableMaid>() || characterId == ModelDb.GetId<IndomitableRaceQueen>();
	}
	
	private static void EnsureExistingStatsAreUnified(ProgressState progress)
	{
		if (MigratedStates.TryGetValue(progress, out _))
			return;
		
		lock (MigrationLock)
		{
			if (MigratedStates.TryGetValue(progress, out _))
				return;
			
			if (CharacterStatsField?.GetValue(progress) is not Dictionary<ModelId, CharacterStats> stats)
			{
				MainFile.Logger.Error("Unable to access ProgressState character stats; Indomitable skin progression could not be unified.");
				return;
			}
			
			var defaultId = ModelDb.GetId<IndomitableDefault>();
			ModelId[] variantIds =
			[
				ModelDb.GetId<IndomitableMaid>(),
				ModelDb.GetId<IndomitableRaceQueen>()
			];
			
			var existingVariantStats = variantIds
				.Select(id => stats.GetValueOrDefault(id))
				.OfType<CharacterStats>()
				.ToArray();
			
			if (existingVariantStats.Length > 0)
			{
				if (!stats.TryGetValue(defaultId, out var sharedStats))
				{
					sharedStats = new CharacterStats { Id = defaultId };
					stats.Add(defaultId, sharedStats);
				}
				
				foreach (var variantStats in existingVariantStats)
					MergeStats(sharedStats, variantStats);
				
				sharedStats.PreferredAscension = Math.Min(sharedStats.PreferredAscension, sharedStats.MaxAscension);
				foreach (var variantId in variantIds)
					stats.Remove(variantId);
			}
			
			MigratedStates.Add(progress, new MigrationMarker());
		}
	}
	
	private static void MergeStats(CharacterStats target, CharacterStats source)
	{
		target.MaxAscension = Math.Max(target.MaxAscension, source.MaxAscension);
		target.PreferredAscension = Math.Max(target.PreferredAscension, source.PreferredAscension);
		target.HighestAscensionWon = Math.Max(target.HighestAscensionWon, source.HighestAscensionWon);
		target.Playtime = SaturatingAdd(target.Playtime, source.Playtime);
		MergeModeStats(target.StandardStats, source.StandardStats);
		MergeModeStats(target.StandardStatsMultiplayer, source.StandardStatsMultiplayer);
		MergeModeStats(target.BlitzStats, source.BlitzStats);
		MergeModeStats(target.BlitzStatsMultiplayer, source.BlitzStatsMultiplayer);
		MergeModeStats(target.DreadStats, source.DreadStats);
		MergeModeStats(target.DreadStatsMultiplayer, source.DreadStatsMultiplayer);
		
		target.CurrentSingleplayerDreadWinStreak = Math.Max(
			target.CurrentSingleplayerDreadWinStreak, source.CurrentSingleplayerDreadWinStreak);
		target.CurrentMultiplayerDreadWinStreak = Math.Max(
			target.CurrentMultiplayerDreadWinStreak, source.CurrentMultiplayerDreadWinStreak);
		var version = NGame.GetGameVersion(); // 与原版结算使用同一版本标签，包括开发构建的回退值。
		var single = MergeDreadRecords(
			ProgressSaveManager.ReconcileDreadWinStreakVersion(version,
				target.BestSingleplayerDreadWinStreakThisVersion, target.BestSingleplayerDreadWinStreakThisVersionTag,
				target.BestSingleplayerDreadWinStreakOldVersion, target.BestSingleplayerDreadWinStreakOldVersionTag),
			ProgressSaveManager.ReconcileDreadWinStreakVersion(version,
				source.BestSingleplayerDreadWinStreakThisVersion, source.BestSingleplayerDreadWinStreakThisVersionTag,
				source.BestSingleplayerDreadWinStreakOldVersion, source.BestSingleplayerDreadWinStreakOldVersionTag));
		(target.BestSingleplayerDreadWinStreakThisVersion, target.BestSingleplayerDreadWinStreakOldVersion,
			target.BestSingleplayerDreadWinStreakOldVersionTag) = single;
		target.BestSingleplayerDreadWinStreakThisVersionTag = version;
		var multi = MergeDreadRecords(
			ProgressSaveManager.ReconcileDreadWinStreakVersion(version,
				target.BestMultiplayerDreadWinStreakThisVersion, target.BestMultiplayerDreadWinStreakThisVersionTag,
				target.BestMultiplayerDreadWinStreakOldVersion, target.BestMultiplayerDreadWinStreakOldVersionTag),
			ProgressSaveManager.ReconcileDreadWinStreakVersion(version,
				source.BestMultiplayerDreadWinStreakThisVersion, source.BestMultiplayerDreadWinStreakThisVersionTag,
				source.BestMultiplayerDreadWinStreakOldVersion, source.BestMultiplayerDreadWinStreakOldVersionTag));
		(target.BestMultiplayerDreadWinStreakThisVersion, target.BestMultiplayerDreadWinStreakOldVersion,
			target.BestMultiplayerDreadWinStreakOldVersionTag) = multi;
		target.BestMultiplayerDreadWinStreakThisVersionTag = version;
	}
	
	private static (int Current, int Old, string? OldTag) MergeDreadRecords(
		(int ThisVersion, int OldVersion, string? OldVersionTag) target,
		(int ThisVersion, int OldVersion, string? OldVersionTag) source)
	{
		var bestOld = source.OldVersion > target.OldVersion ? source : target;
		return (Math.Max(target.ThisVersion, source.ThisVersion), bestOld.OldVersion, bestOld.OldVersionTag);
	}
	
	private static void MergeModeStats(CharacterModeStats target, CharacterModeStats source)
	{
		target.TotalWins = SaturatingAdd(target.TotalWins, source.TotalWins);
		target.TotalLosses = SaturatingAdd(target.TotalLosses, source.TotalLosses);
		target.BestWinStreak = Math.Max(target.BestWinStreak, source.BestWinStreak);
		target.CurrentWinStreak = Math.Max(target.CurrentWinStreak, source.CurrentWinStreak);
		target.FastestWinTime = MergeFastestTime(target.FastestWinTime, source.FastestWinTime);
		
		foreach (var sourceBadge in source.Badges)
		{
			var targetBadge = target.Badges.FirstOrDefault(badge => badge.Id == sourceBadge.Id
				&& badge.Rarity == sourceBadge.Rarity);
			if (targetBadge is null)
			{
				target.Badges.Add(new BadgeStats
				{
					Id = sourceBadge.Id,
					Count = sourceBadge.Count,
					Rarity = sourceBadge.Rarity
				});
			}
			else
			{
				targetBadge.Count = SaturatingAdd(targetBadge.Count, sourceBadge.Count);
			}
		}
	}
	
	private static int SaturatingAdd(int left, int right)
	{
		var total = (long)left + right;
		return total >= int.MaxValue ? int.MaxValue : (int)total;
	}
	
	private static long SaturatingAdd(long left, long right)
	{
		if (right > 0 && left > long.MaxValue - right)
			return long.MaxValue;
		return left + right;
	}
	
	private static long MergeFastestTime(long left, long right)
	{
		if (left < 0) return right;
		if (right < 0) return left;
		return Math.Min(left, right);
	}
	
	private sealed class MigrationMarker;
	
	private sealed record TemporaryStatsAlias(
		Dictionary<ModelId, CharacterStats> Stats,
		ModelId VariantId,
		bool HadOriginal,
		CharacterStats? OriginalStats);
}

// 原版的每日挑战、恐惧模式和欧洛巴斯需要玩过所有角色才能解锁。
// 结算以角色数为分母，以进度字典的行数为分子。两者都应只计一次不挠。
[HarmonyPatch(typeof(ProgressSaveManager), "UpdateEpochsPostRun")]
internal static class SharedProgressionEpochRosterPatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
		instructions.MethodReplacer(AccessTools.PropertyGetter(typeof(ModelDb), nameof(ModelDb.AllCharacters)),
			AccessTools.Method(typeof(SharedProgressionEpochRosterPatch), nameof(GetProgressionCharacters)));
    
	private static IEnumerable<CharacterModel> GetProgressionCharacters() =>
		ModelDb.AllCharacters.Where(character => IndomitableSharedProgressionPatch.GetProgressionId(character.Id) == character.Id);
}