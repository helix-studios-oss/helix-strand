// Macros that Unreal Engine (and windows.h) define, so names in the core that collide with them
// fail to compile here instead of in Unreal. Force-included by the strand-unreal-guard target.
#pragma once

#if defined(_WIN32)
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <windows.h>
#else
// What windows.h defines (with WIN32_LEAN_AND_MEAN), so Linux and macOS builds catch them too.
#define near
#define far
#define ERROR 0
#define DELETE (0x00010000L)
#define IGNORE 0
#define TRANSPARENT 1
#define OPAQUE 2
#define ABSOLUTE 1
#define RELATIVE 2
#define INFINITE 0xFFFFFFFF
#define OPTIONAL
#define CONST const
#define VOID void
#define TRUE 1
#define FALSE 0
#define CALLBACK
#define interface struct
#define PlaySound PlaySoundW_
#define SendMessage SendMessageW_
#define GetObject GetObjectW_
#define CreateEvent CreateEventW_
#define DeleteFile DeleteFileW_
#define GetMessage GetMessageW_
#define DrawText DrawTextW_
#define LoadString LoadStringW_
#define GetCurrentTime() GetTickCount()
#define Yield()
// windows.h also defines min and max unless NOMINMAX is set (on Windows this target leaves it
// unset): the core writes (std::min)(a, b) and (std::numeric_limits<T>::max)(), which work either
// way. They are not defined here because libstdc++'s own headers do not survive them.
#endif

// Unreal redefines these after windows.h.
#undef TEXT
#undef FORCEINLINE

#define check(expr) do { if (!(expr)) { } } while (0)
#define checkf(expr, ...) do { if (!(expr)) { } } while (0)
#define checkSlow(expr) do { } while (0)
#define verify(expr) ((void)(expr))
#define verifyf(expr, ...) ((void)(expr))
#define ensure(expr) (!!(expr))
#define ensureMsgf(expr, ...) (!!(expr))
#define TEXT(x) L##x
#define PI (3.1415926535897932f)
#define SMALL_NUMBER (1.e-8f)
#define KINDA_SMALL_NUMBER (1.e-4f)
#define BIG_NUMBER (3.4e+38f)
#define INDEX_NONE (-1)
#define FORCEINLINE inline
#define UE_LOG(...)
#define LogTemp
#define UPROPERTY(...)
#define UFUNCTION(...)
#define UCLASS(...)
#define USTRUCT(...)
#define UENUM(...)
#define GENERATED_BODY(...)
#define IN
#define OUT
#define CONSTEXPR constexpr
