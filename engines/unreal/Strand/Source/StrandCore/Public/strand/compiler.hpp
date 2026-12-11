// Strand for C++: Event documents (format §1-2), validation against a catalog (format §6) and
// compilation. A port of the C# core's EventDocument and Validator: the same problem paths, codes
// and messages.
#pragma once

#include <map>
#include <memory>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

#include "strand/catalog.hpp"
#include "strand/json.hpp"
#include "strand/value.hpp"

namespace strand {

constexpr const char* kEventFormat = "strand.event/0";

// A node as written in a document, read leniently: problems surface during validation.
struct NodeData {
    std::string type;
    Json::Members params;
    std::optional<std::string> key, note;
    bool enabled = true;
    bool breakpoint = false;
    bool negate = false;
    Json source;
};

struct Reentry {
    std::string policy = "ignore"; // ignore, restart, queue, parallel
    std::optional<int> limit;
};

struct Document {
    std::string id;
    std::string format;
    std::optional<std::string> name, note;
    bool enabled = true;
    std::vector<NodeData> triggers;
    std::vector<NodeData> instructions;
    Reentry reentry;
    Json source;
};

// Reads an Event document. Throws std::invalid_argument when it is not a JSON object, JsonError
// for bad JSON text.
Document readDocument(const Json& j);
Document readDocument(std::string_view text);
NodeData readNode(const Json& j);

// The effective reentry limit: the document's, or the default (queue 1, parallel 4).
int effectiveLimit(const Reentry& reentry);

struct CompiledNode;
using NodeList = std::vector<std::shared_ptr<const CompiledNode>>;

// A compiled parameter value.
struct ParamValue {
    enum class Kind { Literal, Signal, List, Nodes };
    Kind kind = Kind::Literal;
    Value value;                               // Literal
    std::shared_ptr<const CompiledNode> node;  // Signal
    std::vector<ParamValue> items;             // List
    NodeList nodes;                            // Nodes (instructions and conditions parameters)
};

struct CompiledNode {
    const NodeDesc* desc = nullptr;
    NodeData data;
    bool enabled = true;
    bool negate = false;
    bool breakpoint = false;
    std::vector<std::optional<ParamValue>> params; // by parameter index

    // The parameter value at an index: the document's, or the catalog default.
    const ParamValue& param(std::size_t index) const;
    // A parameter written as a literal (or left at its default). Signals give nothing, as they only
    // have a value inside a run. Adapters use it to match Triggers (a key, a tag…).
    std::optional<Value> literal(std::string_view name) const;
};

struct Problem {
    std::string path;
    std::string code;
    std::string message;
};

struct CompiledEvent {
    Document document;
    NodeList triggers;
    NodeList instructions;
    // The document path of a compiled node (for traces of Conditions and for debuggers).
    std::string pathOf(const CompiledNode* node) const;

private:
    friend struct Compilation;
    std::map<const CompiledNode*, std::string> paths_;
};

// Validates a document against a catalog. Returns the problems (empty when valid).
std::vector<Problem> validate(const Document& doc, const Catalog& catalog);
// Compiles a document; nullptr and the problems when it is invalid.
std::shared_ptr<const CompiledEvent> compile(const Document& doc, const Catalog& catalog, std::vector<Problem>* problems = nullptr);

// The compiled default of a parameter descriptor.
std::shared_ptr<const ParamValue> defaultOf(const ParamDesc& param);

} // namespace strand
