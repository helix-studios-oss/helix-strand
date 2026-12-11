// Strand for C++: Event documents, validation and compilation.
#include "strand/compiler.hpp"

#include <cmath>
#include <stdexcept>

namespace strand {

namespace {

std::optional<std::string> textOf(const Json& j, std::string_view key) {
    const Json* v = j.find(key);
    if (v != nullptr && v->isString()) return v->asString();
    return std::nullopt;
}

bool boolOf(const Json& j, std::string_view key, bool fallback) {
    const Json* v = j.find(key);
    if (v != nullptr && v->isBool()) return v->asBool();
    return fallback;
}

bool isPolicy(const std::optional<std::string>& p) {
    return p && (*p == "ignore" || *p == "restart" || *p == "queue" || *p == "parallel");
}

std::vector<NodeData> readList(const Json* j) {
    std::vector<NodeData> list;
    if (j != nullptr && j->isArray())
        for (const auto& item : j->items()) list.push_back(readNode(item));
    return list;
}

bool returnsCompatible(const std::string& returns, const std::string& type) {
    if (returns == "any" || type == "any") return true;
    if (type == "number" || type == "integer") return returns == "number";
    if (type == "enum") return returns == "string";
    return returns == type;
}

ParamValue literalOf(Value v) {
    ParamValue pv;
    pv.kind = ParamValue::Kind::Literal;
    pv.value = std::move(v);
    return pv;
}

} // namespace

NodeData readNode(const Json& j) {
    NodeData n;
    n.source = j;
    if (!j.isObject()) return n;
    n.type = textOf(j, "type").value_or("");
    if (const Json* p = j.find("params"))
        if (p->isObject()) n.params = p->members();
    n.key = textOf(j, "key");
    n.enabled = boolOf(j, "enabled", true);
    n.breakpoint = boolOf(j, "breakpoint", false);
    n.note = textOf(j, "note");
    n.negate = boolOf(j, "negate", false);
    return n;
}

Document readDocument(std::string_view text) { return readDocument(Json::parse(text)); }

Document readDocument(const Json& j) {
    if (!j.isObject()) throw std::invalid_argument("An Event document must be a JSON object");
    Document doc;
    doc.source = j;
    doc.id = textOf(j, "id").value_or("");
    doc.format = textOf(j, "format").value_or("");
    doc.name = textOf(j, "name");
    doc.note = textOf(j, "note");
    doc.enabled = boolOf(j, "enabled", true);
    doc.triggers = readList(j.find("triggers"));
    doc.instructions = readList(j.find("instructions"));
    if (const Json* r = j.find("reentry")) {
        if (r->isObject()) {
            auto policy = textOf(*r, "policy");
            doc.reentry.policy = isPolicy(policy) ? *policy : "ignore";
            const Json* limit = r->find("limit");
            if (limit != nullptr && limit->isNumber() && limit->asNumber() >= 1 && limit->asNumber() <= 2147483647.0)
                doc.reentry.limit = static_cast<int>(std::trunc(limit->asNumber()));
        }
    }
    return doc;
}

int effectiveLimit(const Reentry& reentry) {
    if (reentry.limit) return *reentry.limit;
    return reentry.policy == "parallel" ? 4 : 1;
}

std::shared_ptr<const ParamValue> defaultOf(const ParamDesc& param) {
    auto pv = std::make_shared<ParamValue>();
    if (param.type == "instructions" || param.type == "conditions") {
        pv->kind = ParamValue::Kind::Nodes;
    } else if (param.type == "values") {
        pv->kind = ParamValue::Kind::List;
    } else {
        auto v = Value::fromJson(param.defaultValue);
        if (!v) throw std::invalid_argument("defaults must be literals: " + param.name);
        pv->kind = ParamValue::Kind::Literal;
        pv->value = *v;
    }
    return pv;
}

const ParamValue& CompiledNode::param(std::size_t index) const {
    if (index < params.size() && params[index]) return *params[index];
    const ParamDesc& p = desc->params.at(index);
    if (!p.compiledDefault) throw std::logic_error("missing required parameter " + p.name);
    return *p.compiledDefault;
}

std::optional<Value> CompiledNode::literal(std::string_view name) const {
    int i = desc->indexOf(name);
    if (i < 0) return std::nullopt;
    const ParamValue& pv = param(static_cast<std::size_t>(i));
    if (pv.kind == ParamValue::Kind::Literal) return pv.value;
    return std::nullopt;
}

std::string CompiledEvent::pathOf(const CompiledNode* node) const {
    auto it = paths_.find(node);
    return it == paths_.end() ? std::string() : it->second;
}

struct Compilation {
    const Catalog& catalog;
    std::vector<Problem> problems;

    void add(std::string path, std::string code, std::string message) {
        problems.push_back(Problem{std::move(path), std::move(code), std::move(message)});
    }

