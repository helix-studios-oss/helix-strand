// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.

#include "StrandSubsystem.h"

#include "Components/LightComponent.h"
#include "Components/MeshComponent.h"
#include "Components/TextRenderComponent.h"
#include "Engine/GameInstance.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "GameFramework/Actor.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Materials/MaterialInterface.h"
#include "Misc/App.h"
#include "StrandEventComponent.h"
#include "StrandLog.h"
#include "StrandRuntimeInternal.h"

using StrandConvert::ToStd;
using StrandConvert::ToUnreal;

namespace
{
	const FName ColorParameter(TEXT("Color"));
	const FName OpacityParameter(TEXT("Opacity"));

	FString Describe(const strand::EventInstance& Event, const UStrandEventComponent* Component)
	{
		const AActor* Actor = Component ? Component->GetOwner() : nullptr;
		const FString Owner = Actor ? Actor->GetActorNameOrLabel() : FString(TEXT("?"));
		const std::optional<std::string>& Name = Event.document().name;
		return Name ? FString::Printf(TEXT("%s on %s"), *ToUnreal(*Name), *Owner) : FString::Printf(TEXT("Strand Event on %s"), *Owner);
	}

	void SetGlobal(strand::Host& Host, FName Name, const strand::Value& Value)
	{
		const std::string Key = ToStd(Name.ToString());
		strand::Variables& Variables = Host.variables();
		const std::optional<strand::Value> Current = Variables.tryGet(strand::Scope::Global, Key);
		if (Current && Current->typeName() != Value.typeName())
		{
			Variables.remove(strand::Scope::Global, Key); // Blueprint sets replace the old type
		}
		Variables.set(strand::Scope::Global, Key, Value);
	}
}

// ---------------------------------------------------------------------------------------------
// FStrandRuntime

FStrandRuntime::FStrandRuntime(UStrandSubsystem& InOwner)
	: Owner(InOwner)
{
	Engine = MakeUnique<FStrandEngine>(*this);
	Host = MakeUnique<strand::Host>(StrandCatalog());
	strand::modules::install(*Host, *Engine);

	Host->objectResolver = [this](const strand::EventInstance& Event, const strand::Args& Args, const strand::Reference* Ref) -> strand::Object
	{
		const std::string Path = Ref ? Ref->path : std::string("self");
		if (Path == "self")
		{
			return Event.owner();
		}
		if (Path == "target")
		{
			return Args.target;
		}
		if (!Path.empty() && Path[0] == '#')
		{
			const UStrandEventComponent* Component = ComponentOf(Event);
			const int32 Index = FCString::Atoi(UTF8_TO_TCHAR(Path.c_str() + 1));
			if (Component && Component->Actors.IsValidIndex(Index) && Component->Actors[Index])
			{
				return ObjectOf(Component->Actors[Index].Get());
			}
			return strand::Object();
		}
		AActor* Found = FindActor(ToUnreal(Path));
		return Found ? ObjectOf(Found) : strand::Object();
	};

	Host->objectNamer = [this](const strand::Object& Object) -> std::string
	{
		if (const UObject* Found = Resolve(Object))
		{
			if (const AActor* Actor = Cast<AActor>(Found))
			{
				return ToStd(Actor->GetActorNameOrLabel());
			}
			return ToStd(Found->GetName());
		}
		return Object.name().empty() ? std::string("nothing") : Object.name();
	};

	Host->logHandler = [this](strand::Run& Run, const std::string& Text, const std::string& Level)
	{
		const FString Message = FString::Printf(TEXT("[%s] %s"), *Describe(Run.event(), ComponentOf(Run.event())), *ToUnreal(Text));
		if (Level == "error")
		{
			UE_LOG(LogStrand, Error, TEXT("%s"), *Message);
		}
		else if (Level == "warning")
		{
			UE_LOG(LogStrand, Warning, TEXT("%s"), *Message);
		}
		else
		{
			UE_LOG(LogStrand, Display, TEXT("%s"), *Message);
		}
	};

	Host->onRunFailed([this](strand::Run& Run)
	{
		UE_LOG(LogStrand, Warning, TEXT("[%s] the run stopped at %s: %s"), *Describe(Run.event(), ComponentOf(Run.event())),
			*ToUnreal(Run.errorAt()), *ToUnreal(Run.errorMessage().empty() ? Run.reason() : Run.errorMessage()));
	});
}

