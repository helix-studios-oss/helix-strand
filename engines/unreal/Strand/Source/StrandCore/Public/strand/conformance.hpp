// Strand for C++: the conformance harness (conformance/README.md). Runs one case against a
// catalog and compares the trace (or the validation problems) with what the case expects.
#pragma once

#include <functional>
#include <string>
#include <vector>

#include "strand/catalog.hpp"
#include "strand/json.hpp"

namespace strand {

struct CaseResult {
    std::string id;
    bool passed = false;
    std::vector<std::string> failures;
};

// Runs a case (decoded JSON).
CaseResult runCase(const Json& c, const Catalog& catalog);

// Runs every *.json case under a folder (sorted by path). out receives PASS/FAIL lines.
// Returns the number of failed cases.
int runAllCases(const std::string& folder, const Catalog& catalog, const std::function<void(const std::string&)>& out, int* passed = nullptr);

// The case files under a folder, sorted.
std::vector<std::string> findCases(const std::string& folder);
std::string readTextFile(const std::string& path);

} // namespace strand
