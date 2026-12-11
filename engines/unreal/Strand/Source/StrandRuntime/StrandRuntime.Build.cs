// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.

using UnrealBuildTool;

// The Unreal side of Strand: the Strand subsystem, the Strand Event component, the unreal.* nodes and
// the engine adapter of the Tween, Input, Audio and Save modules.
public class StrandRuntime : ModuleRules
{
	public StrandRuntime(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		bEnableExceptions = true; // catches strand::StrandError from the core
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "StrandCore" });
		PrivateDependencyModuleNames.AddRange(new string[] { "InputCore", "Slate", "SlateCore", "Projects" });
	}
}
