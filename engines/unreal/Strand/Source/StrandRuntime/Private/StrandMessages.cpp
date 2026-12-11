// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.
//
// Show message: a column of messages at the bottom of the game viewport, each for some seconds.

#include "Engine/GameViewportClient.h"
#include "Engine/World.h"
#include "StrandRuntimeInternal.h"
#include "Styling/CoreStyle.h"
#include "Widgets/Layout/SBorder.h"
#include "Widgets/Layout/SBox.h"
#include "Widgets/SBoxPanel.h"
#include "Widgets/Text/STextBlock.h"

void FStrandMessages::Show(UWorld* World, const FString& Text, double Seconds, double Now)
{
	UGameViewportClient* Client = World ? World->GetGameViewport() : nullptr;
	if (!Client)
	{
		return;
	}
	if (Client != Viewport.Get() || !Box.IsValid())
	{
		Clear();
		TSharedRef<SVerticalBox> NewBox = SNew(SVerticalBox);
		TSharedRef<SWidget> NewRoot = SNew(SBox)
			.HAlign(HAlign_Center)
			.VAlign(VAlign_Bottom)
			.Padding(FMargin(0.f, 0.f, 0.f, 48.f))
			[
				NewBox
			];
		Client->AddViewportWidgetContent(NewRoot, 50);
		Viewport = Client;
		Root = NewRoot;
		Box = NewBox;
	}
	TSharedRef<SWidget> Message = SNew(SBorder)
		.BorderImage(FCoreStyle::Get().GetBrush("GenericWhiteBox"))
		.BorderBackgroundColor(FLinearColor(0.f, 0.f, 0.f, 0.65f))
		.Padding(FMargin(16.f, 8.f))
		[
			SNew(STextBlock)
			.Text(FText::FromString(Text))
			.Font(FCoreStyle::GetDefaultFontStyle("Regular", 20))
			.ColorAndOpacity(FLinearColor::White)
			.Justification(ETextJustify::Center)
			.AutoWrapText(true)
		];
	Box->AddSlot()
		.AutoHeight()
		.HAlign(HAlign_Center)
		.Padding(FMargin(4.f))
		[
			Message
		];
	FMessage Entry;
	Entry.Widget = Message;
	Entry.Until = Now + FMath::Max(0.1, Seconds);
	Shown.Add(Entry);
}

void FStrandMessages::Tick(double Now)
{
	if (!Box.IsValid())
	{
		return;
	}
	for (int32 Index = Shown.Num() - 1; Index >= 0; --Index)
	{
		if (Shown[Index].Until <= Now)
		{
			Box->RemoveSlot(Shown[Index].Widget.ToSharedRef());
			Shown.RemoveAt(Index);
		}
	}
}

void FStrandMessages::Clear()
{
	if (UGameViewportClient* Client = Viewport.Get())
	{
		if (Root.IsValid())
		{
			Client->RemoveViewportWidgetContent(Root.ToSharedRef());
		}
	}
	Shown.Reset();
	Box.Reset();
	Root.Reset();
	Viewport.Reset();
}
