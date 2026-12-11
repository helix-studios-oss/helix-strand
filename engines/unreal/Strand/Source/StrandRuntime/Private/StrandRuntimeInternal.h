// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.
//
// The runtime behind UStrandSubsystem: the Strand Host, the engine adapter of the modules
// (strand::modules::Engine) and the Strand Event components that are loaded.

#pragma once

#include "CoreMinimal.h"
#include "UObject/WeakObjectPtrTemplates.h"

#include <array>
#include <memory>
#include <optional>
#include <string>
#include <vector>

#include "strand/modules.hpp"
#include "strand/strand.hpp"

class AActor;
class APlayerController;
class SVerticalBox;
class SWidget;
class UGameViewportClient;
class UStrandEventComponent;
class UStrandSubsystem;
struct FKey;
struct FStrandRuntime;

namespace StrandConvert
{
	inline std::string ToStd(const FString& Text)
	{
		FTCHARToUTF8 Utf8(*Text);
		return std::string(Utf8.Get(), static_cast<size_t>(Utf8.Length()));
	}

	inline FString ToUnreal(const std::string& Text)
	{
		return FString(UTF8_TO_TCHAR(Text.c_str()));
	}

	inline FVector ToVector(const strand::modules::Vec3& V) { return FVector(V.x, V.y, V.z); }
	inline strand::modules::Vec3 FromVector(const FVector& V) { return strand::modules::Vec3{V.X, V.Y, V.Z}; }
	inline FLinearColor ToColor(const strand::Color& C)
	{
		return FLinearColor(static_cast<float>(C.r), static_cast<float>(C.g), static_cast<float>(C.b), static_cast<float>(C.a));
	}
	inline strand::Color FromColor(const FLinearColor& C) { return strand::Color{C.R, C.G, C.B, C.A}; }
}

/** The node catalog of Strand for Unreal: core nodes, unreal.* nodes and the modules. Built once. */
const strand::Catalog& StrandCatalog();

/** Behaviour of the unreal.* nodes (StrandNodes.cpp). */
strand::Behaviours StrandUnrealBehaviours();

/** Loads an asset by path: /Game/Audio/Door, /Game/Audio/Door.Door, or a Blueprint class path ending in _C. */
UObject* StrandLoadAsset(const FString& Path);

/** Turns a binding name (space, leftArrow, buttonSouth, leftX…) into an Unreal key. */
FKey StrandKeyOf(const FString& Device, const std::string& Name);

/** Messages of Show message: a column of text at the bottom of the game viewport. */
class FStrandMessages
{
public:
	void Show(UWorld* World, const FString& Text, double Seconds, double Now);
	void Tick(double Now);
	void Clear();

private:
	struct FMessage
	{
		TSharedPtr<SWidget> Widget;
		double Until = 0;
	};
	TWeakObjectPtr<UGameViewportClient> Viewport;
	TSharedPtr<SWidget> Root;
	TSharedPtr<SVerticalBox> Box;
	TArray<FMessage> Shown;
};

/** The modules' view of Unreal: actors, materials, lights, keys, sounds and save slots. */
class FStrandEngine : public strand::modules::Engine
{
public:
	explicit FStrandEngine(FStrandRuntime& InRuntime) : Runtime(InRuntime) {}

	FStrandRuntime& Runtime;

