// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.

#include "StrandEventComponent.h"

#include "GameFramework/Actor.h"
#include "Misc/MessageDialog.h"
#include "StrandLog.h"
#include "StrandRuntimeInternal.h"
#include "StrandSubsystem.h"

using StrandConvert::ToStd;
using StrandConvert::ToUnreal;

namespace
{
	const char* const OnBeginOverlap = "unreal.physics.on-begin-overlap@1";
	const char* const OnEndOverlap = "unreal.physics.on-end-overlap@1";
	const char* const OnHit = "unreal.physics.on-hit@1";
	const char* const OnBlueprintCall = "unreal.blueprint.on-call@1";

	FStrandRuntime* RuntimeOf(const UObject* Object)
	{
		UStrandSubsystem* Subsystem = UStrandSubsystem::Get(Object);
		return Subsystem ? Subsystem->GetRuntime() : nullptr;
	}

	std::string TextLiteral(const strand::CompiledNode& Trigger, const char* Name)
	{
		const std::optional<strand::Value> Value = Trigger.literal(Name);
		return Value && Value->isText() ? Value->text() : std::string();
	}
}

UStrandEventComponent::UStrandEventComponent()
{
	PrimaryComponentTick.bCanEverTick = false;
	bAutoActivate = true;
}

void UStrandEventComponent::BeginPlay()
{
	Super::BeginPlay();
	if (AActor* Owner = GetOwner())
	{
		Owner->OnActorBeginOverlap.AddDynamic(this, &UStrandEventComponent::HandleBeginOverlap);
		Owner->OnActorEndOverlap.AddDynamic(this, &UStrandEventComponent::HandleEndOverlap);
		Owner->OnActorHit.AddDynamic(this, &UStrandEventComponent::HandleHit);
	}
	if (UStrandSubsystem* Subsystem = UStrandSubsystem::Get(this))
	{
		Subsystem->Register(this);
	}
}

void UStrandEventComponent::EndPlay(const EEndPlayReason::Type EndPlayReason)
{
	if (AActor* Owner = GetOwner())
	{
		Owner->OnActorBeginOverlap.RemoveDynamic(this, &UStrandEventComponent::HandleBeginOverlap);
		Owner->OnActorEndOverlap.RemoveDynamic(this, &UStrandEventComponent::HandleEndOverlap);
		Owner->OnActorHit.RemoveDynamic(this, &UStrandEventComponent::HandleHit);
	}
	if (UStrandSubsystem* Subsystem = UStrandSubsystem::Get(this))
	{
		Subsystem->Unregister(this);
	}
	Super::EndPlay(EndPlayReason);
}

void UStrandEventComponent::Activate(bool bReset)
{
	Super::Activate(bReset);
	if (UStrandSubsystem* Subsystem = UStrandSubsystem::Get(this))
	{
		Subsystem->SetComponentEnabled(this, true);
	}
}

void UStrandEventComponent::Deactivate()
{
	Super::Deactivate();
	if (UStrandSubsystem* Subsystem = UStrandSubsystem::Get(this))
	{
		Subsystem->SetComponentEnabled(this, false);
	}
}

int32 UStrandEventComponent::SendCommand(FName Command, AActor* Target)
{
	FStrandRuntime* Runtime = RuntimeOf(this);
	if (!Runtime)
	{
		return 0;
	}
	Runtime->LoadPending();
	const std::shared_ptr<strand::EventInstance> Instance = Runtime->InstanceOf(this);
	if (!Instance)
	{
		return 0;
	}
	try
	{
		return Instance->sendCommand(ToStd(Command.ToString()), Runtime->ObjectOf(Target));
	}
	catch (const std::exception& Error)
	{
		UE_LOG(LogStrand, Warning, TEXT("Send command %s: %s"), *Command.ToString(), UTF8_TO_TCHAR(Error.what()));
		return 0;
	}
}

