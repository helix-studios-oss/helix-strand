// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.
//
// The modules' view of Unreal (strand::modules::Engine): Tween moves actors and tints their
// materials, Input reads the first player's keys, Audio plays sounds, Save writes save slots.

#include "Components/AudioComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/World.h"
#include "GameFramework/Actor.h"
#include "GameFramework/PlayerController.h"
#include "InputCoreTypes.h"
#include "Kismet/GameplayStatics.h"
#include "Math/RotationMatrix.h"
#include "Misc/Paths.h"
#include "Sound/SoundBase.h"
#include "StrandEventComponent.h"
#include "StrandLog.h"
#include "StrandRuntimeInternal.h"
#include "StrandSaveGame.h"
#include "UObject/SoftObjectPath.h"

using StrandConvert::FromVector;
using StrandConvert::ToStd;
using StrandConvert::ToUnreal;
using StrandConvert::ToVector;

namespace
{
	FString SlotName(int Slot)
	{
		return FString::Printf(TEXT("Strand_%d"), Slot);
	}

	/** A sound that Audio plays, through its audio component. Looping sounds start again when they end. */
	class FStrandVoice : public strand::modules::Voice
	{
	public:
		FStrandVoice(UAudioComponent* InComponent, bool bInLoop)
			: Component(InComponent), bLoop(bInLoop)
		{
		}

		virtual void setVolume(double Volume) override
		{
			if (UAudioComponent* Audio = Component.Get())
			{
				Audio->SetVolumeMultiplier(static_cast<float>(Volume));
			}
		}

		virtual bool isPlaying() const override
		{
			UAudioComponent* Audio = Component.Get();
			if (!Audio || bStopped)
			{
				return false;
			}
			if (!Audio->IsPlaying() && bLoop)
			{
				Audio->Play();
			}
			return Audio->IsPlaying();
		}

		virtual void stop() override
		{
			bStopped = true;
			if (UAudioComponent* Audio = Component.Get())
			{
				Audio->Stop();
			}
		}

	private:
		TWeakObjectPtr<UAudioComponent> Component;
		bool bLoop = false;
		bool bStopped = false;
	};
}

/** Loads an asset by path: /Game/Audio/Door, /Game/Audio/Door.Door or a class path ending in _C. */
UObject* StrandLoadAsset(const FString& InPath)
{
	FString Path = InPath.TrimStartAndEnd();
	if (Path.IsEmpty())
	{
		return nullptr;
	}
	if (!Path.Contains(TEXT(".")))
	{
		Path += TEXT(".") + FPaths::GetBaseFilename(Path);
	}
	return FSoftObjectPath(Path).TryLoad();
}

bool FStrandEngine::isAlive(const strand::Object& Obj)
{
	return Runtime.Resolve(Obj) != nullptr;
}

std::string FStrandEngine::nameOf(const strand::Object& Obj)
{
	return Runtime.Host->nameOf(Obj);
}

strand::modules::Vec3 FStrandEngine::position(const strand::Object& Obj, bool bLocal)
{
	AActor* Actor = Runtime.ActorOf(Obj);
	if (!Actor)
	{
		return {};
	}
	if (bLocal && Actor->GetRootComponent())
	{
		return FromVector(Actor->GetRootComponent()->GetRelativeLocation());
	}
	return FromVector(Actor->GetActorLocation());
}

void FStrandEngine::setPosition(const strand::Object& Obj, const strand::modules::Vec3& P, bool bLocal)
{
	if (AActor* Actor = Runtime.ActorOf(Obj))
	{
		if (bLocal)
		{
			Actor->SetActorRelativeLocation(ToVector(P));
		}
		else
		{
			Actor->SetActorLocation(ToVector(P));
		}
	}
}