	virtual bool isAlive(const strand::Object& Obj) override;
	virtual std::string nameOf(const strand::Object& Obj) override;
	virtual strand::modules::Vec3 position(const strand::Object& Obj, bool bLocal) override;
	virtual void setPosition(const strand::Object& Obj, const strand::modules::Vec3& P, bool bLocal) override;
	virtual strand::modules::Vec3 rotation(const strand::Object& Obj, bool bLocal) override;
	virtual void setRotation(const strand::Object& Obj, const strand::modules::Vec3& R, bool bLocal) override;
	virtual strand::modules::Vec3 scale(const strand::Object& Obj) override;
	virtual void setScale(const strand::Object& Obj, const strand::modules::Vec3& S) override;
	virtual strand::Color color(const strand::Object& Obj) override;
	virtual void setColor(const strand::Object& Obj, const strand::Color& C) override;
	virtual void moveBy(const strand::Object& Obj, const strand::modules::Vec3& Delta) override;
	virtual strand::modules::Vec3 planeOffset(double Right, double Up, const std::string& Plane) override;
	virtual void keepOnScreen(const strand::Object& Obj, double Margin) override;
	virtual bool isActive(const strand::Object& Obj) override;
	virtual void setActive(const strand::Object& Obj, bool bActive) override;
	virtual bool isKeyDown(const std::string& Key) override;
	virtual bool isMouseDown(const std::string& Button) override;
	virtual bool isGamepadDown(const std::string& Control) override;
	virtual double gamepadAxis(const std::string& Axis) override;
	virtual std::array<double, 2> pointer() override;
	virtual std::string assetPath(const strand::EventInstance& Event, const std::string& Path) override;
	virtual std::unique_ptr<strand::modules::Voice> play(const std::string& Asset, double Volume, double Pitch, bool bLoop, const strand::Object* At) override;
	virtual bool saveExists(int Slot) override;
	virtual std::optional<std::string> readSave(int Slot) override;
	virtual void writeSave(int Slot, const std::string& Text) override;
	virtual void deleteSave(int Slot) override;
	virtual std::vector<strand::modules::SavedObject> savedObjects() override;
	virtual std::string sceneName() override;
	virtual void log(const std::string& Level, const std::string& Text) override;
	virtual double random() override;

private:
	APlayerController* Controller() const;
	bool IsDown(const FString& Device, const std::string& Name) const;
};

struct FStrandRuntime
{
	explicit FStrandRuntime(UStrandSubsystem& InOwner);
	~FStrandRuntime();
	FStrandRuntime(const FStrandRuntime&) = delete;
	FStrandRuntime& operator=(const FStrandRuntime&) = delete;

	/** The runtime of a Host made by FStrandRuntime. */
	static FStrandRuntime& Of(strand::Host& Host);

	UStrandSubsystem& Owner;
	// The engine outlives the Host (members are destroyed in reverse order).
	TUniquePtr<FStrandEngine> Engine;
	TUniquePtr<strand::Host> Host;
	FStrandMessages Messages;

	struct FEntry
	{
		TWeakObjectPtr<UStrandEventComponent> Component;
		std::shared_ptr<strand::EventInstance> Instance;
		/** The document's "enabled" (the Event is loaded disabled and enabled once it is listed). */
		bool bDocumentEnabled = true;
	};
	const FEntry* EntryOf(const UStrandEventComponent* Component) const;
	/** Loaded Events, in load order. */
	TArray<FEntry> Events;
	/** Components that began play this frame: they load together on the next tick, once every actor exists. */
	TArray<TWeakObjectPtr<UStrandEventComponent>> Pending;

	UWorld* GetWorld() const;

	// ---- objects: actors and other UObjects as strand::Object (a pointer the runtime keeps a weak reference to)
	strand::Object ObjectOf(const UObject* Object);
	UObject* Resolve(const strand::Object& Object) const;
	AActor* ActorOf(const strand::Object& Object) const;
	/** An actor by name or tag (and, in the editor, by label), for object parameters such as {"object": "Door"}. */
	AActor* FindActor(const FString& NameOrTag) const;

	UStrandEventComponent* ComponentOf(const strand::EventInstance& Event) const;
	std::shared_ptr<strand::EventInstance> InstanceOf(const UStrandEventComponent* Component) const;

	void Register(UStrandEventComponent* Component);
	void LoadPending();
	void Unregister(UStrandEventComponent* Component);
	void Tick(double DeltaTime, double RealDelta);

	// ---- actor state shared by the adapter and the unreal.* nodes
	void SetActorActive(AActor* Actor, bool bActive);
	bool IsActorActive(const AActor* Actor) const;
	FLinearColor GetColor(AActor* Actor);
	void SetColor(AActor* Actor, const FLinearColor& Color, FName Parameter);

private:
	TMap<const void*, TWeakObjectPtr<UObject>> Objects;
	TSet<TWeakObjectPtr<AActor>> Inactive;
	TMap<TWeakObjectPtr<AActor>, FLinearColor> Colors;
	int64 TicksSincePrune = 0;

	void Load(UStrandEventComponent* Component);
	void Prune();
};
