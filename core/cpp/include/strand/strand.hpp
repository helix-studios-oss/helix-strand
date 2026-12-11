// Strand for C++: the runtime of the Strand visual scripting convention
// (Event > Triggers > Instructions > Conditions), C++17, no dependencies.
//
//   strand::Catalog catalog;
//   strand::addCoreNodes(catalog);
//   strand::Host host(catalog);
//   auto ev = host.load(jsonText, strand::Object(myActor));  // validates, compiles, enables
//   host.sendCommand("open");
//   host.tick(dt);                                           // once per frame
//
// Engine adapters add their own nodes (Catalog::add or addFromJson) and set
// Host::objectResolver. See core/cpp/README.md.
#pragma once

#include "strand/catalog.hpp"
#include "strand/compiler.hpp"
#include "strand/core_nodes.hpp"
#include "strand/json.hpp"
#include "strand/runtime.hpp"
#include "strand/value.hpp"

namespace strand {
constexpr const char* kVersion = "0.1.0-preview.1";
constexpr const char* kSpecVersion = "0";
} // namespace strand
