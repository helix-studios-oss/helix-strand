// Strand for C++: node catalogs.
#include "strand/catalog.hpp"

#include <stdexcept>

#include "strand/compiler.hpp"

namespace strand {

const char* jumpName(Jump jump) {
    switch (jump) {
    case Jump::Next: return "next";
    case Jump::Restart: return "restart";
    case Jump::Exit: return "exit";
    case Jump::Break: return "break";
    case Jump::Continue: return "continue";
    case Jump::Stop: return "stop";
    }
    return "next";
}

const char* outcomeName(Outcome outcome) {
    switch (outcome) {
    case Outcome::Done: return "done";
    case Outcome::Break: return "break";
    case Outcome::Continue: return "continue";
    case Outcome::Stop: return "stop";
    }
    return "done";
}

Step Step::pushOne(std::string param, int index) {
    if (index < 0) throw std::invalid_argument("Step::pushOne: index must be 0 or more");
    return Step{Kind::Push, Result::success(), std::move(param), index};
}

Step Step::propagate(Outcome outcome) {
    switch (outcome) {
    case Outcome::Done: return next();
    case Outcome::Break: return jumpTo(Jump::Break);
    case Outcome::Continue: return jumpTo(Jump::Continue);
    case Outcome::Stop: return jumpTo(Jump::Stop);
    }
    return next();
}

Step Instruction::tick(InstructionContext&) { throw std::logic_error("this Instruction suspended but has no tick"); }
Step Instruction::child(InstructionContext&, Outcome outcome) { return Step::propagate(outcome); }
void Instruction::cancel(InstructionContext&) {}

namespace {

class FunctionInstruction : public Instruction {
public:
    FunctionInstruction(const StepFn* enterFn, const StepFn* tickFn) : enterFn_(enterFn), tickFn_(tickFn) {}
    Step enter(InstructionContext& ctx) override { return (*enterFn_)(ctx); }
    Step tick(InstructionContext& ctx) override {
        if (tickFn_ == nullptr || !*tickFn_) return Instruction::tick(ctx);
        return (*tickFn_)(ctx);
    }

private:
    const StepFn* enterFn_;
    const StepFn* tickFn_;
};

bool isNamePart(std::string_view part) {
    if (part.empty() || part[0] < 'a' || part[0] > 'z') return false;
    for (char c : part) {
        bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-';
        if (!ok) return false;
    }
    return true;
}

std::optional<std::string> optionalText(const Json& j, std::string_view key) {
    const Json* v = j.find(key);
    if (v != nullptr && v->isString()) return v->asString();
    return std::nullopt;
}

} // namespace

InstructionFactory instructionOf(StepFn enter, StepFn tick) {
    auto fns = std::make_shared<std::pair<StepFn, StepFn>>(std::move(enter), std::move(tick));
    return [fns]() -> std::unique_ptr<Instruction> { return std::make_unique<FunctionInstruction>(&fns->first, &fns->second); };
}

int NodeDesc::indexOf(std::string_view name) const {
    auto it = index_.find(name);
    return it == index_.end() ? -1 : it->second;
}

const ParamDesc* NodeDesc::param(std::string_view name) const {
    int i = indexOf(name);
    return i < 0 ? nullptr : &params[static_cast<std::size_t>(i)];
}

bool Catalog::isNodeId(std::string_view id) {
    auto at = id.rfind('@');
    if (at == std::string_view::npos || at == 0 || at + 1 >= id.size()) return false;
    for (std::size_t i = at + 1; i < id.size(); i++)
        if (id[i] < '0' || id[i] > '9') return false;
    std::string_view name = id.substr(0, at);
    int parts = 0;
    std::size_t start = 0;
    for (;;) {
        auto dot = name.find('.', start);
        std::string_view part = name.substr(start, dot == std::string_view::npos ? std::string_view::npos : dot - start);
        if (!isNamePart(part)) return false;
        parts++;
        if (dot == std::string_view::npos) break;
        start = dot + 1;
    }
    return parts >= 2;
}

bool Catalog::isParamType(std::string_view type) {
    static const char* const kTypes[] = {"any", "number", "integer", "string", "bool", "enum", "values", "instructions",
                                         "conditions", "vector2", "vector3", "color", "object", "asset"};
    for (const char* t : kTypes)
        if (type == t) return true;
    return false;
}

const NodeDesc& Catalog::add(NodeDesc desc) {
    if (!isNodeId(desc.id)) throw std::invalid_argument("invalid NodeId " + desc.id);
    if (desc.kind != "trigger" && desc.kind != "instruction" && desc.kind != "condition" && desc.kind != "signal")
        throw std::invalid_argument(desc.id + ": unknown kind " + desc.kind);
    if (byId_.find(desc.id) != byId_.end()) throw std::invalid_argument("duplicate node " + desc.id);
    desc.index_.clear();
    for (std::size_t i = 0; i < desc.params.size(); i++) {
        auto& p = desc.params[i];
        if (!isParamType(p.type)) throw std::invalid_argument(desc.id + "." + p.name + ": unknown parameter type " + p.type);
        if (!desc.index_.emplace(p.name, static_cast<int>(i)).second) throw std::invalid_argument(desc.id + ": duplicate parameter " + p.name);
        if (p.type == "enum" && !p.required) {
            bool found = false;
            for (const auto& v : p.values)
                if (p.defaultValue.isString() && p.defaultValue.asString() == v) found = true;
            if (!found) throw std::invalid_argument(desc.id + "." + p.name + ": the default must be one of the values");
        }
        if (!p.required || p.type == "instructions" || p.type == "conditions" || p.type == "values") p.compiledDefault = defaultOf(p);
    }
    if (desc.kind == "instruction" && !desc.instruction) throw std::invalid_argument(desc.id + ": an instruction needs behaviour");
    if (desc.kind == "condition" && !desc.condition) throw std::invalid_argument(desc.id + ": a condition needs behaviour");
    if (desc.kind == "signal" && !desc.signal) throw std::invalid_argument(desc.id + ": a signal needs behaviour");
    if (desc.kind == "signal" && desc.returns.empty()) desc.returns = "any";
    auto owned = std::make_unique<NodeDesc>(std::move(desc));
    const NodeDesc* d = owned.get();
    byId_.emplace(d->id, std::move(owned));
    order_.push_back(d);
    return *d;
}

Catalog& Catalog::addFromJson(std::string_view text, const Behaviours& behaviours) {
    return addFromJson(Json::parse(text), behaviours);
}

Catalog& Catalog::addFromJson(const Json& data, const Behaviours& behaviours) {
    const Json* nodes = data.find("nodes");
    if (nodes == nullptr || !nodes->isArray()) throw std::invalid_argument("catalog data needs a nodes list");
    std::map<std::string, bool> seen;
    for (const auto& n : nodes->items()) {
        NodeDesc d;
        d.id = optionalText(n, "id").value_or("");
        auto b = behaviours.find(d.id);
        if (b == behaviours.end()) throw std::invalid_argument("no C++ behaviour for " + d.id);
        seen[d.id] = true;
        d.kind = optionalText(n, "kind").value_or("");
        d.title = optionalText(n, "title").value_or(d.id);
        d.description = optionalText(n, "description");
        d.icon = optionalText(n, "icon");
        d.summary = optionalText(n, "summary");
        d.returns = optionalText(n, "returns").value_or("any");
        if (const Json* params = n.find("params")) {
            for (const auto& pj : params->items()) {
                ParamDesc p;
                p.name = optionalText(pj, "name").value_or("");
                p.type = optionalText(pj, "type").value_or("");
                const Json* required = pj.find("required");
                p.required = required != nullptr && required->asBool();
                if (!p.required) {
                    const Json* def = pj.find("default");
                    if (def == nullptr) throw std::invalid_argument(d.id + "." + p.name + ": has neither a default nor required = true");
                    p.defaultValue = *def;
                }
                if (const Json* values = pj.find("values"))
                    for (const auto& v : values->items()) p.values.push_back(v.asString());
                p.description = optionalText(pj, "description");
                p.label = optionalText(pj, "label");
                p.hint = optionalText(pj, "hint");
                if (const Json* labels = pj.find("optionLabels"))
                    for (const auto& m : labels->members()) p.optionLabels.emplace_back(m.first, m.second.asString());
                d.params.push_back(std::move(p));
            }
        }
        d.instruction = b->second.instruction;
        d.condition = b->second.condition;
        d.signal = b->second.signal;
        add(std::move(d));
    }
    for (const auto& b : behaviours)
        if (seen.find(b.first) == seen.end()) throw std::invalid_argument("behaviour for " + b.first + ", which is not in the catalog data");
    return *this;
}

const NodeDesc* Catalog::get(std::string_view id, std::string_view kind) const {
    auto it = byId_.find(id);
    if (it == byId_.end()) return nullptr;
    if (!kind.empty() && it->second->kind != kind) return nullptr;
    return it->second.get();
}

Json Catalog::toJson(const std::string& engine, const std::string& package, const std::string& version) const {
    Json nodes = Json::array();
    for (const NodeDesc* d : order_) {
        Json n = Json::object({{"id", Json(d->id)}, {"kind", Json(d->kind)}, {"title", Json(d->title)}});
        if (d->description) n.set("description", Json(*d->description));
        if (d->icon) n.set("icon", Json(*d->icon));
        if (d->summary) n.set("summary", Json(*d->summary));
        if (d->kind == "signal") n.set("returns", Json(d->returns));
        Json params = Json::array();
        for (const auto& p : d->params) {
            Json pj = Json::object({{"name", Json(p.name)}, {"type", Json(p.type)}, {"required", Json(p.required)}});
            if (!p.required) pj.set("default", p.defaultValue);
            if (!p.values.empty() || p.type == "enum") {
                Json values = Json::array();
                for (const auto& v : p.values) values.push(Json(v));
                pj.set("values", values);
            }
            if (p.description) pj.set("description", Json(*p.description));
            if (p.label) pj.set("label", Json(*p.label));
            if (p.hint) pj.set("hint", Json(*p.hint));
            if (!p.optionLabels.empty()) {
                Json labels = Json::object();
                for (const auto& v : p.values)
                    for (const auto& l : p.optionLabels)
                        if (l.first == v) labels.set(l.first, Json(l.second));
                pj.set("optionLabels", labels);
            }
            params.push(pj);
        }
        n.set("params", params);
        nodes.push(n);
    }
    return Json::object({{"format", Json("strand.catalog/0")},
                         {"engine", Json(engine)},
                         {"package", Json(package)},
                         {"version", Json(version)},
                         {"nodes", nodes}});
}

} // namespace strand