// Rotations are (x roll, y pitch, z yaw) in degrees; FRotator takes pitch, yaw, roll.
strand::modules::Vec3 FStrandEngine::rotation(const strand::Object& Obj, bool bLocal)
{
	AActor* Actor = Runtime.ActorOf(Obj);
	if (!Actor)
	{
		return {};
	}
	const FRotator R = bLocal && Actor->GetRootComponent() ? Actor->GetRootComponent()->GetRelativeRotation() : Actor->GetActorRotation();
	return strand::modules::Vec3{R.Roll, R.Pitch, R.Yaw};
}

void FStrandEngine::setRotation(const strand::Object& Obj, const strand::modules::Vec3& R, bool bLocal)
{
	if (AActor* Actor = Runtime.ActorOf(Obj))
	{
		const FRotator Rotator(R.y, R.z, R.x);
		if (bLocal)
		{
			Actor->SetActorRelativeRotation(Rotator);
		}
		else
		{
			Actor->SetActorRotation(Rotator);
		}
	}
}

strand::modules::Vec3 FStrandEngine::scale(const strand::Object& Obj)
{
	AActor* Actor = Runtime.ActorOf(Obj);
	return Actor ? FromVector(Actor->GetActorScale3D()) : strand::modules::Vec3{1, 1, 1};
}

void FStrandEngine::setScale(const strand::Object& Obj, const strand::modules::Vec3& S)
{
	if (AActor* Actor = Runtime.ActorOf(Obj))
	{
		Actor->SetActorScale3D(ToVector(S));
	}
}

strand::Color FStrandEngine::color(const strand::Object& Obj)
{
	return StrandConvert::FromColor(Runtime.GetColor(Runtime.ActorOf(Obj)));
}

void FStrandEngine::setColor(const strand::Object& Obj, const strand::Color& C)
{
	Runtime.SetColor(Runtime.ActorOf(Obj), StrandConvert::ToColor(C), FName(TEXT("Color")));
}

void FStrandEngine::moveBy(const strand::Object& Obj, const strand::modules::Vec3& Delta)
{
	if (AActor* Actor = Runtime.ActorOf(Obj))
	{
		Actor->AddActorWorldOffset(ToVector(Delta), true); // swept: actors with collision stop at walls
	}
}

// Unreal is Z up and X forward: the side view moves along Y (right) and Z (up), the ground along
// Y (right) and X (forward).
strand::modules::Vec3 FStrandEngine::planeOffset(double Right, double Up, const std::string& Plane)
{
	if (Plane == "xz")
	{
		return strand::modules::Vec3{Up, Right, 0};
	}
	return strand::modules::Vec3{0, Right, Up};
}

void FStrandEngine::keepOnScreen(const strand::Object& Obj, double Margin)
{
	AActor* Actor = Runtime.ActorOf(Obj);
	APlayerController* PC = Controller();
	if (!Actor || !PC)
	{
		return;
	}
	int32 Width = 0;
	int32 Height = 0;
	PC->GetViewportSize(Width, Height);
	if (Width <= 0 || Height <= 0)
	{
		return;
	}
	FVector CameraLocation;
	FRotator CameraRotation;
	PC->GetPlayerViewPoint(CameraLocation, CameraRotation);
	const FRotationMatrix Axes(CameraRotation);
	const FVector Forward = Axes.GetScaledAxis(EAxis::X);
	const FVector Right = Axes.GetScaledAxis(EAxis::Y);
	const FVector Up = Axes.GetScaledAxis(EAxis::Z);
	const FVector Location = Actor->GetActorLocation();
	const FPlane Plane(Location, Forward);
	// The visible rectangle at the actor's depth, in the camera's right and up axes around the actor.
	auto Corner = [PC, &Plane](float X, float Y, FVector& Out)
	{
		FVector Origin;
		FVector Direction;
		if (!PC->DeprojectScreenPositionToWorld(X, Y, Origin, Direction))
		{
			return false;
		}
		Out = FMath::RayPlaneIntersection(Origin, Direction, Plane);
		return true;
	};
	FVector TopLeft;
	FVector BottomRight;
	if (!Corner(0.f, 0.f, TopLeft) || !Corner(static_cast<float>(Width), static_cast<float>(Height), BottomRight))
	{
		return;
	}
	const double MinRight = FVector::DotProduct(TopLeft - Location, Right) + Margin;
	const double MaxRight = FVector::DotProduct(BottomRight - Location, Right) - Margin;
	const double MaxUp = FVector::DotProduct(TopLeft - Location, Up) - Margin;
	const double MinUp = FVector::DotProduct(BottomRight - Location, Up) + Margin;
	double ShiftRight = 0;
	double ShiftUp = 0;
	if (MinRight > 0)
	{
		ShiftRight = MinRight;
	}
	else if (MaxRight < 0)
	{
		ShiftRight = MaxRight;
	}
	if (MinUp > 0)
	{
		ShiftUp = MinUp;
	}
	else if (MaxUp < 0)
	{
		ShiftUp = MaxUp;
	}
	if (ShiftRight != 0 || ShiftUp != 0)
	{
		Actor->SetActorLocation(Location + Right * ShiftRight + Up * ShiftUp);
	}
}

