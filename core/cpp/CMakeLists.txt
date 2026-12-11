cmake_minimum_required(VERSION 3.16)
project(strand_cpp VERSION 0.1.0 LANGUAGES CXX)

# Strand for C++: the core library, the conformance runner and the tests.
#   cmake -S core/cpp -B build/cpp && cmake --build build/cpp && ctest --test-dir build/cpp
option(STRAND_WARNINGS_AS_ERRORS "Treat warnings as errors (CI)" OFF)
option(STRAND_NO_RTTI "Build without RTTI, like Unreal Engine modules" ON)

if(NOT CMAKE_CXX_STANDARD)
  set(CMAKE_CXX_STANDARD 17)
endif()
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

set(STRAND_SOURCES
  src/json.cpp
  src/value.cpp
  src/catalog.cpp
  src/compiler.cpp
  src/runtime.cpp
  src/core_nodes.cpp
  src/conformance.cpp
  src/modules/modules.cpp
)

function(strand_options target)
  if(MSVC)
    target_compile_options(${target} PRIVATE /W4 /utf-8 /permissive-)
    if(STRAND_NO_RTTI)
      target_compile_options(${target} PRIVATE /GR-)
    endif()
    if(STRAND_WARNINGS_AS_ERRORS)
      target_compile_options(${target} PRIVATE /WX)
    endif()
  else()
    target_compile_options(${target} PRIVATE -Wall -Wextra -Wpedantic -Wshadow -Wconversion -Wno-sign-conversion)
    if(STRAND_NO_RTTI)
      target_compile_options(${target} PRIVATE -fno-rtti)
    endif()
    if(STRAND_WARNINGS_AS_ERRORS)
      target_compile_options(${target} PRIVATE -Werror)
    endif()
  endif()
endfunction()

add_library(strand ${STRAND_SOURCES})
target_include_directories(strand PUBLIC include)
strand_options(strand)

set(STRAND_CASES_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../../conformance/cases")
set(STRAND_REPO_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../..")

add_executable(strand-conformance tools/run_conformance.cpp)
target_link_libraries(strand-conformance PRIVATE strand)
target_compile_definitions(strand-conformance PRIVATE STRAND_CASES_DIR="${STRAND_CASES_DIR}")
strand_options(strand-conformance)

add_executable(strand-tests tests/tests.cpp)
target_link_libraries(strand-tests PRIVATE strand)
target_compile_definitions(strand-tests PRIVATE STRAND_REPO_DIR="${STRAND_REPO_DIR}")
strand_options(strand-tests)

# The core sources once more with Unreal Engine's macros defined (check, verify, ensure, TEXT…)
# and, on Windows, windows.h first: names that collide with them fail here, not in Unreal.
add_library(strand-unreal-guard STATIC ${STRAND_SOURCES} tests/unreal_guard.cpp)
target_include_directories(strand-unreal-guard PRIVATE include)
strand_options(strand-unreal-guard)
if(MSVC)
  target_compile_options(strand-unreal-guard PRIVATE /FI${CMAKE_CURRENT_SOURCE_DIR}/tests/unreal_macros.h)
else()
  target_compile_options(strand-unreal-guard PRIVATE -include ${CMAKE_CURRENT_SOURCE_DIR}/tests/unreal_macros.h)
endif()

enable_testing()
add_test(NAME conformance COMMAND strand-conformance)
add_test(NAME tests COMMAND strand-tests)