int32 UStrandEventComponent::FireTrigger(FName Name, AActor* Target)
{
	FStrandRuntime* Runtime = RuntimeOf(this);
	if (!Runtime)
	{
		return 0;
	}
	Runtime->LoadPending();
	const std::shared_ptr<strand::EventInstance> Instance = Runtime->InstanceOf(this);
	if (!Instance || !Instance->enabled() || !Instance->listens(OnBlueprintCall))
	{
		return 0;
	}
	const std::string Wanted = ToStd(Name.ToString());
	try
	{
		const strand::Args Args(Runtime->ObjectOf(GetOwner()), Runtime->ObjectOf(Target));
		return Instance->fire(OnBlueprintCall, Args, [&Wanted](const strand::CompiledNode& Trigger) { return TextLiteral(Trigger, "name") == Wanted; });
	}
	catch (const std::exception& Error)
	{
		UE_LOG(LogStrand, Warning, TEXT("Fire Strand Trigger %s: %s"), *Name.ToString(), UTF8_TO_TCHAR(Error.what()));
		return 0;
	}
}

void UStrandEventComponent::StopRuns()
{
	FStrandRuntime* Runtime = RuntimeOf(this);
	if (const std::shared_ptr<strand::EventInstance> Instance = Runtime ? Runtime->InstanceOf(this) : nullptr)
	{
		Instance->stop();
	}
}

bool UStrandEventComponent::IsRunning() const
{
	FStrandRuntime* Runtime = RuntimeOf(this);
	const std::shared_ptr<strand::EventInstance> Instance = Runtime ? Runtime->InstanceOf(this) : nullptr;
	return Instance && !Instance->runs().empty();
}

int32 UStrandEventComponent::FireWithTag(const char* TriggerType, AActor* Other)
{
	FStrandRuntime* Runtime = RuntimeOf(this);
	if (!Runtime)
	{
		return 0;
	}
	Runtime->LoadPending();
	const std::shared_ptr<strand::EventInstance> Instance = Runtime->InstanceOf(this);
	if (!Instance || !Instance->enabled() || !Instance->listens(TriggerType))
	{
		return 0;
	}
	try
	{
		const strand::Args Args(Runtime->ObjectOf(GetOwner()), Runtime->ObjectOf(Other));
		return Instance->fire(TriggerType, Args, [Other](const strand::CompiledNode& Trigger)
		{
			const std::string Tag = TextLiteral(Trigger, "tag");
			return Tag.empty() || (Other && Other->ActorHasTag(FName(*ToUnreal(Tag))));
		});
	}
	catch (const std::exception& Error)
	{
		UE_LOG(LogStrand, Warning, TEXT("Strand Trigger %s: %s"), UTF8_TO_TCHAR(TriggerType), UTF8_TO_TCHAR(Error.what()));
		return 0;
	}
}

void UStrandEventComponent::HandleBeginOverlap(AActor* OverlappedActor, AActor* OtherActor)
{
	FireWithTag(OnBeginOverlap, OtherActor);
}

void UStrandEventComponent::HandleEndOverlap(AActor* OverlappedActor, AActor* OtherActor)
{
	FireWithTag(OnEndOverlap, OtherActor);
}

void UStrandEventComponent::HandleHit(AActor* SelfActor, AActor* OtherActor, FVector NormalImpulse, const FHitResult& Hit)
{
	FireWithTag(OnHit, OtherActor);
}

#if WITH_EDITOR
void UStrandEventComponent::ValidateDocument()
{
	FString Report;
	try
	{
		const std::string Text = ToStd(Document);
		const strand::Document Doc = strand::readDocument(std::string_view(Text));
		const std::vector<strand::Problem> Problems = strand::validate(Doc, StrandCatalog());
		if (Problems.empty())
		{
			Report = TEXT("The Event is valid.");
		}
		else
		{
			Report = FString::Printf(TEXT("%d problem(s):\n"), static_cast<int32>(Problems.size()));
			for (const strand::Problem& Problem : Problems)
			{
				Report += FString::Printf(TEXT("\n%s: %s"), *ToUnreal(Problem.path.empty() ? std::string("(document)") : Problem.path), *ToUnreal(Problem.message));
			}
		}
	}
	catch (const std::exception& Error)
	{
		Report = FString::Printf(TEXT("The document is not a valid Event: %s"), UTF8_TO_TCHAR(Error.what()));
	}
	FMessageDialog::Open(EAppMsgType::Ok, FText::FromString(Report));
}
#endif
