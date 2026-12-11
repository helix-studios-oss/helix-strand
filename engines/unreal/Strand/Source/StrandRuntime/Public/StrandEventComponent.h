// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.

#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "StrandEventComponent.generated.h"

/**
 * A Strand Event on an actor: Triggers start it, then it runs its Instructions, which check
 * Conditions and read Signals. The Event is a strand.event/0 JSON document; write it in the Strand
 * editor and paste it in Document. The actor is the Event's owner ("self"): it keys the Event's
 * local variables and is the default target of every node.
 */
UCLASS(ClassGroup = (Strand), meta = (BlueprintSpawnableComponent, DisplayName = "Strand Event"),
	HideCategories = (Activation, Cooking, AssetUserData, Navigation, Tags, ComponentReplication))
class STRANDRUNTIME_API UStrandEventComponent : public UActorComponent
{
	GENERATED_BODY()

public:
	UStrandEventComponent();

	/** The Event, as a strand.event/0 JSON document. */
	UPROPERTY(EditAnywhere, BlueprintReadOnly, Category = "Strand", meta = (MultiLine = true))
	FString Document;

	/** Actors that object parameters name as #0, #1… (in a level, pick them with the eyedropper). */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Strand")
	TArray<TObjectPtr<AActor>> Actors;

	/** Assets that asset parameters name as #0, #1…: sounds for Play sound, Blueprint classes for Spawn. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Strand")
	TArray<TObjectPtr<UObject>> Assets;

	/** A name that keeps this actor in saves (Save game). Empty: not saved. Unique in the level. */
	UPROPERTY(EditAnywhere, BlueprintReadOnly, Category = "Strand|Save")
	FString SaveId;

	/** Save the actor's local variables. */
	UPROPERTY(EditAnywhere, BlueprintReadOnly, Category = "Strand|Save")
	bool bSaveVariables = true;

	/** Save the actor's location, rotation and scale. */
	UPROPERTY(EditAnywhere, BlueprintReadOnly, Category = "Strand|Save")
	bool bSaveTransform = false;

	/** Save whether the actor is active (Set active). */
	UPROPERTY(EditAnywhere, BlueprintReadOnly, Category = "Strand|Save")
	bool bSaveActive = false;

	/** Runs this Event's On command Triggers with this name. Returns how many fired. */
	UFUNCTION(BlueprintCallable, Category = "Strand")
	int32 SendCommand(FName Command, AActor* Target = nullptr);

	/** Fires this Event's On Blueprint call Triggers with this name; Target becomes the run's Target. */
	UFUNCTION(BlueprintCallable, Category = "Strand", meta = (DisplayName = "Fire Strand Trigger"))
	int32 FireTrigger(FName Name, AActor* Target = nullptr);

	/** Ends every run of this Event and drops queued ones. The Event stays enabled. */
	UFUNCTION(BlueprintCallable, Category = "Strand")
	void StopRuns();

	/** True while the Event has a run going (waiting included). */
	UFUNCTION(BlueprintPure, Category = "Strand")
	bool IsRunning() const;

#if WITH_EDITOR
	/** Checks Document against the node catalog and shows what is wrong. */
	UFUNCTION(CallInEditor, Category = "Strand")
	void ValidateDocument();
#endif

	virtual void Activate(bool bReset = false) override;
	virtual void Deactivate() override;

protected:
	virtual void BeginPlay() override;
	virtual void EndPlay(const EEndPlayReason::Type EndPlayReason) override;

private:
	UFUNCTION()
	void HandleBeginOverlap(AActor* OverlappedActor, AActor* OtherActor);

	UFUNCTION()
	void HandleEndOverlap(AActor* OverlappedActor, AActor* OtherActor);

	UFUNCTION()
	void HandleHit(AActor* SelfActor, AActor* OtherActor, FVector NormalImpulse, const FHitResult& Hit);

	int32 FireWithTag(const char* TriggerType, AActor* Other);
};