FStrandRuntime::~FStrandRuntime()
{
	Messages.Clear();
	if (Host)
	{
		const TArray<FEntry> Loaded = Events;
		for (const FEntry& Entry : Loaded)
		{
			try
			{
				Host->unload(Entry.Instance);
			}
			catch (const std::exception& Error)
			{
				UE_LOG(LogStrand, Warning, TEXT("Unloading a Strand Event: %s"), UTF8_TO_TCHAR(Error.what()));
			}
		}
	}
	Events.Reset();
	Host.Reset();
	Engine.Reset();
}

FStrandRuntime& FStrandRuntime::Of(strand::Host& InHost)
{
	return static_cast<FStrandEngine&>(strand::modules::engineOf(InHost)).Runtime;
}

UWorld* FStrandRuntime::GetWorld() const
{
	return Owner.GetWorld();
}

strand::Object FStrandRuntime::ObjectOf(const UObject* Object)
{
	if (!Object)
	{
		return strand::Object();
	}
	Objects.Add(Object, TWeakObjectPtr<UObject>(const_cast<UObject*>(Object)));
	return strand::Object(static_cast<const void*>(Object));
}

UObject* FStrandRuntime::Resolve(const strand::Object& Object) const
{
	if (Object.pointer() == nullptr)
	{
		return nullptr;
	}
	const TWeakObjectPtr<UObject>* Found = Objects.Find(Object.pointer());
	return Found ? Found->Get() : nullptr;
}

AActor* FStrandRuntime::ActorOf(const strand::Object& Object) const
{
	return Cast<AActor>(Resolve(Object));
}

AActor* FStrandRuntime::FindActor(const FString& NameOrTag) const
{
	UWorld* World = GetWorld();
	if (!World || NameOrTag.IsEmpty())
	{
		return nullptr;
	}
	const FName AsName(*NameOrTag);
	for (TActorIterator<AActor> It(World); It; ++It)
	{
		AActor* Actor = *It;
		if (Actor->GetFName() == AsName || Actor->GetActorNameOrLabel() == NameOrTag)
		{
			return Actor;
		}
	}
	for (TActorIterator<AActor> It(World); It; ++It)
	{
		if (It->ActorHasTag(AsName))
		{
			return *It;
		}
	}
	return nullptr;
}

UStrandEventComponent* FStrandRuntime::ComponentOf(const strand::EventInstance& Event) const
{
	for (const FEntry& Entry : Events)
	{
		if (Entry.Instance.get() == &Event)
		{
			return Entry.Component.Get();
		}
	}
	return nullptr;
}

const FStrandRuntime::FEntry* FStrandRuntime::EntryOf(const UStrandEventComponent* Component) const
{
	for (const FEntry& Entry : Events)
	{
		if (Entry.Component.Get() == Component)
		{
			return &Entry;
		}
	}
	return nullptr;
}

std::shared_ptr<strand::EventInstance> FStrandRuntime::InstanceOf(const UStrandEventComponent* Component) const
{
	const FEntry* Entry = EntryOf(Component);
	return Entry ? Entry->Instance : nullptr;
}

void FStrandRuntime::Register(UStrandEventComponent* Component)
{
	Pending.AddUnique(Component);
}

void FStrandRuntime::LoadPending()
{
	if (Pending.Num() == 0)
	{
		return;
	}
	const TArray<TWeakObjectPtr<UStrandEventComponent>> Batch = MoveTemp(Pending);
	Pending.Reset();
	for (const TWeakObjectPtr<UStrandEventComponent>& Weak : Batch)
	{
		if (UStrandEventComponent* Component = Weak.Get())
		{
			Load(Component);
		}
	}
}

void FStrandRuntime::Load(UStrandEventComponent* Component)
{
	if (InstanceOf(Component))
	{
		return;
	}
	AActor* Actor = Component->GetOwner();
	const strand::Object OwnerObject = ObjectOf(Actor);
	try
	{
		const std::string Text = ToStd(Component->Document);
		strand::Document Doc = strand::readDocument(std::string_view(Text));
		const bool bDocumentEnabled = Doc.enabled;
		// Loaded disabled, then enabled once the Event is in the list, so its On start runs can find their component.
		Doc.enabled = false;
		std::shared_ptr<strand::EventInstance> Instance = Host->load(Doc, OwnerObject, OwnerObject);
		FEntry Entry;
		Entry.Component = Component;
		Entry.Instance = Instance;
		Entry.bDocumentEnabled = bDocumentEnabled;
		Events.Add(Entry);
		if (bDocumentEnabled && Component->IsActive() && IsActorActive(Actor))
		{
			Instance->enable();
		}
	}
	catch (const strand::StrandError& Error)
	{
		UE_LOG(LogStrand, Error, TEXT("Strand Event on %s was not loaded. %s"), Actor ? *Actor->GetActorNameOrLabel() : TEXT("?"), UTF8_TO_TCHAR(Error.what()));
	}
	catch (const std::exception& Error)
	{
		UE_LOG(LogStrand, Error, TEXT("Strand Event on %s was not loaded: its document is not valid (%s)."), Actor ? *Actor->GetActorNameOrLabel() : TEXT("?"),
			UTF8_TO_TCHAR(Error.what()));
	}
}

