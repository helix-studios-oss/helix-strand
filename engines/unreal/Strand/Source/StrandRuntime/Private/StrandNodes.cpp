// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.
//
// Behaviour of the unreal.* nodes, and the catalog of Strand for Unreal. Titles, parameters and
// descriptions come from UnrealCatalog.inc (generated from engines/unreal/catalog/unreal.catalog.json
// by tools/cpp/sync.py); Catalog::addFromJson checks that every node there has behaviour here.

#include "Components/ActorComponent.h"
#include "Components/TextRenderComponent.h"
#include "Engine/World.h"
#include "GameFramework/Actor.h"
#include "Kismet/GameplayStatics.h"
#include "StrandEventComponent.h"
#include "StrandLog.h"
#include "StrandRuntimeInternal.h"
#include "UObject/UnrealType.h"

#include "UnrealCatalog.inc"

using StrandConvert::ToStd;
using StrandConvert::ToUnreal;

namespace
{
	using strand::Behaviour;
	using strand::InstructionContext;
	using strand::NodeContext;
	using strand::Step;
	using strand::Value;

	Behaviour InstructionNode(strand::InstructionFactory Factory)
	{
		Behaviour B;
		B.instruction = std::move(Factory);
		return B;
	}

	Behaviour ConditionNode(strand::ConditionFn Fn)
	{
		Behaviour B;
		B.condition = std::move(Fn);
		return B;
	}

	Behaviour SignalNode(strand::SignalFn Fn)
	{
		Behaviour B;
		B.signal = std::move(Fn);
		return B;
	}

	FStrandRuntime& RuntimeOf(NodeContext& Ctx)
	{
		return FStrandRuntime::Of(Ctx.host);
	}

	/** The actor an object parameter names; ends the run with invalid-value when there is none. */
	AActor* RequireActor(NodeContext& Ctx, const char* Name)
	{
		const strand::Object Object = Ctx.requireObject(Name);
		AActor* Actor = RuntimeOf(Ctx).ActorOf(Object);
		if (!Actor)
		{
			strand::fail("invalid-value", Ctx.node.desc->title + ": " + Ctx.host.nameOf(Object) + " is not an actor in the level");
		}
		return Actor;
	}

	AActor* OptionalActor(NodeContext& Ctx, const char* Name)
	{
		return RuntimeOf(Ctx).ActorOf(Ctx.resolveObject(Name));
	}

	FVector VectorOf(NodeContext& Ctx, const char* Name)
	{
		const std::vector<double> V = Ctx.vector(Name);
		return FVector(V.size() > 0 ? V[0] : 0.0, V.size() > 1 ? V[1] : 0.0, V.size() > 2 ? V[2] : 0.0);
	}

	// ---- reflection: Set property, Property, Call function

	/** The object and property that "Property" or "Component.Property" names on an actor. */
	FProperty* FindPropertyOn(AActor* Actor, const FString& Path, UObject*& Owner)
	{
		FString ComponentName;
		FString PropertyName = Path;
		int32 Dot = INDEX_NONE;
		if (Path.FindChar(TEXT('.'), Dot))
		{
			ComponentName = Path.Left(Dot);
			PropertyName = Path.Mid(Dot + 1);
		}
		Owner = Actor;
		if (!ComponentName.IsEmpty())
		{
			Owner = nullptr;
			TInlineComponentArray<UActorComponent*> Components(Actor);
			for (UActorComponent* Component : Components)
			{
				if (Component->GetName() == ComponentName)
				{
					Owner = Component;
					break;
				}
			}
			if (!Owner)
			{
				return nullptr;
			}
		}
		return FindFProperty<FProperty>(Owner->GetClass(), FName(*PropertyName));
	}

	/** The text Unreal's property import reads for a value: 1.5, true, (X=1,Y=2,Z=3), plain text. */
	FString ImportTextOf(const Value& V)
	{
		if (V.isBool())
		{
			return V.boolean() ? TEXT("True") : TEXT("False");
		}
		if (V.isVector())
		{
			const std::vector<double>& C = V.components();
			if (C.size() == 2)
			{
				return FString::Printf(TEXT("(X=%.17g,Y=%.17g)"), C[0], C[1]);
			}
			if (C.size() >= 3)
			{
				return FString::Printf(TEXT("(X=%.17g,Y=%.17g,Z=%.17g)"), C[0], C[1], C[2]);
			}
		}
		return ToUnreal(V.toText());
	}

