// Strand for C++: node catalogs (spec/catalog-v0.md) and the behaviour of nodes.
//
// A descriptor holds a node's id, kind, title, parameters and presentation (icon, summary), plus
// its behaviour:
//   Trigger      none; adapters fire it.
//   Instruction  a factory of Instruction objects: each time the node starts it gets a new one, so
//                it keeps its own state in its fields.
//   Condition    condition(ctx) -> bool
//   Signal       signal(ctx) -> Value, and returns (a parameter type name)
//
// Descriptors are usually built from catalog JSON (the format every engine exports) with
// Catalog::addFromJson, so the C++ catalog is the same as the C#, Lua and JavaScript ones.
#pragma once

#include <functional>
#include <map>
#include <memory>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

#include "strand/json.hpp"
#include "strand/value.hpp"

namespace strand {

class NodeContext;
class InstructionContext;
struct ParamValue;

// Where execution goes after a node (execution §6).
enum class Jump { Next, Restart, Exit, Break, Continue, Stop };
// How a nested list ended, for Instruction::child.
enum class Outcome { Done, Break, Continue, Stop };

const char* jumpName(Jump jump);
const char* outcomeName(Outcome outcome);

struct Result {
    bool ok = true;
    Jump jump = Jump::Next;
    static Result success() { return {true, Jump::Next}; }
    static Result failure() { return {false, Jump::Next}; }
};

// What an Instruction asks the run to do (execution §7).
struct Step {
    enum class Kind { Done, Running, Push };
    Kind kind = Kind::Done;
    Result result;
    std::string list; // Push: the instructions parameter
    int index = -1;   // Push: -1 for the whole list, else one node (0-based, execution §5.1)

    static Step done(Result r) { return Step{Kind::Done, r, {}, -1}; }
    static Step next() { return done(Result::success()); }
    static Step fail() { return done(Result::failure()); }
    // Suspends until a later tick, when Instruction::tick is called.
    static Step running() { return Step{Kind::Running, Result::success(), {}, -1}; }
    // Runs the node list held by a parameter; Instruction::child is called when it ends.
    static Step push(std::string param) { return Step{Kind::Push, Result::success(), std::move(param), -1}; }
    // Runs only the node at a 0-based index of a nested list, as a list of one.
    static Step pushOne(std::string param, int index);
    static Step jumpTo(Jump jump) { return done(Result{true, jump}); }
    // The default child handling: a finished list goes on; break, continue and stop pass up.
    static Step propagate(Outcome outcome);
};

// One started Instruction. Override enter; tick when enter can return Step::running(); child when
// the node pushes lists; cancel to clean up when the run is canceled while the node is active.
class Instruction {
public:
    virtual ~Instruction() = default;
    virtual Step enter(InstructionContext& ctx) = 0;
    virtual Step tick(InstructionContext& ctx);
    virtual Step child(InstructionContext& ctx, Outcome outcome);
    virtual void cancel(InstructionContext& ctx);
};

using InstructionFactory = std::function<std::unique_ptr<Instruction>()>;
using ConditionFn = std::function<bool(NodeContext&)>;
using SignalFn = std::function<Value(NodeContext&)>;
using StepFn = std::function<Step(InstructionContext&)>;

// A factory for an Instruction without state: enter, and tick for one that waits.
InstructionFactory instructionOf(StepFn enter, StepFn tick = nullptr);

// The behaviour of a node, for Catalog::addFromJson: one of the three (none for Triggers).
struct Behaviour {
    InstructionFactory instruction;
    ConditionFn condition;
    SignalFn signal;
};
using Behaviours = std::map<std::string, Behaviour>;

struct ParamDesc {
    std::string name;
    std::string type; // any, number, integer, string, bool, enum, values, instructions, conditions,
                      // vector2, vector3, color, object, asset
    bool required = false;
    Json defaultValue; // the JSON default, when not required
    std::vector<std::string> values; // enum options
    std::optional<std::string> description, label, hint;
    std::vector<std::pair<std::string, std::string>> optionLabels;
    // The default as a compiled parameter value (set by Catalog::add).
    std::shared_ptr<const ParamValue> compiledDefault;
};

struct NodeDesc {
    std::string id;
    std::string kind; // trigger, instruction, condition, signal
    std::string title;
    std::optional<std::string> description, icon, summary;
    std::string returns = "any"; // signals
    std::vector<ParamDesc> params;
    InstructionFactory instruction;
    ConditionFn condition;
    SignalFn signal;

    // The index of a parameter, or -1.
    int indexOf(std::string_view name) const;
    const ParamDesc* param(std::string_view name) const;

private:
    friend class Catalog;
    std::map<std::string, int, std::less<>> index_;
};

class Catalog {
public:
    Catalog() = default;
    Catalog(const Catalog&) = delete;
    Catalog& operator=(const Catalog&) = delete;
    Catalog(Catalog&&) = default;
    Catalog& operator=(Catalog&&) = default;

    // True for a valid NodeId: dotted lowercase names and a version, like core.control.if@1.
    static bool isNodeId(std::string_view id);
    static bool isParamType(std::string_view type);

    // Adds a descriptor. Throws std::invalid_argument for a bad id, a duplicate, a parameter without
    // a default, or missing behaviour.
    const NodeDesc& add(NodeDesc desc);
    // Adds the nodes of catalog JSON with their behaviour by id. Every node needs behaviour and
    // every behaviour needs a node, so the two never drift apart.
    Catalog& addFromJson(const Json& data, const Behaviours& behaviours);
    Catalog& addFromJson(std::string_view text, const Behaviours& behaviours);

    // The descriptor of an id (of a kind, when given), or nullptr.
    const NodeDesc* get(std::string_view id, std::string_view kind = {}) const;
    const std::vector<const NodeDesc*>& nodes() const { return order_; }

    // The catalog in the strand.catalog/0 format (the same as every engine exports).
    Json toJson(const std::string& engine = "cpp", const std::string& package = "strand-cpp", const std::string& version = "0.1.0-preview.1") const;

private:
    std::map<std::string, std::unique_ptr<NodeDesc>, std::less<>> byId_;
    std::vector<const NodeDesc*> order_;
};

} // namespace strand