void FStrandRuntime::Unregister(UStrandEventComponent* Component)
{
	Pending.Remove(Component);
	const int32 Index = Events.IndexOfByPredicate([Component](const FEntry& Entry) { return Entry.Component.Get() == Component; });
	if (Index == INDEX_NONE)
	{
		return;
	}
	const FEntry Entry = Events[Index];
	Events.RemoveAt(Index);
	try
	{
		Host->unload(Entry.Instance);
		const AActor* Actor = Component->GetOwner();
		const bool bOthers = Events.ContainsByPredicate([Actor](const FEntry& Other) { return Other.Component.IsValid() && Other.Component->GetOwner() == Actor; });
		if (!bOthers && Entry.Instance)
		{
			Host->variables().forgetOwner(Entry.Instance->owner());
		}
	}
	catch (const std::exception& Error)
	{
		UE_LOG(LogStrand, Warning, TEXT("Unloading a Strand Event: %s"), UTF8_TO_TCHAR(Error.what()));
	}
}

void FStrandRuntime::Tick(double DeltaTime, double RealDelta)
{
	LoadPending();
	try
	{
		Host->tick(DeltaTime, RealDelta);
	}
	catch (const std::exception& Error)
	{
		UE_LOG(LogStrand, Error, TEXT("Strand tick: %s"), UTF8_TO_TCHAR(Error.what()));
	}
	Messages.Tick(Host->realTime());
	if (++TicksSincePrune >= 600)
	{
		Prune();
	}
}

void FStrandRuntime::Prune()
{
	TicksSincePrune = 0;
	for (auto It = Objects.CreateIterator(); It; ++It)
	{
		if (!It.Value().IsValid())
		{
			It.RemoveCurrent();
		}
	}
	for (auto It = Inactive.CreateIterator(); It; ++It)
	{
		if (!It->IsValid())
		{
			It.RemoveCurrent();
		}
	}
	for (auto It = Colors.CreateIterator(); It; ++It)
	{
		if (!It.Key().IsValid())
		{
			It.RemoveCurrent();
		}
	}
	const TArray<FEntry> Loaded = Events;
	for (const FEntry& Entry : Loaded)
	{
		if (!Entry.Component.IsValid())
		{
			Host->unload(Entry.Instance);
			Events.RemoveAll([&Entry](const FEntry& Other) { return Other.Instance == Entry.Instance; });
		}
	}
}

void FStrandRuntime::SetActorActive(AActor* Actor, bool bActive)
{
	if (!Actor)
	{
		return;
	}
	TArray<AActor*> Affected;
	Affected.Add(Actor);
	TArray<AActor*> Attached;
	Actor->GetAttachedActors(Attached, true, true);
	Affected.Append(Attached);
	for (AActor* One : Affected)
	{
		if (bActive)
		{
			Inactive.Remove(TWeakObjectPtr<AActor>(One));
		}
		else
		{
			Inactive.Add(TWeakObjectPtr<AActor>(One));
		}
		One->SetActorHiddenInGame(!bActive);
		One->SetActorEnableCollision(bActive);
		One->SetActorTickEnabled(bActive);
	}
	// The actors' Strand Events stop and start with them.
	const TArray<FEntry> Loaded = Events;
	for (const FEntry& Entry : Loaded)
	{
		UStrandEventComponent* Component = Entry.Component.Get();
		if (!Component || !Entry.Instance || !Affected.Contains(Component->GetOwner()))
		{
			continue;
		}
		if (!bActive)
		{
			Entry.Instance->disable();
		}
		else if (Component->IsActive() && Entry.bDocumentEnabled)
		{
			Entry.Instance->enable();
		}
	}
}

bool FStrandRuntime::IsActorActive(const AActor* Actor) const
{
	return Actor && !Inactive.Contains(TWeakObjectPtr<AActor>(const_cast<AActor*>(Actor)));
}

