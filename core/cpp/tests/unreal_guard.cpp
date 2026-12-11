// Includes every public header of the core under Unreal's macros (see unreal_macros.h).
#include "strand/strand.hpp"
#include "strand/conformance.hpp"

namespace strand_unreal_guard {
int touch() {
    strand::Catalog catalog;
    strand::addCoreNodes(catalog);
    return static_cast<int>(catalog.nodes().size());
}
} // namespace strand_unreal_guard