bool FStrandEngine::isActive(const strand::Object& Obj)
{
	AActor* Actor = Runtime.ActorOf(Obj);
	return Actor && Runtime.IsActorActive(Actor);
}

void FStrandEngine::setActive(const strand::Object& Obj, bool bActive)
{
	Runtime.SetActorActive(Runtime.ActorOf(Obj), bActive);
}

APlayerController* FStrandEngine::Controller() const
{
	UWorld* World = Runtime.GetWorld();
	return World ? World->GetFirstPlayerController() : nullptr;
}

bool FStrandEngine::IsDown(const FString& Device, const std::string& Name) const
{
	APlayerController* PC = Controller();
	const FKey Key = StrandKeyOf(Device, Name);
	return PC && Key.IsValid() && PC->IsInputKeyDown(Key);
}

bool FStrandEngine::isKeyDown(const std::string& Key)
{
	return IsDown(TEXT("Keyboard"), Key);
}

bool FStrandEngine::isMouseDown(const std::string& Button)
{
	return IsDown(TEXT("Mouse"), Button);
}

bool FStrandEngine::isGamepadDown(const std::string& Control)
{
	return IsDown(TEXT("Gamepad"), Control);
}

double FStrandEngine::gamepadAxis(const std::string& Axis)
{
	APlayerController* PC = Controller();
	const FKey Key = StrandKeyOf(TEXT("Gamepad"), Axis);
	return PC && Key.IsValid() ? static_cast<double>(PC->GetInputAnalogKeyState(Key)) : 0.0;
}

std::array<double, 2> FStrandEngine::pointer()
{
	float X = 0.f;
	float Y = 0.f;
	if (APlayerController* PC = Controller())
	{
		PC->GetMousePosition(X, Y);
	}
	return {static_cast<double>(X), static_cast<double>(Y)};
}

std::string FStrandEngine::assetPath(const strand::EventInstance& Event, const std::string& Path)
{
	if (Path.empty() || Path[0] != '#')
	{
		return Path;
	}
	const UStrandEventComponent* Component = Runtime.ComponentOf(Event);
	const int32 Index = FCString::Atoi(UTF8_TO_TCHAR(Path.c_str() + 1));
	if (!Component || !Component->Assets.IsValidIndex(Index) || !Component->Assets[Index])
	{
		strand::fail("invalid-value", "asset " + Path + " is not in the Strand Event's Assets list");
	}
	return ToStd(Component->Assets[Index]->GetPathName());
}

