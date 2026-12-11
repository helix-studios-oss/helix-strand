// Strand for C++: the runtime (spec/execution-v0.md). A port of the C# core's Host, EventInstance
// and Run: the same tick order, reentry, budget, cancellation and trace events, so every core
// passes the same conformance suite.
#pragma once

#include <functional>
#include <limits>
#include <map>
#include <memory>
#include <optional>
#include <stdexcept>
#include <string>
#include <string_view>
#include <vector>

#include "strand/catalog.hpp"
#include "strand/compiler.hpp"
#include "strand/json.hpp"
#include "strand/value.hpp"

namespace strand {

constexpr int kBudget = 10000;
constexpr double kEpsilon = 1e-9;

// A failure inside a run: the run ends with status error and this code (invalid-value,
// undefined-variable, type-mismatch, budget-exceeded…).
class StrandError : public std::runtime_error {
public:
    StrandError(std::string code, const std::string& message) : std::runtime_error(message), code_(std::move(code)) {}
    const std::string& code() const { return code_; }
    std::vector<Problem> problems; // invalid-document

private:
    std::string code_;
};

// Throws a StrandError.
[[noreturn]] void fail(const std::string& code, const std::string& message = {});

namespace ids {
constexpr const char* kOnStart = "core.lifecycle.on-start@1";
constexpr const char* kOnTick = "core.lifecycle.on-tick@1";
constexpr const char* kOnCommand = "core.event.on-command@1";
constexpr const char* kOnChange = "core.variables.on-change@1";
} // namespace ids

using Params = std::map<std::string, Value, std::less<>>;

// Run arguments (execution §4): Source (the Event's owner), Target and named parameters.
struct Args {
    Object source;
    Object target;
    std::shared_ptr<const Params> params;

    Args() = default;
    Args(Object s, Object t, std::shared_ptr<const Params> p = nullptr) : source(std::move(s)), target(std::move(t)), params(std::move(p)) {}
    // A parameter, or nullptr.
    const Value* param(std::string_view name) const;
};

enum class Scope { Global, Local };
const char* scopeName(Scope scope);
// Throws invalid-value for anything but global and local.
Scope parseScope(std::string_view scope);

// Variables (execution §13): created by their first assignment, which fixes their type.
class Variables {
public:
    using Store = std::map<std::string, Value, std::less<>>;
    using Listener = std::function<void(Scope, const std::string& name, const Object& owner, const Value& previous, const Value& value)>;

    void set(Scope scope, const std::string& name, const Value& value, const Object& owner = {});
    // The value, or nothing.
    std::optional<Value> tryGet(Scope scope, std::string_view name, const Object& owner = {}) const;
    // The value; throws undefined-variable.
    Value get(Scope scope, std::string_view name, const Object& owner = {}) const;
    // Removes a variable, so that its next assignment may give it another type.
    bool remove(Scope scope, std::string_view name, const Object& owner = {});
    // A copy of one scope (and owner, for local variables).
    Store snapshot(Scope scope, const Object& owner = {}) const;
    // Forgets the local variables of an owner, for example when it is destroyed.
    void forgetOwner(const Object& owner);
    // Called after an assignment gives a variable a different value, including its first one.
    void onChanged(Listener listener) { listeners_.push_back(std::move(listener)); }

private:
    Store global_;
    Store ownerless_;
    std::map<Object, Store> locals_;
    std::vector<Listener> listeners_;
    const Store* find(Scope scope, const Object& owner) const;
    Store& storeFor(Scope scope, const Object& owner);
};

// A trace event (execution §11).
struct TraceEvent {
    std::string ev;
    std::optional<int> run;
    std::optional<std::string> path, type;
    std::optional<bool> ok;
    std::optional<std::string> jump, status, reason, text, level;
    double t = 0;
    long long f = 0;
    // The event as JSON, with the fields in the order of the other cores.
    Json toJson() const;
};

class Host;
class Run;
class EventInstance;

// What a node sees while it runs. Parameter readers evaluate Signals and check the value against
// the parameter's type; a mismatch ends the run with error invalid-value. Do not keep a context
// after the call.
class NodeContext {
public:
    NodeContext(Run& r, const CompiledNode& n);
    virtual ~NodeContext();

