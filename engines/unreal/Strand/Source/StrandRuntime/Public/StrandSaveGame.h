// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.

#pragma once

#include "CoreMinimal.h"
#include "GameFramework/SaveGame.h"
#include "StrandSaveGame.generated.h"

/** A Strand save slot (slot name Strand_<n>): the strand.save/0 JSON text that Save game writes. */
UCLASS()
class STRANDRUNTIME_API UStrandSaveGame : public USaveGame
{
	GENERATED_BODY()

public:
	UPROPERTY()
	FString Data;
};