std::unique_ptr<strand::modules::Voice> FStrandEngine::play(const std::string& Asset, double Volume, double Pitch, bool bLoop, const strand::Object* At)
{
	UWorld* World = Runtime.GetWorld();
	if (!World)
	{
		return nullptr;
	}
	USoundBase* Sound = Cast<USoundBase>(StrandLoadAsset(ToUnreal(Asset)));
	if (!Sound)
	{
		UE_LOG(LogStrand, Warning, TEXT("Play sound: %s is not a sound"), *ToUnreal(Asset));
		return nullptr;
	}
	AActor* AtActor = At ? Runtime.ActorOf(*At) : nullptr;
	UAudioComponent* Audio = nullptr;
	if (AtActor)
	{
		Audio = UGameplayStatics::SpawnSoundAtLocation(World, Sound, AtActor->GetActorLocation(), FRotator::ZeroRotator, static_cast<float>(Volume),
			static_cast<float>(Pitch));
	}
	else
	{
		Audio = UGameplayStatics::CreateSound2D(World, Sound, static_cast<float>(Volume), static_cast<float>(Pitch));
		if (Audio)
		{
			Audio->Play();
		}
	}
	if (!Audio)
	{
		return nullptr; // no audio device (a server, -nosound)
	}
	return std::make_unique<FStrandVoice>(Audio, bLoop);
}

bool FStrandEngine::saveExists(int Slot)
{
	return UGameplayStatics::DoesSaveGameExist(SlotName(Slot), 0);
}

std::optional<std::string> FStrandEngine::readSave(int Slot)
{
	const UStrandSaveGame* Save = Cast<UStrandSaveGame>(UGameplayStatics::LoadGameFromSlot(SlotName(Slot), 0));
	if (!Save)
	{
		return std::nullopt;
	}
	return ToStd(Save->Data);
}

void FStrandEngine::writeSave(int Slot, const std::string& Text)
{
	UStrandSaveGame* Save = Cast<UStrandSaveGame>(UGameplayStatics::CreateSaveGameObject(UStrandSaveGame::StaticClass()));
	if (!Save)
	{
		strand::fail("invalid-value", "could not create a save game object");
	}
	Save->Data = ToUnreal(Text);
	if (!UGameplayStatics::SaveGameToSlot(Save, SlotName(Slot), 0))
	{
		strand::fail("invalid-value", "the save slot could not be written");
	}
}

void FStrandEngine::deleteSave(int Slot)
{
	UGameplayStatics::DeleteGameInSlot(SlotName(Slot), 0);
}

std::vector<strand::modules::SavedObject> FStrandEngine::savedObjects()
{
	std::vector<strand::modules::SavedObject> Saved;
	for (const FStrandRuntime::FEntry& Entry : Runtime.Events)
	{
		const UStrandEventComponent* Component = Entry.Component.Get();
		if (!Component || Component->SaveId.IsEmpty() || !Component->GetOwner())
		{
			continue;
		}
		strand::modules::SavedObject One;
		One.key = ToStd(Component->SaveId);
		One.object = Runtime.ObjectOf(Component->GetOwner());
		One.locals = Component->bSaveVariables;
		One.transform = Component->bSaveTransform;
		One.active = Component->bSaveActive;
		Saved.push_back(One);
	}
	return Saved;
}

std::string FStrandEngine::sceneName()
{
	UWorld* World = Runtime.GetWorld();
	return World ? ToStd(UGameplayStatics::GetCurrentLevelName(World, true)) : std::string();
}

void FStrandEngine::log(const std::string& Level, const std::string& Text)
{
	if (Level == "error")
	{
		UE_LOG(LogStrand, Error, TEXT("%s"), *ToUnreal(Text));
	}
	else if (Level == "warning")
	{
		UE_LOG(LogStrand, Warning, TEXT("%s"), *ToUnreal(Text));
	}
	else
	{
		UE_LOG(LogStrand, Display, TEXT("%s"), *ToUnreal(Text));
	}
}

double FStrandEngine::random()
{
	return FMath::Min(static_cast<double>(FMath::FRand()), 0.9999999);
}