    Run& run;
    Host& host;
    EventInstance& event;
    const Args& args;
    const CompiledNode& node;

    double now(std::string_view clock = "game") const;

    Value any(std::string_view name);
    double number(std::string_view name);
    // A number truncated toward zero (format §3).
    long long integer(std::string_view name);
    std::string text(std::string_view name);
    bool boolean(std::string_view name);
    std::string enumValue(std::string_view name) { return text(name); }
    std::string color(std::string_view name) { return text(name); }
    std::vector<double> vector(std::string_view name);
    // An object or asset reference, or nothing (null).
    std::optional<Reference> reference(std::string_view name);
    // The engine object an object parameter names (through Host::objectResolver), or none.
    Object resolveObject(std::string_view name);
    // Like resolveObject, but ends the run with invalid-value when nothing is found.
    Object requireObject(std::string_view name);
    // A list of values (a vector gives its numbers).
    std::vector<Value> values(std::string_view name);

    // Evaluates a Conditions parameter with AND semantics (execution §8).
    bool checkAll(std::string_view name);
    // Evaluates a Conditions parameter with OR semantics.
    bool checkAny(std::string_view name);
    // How many nodes a nested Instructions parameter holds.
    int childCount(std::string_view name);
    // A context for reading the parameters of one node (0-based) of a nested Instructions list
    // without running it. Valid until the next call. Use Step::pushOne to run it.
    NodeContext& child(std::string_view name, int index);

protected:
    Value read(std::string_view name);
    [[noreturn]] void mismatch(std::string_view name, const std::string& expected, const Value& v);
    const NodeList& nodeList(std::string_view name, const char* expected);
    std::unique_ptr<NodeContext> child_;
};

// The context of an Instruction: adds the previous result, the child's ok and logging.
class InstructionContext : public NodeContext {
public:
    InstructionContext(Run& r, const CompiledNode& n, Result previous, bool childResult = true)
        : NodeContext(r, n), prev(previous), childOk(childResult) {}
    Result prev;
    bool childOk;
    // Sends a message to the Host's log handler and emits a log trace event.
    void log(const std::string& text, const std::string& level = "info");
};

enum class RunStatus { Running, Completed, Stopped, Canceled, Error };
const char* runStatusName(RunStatus status);

// One execution of an Event's instruction list: a stack of lists, each with a program counter and
// the previous result (execution §5).
class Run : public std::enable_shared_from_this<Run> {
public:
    Run(std::shared_ptr<EventInstance> ev, int id, Args args, long long seq);
    ~Run();

    EventInstance& event() const { return *event_; }
    Host& host() const { return *host_; }
    int id() const { return id_; }
    const Args& args() const { return args_; }
    long long seq() const { return seq_; }
    bool active() const { return active_; }
    RunStatus status() const { return status_; }
    const std::string& reason() const { return reason_; }
    // Where the break handler holds the run, or empty.
    const std::string& heldAt() const { return heldAt_; }
    // The path of the node that failed, and the message.
    const std::string& errorAt() const { return errorAt_; }
    const std::string& errorMessage() const { return errorMessage_; }
    // The paths of the run's active nodes, outermost first.
    std::vector<std::string> activePaths() const;

    // Lets a run held by the break handler go on: the node starts on the next tick.
    void resume();
    // Cancels the run (execution §9): active nodes from the innermost outward.
    void cancel(const std::string& reason);

    // Evaluation, for contexts.
    Value evaluate(const ParamValue& pv);
    bool checkAll(const NodeList& conditions);
    bool checkOne(const CompiledNode& condition);

private:
    friend class EventInstance;
    friend class Host;
    struct Frame;

    std::shared_ptr<EventInstance> event_;
    Host* host_;
    int id_;
    Args args_;
    long long seq_;
    bool active_ = true;
    RunStatus status_ = RunStatus::Running;
    std::string reason_, heldAt_, errorAt_, errorMessage_;
    long long suspendedFrame_ = (std::numeric_limits<long long>::max)();
    std::vector<std::unique_ptr<Frame>> stack_;
    // Frames of a finished run stay alive until the run goes away: a node may still be running.
    std::vector<std::unique_ptr<Frame>> retired_;
    int budget_ = kBudget;
    bool passBreak_ = false;

