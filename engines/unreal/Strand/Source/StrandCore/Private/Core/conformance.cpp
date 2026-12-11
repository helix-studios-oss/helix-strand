// Strand for C++: the conformance harness.
#include "strand/conformance.hpp"

#include <algorithm>
#include <filesystem>
#include <fstream>
#include <sstream>

#include "strand/compiler.hpp"
#include "strand/runtime.hpp"

namespace strand {

namespace {

bool matches(const Json& expected, const Json& actual) {
    for (const auto& m : expected.members()) {
        const Json* a = actual.find(m.first);
        if (a == nullptr || !m.second.equals(*a)) return false;
    }
    return true;
}

Value toValue(const Json& j) {
    auto v = Value::fromJson(j);
    if (!v) throw std::invalid_argument("not a value: " + j.dump());
    return *v;
}

Json problemJson(const Problem& p) {
    return Json::object({{"path", Json(p.path)}, {"code", Json(p.code)}, {"message", Json(p.message)}});
}

std::vector<std::string> runValidation(const Json& c, const Catalog& catalog) {
    const Json* event = c.find("event");
    std::vector<Problem> problems = validate(readDocument(event != nullptr ? *event : Json()), catalog);
    std::vector<Json> left;
    for (const auto& p : problems) left.push_back(problemJson(p));
    std::vector<std::string> failures;
    if (const Json* expect = c.find("expectProblems")) {
        for (const auto& exp : expect->items()) {
            auto found = std::find_if(left.begin(), left.end(), [&exp](const Json& p) { return matches(exp, p); });
            if (found != left.end()) left.erase(found);
            else failures.push_back("missing problem " + exp.dump());
        }
    }
    for (const auto& extra : left) failures.push_back("unexpected problem " + extra.dump());
    return failures;
}

std::vector<std::string> runTrace(const Json& c, const Catalog& catalog) {
    std::vector<TraceEvent> trace;
    Host host(catalog);
    host.tracer = [&trace](const TraceEvent& e, const EventInstance&) { trace.push_back(e); };
    if (const Json* vars = c.find("vars")) {
        for (const auto& scope : vars->members())
            for (const auto& v : scope.second.members()) host.variables().set(parseScope(scope.first), v.first, toValue(v.second));
    }
    const Json* event = c.find("event");
    auto ev = host.load(event != nullptr ? *event : Json());
    if (const Json* steps = c.find("steps")) {
        for (const auto& step : steps->items()) {
            if (const Json* command = step.find("command")) {
                std::shared_ptr<Params> params;
                if (const Json* p = step.find("params")) {
                    params = std::make_shared<Params>();
                    for (const auto& m : p->members()) (*params)[m.first] = toValue(m.second);
                }
                const Json* target = step.find("target");
                Object t = target != nullptr && target->isString() ? Object::named(target->asString()) : Object();
                ev->sendCommand(command->asString(), t, params);
            } else if (const Json* tick = step.find("tick")) {
                const Json* times = step.find("times");
                const Json* real = step.find("real");
                int n = times != nullptr ? static_cast<int>(times->asNumber()) : 1;
                for (int i = 0; i < n; i++) {
                    if (real != nullptr) host.tick(tick->asNumber(), real->asNumber());
                    else host.tick(tick->asNumber());
                }
            } else if (step.find("enable") != nullptr) {
                ev->enable();
            } else if (step.find("disable") != nullptr) {
                ev->disable();
            } else if (step.find("stop") != nullptr) {
                ev->stop();
            } else if (const Json* set = step.find("set")) {
                const Json* scope = set->find("scope");
                const Json* name = set->find("name");
                const Json* value = set->find("value");
                host.variables().set(parseScope(scope != nullptr ? scope->asString() : "global"), name != nullptr ? name->asString() : "",
                                     toValue(value != nullptr ? *value : Json()));
            } else {
                throw std::invalid_argument("unknown step " + step.dump());
            }
        }
    }
    std::vector<std::string> observe;
    if (const Json* o = c.find("observe"))
        for (const auto& name : o->items()) observe.push_back(name.asString());
    std::vector<Json> observed;
    for (const auto& e : trace)
        if (std::find(observe.begin(), observe.end(), e.ev) != observe.end()) observed.push_back(e.toJson());
    const Json* expectJson = c.find("expect");
    const Json::Array expect = expectJson != nullptr ? expectJson->items() : Json::Array{};
    std::vector<std::string> failures;
    std::size_t n = (std::max)(observed.size(), expect.size());
    for (std::size_t i = 0; i < n; i++) {
        std::string at = "[" + std::to_string(i) + "] ";
        if (i >= expect.size()) failures.push_back(at + "unexpected " + observed[i].dump());
        else if (i >= observed.size()) failures.push_back(at + "missing " + expect[i].dump());
        else if (!matches(expect[i], observed[i])) failures.push_back(at + "expected " + expect[i].dump() + ", got " + observed[i].dump());
    }
    return failures;
}

} // namespace

CaseResult runCase(const Json& c, const Catalog& catalog) {
    CaseResult result;
    if (const Json* id = c.find("id")) result.id = id->asString();
    try {
        result.failures = c.find("expectProblems") != nullptr ? runValidation(c, catalog) : runTrace(c, catalog);
    } catch (const std::exception& e) {
        result.failures = {std::string("runner error: ") + e.what()};
    }
    result.passed = result.failures.empty();
    return result;
}

std::vector<std::string> findCases(const std::string& folder) {
    std::vector<std::string> files;
    for (const auto& entry : std::filesystem::recursive_directory_iterator(folder))
        if (entry.is_regular_file() && entry.path().extension() == ".json") files.push_back(entry.path().generic_string());
    std::sort(files.begin(), files.end());
    return files;
}

std::string readTextFile(const std::string& path) {
    std::ifstream in(path, std::ios::binary);
    if (!in) throw std::runtime_error("cannot read " + path);
    std::ostringstream s;
    s << in.rdbuf();
    return s.str();
}

int runAllCases(const std::string& folder, const Catalog& catalog, const std::function<void(const std::string&)>& out, int* passed) {
    int ok = 0, failed = 0;
    for (const auto& file : findCases(folder)) {
        CaseResult r = runCase(Json::parse(readTextFile(file)), catalog);
        if (r.passed) {
            ok++;
            out("PASS " + r.id);
        } else {
            failed++;
            out("FAIL " + r.id + " (" + file + ")");
            for (std::size_t i = 0; i < r.failures.size() && i < 5; i++) out("   " + r.failures[i]);
        }
    }
    out("\n" + std::to_string(ok) + " passed, " + std::to_string(failed) + " failed");
    if (passed != nullptr) *passed = ok;
    return failed;
}

} // namespace strand