FLinearColor FStrandRuntime::GetColor(AActor* Actor)
{
	if (!Actor)
	{
		return FLinearColor::White;
	}
	if (const FLinearColor* Known = Colors.Find(TWeakObjectPtr<AActor>(Actor)))
	{
		return *Known;
	}
	FLinearColor Result = FLinearColor::White;
	TInlineComponentArray<UMeshComponent*> Meshes(Actor);
	for (UMeshComponent* Mesh : Meshes)
	{
		if (UMaterialInterface* Material = Mesh->GetMaterial(0))
		{
			FLinearColor Value;
			if (Material->GetVectorParameterValue(FHashedMaterialParameterInfo(FMaterialParameterInfo(ColorParameter)), Value))
			{
				Result = Value;
			}
			float Opacity = 1.f;
			Result.A = Material->GetScalarParameterValue(FHashedMaterialParameterInfo(FMaterialParameterInfo(OpacityParameter)), Opacity) ? Opacity : 1.f;
			return Result;
		}
	}
	TInlineComponentArray<ULightComponent*> Lights(Actor);
	if (Lights.Num() > 0)
	{
		Result = Lights[0]->GetLightColor();
		Result.A = 1.f;
		return Result;
	}
	TInlineComponentArray<UTextRenderComponent*> Texts(Actor);
	if (Texts.Num() > 0)
	{
		Result = FLinearColor(Texts[0]->TextRenderColor);
	}
	return Result;
}

void FStrandRuntime::SetColor(AActor* Actor, const FLinearColor& Color, FName Parameter)
{
	if (!Actor)
	{
		return;
	}
	if (Parameter == ColorParameter)
	{
		Colors.Add(TWeakObjectPtr<AActor>(Actor), Color);
	}
	TInlineComponentArray<UMeshComponent*> Meshes(Actor);
	for (UMeshComponent* Mesh : Meshes)
	{
		for (int32 Index = 0; Index < Mesh->GetNumMaterials(); ++Index)
		{
			if (UMaterialInstanceDynamic* Material = Mesh->CreateDynamicMaterialInstance(Index))
			{
				Material->SetVectorParameterValue(Parameter, Color);
				if (Parameter == ColorParameter)
				{
					Material->SetScalarParameterValue(OpacityParameter, Color.A);
				}
			}
		}
	}
	if (Parameter == ColorParameter)
	{
		TInlineComponentArray<ULightComponent*> Lights(Actor);
		for (ULightComponent* Light : Lights)
		{
			Light->SetLightColor(Color);
		}
		TInlineComponentArray<UTextRenderComponent*> Texts(Actor);
		for (UTextRenderComponent* Text : Texts)
		{
			Text->SetTextRenderColor(Color.ToFColor(true));
		}
	}
}

// ---------------------------------------------------------------------------------------------
// UStrandSubsystem

void UStrandSubsystem::Initialize(FSubsystemCollectionBase& Collection)
{
	Super::Initialize(Collection);
	try
	{
		Runtime = MakeShared<FStrandRuntime>(*this);
	}
	catch (const std::exception& Error)
	{
		UE_LOG(LogStrand, Error, TEXT("Strand could not start: %s"), UTF8_TO_TCHAR(Error.what()));
	}
}

void UStrandSubsystem::Deinitialize()
{
	Runtime.Reset();
	Super::Deinitialize();
}

void UStrandSubsystem::Tick(float DeltaTime)
{
	if (Runtime)
	{
		Runtime->Tick(DeltaTime, FApp::GetDeltaTime());
	}
}

TStatId UStrandSubsystem::GetStatId() const
{
	RETURN_QUICK_DECLARE_CYCLE_STAT(UStrandSubsystem, STATGROUP_Tickables);
}

ETickableTickType UStrandSubsystem::GetTickableTickType() const
{
	return IsTemplate() ? ETickableTickType::Never : ETickableTickType::Conditional;
}

bool UStrandSubsystem::IsTickable() const
{
	return Runtime.IsValid();
}

UWorld* UStrandSubsystem::GetTickableGameObjectWorld() const
{
	return GetWorld();
}

UStrandSubsystem* UStrandSubsystem::Get(const UObject* WorldContextObject)
{
	const UWorld* World = WorldContextObject ? WorldContextObject->GetWorld() : nullptr;
	const UGameInstance* GameInstance = World ? World->GetGameInstance() : nullptr;
	return GameInstance ? GameInstance->GetSubsystem<UStrandSubsystem>() : nullptr;
}

