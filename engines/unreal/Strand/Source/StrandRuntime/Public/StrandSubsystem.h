// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.

#pragma once

#include "CoreMinimal.h"
#include "Subsystems/GameInstanceSubsystem.h"
#include "Tickable.h"
#include "StrandSubsystem.generated.h"

class UStrandEventComponent;
struct FStrandRuntime;

/**
 * Runs the Strand Events of a game: one Strand runtime per game instance, ticked once per frame.
 * Strand Event components register here when they begin play. Global variables live here too, so
 * they keep their values when another level opens.
 */
UCLASS()
class STRANDRUNTIME_API UStrandSubsystem : public UGameInstanceSubsystem, public FTickableGameObject
{
	GENERATED_BODY()

public:
	virtual void Initialize(FSubsystemCollectionBase& Collection) override;
	virtual void Deinitialize() override;

	// FTickableGameObject
	virtual void Tick(float DeltaTime) override;
	virtual TStatId GetStatId() const override;
	virtual ETickableTickType GetTickableTickType() const override;
	virtual bool IsTickable() const override;
	virtual UWorld* GetTickableGameObjectWorld() const override;

	/** The subsystem of the game an object belongs to, or nullptr (for example in the editor's world). */
	static UStrandSubsystem* Get(const UObject* WorldContextObject);

	/** Runs the On command Triggers with this name on every Strand Event. Returns how many fired. */
	UFUNCTION(BlueprintCallable, Category = "Strand")
	int32 SendCommand(FName Command, AActor* Target = nullptr);

	/** Holds an input binding by code (<Keyboard>/space, action:jump…) for On press, Is held and Move with input. */
	UFUNCTION(BlueprintCallable, Category = "Strand|Input")
	void SimulateInput(const FString& Binding, bool bHeld);

	/** Sets a global variable to a number. */
	UFUNCTION(BlueprintCallable, Category = "Strand|Variables")
	void SetGlobalNumber(FName Name, double Value);

	/** Sets a global variable to text. */
	UFUNCTION(BlueprintCallable, Category = "Strand|Variables")
	void SetGlobalText(FName Name, const FString& Value);

	/** Sets a global variable to true or false. */
	UFUNCTION(BlueprintCallable, Category = "Strand|Variables")
	void SetGlobalBool(FName Name, bool Value);

	/** Reads a global variable that holds a number. False when there is none. */
	UFUNCTION(BlueprintCallable, Category = "Strand|Variables")
	bool GetGlobalNumber(FName Name, double& Value) const;

	/** Reads a global variable as text (numbers and booleans too). False when there is none. */
	UFUNCTION(BlueprintCallable, Category = "Strand|Variables")
	bool GetGlobalText(FName Name, FString& Value) const;

	/** Writes global variables and the actors whose Strand Event has a Save ID to a slot. */
	UFUNCTION(BlueprintCallable, Category = "Strand|Save")
	void SaveGame(int32 Slot = 1, bool bGlobals = true);

	/** Restores a slot. False when the slot is empty. */
	UFUNCTION(BlueprintCallable, Category = "Strand|Save")
	bool LoadGame(int32 Slot = 1);

	/** The node catalog in the strand.catalog/0 format, for editors and the Strand MCP server. */
	UFUNCTION(BlueprintCallable, Category = "Strand")
	static FString GetCatalogJson();

	/** Called by Strand Event components. */
	void Register(UStrandEventComponent* Component);
	void Unregister(UStrandEventComponent* Component);
	void SetComponentEnabled(UStrandEventComponent* Component, bool bEnabled);

	/** The runtime (C++ only): the Strand Host, the engine adapter and the registered Events. */
	FStrandRuntime* GetRuntime() const { return Runtime.Get(); }

private:
	TSharedPtr<FStrandRuntime> Runtime;
};