	void SetPropertyValue(const char* Title, FProperty* Property, UObject* Owner, const Value& V)
	{
		void* Data = Property->ContainerPtrToValuePtr<void>(Owner);
		if (FNumericProperty* Numeric = CastField<FNumericProperty>(Property))
		{
			if (V.isNumber() && !Numeric->IsEnum())
			{
				if (Numeric->IsFloatingPoint())
				{
					Numeric->SetFloatingPointPropertyValue(Data, V.number());
				}
				else
				{
					Numeric->SetIntPropertyValue(Data, static_cast<int64>(V.number()));
				}
				return;
			}
		}
		else if (FBoolProperty* Bool = CastField<FBoolProperty>(Property))
		{
			if (V.isBool())
			{
				Bool->SetPropertyValue(Data, V.boolean());
				return;
			}
		}
		else if (FStrProperty* Str = CastField<FStrProperty>(Property))
		{
			Str->SetPropertyValue(Data, ToUnreal(V.toText()));
			return;
		}
		else if (FNameProperty* Name = CastField<FNameProperty>(Property))
		{
			Name->SetPropertyValue(Data, FName(*ToUnreal(V.toText())));
			return;
		}
		else if (FTextProperty* Text = CastField<FTextProperty>(Property))
		{
			Text->SetPropertyValue(Data, FText::FromString(ToUnreal(V.toText())));
			return;
		}
		const FString Imported = ImportTextOf(V);
		if (Property->ImportText_Direct(*Imported, Data, Owner, PPF_None) == nullptr)
		{
			strand::fail("invalid-value", std::string(Title) + ": " + ToStd(Imported) + " does not fit " + ToStd(Property->GetName()));
		}
	}

	Value GetPropertyValue(FProperty* Property, UObject* Owner)
	{
		const void* Data = Property->ContainerPtrToValuePtr<void>(Owner);
		if (const FNumericProperty* Numeric = CastField<FNumericProperty>(Property))
		{
			if (!Numeric->IsEnum())
			{
				return Numeric->IsFloatingPoint() ? Value(Numeric->GetFloatingPointPropertyValue(Data))
					: Value(static_cast<double>(Numeric->GetSignedIntPropertyValue(Data)));
			}
		}
		if (const FBoolProperty* Bool = CastField<FBoolProperty>(Property))
		{
			return Value(Bool->GetPropertyValue(Data));
		}
		if (const FStructProperty* Struct = CastField<FStructProperty>(Property))
		{
			if (Struct->Struct == TBaseStructure<FVector>::Get())
			{
				const FVector* V = static_cast<const FVector*>(Data);
				return Value::vector({V->X, V->Y, V->Z});
			}
			if (Struct->Struct == TBaseStructure<FVector2D>::Get())
			{
				const FVector2D* V = static_cast<const FVector2D*>(Data);
				return Value::vector({V->X, V->Y});
			}
		}
		if (const FStrProperty* Str = CastField<FStrProperty>(Property))
		{
			return Value(ToStd(Str->GetPropertyValue(Data)));
		}
		if (const FNameProperty* Name = CastField<FNameProperty>(Property))
		{
			return Value(ToStd(Name->GetPropertyValue(Data).ToString()));
		}
		if (const FTextProperty* Text = CastField<FTextProperty>(Property))
		{
			return Value(ToStd(Text->GetPropertyValue(Data).ToString()));
		}
		FString Exported;
		Property->ExportTextItem_Direct(Exported, Data, nullptr, Owner, PPF_None);
		return Value(ToStd(Exported));
	}

	/** An argument as Call function's command line reads it: numbers and booleans as they are, text quoted. */
	FString ArgumentOf(const Value& V)
	{
		if (V.isText())
		{
			FString Text = ToUnreal(V.text());
			Text.ReplaceInline(TEXT("\""), TEXT("'"));
			return TEXT("\"") + Text + TEXT("\"");
		}
		return ImportTextOf(V);
	}