    std::optional<ParamValue> invalid(const std::string& path, const std::string& type) {
        add(path, "invalid-value", "expected " + type);
        return std::nullopt;
    }

    std::shared_ptr<CompiledEvent> compileEvent(const Document& doc) {
        auto compiled = std::make_shared<CompiledEvent>();
        compiled->document = doc;
        if (doc.format != kEventFormat) add("format", "invalid-format", std::string("expected ") + kEventFormat);
        checkReentry(doc);
        compiled->triggers = compileList(doc.triggers, "trigger", "triggers");
        compiled->instructions = compileList(doc.instructions, "instruction", "instructions");
        return compiled;
    }

    void checkReentry(const Document& doc) {
        const Json* r = doc.source.find("reentry");
        if (r == nullptr || r->isNull()) return;
        std::optional<std::string> policy = r->isObject() ? textOf(*r, "policy") : std::nullopt;
        if (!isPolicy(policy)) add("reentry/policy", "invalid-value", "expected ignore, restart, queue or parallel");
        const Json* limit = r->isObject() ? r->find("limit") : nullptr;
        if (limit != nullptr) {
            bool ok = limit->isNumber() && limit->asNumber() >= 1 && limit->asNumber() <= 2147483647.0 &&
                      std::floor(limit->asNumber()) == limit->asNumber();
            if (!ok) add("reentry/limit", "invalid-value", "expected an integer of at least 1");
        }
    }

    NodeList compileList(const std::vector<NodeData>& list, const std::string& kind, const std::string& path) {
        NodeList result;
        for (std::size_t i = 0; i < list.size(); i++) {
            const NodeData& data = list[i];
            std::string p = path + "/" + std::to_string(i);
            const NodeDesc* desc = catalog.get(data.type, kind);
            if (desc == nullptr) {
                add(p, "unknown-node", "unknown " + kind + " " + data.type);
                continue;
            }
            auto node = std::make_shared<CompiledNode>();
            node->desc = desc;
            node->data = data;
            node->enabled = data.enabled;
            node->negate = data.negate;
            node->breakpoint = data.breakpoint;
            node->params = compileParams(*desc, data.params, p);
            result.push_back(std::move(node));
        }
        return result;
    }

    std::vector<std::optional<ParamValue>> compileParams(const NodeDesc& desc, const Json::Members& raw, const std::string& path) {
        std::vector<std::optional<ParamValue>> values(desc.params.size());
        std::map<std::string, bool> present;
        for (const auto& pair : raw) {
            const std::string& key = pair.first;
            const Json& v = pair.second;
            present[key] = true;
            if (key.compare(0, 2, "x-") == 0) continue;
            std::string p = path + "/" + key;
            int index = desc.indexOf(key);
            if (index < 0) {
                add(p, "unknown-parameter", "unknown parameter " + key);
                continue;
            }
            const ParamDesc& pdesc = desc.params[static_cast<std::size_t>(index)];
            if (pdesc.type == "instructions" || pdesc.type == "conditions") {
                if (!v.isArray()) {
                    add(p, "invalid-value", "expected a list of nodes");
                    continue;
                }
                std::vector<NodeData> nodes;
                for (const auto& item : v.items()) nodes.push_back(readNode(item));
                ParamValue pv;
                pv.kind = ParamValue::Kind::Nodes;
                pv.nodes = compileList(nodes, pdesc.type == "instructions" ? "instruction" : "condition", p);
                values[static_cast<std::size_t>(index)] = std::move(pv);
            } else {
                values[static_cast<std::size_t>(index)] = compileValue(v, pdesc.type, &pdesc, p);
            }
        }
        for (const auto& pdesc : desc.params)
            if (pdesc.required && present.find(pdesc.name) == present.end())
                add(path + "/" + pdesc.name, "missing-parameter", "missing parameter " + pdesc.name);
        return values;
    }