    void drive(bool resume);
    void driveBody(bool resume);
    bool handle(Frame& frame, const Step& step); // false: stop driving
    bool popFrame(Outcome outcome);
    void stepBudget();
    void noteError(const std::string& message);
    void finish(RunStatus status, const std::string& reason);
    void emitPath(const char* kind, const std::string& path);
    static std::string framePath(Frame& frame);
    static std::string currentPath(Frame& frame);
};

// A loaded Event: its lifecycle (execution §3) and run requests with reentry (§4).
class EventInstance : public std::enable_shared_from_this<EventInstance> {
public:
    EventInstance(Host& host, std::shared_ptr<const CompiledEvent> compiled, Object owner, Object localScope);

    Host& host() const { return *host_; }
    const CompiledEvent& compiled() const { return *compiled_; }
    const Document& document() const { return compiled_->document; }
    const Object& owner() const { return owner_; }
    const Object& localScope() const { return localScope_; }
    bool enabled() const { return enabled_; }
    bool destroyed() const { return destroyed_; }
    // Traced even when Host::traceAllEvents is off.
    bool traced = false;
    bool tracing() const;
    const std::vector<std::shared_ptr<Run>>& runs() const { return runs_; }
    std::size_t queuedRequests() const { return queue_.size(); }

    void enable();
    void disable();
    // Cancels every run and discards queued requests. The Event stays enabled.
    void stop();
    void destroy();

    using TriggerMatch = std::function<bool(const CompiledNode& trigger)>;
    // Fires every enabled Trigger of a type (that match accepts), in document order. Each one
    // requests a run. Returns how many fired.
    int fire(std::string_view triggerType, const Args& args, const TriggerMatch& match = nullptr);
    // True when the Event has an enabled Trigger of this type.
    bool listens(std::string_view triggerType) const;
    // Delivers a command to this Event's on-command Triggers.
    int sendCommand(const std::string& command, const Object& target = {}, std::shared_ptr<const Params> params = nullptr);

private:
    friend class Run;
    friend class Host;
    Host* host_;
    std::shared_ptr<const CompiledEvent> compiled_;
    Object owner_;
    Object localScope_;
    std::string policy_;
    int limit_;
    bool enabled_ = false, destroyed_ = false, started_ = false;
    std::vector<std::shared_ptr<Run>> runs_;
    std::vector<Args> queue_;
    int runNumber_ = 0;
    long long loadSeq_ = 0;

    void shutdown(const std::string& reason);
    void cancelAll(const std::string& reason);
    void request(const Args& args);
    void start(const Args& args);
    void onRunEnded(Run& run);
    void trace(const char* kind);
};

// Loads Event documents and drives them with ticks (execution §2). An engine adapter owns one Host
// per world and calls tick once per frame.
class Host {
public:
    explicit Host(const Catalog& catalog);
    ~Host();
    Host(const Host&) = delete;
    Host& operator=(const Host&) = delete;

    const Catalog& catalog() const { return *catalog_; }
    Variables& variables() { return variables_; }
    double time() const { return time_; }
    double realTime() const { return realTime_; }
    long long frame() const { return frame_; }
    const std::vector<std::shared_ptr<EventInstance>>& events() const { return events_; }

    // ---- settings
    // Receives trace events; empty turns tracing off at no cost.
    std::function<void(const TraceEvent&, const EventInstance&)> tracer;
    // True (default) traces every Event; false only those with EventInstance::traced.
    bool traceAllEvents = true;
    // Also trace each Condition checked (kind check).
    bool traceConditions = false;
    // Returns true to hold a run before a node until Run::resume.
    std::function<bool(Run&, const std::string& path, const CompiledNode&)> breakHandler;
    // Receives messages from log nodes.
    std::function<void(Run&, const std::string& text, const std::string& level)> logHandler;
    // Turns a reference (nullptr: self) into an engine object.
    std::function<Object(const EventInstance&, const Args&, const Reference*)> objectResolver;
    // A short name for an engine object, for logs and messages.
    std::function<std::string(const Object&)> objectNamer;