	// ---- instructions with state

	/** Keep moving: moves an actor every frame at a velocity (read every frame) until the run ends. */
	class FKeepMoving : public strand::Instruction
	{
	public:
		virtual Step enter(InstructionContext& Ctx) override
		{
			RequireActor(Ctx, "target");
			Last = Ctx.now("game");
			return Step::running();
		}

		virtual Step tick(InstructionContext& Ctx) override
		{
			AActor* Actor = RuntimeOf(Ctx).ActorOf(Ctx.resolveObject("target"));
			if (!Actor)
			{
				return Step::next();
			}
			const double Now = Ctx.now("game");
			const double Delta = Now - Last;
			Last = Now;
			const FVector Offset = VectorOf(Ctx, "velocity") * Delta;
			if (Ctx.enumValue("space") == "self")
			{
				Actor->AddActorLocalOffset(Offset);
			}
			else
			{
				Actor->AddActorWorldOffset(Offset);
			}
			return Step::running();
		}

	private:
		double Last = 0;
	};

	template <typename T>
	strand::InstructionFactory Make()
	{
		return []() -> std::unique_ptr<strand::Instruction> { return std::make_unique<T>(); };
	}

	strand::Behaviours MakeBehaviours()
	{
		strand::Behaviours B;

		// ---- triggers: fired by UStrandEventComponent
		B["unreal.physics.on-begin-overlap@1"] = Behaviour();
		B["unreal.physics.on-end-overlap@1"] = Behaviour();
		B["unreal.physics.on-hit@1"] = Behaviour();
		B["unreal.blueprint.on-call@1"] = Behaviour();

		// ---- instructions
		B["unreal.actor.set-active@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			RuntimeOf(Ctx).SetActorActive(RequireActor(Ctx, "target"), Ctx.boolean("active"));
			return Step::next();
		}));
		B["unreal.actor.set-visible@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			RequireActor(Ctx, "target")->SetActorHiddenInGame(!Ctx.boolean("visible"));
			return Step::next();
		}));
		B["unreal.actor.destroy@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			AActor* Actor = RequireActor(Ctx, "target");
			const double Delay = Ctx.number("delay");
			if (Delay > 0)
			{
				Actor->SetLifeSpan(static_cast<float>(Delay));
			}
			else
			{
				Actor->Destroy();
			}
			return Step::next();
		}));
		B["unreal.actor.spawn@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			FStrandRuntime& Runtime = RuntimeOf(Ctx);
			const std::optional<strand::Reference> Ref = Ctx.reference("class");
			if (!Ref || Ref->path.empty())
			{
				strand::fail("invalid-value", "Spawn: choose a class");
			}
			const FString Path = ToUnreal(Runtime.Engine->assetPath(Ctx.event, Ref->path));
			UClass* Class = Cast<UClass>(StrandLoadAsset(Path));
			// A Blueprint asset (/Game/BP_Bullet.BP_Bullet): its class is BP_Bullet_C.
			if (!Class && !Path.EndsWith(TEXT("_C")))
			{
				Class = Cast<UClass>(StrandLoadAsset(Path + TEXT("_C")));
			}
			if (!Class || !Class->IsChildOf(AActor::StaticClass()))
			{
				strand::fail("invalid-value", "Spawn: " + ToStd(Path) + " is not an actor class");
			}
			UWorld* World = Runtime.GetWorld();
			if (!World)
			{
				return Step::fail();
			}
			const AActor* At = OptionalActor(Ctx, "at");
			const FVector Location = (At ? At->GetActorLocation() : FVector::ZeroVector) + VectorOf(Ctx, "offset");
			const FRotator Rotation = At ? At->GetActorRotation() : FRotator::ZeroRotator;
			FActorSpawnParameters Parameters;
			Parameters.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
			return World->SpawnActor<AActor>(Class, Location, Rotation, Parameters) ? Step::next() : Step::fail();
		}));
		B["unreal.actor.set-color@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			AActor* Actor = RequireActor(Ctx, "target");
			const std::optional<strand::Color> Color = strand::parseColor(Ctx.color("color"));
			if (!Color)
			{
				strand::fail("invalid-value", "Set color: " + Ctx.color("color") + " is not a color");
			}
			const FString Parameter = ToUnreal(Ctx.text("parameter"));
			RuntimeOf(Ctx).SetColor(Actor, StrandConvert::ToColor(*Color), FName(*(Parameter.IsEmpty() ? FString(TEXT("Color")) : Parameter)));
			return Step::next();
		}));
		B["unreal.ui.show-message@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			FStrandRuntime& Runtime = RuntimeOf(Ctx);
			const std::string Text = Ctx.any("text").toText();
			UE_LOG(LogStrand, Display, TEXT("Message: %s"), *ToUnreal(Text));
			Runtime.Messages.Show(Runtime.GetWorld(), ToUnreal(Text), Ctx.number("seconds"), Ctx.host.realTime());
			return Step::next();
		}));
		B["unreal.ui.set-text@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			AActor* Actor = RequireActor(Ctx, "target");
			UTextRenderComponent* Text = Actor->FindComponentByClass<UTextRenderComponent>();
			if (!Text)
			{
				strand::fail("invalid-value", "Set text: " + ToStd(Actor->GetActorNameOrLabel()) + " has no Text Render component");
			}
			Text->SetText(FText::FromString(ToUnreal(Ctx.any("text").toText())));
			return Step::next();
		}));
		B["unreal.event.send-command@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			FStrandRuntime& Runtime = RuntimeOf(Ctx);
			AActor* Target = RequireActor(Ctx, "target");
			TArray<AActor*> Actors;
			Actors.Add(Target);
			if (Ctx.boolean("children"))
			{
				TArray<AActor*> Attached;
				Target->GetAttachedActors(Attached, true, true);
				Actors.Append(Attached);
			}
			const std::string Command = Ctx.text("command");
			const strand::Object Sender = Ctx.event.owner();
			const TArray<FStrandRuntime::FEntry> Loaded = Runtime.Events;
			for (const FStrandRuntime::FEntry& Entry : Loaded)
			{
				const UStrandEventComponent* Component = Entry.Component.Get();
				if (Component && Entry.Instance && Actors.Contains(Component->GetOwner()))
				{
					Entry.Instance->sendCommand(Command, Sender);
				}
			}
			return Step::next();
		}));
		B["unreal.level.open@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			UWorld* World = RuntimeOf(Ctx).GetWorld();
			const std::string Level = Ctx.text("level");
			if (Level.empty())
			{
				strand::fail("invalid-value", "Open level: choose a level");
			}
			UGameplayStatics::OpenLevel(World, FName(*ToUnreal(Level)));
			return Step::next();
		}));
		B["unreal.level.reload@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			UWorld* World = RuntimeOf(Ctx).GetWorld();
			UGameplayStatics::OpenLevel(World, FName(*UGameplayStatics::GetCurrentLevelName(World, true)));
			return Step::next();
		}));
		B["unreal.actor.keep-moving@1"] = InstructionNode(Make<FKeepMoving>());
		B["unreal.object.set-property@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			AActor* Actor = RequireActor(Ctx, "target");
			const FString Path = ToUnreal(Ctx.text("property"));
			UObject* Owner = nullptr;
			FProperty* Property = FindPropertyOn(Actor, Path, Owner);
			if (!Property || !Owner)
			{
				strand::fail("invalid-value", "Set property: " + ToStd(Actor->GetActorNameOrLabel()) + " has no property " + ToStd(Path));
			}
			SetPropertyValue("Set property", Property, Owner, Ctx.any("value"));
			if (UActorComponent* Component = Cast<UActorComponent>(Owner))
			{
				Component->MarkRenderStateDirty();
			}
			return Step::next();
		}));
		B["unreal.object.call@1"] = InstructionNode(strand::instructionOf([](InstructionContext& Ctx)
		{
			AActor* Actor = RequireActor(Ctx, "target");
			const FString Function = ToUnreal(Ctx.text("function"));
			if (!Actor->FindFunction(FName(*Function)))
			{
				strand::fail("invalid-value", "Call function: " + ToStd(Actor->GetActorNameOrLabel()) + " has no function " + ToStd(Function));
			}
			FString Command = Function;
			for (const Value& Argument : Ctx.values("args"))
			{
				Command += TEXT(" ") + ArgumentOf(Argument);
			}
			if (!Actor->CallFunctionByNameWithArguments(*Command, *GLog, nullptr, true))
			{
				strand::fail("invalid-value", "Call function: " + ToStd(Function) + " could not be called with these arguments");
			}
			return Step::next();
		}));

		// ---- conditions
		B["unreal.actor.is-active@1"] = ConditionNode([](NodeContext& Ctx)
		{
			AActor* Actor = OptionalActor(Ctx, "target");
			return Actor && RuntimeOf(Ctx).IsActorActive(Actor) && !Actor->IsHidden() && Actor->GetActorEnableCollision();
		});
		B["unreal.actor.has-tag@1"] = ConditionNode([](NodeContext& Ctx)
		{
			AActor* Actor = OptionalActor(Ctx, "target");
			return Actor && Actor->ActorHasTag(FName(*ToUnreal(Ctx.text("tag"))));
		});
		B["unreal.random.chance@1"] = ConditionNode([](NodeContext& Ctx)
		{
			return RuntimeOf(Ctx).Engine->random() * 100.0 < Ctx.number("percent");
		});

		// ---- signals
		B["unreal.actor.location@1"] = SignalNode([](NodeContext& Ctx)
		{
			const FVector L = RequireActor(Ctx, "target")->GetActorLocation();
			return Value::vector({L.X, L.Y, L.Z});
		});
		B["unreal.actor.name@1"] = SignalNode([](NodeContext& Ctx)
		{
			return Value(ToStd(RequireActor(Ctx, "target")->GetActorNameOrLabel()));
		});
		B["unreal.object.property@1"] = SignalNode([](NodeContext& Ctx)
		{
			AActor* Actor = RequireActor(Ctx, "target");
			const FString Path = ToUnreal(Ctx.text("property"));
			UObject* Owner = nullptr;
			FProperty* Property = FindPropertyOn(Actor, Path, Owner);
			if (!Property || !Owner)
			{
				strand::fail("invalid-value", "Property: " + ToStd(Actor->GetActorNameOrLabel()) + " has no property " + ToStd(Path));
			}
			return GetPropertyValue(Property, Owner);
		});
		B["unreal.random.number@1"] = SignalNode([](NodeContext& Ctx)
		{
			const double Min = Ctx.number("min");
			const double Max = Ctx.number("max");
			const double R = RuntimeOf(Ctx).Engine->random();
			if (Ctx.boolean("whole"))
			{
				const double Low = FMath::CeilToDouble(FMath::Min(Min, Max));
				const double High = FMath::FloorToDouble(FMath::Max(Min, Max));
				return High < Low ? Value(Low) : Value(Low + FMath::FloorToDouble(R * (High - Low + 1)));
			}
			return Value(Min + R * (Max - Min));
		});
		B["unreal.math.vector@1"] = SignalNode([](NodeContext& Ctx)
		{
			return Value::vector({Ctx.number("x"), Ctx.number("y"), Ctx.number("z")});
		});
		return B;
	}
}

strand::Behaviours StrandUnrealBehaviours()
{
	return MakeBehaviours();
}

const strand::Catalog& StrandCatalog()
{
	static const strand::Catalog* Catalog = []()
	{
		strand::Catalog* Made = new strand::Catalog();
		strand::addCoreNodes(*Made);
		strand::Behaviours Behaviours = StrandUnrealBehaviours();
		for (const auto& Module : strand::modules::behaviours())
		{
			Behaviours.insert(Module);
		}
		std::string Text;
		for (const char* Piece : kUnrealCatalogPieces)
		{
			Text += Piece;
		}
		try
		{
			Made->addFromJson(std::string_view(Text), Behaviours);
		}
		catch (const std::exception& Error)
		{
			UE_LOG(LogStrand, Error, TEXT("The Strand catalog does not match its behaviour (run tools/cpp/sync.py): %s"), UTF8_TO_TCHAR(Error.what()));
		}
		return Made;
	}();
	return *Catalog;
}
