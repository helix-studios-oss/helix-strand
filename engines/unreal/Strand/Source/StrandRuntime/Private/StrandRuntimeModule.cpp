// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.

#include "HAL/IConsoleManager.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "Modules/ModuleManager.h"
#include "StrandLog.h"
#include "StrandRuntimeInternal.h"
#include "StrandSubsystem.h"

DEFINE_LOG_CATEGORY(LogStrand);

namespace
{
	/** Saved/Strand/catalog.json: where editors and the Strand MCP server (--unreal-project) read the catalog. */
	FString DefaultCatalogPath()
	{
		return FPaths::ProjectSavedDir() / TEXT("Strand") / TEXT("catalog.json");
	}

	bool WriteCatalog(const FString& Path)
	{
		const FString Json = UStrandSubsystem::GetCatalogJson();
		FString Current;
		if (FFileHelper::LoadFileToString(Current, *Path) && Current == Json)
		{
			return true;
		}
		return FFileHelper::SaveStringToFile(Json, *Path, FFileHelper::EEncodingOptions::ForceUTF8WithoutBOM);
	}

	FAutoConsoleCommand ExportCatalogCommand(
		TEXT("Strand.ExportCatalog"),
		TEXT("Writes the Strand node catalog (strand.catalog/0). Strand.ExportCatalog [file], by default Saved/Strand/catalog.json."),
		FConsoleCommandWithArgsDelegate::CreateLambda([](const TArray<FString>& Args)
		{
			const FString Path = Args.Num() > 0 ? Args[0] : DefaultCatalogPath();
			if (WriteCatalog(Path))
			{
				UE_LOG(LogStrand, Display, TEXT("Strand catalog written to %s"), *Path);
			}
			else
			{
				UE_LOG(LogStrand, Error, TEXT("Could not write %s"), *Path);
			}
		}));
}

class FStrandRuntimeModule : public IModuleInterface
{
public:
	virtual void StartupModule() override
	{
#if WITH_EDITOR
		// Keeps Saved/Strand/catalog.json current for the Strand editor and MCP server.
		if (GIsEditor && !IsRunningCommandlet())
		{
			WriteCatalog(DefaultCatalogPath());
		}
#endif
	}
};

IMPLEMENT_MODULE(FStrandRuntimeModule, StrandRuntime)
