// Strand for C++: behaviour of the core catalog (spec/nodes/core-v0.md).
#pragma once

#include <string>

#include "strand/catalog.hpp"

namespace strand {

// The behaviour of the 35 core.* nodes, by id.
const Behaviours& coreBehaviours();
// The catalog data of the core nodes (JSON text, generated from the C# core's catalog).
std::string coreCatalogJson();
// Adds the core nodes to a catalog.
Catalog& addCoreNodes(Catalog& catalog);

} // namespace strand