int32 UStrandSubsystem::SendCommand(FName Command, AActor* Target)
{
	if (!Runtime)
	{
		return 0;
	}
	Runtime->LoadPending();
	const std::string Name = ToStd(Command.ToString());
	const strand::Object TargetObject = Runtime->ObjectOf(Target);
	int32 Fired = 0;
	const std::vector<std::shared_ptr<strand::EventInstance>> Loaded = Runtime->Host->events();
	for (const std::shared_ptr<strand::EventInstance>& Event : Loaded)
	{
		try
		{
			Fired += Event->sendCommand(Name, TargetObject);
		}
		catch (const std::exception& Error)
		{
			UE_LOG(LogStrand, Warning, TEXT("Send command %s: %s"), *Command.ToString(), UTF8_TO_TCHAR(Error.what()));
		}
	}
	return Fired;
}

void UStrandSubsystem::SimulateInput(const FString& Binding, bool bHeld)
{
	if (Runtime)
	{
		strand::modules::inputOf(*Runtime->Host).simulate(ToStd(Binding), bHeld);
	}
}

void UStrandSubsystem::SetGlobalNumber(FName Name, double Value)
{
	if (Runtime)
	{
		SetGlobal(*Runtime->Host, Name, strand::Value(Value));
	}
}

void UStrandSubsystem::SetGlobalText(FName Name, const FString& Value)
{
	if (Runtime)
	{
		SetGlobal(*Runtime->Host, Name, strand::Value(ToStd(Value)));
	}
}

void UStrandSubsystem::SetGlobalBool(FName Name, bool Value)
{
	if (Runtime)
	{
		SetGlobal(*Runtime->Host, Name, strand::Value(Value));
	}
}

bool UStrandSubsystem::GetGlobalNumber(FName Name, double& Value) const
{
	Value = 0;
	if (!Runtime)
	{
		return false;
	}
	const std::optional<strand::Value> Found = Runtime->Host->variables().tryGet(strand::Scope::Global, ToStd(Name.ToString()));
	if (!Found || !Found->isNumber())
	{
		return false;
	}
	Value = Found->number();
	return true;
}

bool UStrandSubsystem::GetGlobalText(FName Name, FString& Value) const
{
	Value.Reset();
	if (!Runtime)
	{
		return false;
	}
	const std::optional<strand::Value> Found = Runtime->Host->variables().tryGet(strand::Scope::Global, ToStd(Name.ToString()));
	if (!Found)
	{
		return false;
	}
	Value = ToUnreal(Found->toText());
	return true;
}

void UStrandSubsystem::SaveGame(int32 Slot, bool bGlobals)
{
	if (!Runtime)
	{
		return;
	}
	try
	{
		strand::modules::saveGame(*Runtime->Host, Slot, bGlobals);
	}
	catch (const std::exception& Error)
	{
		UE_LOG(LogStrand, Error, TEXT("Save game: %s"), UTF8_TO_TCHAR(Error.what()));
	}
}

bool UStrandSubsystem::LoadGame(int32 Slot)
{
	if (!Runtime)
	{
		return false;
	}
	try
	{
		Runtime->LoadPending();
		if (!strand::modules::loadGame(*Runtime->Host, Slot))
		{
			return false;
		}
		Runtime->Host->fireAll("save.game.on-load@1", nullptr, [](strand::EventInstance&) { return strand::Args(); });
		return true;
	}
	catch (const std::exception& Error)
	{
		UE_LOG(LogStrand, Error, TEXT("Load game: %s"), UTF8_TO_TCHAR(Error.what()));
		return false;
	}
}

FString UStrandSubsystem::GetCatalogJson()
{
	return ToUnreal(StrandCatalog().toJson("unreal", "strand-unreal", strand::kVersion).dump(2)) + TEXT("\n");
}

void UStrandSubsystem::Register(UStrandEventComponent* Component)
{
	if (Runtime && Component)
	{
		Runtime->Register(Component);
	}
}

void UStrandSubsystem::Unregister(UStrandEventComponent* Component)
{
	if (Runtime && Component)
	{
		Runtime->Unregister(Component);
	}
}

void UStrandSubsystem::SetComponentEnabled(UStrandEventComponent* Component, bool bEnabled)
{
	if (!Runtime)
	{
		return;
	}
	const FStrandRuntime::FEntry* Entry = Runtime->EntryOf(Component);
	if (!Entry || !Entry->Instance)
	{
		return;
	}
	const std::shared_ptr<strand::EventInstance> Instance = Entry->Instance;
	if (!bEnabled)
	{
		Instance->disable();
	}
	else if (Entry->bDocumentEnabled && Runtime->IsActorActive(Component->GetOwner()))
	{
		Instance->enable();
	}
}
