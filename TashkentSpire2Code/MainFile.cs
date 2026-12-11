using BaseLib.Config;
using Godot;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using TashkentSpire2.TashkentSpire2Code.Character;
using TashkentSpire2.TashkentSpire2Code.Config;
using TashkentSpire2.TashkentSpire2Code.Rewards;

namespace TashkentSpire2.TashkentSpire2Code;

public partial class MainFile : Node
{
	public const string ModId = "TashkentSpire2";
	public static readonly bool EnableWorkshopVote = false;

	public static MegaCrit.Sts2.Core.Logging.Logger Logger { get; } =
		new(ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);
		
	public static void Initialize()
	{
		if (!ModStorage.For(ModId).PackFileExists("bundle/g0.115.json"))
			throw new InvalidOperationException("The Tashkent 0.115 resource overlay is missing. Install the complete mod bundle.");

		Harmony harmony = new(ModId);

		ScriptManagerBridge.LookupScriptsInAssembly(typeof(MainFile).Assembly);
		TashkentSkinManager.RegisterAllSceneConversions();
		Patches.PoseidonFormBackgroundEvents.Initialize();
		
		ModConfigRegistry.Register(ModId, new TashkentConfig());
		
		new TashkentOathReward(null!).Initialize();
		
		harmony.PatchAll(typeof(MainFile).Assembly);
		
		Logger.Info("Tashkent mod loaded");
	}
}