    // ---- notifications; each returns an id for off
    int onNodeException(std::function<void(Run&, const std::string& message)> fn);
    int onRunFailed(std::function<void(Run&)> fn);
    int onRunEnded(std::function<void(Run&)> fn);
    int onTicked(std::function<void(double dt)> fn);
    void off(int id);

    // Validates a document against the Host's catalog.
    std::vector<Problem> validate(const Document& doc) const { return strand::validate(doc, *catalog_); }
    // Validates, compiles and adds an Event. If the document is enabled, the Event is enabled now,
    // which fires its on-start Triggers. Throws StrandError invalid-document (with the problems).
    // localScope keys the Event's local variables (by default its owner).
    std::shared_ptr<EventInstance> load(const Document& doc, const Object& owner = {}, const Object& localScope = {});
    std::shared_ptr<EventInstance> load(const Json& doc, const Object& owner = {}, const Object& localScope = {});
    std::shared_ptr<EventInstance> load(std::string_view text, const Object& owner = {}, const Object& localScope = {});
    // Destroys an Event: cancels its runs with reason destroyed and removes it.
    void unload(const std::shared_ptr<EventInstance>& ev);
    // Delivers a command to every loaded Event, in load order.
    void sendCommand(const std::string& command, const Object& target = {}, std::shared_ptr<const Params> params = nullptr);
    // Advances the clocks, resumes the runs suspended before this tick in start order, fires
    // on-change Triggers for variables changed since the last tick, fires on-tick Triggers, then
    // notifies ticked listeners (execution §2).
    void tick(double dt, std::optional<double> realDt = std::nullopt);

    using EventMatch = std::function<bool(EventInstance&, const CompiledNode& trigger)>;
    // Fires a Trigger type on every loaded Event. match chooses which Triggers fire (empty: all);
    // args builds each run's arguments. Returns how many Triggers fired.
    int fireAll(std::string_view triggerType, const EventMatch& match, const std::function<Args(EventInstance&)>& args);

    // The engine object a reference names (nullptr: self) for an Event and run arguments.
    Object resolveObject(const EventInstance& ev, const Args& args, const Reference* reference) const;
    std::string nameOf(const Object& obj) const;

    // The Host's instance of a module service (an inventory, a tween list…), created on first use.
    // Each Host has its own, so state never leaks between Hosts.
    template <typename T>
    T& service(const std::string& key, const std::function<std::shared_ptr<T>(Host&)>& create) {
        auto it = services_.find(key);
        if (it == services_.end()) {
            std::shared_ptr<T> made = create(*this);
            if (!made) throw std::logic_error("the service factory returned nothing for " + key);
            it = services_.emplace(key, std::static_pointer_cast<void>(made)).first;
        }
        return *static_cast<T*>(it->second.get());
    }
    template <typename T> T* tryService(const std::string& key) {
        auto it = services_.find(key);
        return it == services_.end() ? nullptr : static_cast<T*>(it->second.get());
    }

    // For runs and Events.
    void emit(TraceEvent e, const EventInstance& ev);
    void raiseNodeException(Run& run, const std::string& message);

private:
    friend class Run;
    friend class EventInstance;
    struct Change {
        Scope scope;
        std::string name;
        Object owner;
        Value previous, value;
        long long loadLimit;
    };
    template <typename F> struct Listener {
        int id;
        F fn;
    };

    const Catalog* catalog_;
    Variables variables_;
    std::vector<std::shared_ptr<EventInstance>> events_;
    double time_ = 0, realTime_ = 0;
    long long frame_ = 0;
    long long runSeq_ = 0, loadSeq_ = 0;
    int nextListener_ = 0;
    std::vector<Change> pendingChanges_;
    std::map<std::string, std::shared_ptr<void>> services_;
    std::vector<Listener<std::function<void(Run&, const std::string&)>>> nodeException_;
    std::vector<Listener<std::function<void(Run&)>>> runFailed_, runEnded_;
    std::vector<Listener<std::function<void(double)>>> ticked_;

    long long nextRunSeq() { return ++runSeq_; }
    void onVariableChanged(Scope scope, const std::string& name, const Object& owner, const Value& previous, const Value& value);
    void dispatchChanges();
};

} // namespace strand
