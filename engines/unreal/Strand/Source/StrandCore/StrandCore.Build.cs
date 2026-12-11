// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.

using UnrealBuildTool;

// The Strand core: the same engine-free C++17 sources as core/cpp in the repository, copied here by
// tools/cpp/sync.py (Public/strand and Private/Core). They use no Unreal types or macros and report
// errors with exceptions (strand::StrandError), so exceptions are on for this module.
public class StrandCore : ModuleRules
{
	public StrandCore(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.NoPCHs;
		bUseUnity = false;
		bEnableExceptions = true;
		PublicDependencyModuleNames.Add("Core");
	}
}
