// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.
//
// Automation tests (Session Frontend > Automation, or -ExecCmds="Automation RunTests Strand"):
// the conformance suite of the Strand spec and the catalog of the plugin.

#include "Interfaces/IPluginManager.h"
#include "Misc/AutomationTest.h"
#include "Misc/Paths.h"
#include "StrandRuntimeInternal.h"
#include "StrandSubsystem.h"

#include "strand/conformance.hpp"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FStrandConformanceTest, "Strand.Conformance",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::EngineFilter)

bool FStrandConformanceTest::RunTest(const FString& Parameters)
{
	const TSharedPtr<IPlugin> Plugin = IPluginManager::Get().FindPlugin(TEXT("Strand"));
	if (!Plugin.IsValid())
	{
		AddError(TEXT("The Strand plugin was not found"));
		return false;
	}
	const FString Folder = FPaths::ConvertRelativePathToFull(Plugin->GetBaseDir() / TEXT("Tests") / TEXT("Conformance"));
	strand::Catalog Catalog;
	strand::addCoreNodes(Catalog);
	int Passed = 0;
	const int Failed = strand::runAllCases(StrandConvert::ToStd(Folder), Catalog, [this](const std::string& Line)
	{
		if (Line.rfind("FAIL", 0) == 0)
		{
			AddError(StrandConvert::ToUnreal(Line));
		}
	}, &Passed);
	AddInfo(FString::Printf(TEXT("%d passed, %d failed"), Passed, Failed));
	TestEqual(TEXT("failed cases"), Failed, 0);
	TestTrue(TEXT("the cases ran (79 or more)"), Passed >= 79);
	return Failed == 0;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FStrandCatalogTest, "Strand.Catalog",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::EngineFilter)

bool FStrandCatalogTest::RunTest(const FString& Parameters)
{
	const strand::Catalog& Catalog = StrandCatalog();
	TestTrue(TEXT("core nodes"), Catalog.get("core.debug.log@1") != nullptr);
	TestTrue(TEXT("unreal nodes"), Catalog.get("unreal.actor.spawn@1", "instruction") != nullptr);
	TestTrue(TEXT("module nodes"), Catalog.get("tween.transform.move-to@1", "instruction") != nullptr);
	TestEqual(TEXT("node count"), static_cast<int32>(Catalog.nodes().size()), 86);
	const FString Json = UStrandSubsystem::GetCatalogJson();
	TestTrue(TEXT("export names the engine"), Json.Contains(TEXT("\"engine\": \"unreal\"")));
	return true;
}

#endif