    std::optional<ParamValue> compileValue(const Json& v, const std::string& type, const ParamDesc* pdesc, const std::string& path) {
        std::optional<std::string> signalId = v.isObject() ? textOf(v, "signal") : std::nullopt;
        if (signalId) {
            const NodeDesc* sdesc = catalog.get(*signalId, "signal");
            if (sdesc == nullptr) {
                add(path, "unknown-node", "unknown signal " + *signalId);
                return std::nullopt;
            }
            if (!returnsCompatible(sdesc->returns, type))
                add(path, "invalid-value", *signalId + " returns " + sdesc->returns + ", expected " + type);
            Json::Members raw;
            if (const Json* params = v.find("params"))
                if (params->isObject()) raw = params->members();
            auto node = std::make_shared<CompiledNode>();
            node->desc = sdesc;
            node->data.type = *signalId;
            node->data.params = raw;
            node->data.source = v;
            node->params = compileParams(*sdesc, raw, path);
            ParamValue pv;
            pv.kind = ParamValue::Kind::Signal;
            pv.node = std::move(node);
            return pv;
        }

        if (type == "any") {
            if (v.isArray()) {
                for (const auto& item : v.items()) {
                    if (!item.isNumber()) {
                        add(path, "invalid-value", "expected a vector literal");
                        return std::nullopt;
                    }
                }
            } else if (v.isObject() && !Value::referenceFromJson(v)) {
                add(path, "invalid-value", "expected a value");
                return std::nullopt;
            }
            auto value = Value::fromJson(v);
            return literalOf(value ? *value : Value());
        }
        if (type == "values") {
            if (!v.isArray()) {
                add(path, "invalid-value", "expected a list of values");
                return std::nullopt;
            }
            ParamValue pv;
            pv.kind = ParamValue::Kind::List;
            bool ok = true;
            for (std::size_t i = 0; i < v.size(); i++) {
                auto item = compileValue(v[i], "any", nullptr, path + "/" + std::to_string(i));
                if (!item) ok = false;
                else pv.items.push_back(std::move(*item));
            }
            if (ok) return pv;
            return std::nullopt;
        }
        if (type == "enum") {
            bool found = false;
            if (v.isString() && pdesc != nullptr)
                for (const auto& allowed : pdesc->values)
                    if (allowed == v.asString()) found = true;
            if (!found) {
                std::string options;
                if (pdesc != nullptr)
                    for (std::size_t i = 0; i < pdesc->values.size(); i++) options += (i > 0 ? ", " : "") + pdesc->values[i];
                add(path, "invalid-value", "expected one of " + options);
                return std::nullopt;
            }
            return literalOf(Value(v.asString()));
        }
        if (type == "number" || type == "integer") {
            if (!v.isNumber()) return invalid(path, type);
            return literalOf(Value(v.asNumber()));
        }
        if (type == "string") {
            if (!v.isString()) return invalid(path, type);
            return literalOf(Value(v.asString()));
        }
        if (type == "bool") {
            if (!v.isBool()) return invalid(path, type);
            return literalOf(Value(v.asBool()));
        }
        if (type == "vector2" || type == "vector3") {
            std::size_t size = type == "vector2" ? 2 : 3;
            if (!v.isArray() || v.size() != size) return invalid(path, type);
            std::vector<double> c;
            for (const auto& item : v.items()) {
                if (!item.isNumber()) return invalid(path, type);
                c.push_back(item.asNumber());
            }
            return literalOf(Value::vector(std::move(c)));
        }
        if (type == "color") {
            if (!v.isString() || !isColor(v.asString())) return invalid(path, type);
            return literalOf(Value(v.asString()));
        }
        if (type == "object" || type == "asset") {
            if (v.isNull()) return literalOf(Value());
            auto r = Value::referenceFromJson(v);
            if (!r || r->reference().kind != type) return invalid(path, type);
            return literalOf(*r);
        }
        return invalid(path, type);
    }

    static void indexNode(CompiledEvent& event, const CompiledNode& n, const std::string& path) {
        event.paths_[&n] = path;
        for (std::size_t i = 0; i < n.desc->params.size() && i < n.params.size(); i++)
            if (n.params[i]) indexValue(event, *n.params[i], path + "/" + n.desc->params[i].name);
    }

    static void indexValue(CompiledEvent& event, const ParamValue& pv, const std::string& path) {
        switch (pv.kind) {
        case ParamValue::Kind::Nodes: indexList(event, pv.nodes, path); break;
        case ParamValue::Kind::Signal: indexNode(event, *pv.node, path); break;
        case ParamValue::Kind::List:
            for (std::size_t i = 0; i < pv.items.size(); i++) indexValue(event, pv.items[i], path + "/" + std::to_string(i));
            break;
        case ParamValue::Kind::Literal: break;
        }
    }

    static void indexList(CompiledEvent& event, const NodeList& list, const std::string& path) {
        for (std::size_t i = 0; i < list.size(); i++) indexNode(event, *list[i], path + "/" + std::to_string(i));
    }
};

std::vector<Problem> validate(const Document& doc, const Catalog& catalog) {
    Compilation c{catalog, {}};
    c.compileEvent(doc);
    return c.problems;
}

std::shared_ptr<const CompiledEvent> compile(const Document& doc, const Catalog& catalog, std::vector<Problem>* problems) {
    Compilation c{catalog, {}};
    auto compiled = c.compileEvent(doc);
    if (problems != nullptr) *problems = c.problems;
    if (!c.problems.empty()) return nullptr;
    Compilation::indexList(*compiled, compiled->triggers, "triggers");
    Compilation::indexList(*compiled, compiled->instructions, "instructions");
    return compiled;
}

} // namespace strand
