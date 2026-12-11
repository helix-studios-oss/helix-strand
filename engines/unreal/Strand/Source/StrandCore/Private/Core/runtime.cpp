// Strand for C++: the runtime.
#include "strand/runtime.hpp"

#include <algorithm>
#include <cmath>
#include <exception>

namespace strand {

void fail(const std::string& code, const std::string& message) { throw StrandError(code, message.empty() ? code : message); }

const Value* Args::param(std::string_view name) const {
    if (!params) return nullptr;
    auto it = params->find(name);
    return it == params->end() ? nullptr : &it->second;
}

const char* scopeName(Scope scope) { return scope == Scope::Global ? "global" : "local"; }

Scope parseScope(std::string_view scope) {
    if (scope == "global") return Scope::Global;
    if (scope == "local") return Scope::Local;
    fail("invalid-value", "unknown scope " + std::string(scope));
}

const char* runStatusName(RunStatus status) {
    switch (status) {
    case RunStatus::Running: return "running";
    case RunStatus::Completed: return "completed";
    case RunStatus::Stopped: return "stopped";
    case RunStatus::Canceled: return "canceled";
    case RunStatus::Error: return "error";
    }
    return "running";
}

// ---------------------------------------------------------------------------------------------
// Variables

const Variables::Store* Variables::find(Scope scope, const Object& owner) const {
    if (scope == Scope::Global) return &global_;
    if (owner.empty()) return &ownerless_;
    auto it = locals_.find(owner);
    return it == locals_.end() ? nullptr : &it->second;
}

Variables::Store& Variables::storeFor(Scope scope, const Object& owner) {
    if (scope == Scope::Global) return global_;
    if (owner.empty()) return ownerless_;
    return locals_[owner];
}

void Variables::set(Scope scope, const std::string& name, const Value& value, const Object& owner) {
    Store& store = storeFor(scope, owner);
    auto it = store.find(name);
    std::optional<Value> current;
    if (it != store.end()) {
        current = it->second;
        if (current->typeName() != value.typeName())
            fail("type-mismatch", std::string(scopeName(scope)) + "." + name + " is " + current->typeName() + ", not " + value.typeName());
        it->second = value;
    } else {
        store.emplace(name, value);
    }
    if (!current || !current->equals(value)) {
        Value previous = current ? *current : Value();
        auto listeners = listeners_;
        for (auto& fn : listeners) fn(scope, name, owner, previous, value);
    }
}

std::optional<Value> Variables::tryGet(Scope scope, std::string_view name, const Object& owner) const {
    const Store* store = find(scope, owner);
    if (store == nullptr) return std::nullopt;
    auto it = store->find(name);
    if (it == store->end()) return std::nullopt;
    return it->second;
}

Value Variables::get(Scope scope, std::string_view name, const Object& owner) const {
    auto v = tryGet(scope, name, owner);
    if (!v) fail("undefined-variable", std::string(scopeName(scope)) + "." + std::string(name));
    return *v;
}

bool Variables::remove(Scope scope, std::string_view name, const Object& owner) {
    const Store* found = find(scope, owner);
    if (found == nullptr) return false;
    Store& store = storeFor(scope, owner);
    auto it = store.find(name);
    if (it == store.end()) return false;
    store.erase(it);
    return true;
}

Variables::Store Variables::snapshot(Scope scope, const Object& owner) const {
    const Store* store = find(scope, owner);
    return store == nullptr ? Store() : *store;
}

void Variables::forgetOwner(const Object& owner) { locals_.erase(owner); }

// ---------------------------------------------------------------------------------------------
// Trace events

Json TraceEvent::toJson() const {
    Json o = Json::object();
    o.set("ev", Json(ev));
    if (run) o.set("run", Json(*run));
    if (path) o.set("path", Json(*path));
    if (type) o.set("type", Json(*type));
    if (ok) o.set("ok", Json(*ok));
    if (jump) o.set("jump", Json(*jump));
    if (status) o.set("status", Json(*status));
    if (reason) o.set("reason", Json(*reason));
    if (text) o.set("text", Json(*text));
    if (level) o.set("level", Json(*level));
    o.set("t", Json(t));
    o.set("f", Json(f));
    return o;
}

// ---------------------------------------------------------------------------------------------
// Contexts

namespace {

bool fits(const Value& v, const ParamDesc& p) {
    const std::string& t = p.type;
    if (t == "number" || t == "integer") return v.isNumber();
    if (t == "string") return v.isText();
    if (t == "bool") return v.isBool();
    if (t == "enum") {
        if (!v.isText()) return false;
        for (const auto& allowed : p.values)
            if (allowed == v.text()) return true;
        return false;
    }
    if (t == "values") return v.isList() || v.isVector();
    if (t == "vector2") return v.isVector() && v.components().size() == 2;
    if (t == "vector3") return v.isVector() && v.components().size() == 3;
    if (t == "color") return v.isText() && isColor(v.text());
    if (t == "object" || t == "asset") return v.isNull() || v.isReference();
    return true;
}

} // namespace

NodeContext::NodeContext(Run& r, const CompiledNode& n)
    : run(r), host(r.host()), event(r.event()), args(r.args()), node(n) {}

NodeContext::~NodeContext() = default;

double NodeContext::now(std::string_view clock) const { return clock == "real" ? host.realTime() : host.time(); }

Value NodeContext::read(std::string_view name) {
    int i = node.desc->indexOf(name);
    if (i < 0) throw std::logic_error(node.desc->id + " has no parameter '" + std::string(name) + "'");
    const ParamDesc& p = node.desc->params[static_cast<std::size_t>(i)];
    Value v = run.evaluate(node.param(static_cast<std::size_t>(i)));
    if (!fits(v, p)) mismatch(name, p.type, v);
    return v;
}

void NodeContext::mismatch(std::string_view name, const std::string& expected, const Value& v) {
    fail("invalid-value", node.desc->id + "." + std::string(name) + ": expected " + expected + ", got " + v.typeName());
}

Value NodeContext::any(std::string_view name) { return read(name); }

double NodeContext::number(std::string_view name) {
    Value v = read(name);
    if (!v.isNumber()) mismatch(name, "number", v);
    return v.number();
}

long long NodeContext::integer(std::string_view name) {
    double d = number(name);
    if (std::isnan(d)) return 0;
    double t = std::trunc(d);
    if (t >= 9.2e18) return (std::numeric_limits<long long>::max)();
    if (t <= -9.2e18) return (std::numeric_limits<long long>::min)();
    return static_cast<long long>(t);
}

std::string NodeContext::text(std::string_view name) {
    Value v = read(name);
    if (!v.isText()) mismatch(name, "string", v);
    return v.text();
}

bool NodeContext::boolean(std::string_view name) {
    Value v = read(name);
    if (!v.isBool()) mismatch(name, "bool", v);
    return v.boolean();
}

std::vector<double> NodeContext::vector(std::string_view name) {
    Value v = read(name);
    if (!v.isVector()) mismatch(name, "vector", v);
    return v.components();
}

std::optional<Reference> NodeContext::reference(std::string_view name) {
    Value v = read(name);
    if (v.isNull()) return std::nullopt;
    if (!v.isReference()) mismatch(name, "reference", v);
    return v.reference();
}

Object NodeContext::resolveObject(std::string_view name) {
    auto r = reference(name);
    return host.resolveObject(event, args, r ? &*r : nullptr);
}

Object NodeContext::requireObject(std::string_view name) {
    auto r = reference(name);
    Object found = host.resolveObject(event, args, r ? &*r : nullptr);
    if (found) return found;
    std::string path = r ? r->path : "self";
    std::string what;
    if (path == "target") what = "this run has no Target object";
    else if (path == "self") what = "this Event has no owner object";
    else what = "object '" + path + "' was not found";
    fail("invalid-value", node.desc->title + ": " + what);
}

std::vector<Value> NodeContext::values(std::string_view name) {
    Value v = read(name);
    if (v.isList()) return v.items();
    if (v.isVector()) {
        std::vector<Value> items;
        for (double c : v.components()) items.emplace_back(c);
        return items;
    }
    mismatch(name, "values", v);
}

const NodeList& NodeContext::nodeList(std::string_view name, const char* expected) {
    int i = node.desc->indexOf(name);
    if (i < 0) throw std::logic_error(node.desc->id + " has no parameter '" + std::string(name) + "'");
    if (node.desc->params[static_cast<std::size_t>(i)].type != expected)
        throw std::logic_error(node.desc->id + "." + std::string(name) + " is not a " + expected + " list");
    return node.param(static_cast<std::size_t>(i)).nodes;
}

bool NodeContext::checkAll(std::string_view name) { return run.checkAll(nodeList(name, "conditions")); }

bool NodeContext::checkAny(std::string_view name) {
    for (const auto& c : nodeList(name, "conditions"))
        if (run.checkOne(*c)) return true;
    return false;
}

int NodeContext::childCount(std::string_view name) { return static_cast<int>(nodeList(name, "instructions").size()); }

NodeContext& NodeContext::child(std::string_view name, int index) {
    const NodeList& nodes = nodeList(name, "instructions");
    if (index < 0 || static_cast<std::size_t>(index) >= nodes.size()) throw std::out_of_range("child: index out of range");
    child_ = std::make_unique<NodeContext>(run, *nodes[static_cast<std::size_t>(index)]);
    return *child_;
}

void InstructionContext::log(const std::string& message, const std::string& level) {
    if (host.logHandler) host.logHandler(run, message, level);
    if (event.tracing()) {
        TraceEvent e;
        e.ev = "log";
        e.run = run.id();
        e.text = message;
        e.level = level;
        host.emit(std::move(e), event);
    }
}

// ---------------------------------------------------------------------------------------------
// Run

struct Run::Frame {
    const NodeList* list = nullptr;
    int pc = 0, start = 0, finish = 0;
    Result prev = Result::success();
    std::unique_ptr<Instruction> current;
    const CompiledNode* currentNode = nullptr;
    Frame* parent = nullptr;
    std::string paramName;
    std::string path; // cached; empty until needed
};

Run::Run(std::shared_ptr<EventInstance> ev, int id, Args args, long long seq)
    : event_(std::move(ev)), host_(&event_->host()), id_(id), args_(std::move(args)), seq_(seq) {
    auto frame = std::make_unique<Frame>();
    frame->list = &event_->compiled().instructions;
    frame->finish = static_cast<int>(frame->list->size());
    stack_.push_back(std::move(frame));
}

Run::~Run() = default;

std::string Run::framePath(Frame& frame) {
    if (frame.path.empty()) {
        if (frame.parent == nullptr) frame.path = "instructions";
        else frame.path = framePath(*frame.parent) + "/" + std::to_string(frame.parent->pc) + "/" + frame.paramName;
    }
    return frame.path;
}

std::string Run::currentPath(Frame& frame) { return framePath(frame) + "/" + std::to_string(frame.pc); }

void Run::resume() {
    if (!active_ || heldAt_.empty()) return;
    heldAt_.clear();
    passBreak_ = true;
    suspendedFrame_ = host_->frame();
}

void Run::stepBudget() {
    budget_--;
    if (budget_ < 0) fail("budget-exceeded");
}

void Run::emitPath(const char* kind, const std::string& path) {
    TraceEvent e;
    e.ev = kind;
    e.run = id_;
    e.path = path;
    host_->emit(std::move(e), *event_);
}

void Run::drive(bool resume) {
    auto keepAlive = shared_from_this();
    budget_ = kBudget;
    try {
        driveBody(resume);
    } catch (const StrandError& e) {
        noteError(e.what());
        finish(RunStatus::Error, e.code());
    } catch (const std::exception& e) {
        noteError(e.what());
        host_->raiseNodeException(*this, e.what());
        finish(RunStatus::Error, "exception");
    }
}

void Run::driveBody(bool resume) {
    if (resume) {
        Frame& frame = *stack_.back();
        suspendedFrame_ = (std::numeric_limits<long long>::max)();
        if (frame.current) { // else it was held before a node: start that node now
            InstructionContext ctx(*this, *frame.currentNode, frame.prev);
            Step step = frame.current->tick(ctx);
            if (!handle(frame, step)) return;
        }
    }
    while (active_) {
        Frame& frame = *stack_.back();
        if (frame.current) return; // suspended
        if (frame.pc < frame.start || frame.pc >= frame.finish) {
            if (!popFrame(Outcome::Done)) return;
            continue;
        }
        const CompiledNode& node = *(*frame.list)[static_cast<std::size_t>(frame.pc)];
        if (!node.enabled) {
            if (event_->tracing()) emitPath("skip", currentPath(frame));
            frame.prev = Result{frame.prev.ok, Jump::Next};
            frame.pc++;
            continue;
        }
        if (host_->breakHandler && !passBreak_ && host_->breakHandler(*this, currentPath(frame), node)) {
            heldAt_ = currentPath(frame);
            return;
        }
        passBreak_ = false;
        stepBudget();
        frame.currentNode = &node;
        frame.current = node.desc->instruction();
        if (event_->tracing()) {
            TraceEvent e;
            e.ev = "enter";
            e.run = id_;
            e.path = currentPath(frame);
            e.type = node.desc->id;
            host_->emit(std::move(e), *event_);
        }
        InstructionContext ctx(*this, node, frame.prev);
        Step step = frame.current->enter(ctx);
        if (!handle(frame, step)) return;
    }
}

bool Run::handle(Frame& frame, const Step& step) {
    if (!active_) return false;
    if (step.kind == Step::Kind::Running) {
        suspendedFrame_ = host_->frame();
        return false;
    }
    if (step.kind == Step::Kind::Push) {
        const CompiledNode& owner = *frame.currentNode;
        int index = owner.desc->indexOf(step.list);
        if (index < 0 || owner.desc->params[static_cast<std::size_t>(index)].type != "instructions")
            throw std::logic_error(owner.desc->id + " pushed '" + step.list + "', which is not an instructions parameter");
        const NodeList& nodes = owner.param(static_cast<std::size_t>(index)).nodes;
        auto child = std::make_unique<Frame>();
        child->list = &nodes;
        child->parent = &frame;
        child->paramName = step.list;
        if (step.index < 0) {
            child->start = 0;
            child->finish = static_cast<int>(nodes.size());
        } else if (static_cast<std::size_t>(step.index) < nodes.size()) {
            child->start = step.index;
            child->finish = step.index + 1;
        } else {
            throw std::logic_error(owner.desc->id + " pushed node " + std::to_string(step.index) + " of '" + step.list + "', which has " +
                                   std::to_string(nodes.size()));
        }
        child->pc = child->start;
        stack_.push_back(std::move(child));
        return true;
    }

    const Result result = step.result;
    if (event_->tracing()) {
        TraceEvent e;
        e.ev = "exit";
        e.run = id_;
        e.path = currentPath(frame);
        e.ok = result.ok;
        e.jump = jumpName(result.jump);
        host_->emit(std::move(e), *event_);
    }
    // The node may still be on the call stack (a child that returned); keep it until we leave.
    std::unique_ptr<Instruction> done = std::move(frame.current);
    frame.currentNode = nullptr;
    frame.prev = result;
    switch (result.jump) {
    case Jump::Next: frame.pc++; return true;
    case Jump::Restart:
        frame.pc = frame.start;
        frame.prev = Result::success();
        return true;
    case Jump::Exit: return popFrame(Outcome::Done);
    case Jump::Break: return popFrame(Outcome::Break);
    case Jump::Continue: return popFrame(Outcome::Continue);
    case Jump::Stop: return popFrame(Outcome::Stop);
    }
    return true;
}

bool Run::popFrame(Outcome outcome) {
    std::unique_ptr<Frame> frame = std::move(stack_.back());
    stack_.pop_back();
    if (stack_.empty()) {
        retired_.push_back(std::move(frame));
        finish(outcome == Outcome::Stop ? RunStatus::Stopped : RunStatus::Completed, "");
        return false;
    }
    bool childOk = frame->prev.ok;
    Frame& parent = *stack_.back();
    stepBudget();
    InstructionContext ctx(*this, *parent.currentNode, parent.prev, childOk);
    Step step = parent.current->child(ctx, outcome);
    return handle(parent, step);
}

void Run::noteError(const std::string& message) {
    // The innermost node that started and has not finished is the one that failed.
    for (auto it = stack_.rbegin(); it != stack_.rend() && errorAt_.empty(); ++it)
        if ((*it)->current) errorAt_ = currentPath(**it);
    errorMessage_ = message;
}

std::vector<std::string> Run::activePaths() const {
    std::vector<std::string> paths;
    for (const auto& frame : stack_)
        if (frame->current) paths.push_back(currentPath(*frame));
    return paths;
}

void Run::cancel(const std::string& reason) {
    if (!active_) return;
    auto keepAlive = shared_from_this();
    for (auto it = stack_.rbegin(); it != stack_.rend(); ++it) {
        Frame& frame = **it;
        if (!frame.current) continue;
        try {
            InstructionContext ctx(*this, *frame.currentNode, frame.prev);
            frame.current->cancel(ctx);
        } catch (const std::exception& e) {
            host_->raiseNodeException(*this, e.what());
        }
        if (event_->tracing()) emitPath("cancel", currentPath(frame));
    }
    finish(RunStatus::Canceled, reason);
}

void Run::finish(RunStatus status, const std::string& reason) {
    if (!active_) return;
    auto keepAlive = shared_from_this();
    active_ = false;
    status_ = status;
    reason_ = reason;
    heldAt_.clear();
    if (event_->tracing()) {
        TraceEvent e;
        e.ev = "run-end";
        e.run = id_;
        e.status = runStatusName(status);
        if (!reason.empty()) e.reason = reason;
        host_->emit(std::move(e), *event_);
    }
    for (auto& frame : stack_) retired_.push_back(std::move(frame));
    stack_.clear();
    if (status == RunStatus::Error) {
        auto listeners = host_->runFailed_;
        for (auto& l : listeners) l.fn(*this);
    }
    event_->onRunEnded(*this);
    auto listeners = host_->runEnded_;
    for (auto& l : listeners) l.fn(*this);
}

Value Run::evaluate(const ParamValue& pv) {
    switch (pv.kind) {
    case ParamValue::Kind::Literal: return pv.value;
    case ParamValue::Kind::Signal: {
        NodeContext ctx(*this, *pv.node);
        return pv.node->desc->signal(ctx);
    }
    case ParamValue::Kind::List: {
        std::vector<Value> items;
        items.reserve(pv.items.size());
        for (const auto& item : pv.items) items.push_back(evaluate(item));
        return Value::list(std::move(items));
    }
    case ParamValue::Kind::Nodes: break;
    }
    throw std::logic_error("a node list is not a value");
}

bool Run::checkAll(const NodeList& conditions) {
    for (const auto& c : conditions)
        if (!checkOne(*c)) return false;
    return true;
}

bool Run::checkOne(const CompiledNode& condition) {
    if (!condition.enabled) return true;
    NodeContext ctx(*this, condition);
    bool result = condition.desc->condition(ctx);
    if (condition.negate) result = !result;
    if (host_->traceConditions && event_->tracing()) {
        TraceEvent e;
        e.ev = "check";
        e.run = id_;
        e.path = event_->compiled().pathOf(&condition);
        e.type = condition.desc->id;
        e.ok = result;
        host_->emit(std::move(e), *event_);
    }
    return result;
}

// ---------------------------------------------------------------------------------------------
// EventInstance

EventInstance::EventInstance(Host& host, std::shared_ptr<const CompiledEvent> compiled, Object owner, Object localScope)
    : host_(&host), compiled_(std::move(compiled)), owner_(std::move(owner)), localScope_(std::move(localScope)) {
    if (localScope_.empty()) localScope_ = owner_;
    policy_ = compiled_->document.reentry.policy;
    limit_ = effectiveLimit(compiled_->document.reentry);
}

bool EventInstance::tracing() const { return host_->tracer && (host_->traceAllEvents || traced); }

void EventInstance::enable() {
    if (enabled_ || destroyed_) return;
    enabled_ = true;
    if (!started_) {
        started_ = true;
        fire(ids::kOnStart, Args());
    }
}

void EventInstance::disable() { shutdown("disabled"); }

void EventInstance::stop() {
    queue_.clear();
    cancelAll("stopped");
}

void EventInstance::destroy() {
    shutdown("destroyed");
    destroyed_ = true;
}

void EventInstance::shutdown(const std::string& reason) {
    if (!enabled_) return;
    enabled_ = false;
    queue_.clear();
    cancelAll(reason);
}

void EventInstance::cancelAll(const std::string& reason) {
    if (runs_.empty()) return;
    auto copy = runs_;
    for (auto& run : copy) run->cancel(reason);
}

int EventInstance::fire(std::string_view triggerType, const Args& args, const TriggerMatch& match) {
    if (!enabled_) return 0;
    auto keepAlive = shared_from_this();
    auto compiled = compiled_;
    int fired = 0;
    for (const auto& trigger : compiled->triggers) {
        if (!trigger->enabled || trigger->desc->id != triggerType) continue;
        if (match && !match(*trigger)) continue;
        fired++;
        if (args.source.empty() && !owner_.empty()) request(Args(owner_, args.target, args.params));
        else request(args);
    }
    return fired;
}

bool EventInstance::listens(std::string_view triggerType) const {
    for (const auto& trigger : compiled_->triggers)
        if (trigger->enabled && trigger->desc->id == triggerType) return true;
    return false;
}

int EventInstance::sendCommand(const std::string& command, const Object& target, std::shared_ptr<const Params> params) {
    return fire(ids::kOnCommand, Args(owner_, target, std::move(params)), [&command](const CompiledNode& t) {
        auto v = t.literal("command");
        return v && v->isText() && v->text() == command;
    });
}

void EventInstance::trace(const char* kind) {
    if (!tracing()) return;
    TraceEvent e;
    e.ev = kind;
    if (std::string(kind) == "request-dropped") e.reason = "busy";
    host_->emit(std::move(e), *this);
}

void EventInstance::request(const Args& args) {
    if (!enabled_) return;
    if (policy_ == "ignore") {
        if (!runs_.empty()) {
            trace("request-dropped");
            return;
        }
    } else if (policy_ == "restart") {
        cancelAll("restart");
    } else if (policy_ == "queue") {
        if (!runs_.empty()) {
            if (static_cast<int>(queue_.size()) < limit_) {
                queue_.push_back(args);
                trace("request-queued");
            } else {
                trace("request-dropped");
            }
            return;
        }
    } else if (policy_ == "parallel") {
        if (static_cast<int>(runs_.size()) >= limit_) {
            trace("request-dropped");
            return;
        }
    }
    start(args);
}

void EventInstance::start(const Args& args) {
    runNumber_++;
    auto run = std::make_shared<Run>(shared_from_this(), runNumber_, args, host_->nextRunSeq());
    runs_.push_back(run);
    if (tracing()) {
        TraceEvent e;
        e.ev = "run-start";
        e.run = run->id();
        host_->emit(std::move(e), *this);
    }
    run->drive(false);
}

void EventInstance::onRunEnded(Run& run) {
    for (auto it = runs_.begin(); it != runs_.end(); ++it) {
        if (it->get() == &run) {
            runs_.erase(it);
            break;
        }
    }
    if (policy_ == "queue" && enabled_ && !queue_.empty() && runs_.empty()) {
        Args next = queue_.front();
        queue_.erase(queue_.begin());
        start(next);
    }
}

// ---------------------------------------------------------------------------------------------
// Host

Host::Host(const Catalog& catalog) : catalog_(&catalog) {
    variables_.onChanged([this](Scope scope, const std::string& name, const Object& owner, const Value& previous, const Value& value) {
        onVariableChanged(scope, name, owner, previous, value);
    });
}

Host::~Host() {
    // Runs and Events point back at the Host: end them first.
    auto events = events_;
    for (auto& ev : events) ev->destroy();
    events_.clear();
}

int Host::onNodeException(std::function<void(Run&, const std::string&)> fn) {
    nodeException_.push_back({++nextListener_, std::move(fn)});
    return nextListener_;
}
int Host::onRunFailed(std::function<void(Run&)> fn) {
    runFailed_.push_back({++nextListener_, std::move(fn)});
    return nextListener_;
}
int Host::onRunEnded(std::function<void(Run&)> fn) {
    runEnded_.push_back({++nextListener_, std::move(fn)});
    return nextListener_;
}
int Host::onTicked(std::function<void(double)> fn) {
    ticked_.push_back({++nextListener_, std::move(fn)});
    return nextListener_;
}

void Host::off(int id) {
    auto drop = [id](auto& list) {
        list.erase(std::remove_if(list.begin(), list.end(), [id](const auto& l) { return l.id == id; }), list.end());
    };
    drop(nodeException_);
    drop(runFailed_);
    drop(runEnded_);
    drop(ticked_);
}

void Host::raiseNodeException(Run& run, const std::string& message) {
    auto listeners = nodeException_;
    for (auto& l : listeners) l.fn(run, message);
}

void Host::emit(TraceEvent e, const EventInstance& ev) {
    if (!tracer) return;
    e.t = time_;
    e.f = frame_;
    tracer(e, ev);
}

void Host::onVariableChanged(Scope scope, const std::string& name, const Object& owner, const Value& previous, const Value& value) {
    Object key = scope == Scope::Global ? Object() : owner;
    for (auto& p : pendingChanges_) {
        if (p.scope == scope && p.name == name && p.owner == key) {
            p.value = value;
            p.loadLimit = loadSeq_;
            return;
        }
    }
    pendingChanges_.push_back(Change{scope, name, key, previous, value, loadSeq_});
}

void Host::dispatchChanges() {
    if (pendingChanges_.empty()) return;
    auto changes = std::move(pendingChanges_);
    pendingChanges_.clear();
    auto events = events_;
    for (const auto& change : changes) {
        if (change.previous.equals(change.value)) continue;
        auto params = std::make_shared<Params>();
        params->emplace("value", change.value);
        params->emplace("previous", change.previous);
        Args args(Object(), Object(), params);
        const char* scope = scopeName(change.scope);
        auto match = [&change, scope](const CompiledNode& t) {
            auto s = t.literal("scope");
            auto n = t.literal("name");
            return s && n && s->toText() == scope && n->toText() == change.name;
        };
        for (auto& ev : events) {
            if (ev->loadSeq_ <= change.loadLimit && !ev->destroyed() && (change.scope != Scope::Local || ev->localScope() == change.owner))
                ev->fire(ids::kOnChange, args, match);
        }
    }
}

Object Host::resolveObject(const EventInstance& ev, const Args& args, const Reference* reference) const {
    if (objectResolver) return objectResolver(ev, args, reference);
    std::string path = reference != nullptr ? reference->path : "self";
    if (path == "self") return ev.owner();
    if (path == "target") return args.target;
    return Object();
}

std::string Host::nameOf(const Object& obj) const {
    if (obj.empty()) return "nothing";
    if (objectNamer) return objectNamer(obj);
    return obj.name().empty() ? "object" : obj.name();
}

int Host::fireAll(std::string_view triggerType, const EventMatch& match, const std::function<Args(EventInstance&)>& args) {
    auto events = events_;
    int fired = 0;
    for (auto& ev : events) {
        if (!ev->enabled() || ev->destroyed() || !ev->listens(triggerType)) continue;
        EventInstance::TriggerMatch m;
        if (match) m = [&match, &ev](const CompiledNode& t) { return match(*ev, t); };
        fired += ev->fire(triggerType, args(*ev), m);
    }
    return fired;
}

std::shared_ptr<EventInstance> Host::load(std::string_view text, const Object& owner, const Object& localScope) {
    return load(readDocument(text), owner, localScope);
}

std::shared_ptr<EventInstance> Host::load(const Json& doc, const Object& owner, const Object& localScope) {
    return load(readDocument(doc), owner, localScope);
}

std::shared_ptr<EventInstance> Host::load(const Document& doc, const Object& owner, const Object& localScope) {
    std::vector<Problem> problems;
    auto compiled = compile(doc, *catalog_, &problems);
    if (!compiled) {
        std::string message = "Invalid Event document:";
        for (const auto& p : problems) message += "\n" + p.path + ": " + p.code + ": " + p.message;
        StrandError error("invalid-document", message);
        error.problems = problems;
        throw error;
    }
    auto ev = std::make_shared<EventInstance>(*this, compiled, owner, localScope);
    ev->loadSeq_ = ++loadSeq_;
    events_.push_back(ev);
    if (compiled->document.enabled) ev->enable();
    return ev;
}

void Host::unload(const std::shared_ptr<EventInstance>& ev) {
    if (!ev) return;
    auto keep = ev;
    keep->destroy();
    events_.erase(std::remove(events_.begin(), events_.end(), keep), events_.end());
}

void Host::sendCommand(const std::string& command, const Object& target, std::shared_ptr<const Params> params) {
    auto events = events_;
    for (auto& ev : events) ev->sendCommand(command, target, params);
}

void Host::tick(double dt, std::optional<double> realDt) {
    if (!(dt >= 0)) throw std::invalid_argument("tick: delta time must be 0 or more");
    time_ += dt;
    realTime_ += realDt ? *realDt : dt;
    frame_++;

    std::vector<std::shared_ptr<Run>> resume;
    for (auto& ev : events_)
        for (auto& run : ev->runs_)
            if (run->suspendedFrame_ < frame_) resume.push_back(run);
    std::stable_sort(resume.begin(), resume.end(), [](const auto& a, const auto& b) { return a->seq() < b->seq(); });
    for (auto& run : resume)
        if (run->active()) run->drive(true);

    dispatchChanges();

    auto events = events_;
    for (auto& ev : events) ev->fire(ids::kOnTick, Args());

    auto listeners = ticked_;
    for (auto& l : listeners) l.fn(dt);
}

} // namespace strand
