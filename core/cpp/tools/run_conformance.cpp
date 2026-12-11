// strand-conformance: runs the conformance suite (conformance/cases) on the C++ core.
// Usage: strand-conformance [casesFolder]   (default: ../../conformance/cases from the repository)
#include <iostream>

#include "strand/conformance.hpp"
#include "strand/strand.hpp"

int main(int argc, char** argv) {
    std::string folder = argc > 1 ? argv[1] : STRAND_CASES_DIR;
    strand::Catalog catalog;
    strand::addCoreNodes(catalog);
    std::cout << "Strand for C++ " << strand::kVersion << " (C++" << __cplusplus / 100 % 100 << ")\n";
    int failed = strand::runAllCases(folder, catalog, [](const std::string& line) { std::cout << line << "\n"; });
    return failed == 0 ? 0 : 1;
}
