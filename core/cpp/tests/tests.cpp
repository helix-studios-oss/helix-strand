// Tests of Strand for C++ beyond the conformance suite: the catalog matches the C# one, number
// text, JSON, and the Host API that engine adapters use.
#include <algorithm>
#include <cctype>
#include <cmath>
#include <map>
#include <memory>
#include <functional>
#include <iostream>
#include <string>
#include <vector>

#include "strand/conformance.hpp"
#include "strand/modules.hpp"
#include "strand/strand.hpp"

using namespace strand;

namespace {

struct TestCase {
    const char* name;
    std::function<void()> fn;
};
std::vector<TestCase>& registry() {
    static std::vector<TestCase> tests;
    return tests;
}
struct Register {
    Register(const char* name, std::function<void()> fn) { registry().push_back({name, std::move(fn)}); }
};
#define STRAND_TEST(id, name) \
    void id(); \
    Register id##_register(name, id); \
    void id()

struct Failure {
    std::string message;
};
void expectTrue(bool value, const std::string& what) {
    if (!value) throw Failure{what};
}
template <typename A, typename B> void expectEqual(const A& expected, const B& actual, const std::string& what) {
    if (!(expected == actual)) throw Failure{what};
}

Catalog& coreCatalog() {
    static Catalog catalog;
    static bool ready = false;
    if (!ready) {
        addCoreNodes(catalog);
        ready = true;
    }
    return catalog;
}

STRAND_TEST(catalogMatchesCSharp, "the core catalog equals the C# core's export") {
    Json snapshot = Json::parse(readTextFile(std::string(STRAND_REPO_DIR) + "/engines/stage/catalog/stage.catalog.json"));
    Json mine = coreCatalog().toJson();
    std::vector<Json> core;
    for (const auto& n : snapshot.find("nodes")->items())
        if (n.find("id")->asString().compare(0, 5, "core.") == 0) core.push_back(n);
    const auto& nodes = mine.find("nodes")->items();
    expectEqual(core.size(), nodes.size(), "node count");
    for (std::size_t i = 0; i < core.size(); i++)
        expectEqual(core[i].dump(), nodes[i].dump(), "node " + core[i].find("id")->asString());
}

STRAND_TEST(numberText, "numbers print as in ECMAScript") {
    const std::pair<double, const char*> samples[] = {
        {1, "1"}, {0.5, "0.5"}, {-0.1, "-0.1"}, {100, "100"}, {1e21, "1e+21"}, {1e20, "100000000000000000000"},
        {1e-7, "1e-7"}, {0.000001, "0.000001"}, {123.456, "123.456"}, {0.1 + 0.2, "0.30000000000000004"},
        {1.5e300, "1.5e+300"}, {-2.5e-10, "-2.5e-10"}, {3, "3"}, {0, "0"}};
    for (const auto& s : samples) expectEqual(std::string(s.second), formatNumber(s.first), std::string("formatNumber ") + s.second);
    expectEqual(std::string("NaN"), formatNumber(std::nan("")), "NaN");
    expectEqual(std::string("(1, 2.5)"), Value::vector({1, 2.5}).toText(), "vector text");
    expectEqual(std::string("(a, true, null)"), Value::list({Value("a"), Value(true), Value()}).toText(), "list text");
}

STRAND_TEST(jsonRoundTrip, "JSON keeps key order, escapes and numbers") {
    std::string text = R"({"b":1,"a":[true,null,"x\n\"y\"",0.25,-3],"c":{"é":"≠"},"d":1e21})";
    Json j = Json::parse(text);
    expectEqual(std::string(R"({"b":1,"a":[true,null,"x\n\"y\"",0.25,-3],"c":{"é":"≠"},"d":1e+21})"), j.dump(), "compact dump");
    expectTrue(j.find("c")->find("\xc3\xa9") != nullptr, "unicode key");
    expectEqual(std::string("{\n  \"x\": []\n}"), Json::parse(R"({"x":[]})").dump(2), "pretty dump");
    bool threw = false;
    try {
        Json::parse("{\n  \"a\": tru }");
    } catch (const JsonError& e) {
        threw = std::string(e.what()).find("line 2, column 8") != std::string::npos;
    }
    expectTrue(threw, "error with line and column");
}

class Say : public Instruction {
public:
    explicit Say(std::vector<std::string>* out) : out_(out) {}
    Step enter(InstructionContext& ctx) override {
        out_->push_back(ctx.host.nameOf(ctx.args.source) + ": " + ctx.text("text"));
        return Step::next();
    }

private:
    std::vector<std::string>* out_;
};

std::vector<std::string> said;

Catalog& gameCatalog() {
    static Catalog catalog;
    static bool ready = false;
    if (!ready) {
        addCoreNodes(catalog);
        NodeDesc say;
        say.id = "game.say@1";
        say.kind = "instruction";
        say.title = "Say";
        ParamDesc text;
        text.name = "text";
        text.type = "string";
        text.defaultValue = Json("Hello");
        say.params.push_back(text);
        say.instruction = []() -> std::unique_ptr<Instruction> { return std::make_unique<Say>(&said); };
        catalog.add(std::move(say));

        NodeDesc unload;
        unload.id = "game.unload-self@1";
        unload.kind = "instruction";
        unload.title = "Unload this Event";
        unload.instruction = instructionOf([](InstructionContext& ctx) {
            for (const auto& ev : ctx.host.events())
                if (ev.get() == &ctx.event) {
                    ctx.host.unload(ev);
                    break;
                }
            return Step::next();
        });
        catalog.add(std::move(unload));

        NodeDesc onHit;
        onHit.id = "game.on-hit@1";
        onHit.kind = "trigger";
        onHit.title = "On hit";
        ParamDesc tag;
        tag.name = "tag";
        tag.type = "string";
        tag.defaultValue = Json("");
        onHit.params.push_back(tag);
        catalog.add(std::move(onHit));
    }
    ready = true;
    return catalog;
}

const char* kDoor = R"({
  "format": "strand.event/0", "id": "door", "name": "Door",
  "triggers": [{ "type": "core.event.on-command@1", "params": { "command": "open" } }],
  "instructions": [
    { "type": "game.say@1", "params": { "text": "Opening" } },
    { "type": "core.control.wait-seconds@1", "params": { "seconds": 0.5 } },
    { "type": "game.say@1", "params": { "text": "Open" } },
    { "type": "core.variables.set@1", "params": { "name": "opened", "value": true } }
  ]
})";

STRAND_TEST(hostRunsAnEvent, "a Host runs an Event with a custom node, waits and sets a variable") {
    said.clear();
    Host host(gameCatalog());
    host.objectNamer = [](const Object& o) { return "#" + o.name(); };
    auto ev = host.load(std::string_view(kDoor), Object::named("door"));
    host.sendCommand("open");
    expectEqual(std::size_t(1), said.size(), "said Opening at once");
    for (int i = 0; i < 29; i++) host.tick(1.0 / 60);
    expectEqual(std::size_t(1), said.size(), "still waiting at 29 frames");
    host.tick(1.0 / 60);
    expectEqual(std::size_t(2), said.size(), "said Open after 0.5 s");
    expectEqual(std::string("#door: Open"), said[1], "the owner is the Source");
    expectTrue(host.variables().get(Scope::Global, "opened").boolean(), "opened is true");
    expectTrue(ev->runs().empty(), "the run ended");
}

STRAND_TEST(invalidDocument, "an invalid document throws with its problems") {
    Host host(gameCatalog());
    bool threw = false;
    try {
        host.load(std::string_view(R"({"format":"strand.event/0","instructions":[{"type":"game.nope@1"}]})"));
    } catch (const StrandError& e) {
        threw = e.code() == "invalid-document" && e.problems.size() == 1 && e.problems[0].path == "instructions/0";
    }
    expectTrue(threw, "invalid-document with instructions/0");
}

STRAND_TEST(unloadDuringRun, "an Event can unload itself while it runs") {
    said.clear();
    Host host(gameCatalog());
    host.load(std::string_view(R"({"format":"strand.event/0","triggers":[{"type":"core.lifecycle.on-start@1"}],
        "instructions":[{"type":"game.unload-self@1"},{"type":"game.say@1","params":{"text":"after"}}]})"),
              Object::named("x"));
    expectTrue(host.events().empty(), "unloaded");
    expectTrue(said.empty(), "the run was canceled");
    host.tick(0.1);
}

STRAND_TEST(fireAllWithMatch, "adapters fire their Triggers with a match and a Target") {
    said.clear();
    Host host(gameCatalog());
    host.objectNamer = [](const Object& o) { return o.name(); };
    const char* doc = R"({"format":"strand.event/0","triggers":[{"type":"game.on-hit@1","params":{"tag":"%s"}}],
        "instructions":[{"type":"game.say@1","params":{"text":"hit"}}]})";
    std::string a(doc), b(doc);
    a.replace(a.find("%s"), 2, "player");
    b.replace(b.find("%s"), 2, "enemy");
    host.load(std::string_view(a), Object::named("A"));
    host.load(std::string_view(b), Object::named("B"));
    int fired = host.fireAll(
        "game.on-hit@1",
        [](EventInstance&, const CompiledNode& t) {
            auto tag = t.literal("tag");
            return tag && tag->text() == "player";
        },
        [](EventInstance&) { return Args(Object(), Object::named("Hero")); });
    expectEqual(1, fired, "one Trigger fired");
    expectEqual(std::size_t(1), said.size(), "one run");
    expectEqual(std::string("A: hit"), said[0], "the owner A ran");
}

STRAND_TEST(objectsAndServices, "object references resolve through the adapter, services are per Host") {
    Catalog catalog;
    addCoreNodes(catalog);
    NodeDesc name;
    name.id = "game.name-of@1";
    name.kind = "signal";
    name.title = "Name of";
    name.returns = "string";
    ParamDesc obj;
    obj.name = "object";
    obj.type = "object";
    obj.defaultValue = Json();
    name.params.push_back(obj);
    name.signal = [](NodeContext& ctx) { return Value(ctx.host.nameOf(ctx.requireObject("object"))); };
    catalog.add(std::move(name));

    Host host(catalog);
    int actors[2] = {1, 2};
    host.objectResolver = [&actors](const EventInstance& ev, const Args& args, const Reference* r) {
        if (r == nullptr || r->path == "self") return ev.owner();
        if (r->path == "target") return args.target;
        if (r->path == "Lamp") return Object(&actors[1]);
        return Object();
    };
    host.objectNamer = [&actors](const Object& o) { return o.pointer() == &actors[1] ? std::string("Lamp") : std::string("Door"); };
    host.load(std::string_view(R"({"format":"strand.event/0","triggers":[{"type":"core.lifecycle.on-start@1"}],
        "instructions":[{"type":"core.variables.set@1","params":{"name":"a","value":{"signal":"game.name-of@1"}}},
                        {"type":"core.variables.set@1","params":{"name":"b","value":{"signal":"game.name-of@1","params":{"object":{"object":"Lamp"}}}}},
                        {"type":"core.variables.set@1","params":{"name":"c","value":{"signal":"game.name-of@1","params":{"object":{"object":"Nope"}}}}}]})"),
              Object(&actors[0]));
    expectEqual(std::string("Door"), host.variables().get(Scope::Global, "a").text(), "self");
    expectEqual(std::string("Lamp"), host.variables().get(Scope::Global, "b").text(), "by name");
    expectTrue(!host.variables().tryGet(Scope::Global, "c"), "a missing object ends the run");

    struct Counter {
        int n = 0;
    };
    auto& c1 = host.service<Counter>("counter", [](Host&) { return std::make_shared<Counter>(); });
    c1.n++;
    auto& c2 = host.service<Counter>("counter", [](Host&) { return std::make_shared<Counter>(); });
    expectEqual(1, c2.n, "the same service");
    Host other(catalog);
    expectTrue(other.tryService<Counter>("counter") == nullptr, "another Host has its own");
}

STRAND_TEST(localVariablesAndChanges, "local variables are per owner and on-change fires on the next tick") {
    Host host(coreCatalog());
    std::vector<std::string> logs;
    host.logHandler = [&logs](Run&, const std::string& text, const std::string&) { logs.push_back(text); };
    const char* watcher = R"({"format":"strand.event/0",
        "triggers":[{"type":"core.variables.on-change@1","params":{"scope":"local","name":"hp"}}],
        "instructions":[{"type":"core.debug.log@1","params":{"text":{"signal":"core.text.concat@1","params":{"parts":[
            {"signal":"core.args.param@1","params":{"name":"previous"}}, " -> ",
            {"signal":"core.args.param@1","params":{"name":"value"}}]}}}}]})";
    host.load(std::string_view(watcher), Object::named("orc"));
    host.variables().set(Scope::Local, "hp", Value(10), Object::named("orc"));
    host.variables().set(Scope::Local, "hp", Value(5), Object::named("elf"));
    expectTrue(logs.empty(), "nothing before the tick");
    host.tick(0.016);
    expectEqual(std::size_t(1), logs.size(), "only the orc's Event fired");
    expectEqual(std::string("null -> 10"), logs[0], "previous and value");
    bool mismatch = false;
    try {
        host.variables().set(Scope::Local, "hp", Value("ten"), Object::named("orc"));
    } catch (const StrandError& e) {
        mismatch = e.code() == "type-mismatch";
    }
    expectTrue(mismatch, "variables keep their type");
}

STRAND_TEST(budget, "an endless loop ends with budget-exceeded") {
    Host host(coreCatalog());
    std::string reason;
    host.onRunEnded([&reason](Run& run) { reason = run.reason(); });
    host.load(std::string_view(R"({"format":"strand.event/0","triggers":[{"type":"core.lifecycle.on-start@1"}],
        "instructions":[{"type":"core.control.while@1","params":{"conditions":[{"type":"core.logic.true@1"}]}}]})"));
    expectEqual(std::string("budget-exceeded"), reason, "budget");
}

// ---- modules: Tween, Input, Audio and Save with a fake engine

struct FakeVoiceState {
    std::string asset;
    double level = 0;
    bool playing = true;
    bool at3d = false;
};

class FakeVoice : public modules::Voice {
public:
    explicit FakeVoice(std::shared_ptr<FakeVoiceState> s) : state_(std::move(s)) {}
    void setVolume(double volume) override { state_->level = volume; }
    bool isPlaying() const override { return state_->playing; }
    void stop() override { state_->playing = false; }

private:
    std::shared_ptr<FakeVoiceState> state_;
};

struct Thing {
    modules::Vec3 position, rotation, scale{1, 1, 1};
    Color color{1, 1, 1, 1};
    bool active = true;
};

class FakeEngine : public modules::Engine {
public:
    std::map<std::string, Thing> things;
    std::map<std::string, bool> keys, pad;
    std::map<std::string, double> axes;
    std::vector<std::shared_ptr<FakeVoiceState>> voices;
    std::map<int, std::string> saves;
    std::vector<modules::SavedObject> saved;
    std::vector<std::string> references; // what "#i" assets name
    std::vector<std::string> logs;

    Thing& thing(const Object& o) { return things.at(o.name()); }

    bool isAlive(const Object& o) override { return things.count(o.name()) > 0; }
    std::string nameOf(const Object& o) override { return o.name(); }
    modules::Vec3 position(const Object& o, bool) override { return thing(o).position; }
    void setPosition(const Object& o, const modules::Vec3& p, bool) override { thing(o).position = p; }
    modules::Vec3 rotation(const Object& o, bool) override { return thing(o).rotation; }
    void setRotation(const Object& o, const modules::Vec3& r, bool) override { thing(o).rotation = r; }
    modules::Vec3 scale(const Object& o) override { return thing(o).scale; }
    void setScale(const Object& o, const modules::Vec3& s) override { thing(o).scale = s; }
    Color color(const Object& o) override { return thing(o).color; }
    void setColor(const Object& o, const Color& c) override { thing(o).color = c; }
    void keepOnScreen(const Object& o, double margin) override {
        auto& p = thing(o).position;
        p.x = (std::max)(margin, (std::min)(400 - margin, p.x));
        p.y = (std::max)(margin, (std::min)(300 - margin, p.y));
    }
    bool isActive(const Object& o) override { return thing(o).active; }
    void setActive(const Object& o, bool a) override { thing(o).active = a; }
    bool isKeyDown(const std::string& k) override { return keys[lowerText(k)]; }
    bool isMouseDown(const std::string&) override { return false; }
    bool isGamepadDown(const std::string& c) override { return pad[lowerText(c)]; }
    double gamepadAxis(const std::string& a) override { return axes[a]; }
    std::array<double, 2> pointer() override { return {12, 34}; }
    std::string assetPath(const EventInstance&, const std::string& path) override {
        if (!path.empty() && path[0] == '#') return references.at(std::stoul(path.substr(1)));
        return path;
    }
    std::unique_ptr<modules::Voice> play(const std::string& asset, double volume, double, bool, const Object* at) override {
        auto s = std::make_shared<FakeVoiceState>();
        s->asset = asset;
        s->level = volume;
        s->at3d = at != nullptr;
        voices.push_back(s);
        return std::make_unique<FakeVoice>(s);
    }
    bool saveExists(int slot) override { return saves.count(slot) > 0; }
    std::optional<std::string> readSave(int slot) override {
        auto it = saves.find(slot);
        if (it == saves.end()) return std::nullopt;
        return it->second;
    }
    void writeSave(int slot, const std::string& text) override { saves[slot] = text; }
    void deleteSave(int slot) override { saves.erase(slot); }
    std::vector<modules::SavedObject> savedObjects() override { return saved; }
    std::string sceneName() override { return "Test"; }
    void log(const std::string& level, const std::string& text) override { logs.push_back(level + ": " + text); }

    static std::string lowerText(std::string s) {
        for (auto& c : s) c = static_cast<char>(std::tolower(static_cast<unsigned char>(c)));
        return s;
    }
};

bool isModuleNode(const std::string& id) {
    for (const char* prefix : {"tween.", "input.", "audio.", "save."})
        if (id.compare(0, std::char_traits<char>::length(prefix), prefix) == 0) return true;
    return false;
}

Catalog& moduleCatalog() {
    static Catalog catalog;
    static bool ready = false;
    if (!ready) {
        addCoreNodes(catalog);
        Json all = Json::parse(readTextFile(std::string(STRAND_REPO_DIR) + "/engines/unreal/catalog/unreal.catalog.json"));
        Json nodes = Json::array();
        for (const auto& n : all.find("nodes")->items())
            if (isModuleNode(n.find("id")->asString())) nodes.push(n);
        catalog.addFromJson(Json::object({{"nodes", nodes}}), modules::behaviours());
        ready = true;
    }
    return catalog;
}

// A Host with the modules installed and logs collected as "level: text".
struct World {
    FakeEngine engine;
    Host host{moduleCatalog()};
    std::vector<std::string> logs;
    World() {
        modules::install(host, engine);
        host.logHandler = [this](Run&, const std::string& text, const std::string& level) { logs.push_back(level + ": " + text); };
        host.onRunFailed([this](Run& run) { logs.push_back("failed: " + run.reason()); });
    }
    std::shared_ptr<EventInstance> load(const std::string& owner, const std::string& triggers, const std::string& instructions) {
        std::string text = "{\"format\":\"strand.event/0\",\"triggers\":[" + triggers + "],\"instructions\":[" + instructions + "]}";
        for (auto& c : text)
            if (c == '\'') c = '"';
        if (!owner.empty() && engine.things.count(owner) == 0) engine.things[owner] = Thing();
        return host.load(std::string_view(text), owner.empty() ? Object() : Object::named(owner));
    }
    void seconds(double s, double step = 0.05) {
        for (double t = 0; t < s - 1e-9; t += step) host.tick(step);
    }
};

bool isNear(double expected, double actual, double tolerance = 1e-6) { return std::fabs(expected - actual) <= tolerance; }
void expectNear(double expected, double actual, const std::string& what, double tolerance = 1e-6) {
    if (!isNear(expected, actual, tolerance)) throw Failure{what + ": expected " + formatNumber(expected) + ", got " + formatNumber(actual)};
}

STRAND_TEST(moduleBehaviours, "every Tween, Input, Audio and Save node of the Unreal catalog has a C++ behaviour") {
    Json all = Json::parse(readTextFile(std::string(STRAND_REPO_DIR) + "/engines/unreal/catalog/unreal.catalog.json"));
    std::vector<std::string> ids;
    for (const auto& n : all.find("nodes")->items())
        if (isModuleNode(n.find("id")->asString())) ids.push_back(n.find("id")->asString());
    expectEqual(modules::behaviours().size(), ids.size(), "module node count");
    for (const auto& id : ids) expectTrue(modules::behaviours().count(id) == 1, "behaviour of " + id);
    expectTrue(moduleCatalog().get("tween.transform.move-to@1", "instruction") != nullptr, "catalog has the module nodes");
}

STRAND_TEST(easing, "easing curves start at 0 and end at 1") {
    const char* names[] = {"linear", "in-sine", "out-sine", "in-out-sine", "in-quad", "out-quad", "in-out-quad", "in-cubic", "out-cubic",
                           "in-out-cubic", "in-quart", "out-quart", "in-out-quart", "in-expo", "out-expo", "in-out-expo", "in-back", "out-back",
                           "in-out-back", "in-elastic", "out-elastic", "in-out-elastic", "in-bounce", "out-bounce", "in-out-bounce"};
    for (const char* n : names) {
        expectNear(0, modules::ease(n, 0), std::string(n) + " at 0");
        expectNear(1, modules::ease(n, 1), std::string(n) + " at 1");
    }
    expectNear(0.5, modules::ease("linear", 0.5), "linear");
    expectNear(0.875, modules::ease("out-cubic", 0.5), "out-cubic");
    expectNear(modules::ease("out-cubic", 0.3), modules::ease("no-such-curve", 0.3), "unknown names use out-cubic");
}

STRAND_TEST(tweens, "tweens move, turn, scale and color objects") {
    World w;
    w.engine.things["box"].color = Color{1, 0, 0, 1};
    auto ev = w.load("box", "{'type':'core.lifecycle.on-start@1'}",
                     "{'type':'tween.transform.move-by@1','params':{'offset':[100,50,0],'duration':1,'ease':'linear','mode':'continue'}},"
                     "{'type':'tween.transform.rotate-by@1','params':{'angles':[0,0,720],'duration':1,'mode':'continue'}},"
                     "{'type':'tween.transform.scale-to@1','params':{'scale':[2,3,1],'duration':1,'mode':'continue'}},"
                     "{'type':'tween.renderer.color-to@1','params':{'color':'#0000FF','duration':1}},"
                     "{'type':'tween.renderer.fade@1','params':{'alpha':0.5,'duration':0}},"
                     "{'type':'core.debug.log@1','params':{'text':'done'}}");
    Thing& box = w.engine.things["box"];
    w.seconds(0.5);
    expectNear(50, box.position.x, "halfway", 1);
    expectEqual(std::size_t(1), ev->runs().size(), "waiting for the color");
    w.seconds(0.6);
    expectNear(100, box.position.x, "x");
    expectNear(50, box.position.y, "y");
    expectNear(720, box.rotation.z, "two turns");
    expectNear(2, box.scale.x, "scale x");
    expectNear(3, box.scale.y, "scale y");
    expectNear(0, box.color.r, "red");
    expectNear(1, box.color.b, "blue");
    expectNear(0.5, box.color.a, "alpha");
    expectEqual(std::vector<std::string>{"info: done"}, w.logs, "logs");
}

STRAND_TEST(tweenControl, "move-to waits, a new tween of the same property replaces the old one, and stop ends them") {
    World w;
    w.engine.things["door"].position = {0, 0, 10};
    auto ev = w.load("door", "{'type':'core.event.on-command@1','params':{'command':'open'}}",
                     "{'type':'tween.transform.move-to@1','params':{'position':[0,0,110],'duration':2,'ease':'linear'}},"
                     "{'type':'core.debug.log@1','params':{'text':'open'}}");
    w.load("door", "{'type':'core.event.on-command@1','params':{'command':'check'}}",
           "{'type':'core.control.if@1','params':{'conditions':[{'type':'tween.control.is-tweening@1'}],"
           "'then':[{'type':'core.debug.log@1','params':{'text':'moving'}}]}}");
    w.load("door", "{'type':'core.event.on-command@1','params':{'command':'stop'}}", "{'type':'tween.control.stop@1'}");
    w.host.sendCommand("open");
    w.seconds(1);
    expectNear(60, w.engine.things["door"].position.z, "halfway up");
    w.host.sendCommand("check");
    w.host.sendCommand("stop");
    w.seconds(0.5);
    expectNear(60, w.engine.things["door"].position.z, "stopped");
    w.host.sendCommand("check");
    expectEqual(std::vector<std::string>{"info: moving", "info: open"}, w.logs, "logs");
    expectEqual(std::size_t(0), ev->runs().size(), "the run ended");
}

STRAND_TEST(inputBindings, "input bindings fire Triggers and move objects") {
    World w;
    w.engine.things["ship"].position = {200, 150, 0};
    w.load("ship", "{'type':'core.lifecycle.on-start@1'}",
           "{'type':'input.move.with-input@1','params':{'speed':100,'onScreen':true,'margin':10}}");
    w.load("ship", "{'type':'input.button.on-press@1','params':{'binding':'<Keyboard>/space|<Gamepad>/buttonSouth'}}",
           "{'type':'core.debug.log@1','params':{'text':'press'}}");
    w.load("ship", "{'type':'input.button.on-release@1','params':{'binding':'<Keyboard>/space|<Gamepad>/buttonSouth'}}",
           "{'type':'core.debug.log@1','params':{'text':'release'}}");
    Thing& ship = w.engine.things["ship"];
    w.engine.keys["d"] = w.engine.keys["w"] = true;
    w.seconds(0.5);
    expectTrue(ship.position.x > 230 && ship.position.y > 180, "moved right and up: " + formatNumber(ship.position.x) + ", " + formatNumber(ship.position.y));
    w.engine.keys.clear();
    w.engine.keys["leftarrow"] = true;
    w.seconds(5);
    expectNear(10, ship.position.x, "stays on screen");
    w.engine.keys.clear();
    auto& input = modules::inputOf(w.host);
    input.simulate("<Keyboard>/space", true);
    w.host.tick(0.02);
    w.host.tick(0.02);
    input.simulate("<Keyboard>/space", false);
    w.host.tick(0.02);
    w.engine.pad["buttonsouth"] = true;
    w.host.tick(0.02);
    w.engine.pad.clear();
    w.host.tick(0.02);
    expectEqual(std::vector<std::string>{"info: press", "info: release", "info: press", "info: release"}, w.logs, "logs");
    w.engine.axes["leftX"] = 0.1;
    expectTrue(!input.isHeld("<Gamepad>/leftStick"), "dead zone");
    w.engine.axes["leftX"] = -1;
    expectNear(-1, input.vector("wasd|<Gamepad>/leftStick")[0], "stick");
    input.simulate("action:jump", true);
    expectTrue(input.isHeld("action:jump"), "actions are held by code");
    input.simulate("action:right", true);
    expectNear(1, input.vector("action:left,right,down,up")[0], "action vector");
}

STRAND_TEST(soundsAndMusic, "sounds play on channels and music crossfades") {
    World w;
    w.engine.references = {"b.wav"};
    auto ev = w.load("jukebox", "{'type':'core.event.on-command@1','params':{'command':'go'}}",
                     "{'type':'audio.channel.set-volume@1','params':{'channel':'sfx','volume':0.5}},"
                     "{'type':'audio.sound.play@1','params':{'clip':{'asset':'a.wav'},'volume':0.8}},"
                     "{'type':'audio.music.play@1','params':{'clip':{'asset':'#0'},'fade':0}},"
                     "{'type':'audio.music.play@1','params':{'clip':{'asset':'a.wav'},'fade':1}}");
    w.load("jukebox", "{'type':'core.event.on-command@1','params':{'command':'which'}}",
           "{'type':'core.control.if@1','params':{'conditions':[{'type':'audio.music.is-playing@1','params':{'clip':{'asset':'a.wav'}}}],"
           "'then':[{'type':'core.debug.log@1','params':{'text':'a is playing'}}]}}");
    ev->sendCommand("go");
    auto& v = w.engine.voices;
    expectEqual(std::size_t(3), v.size(), "three voices");
    expectNear(0.4, v[0]->level, "sfx channel volume");
    expectEqual(std::string("b.wav"), v[1]->asset, "#0 is the first reference");
    w.seconds(0.5, 0.05);
    expectTrue(v[1]->level >= 0.45 && v[1]->level <= 0.55, "old music fades out: " + formatNumber(v[1]->level));
    expectTrue(v[2]->level >= 0.45 && v[2]->level <= 0.55, "new music fades in: " + formatNumber(v[2]->level));
    w.seconds(0.6, 0.05);
    expectTrue(!v[1]->playing, "old music stopped");
    expectNear(1, v[2]->level, "new music at full volume");
    w.host.sendCommand("which");
    expectEqual(std::vector<std::string>{"info: a is playing"}, w.logs, "logs");
}

STRAND_TEST(playSoundWaits, "Play sound can wait for the sound and play at an object") {
    World w;
    w.engine.things["bell"] = Thing();
    w.load("ringer", "{'type':'core.lifecycle.on-start@1'}",
           "{'type':'audio.sound.play@1','params':{'clip':{'asset':'ring.wav'},'space':'3d','at':{'object':'self'},'mode':'wait'}},"
           "{'type':'core.debug.log@1','params':{'text':'quiet'}}");
    w.seconds(0.5);
    expectTrue(w.logs.empty(), "still ringing");
    expectTrue(w.engine.voices.at(0)->at3d, "3D sound");
    w.engine.voices[0]->playing = false;
    w.seconds(0.1);
    expectEqual(std::vector<std::string>{"info: quiet"}, w.logs, "logs");
}

STRAND_TEST(saveAndLoad, "save and load restore variables and objects") {
    World w;
    w.engine.things["chest"].position = {10, 20, 0};
    w.engine.saved.push_back(modules::SavedObject{"chest", Object::named("chest"), true, true, true});
    Object chest = Object::named("chest");
    w.host.variables().set(Scope::Global, "coins", Value(0.0));
    w.host.variables().set(Scope::Local, "open", Value(false), chest);
    auto save = w.load("game", "{'type':'core.event.on-command@1','params':{'command':'save'}}", "{'type':'save.game.save@1','params':{'slot':2}}");
    auto load = w.load("game", "{'type':'core.event.on-command@1','params':{'command':'load'}}",
                       "{'type':'save.game.load@1','params':{'slot':2}},"
                       "{'type':'core.control.else@1','params':{'then':[{'type':'core.debug.log@1','params':{'text':'empty'}}]}}");
    w.load("game", "{'type':'save.game.on-load@1'}", "{'type':'core.debug.log@1','params':{'text':'loaded'}}");
    load->sendCommand("load");
    w.host.variables().set(Scope::Global, "coins", Value(7.0));
    w.host.variables().set(Scope::Local, "open", Value(true), chest);
    save->sendCommand("save");
    w.host.variables().set(Scope::Global, "coins", Value(1.0));
    w.host.variables().set(Scope::Local, "open", Value(false), chest);
    w.engine.things["chest"].position = {99, 99, 0};
    w.engine.things["chest"].active = false;
    load->sendCommand("load");
    expectNear(7, w.host.variables().get(Scope::Global, "coins").number(), "coins");
    expectTrue(w.host.variables().get(Scope::Local, "open", chest).boolean(), "open");
    expectNear(10, w.engine.things["chest"].position.x, "x");
    expectNear(20, w.engine.things["chest"].position.y, "y");
    expectTrue(w.engine.things["chest"].active, "active");
    expectEqual(std::vector<std::string>{"info: empty", "info: loaded"}, w.logs, "logs");
    Json saved = Json::parse(w.engine.saves.at(2));
    expectEqual(std::string("strand.save/0"), saved.find("format")->asString(), "format");
    expectEqual(std::string("Test"), saved.find("scene")->asString(), "scene");
    expectEqual(std::string(R"({"locals":{"open":true},"position":[10,20,0],"rotation":[0,0,0],"scale":[1,1,1],"active":true})"),
                saved.find("objects")->find("chest")->dump(), "chest entry");
    w.engine.saves[3] = "{\"format\":\"something-else\"}";
    bool rejected = false;
    try {
        modules::loadGame(w.host, 3);
    } catch (const StrandError& e) {
        rejected = e.code() == "invalid-value";
    }
    expectTrue(rejected, "other files are not loaded");
}

STRAND_TEST(unrealCatalogExport, "the Unreal catalog snapshot is what the C++ catalog exports") {
    const std::string path = std::string(STRAND_REPO_DIR) + "/engines/unreal/catalog/unreal.catalog.json";
    const std::string text = readTextFile(path);
    Json snapshot = Json::parse(text);
    Json own = Json::array();
    Behaviours behaviours = modules::behaviours();
    for (const auto& n : snapshot.find("nodes")->items()) {
        const std::string id = n.find("id")->asString();
        if (id.compare(0, 5, "core.") == 0) continue;
        own.push(n);
        if (id.compare(0, 7, "unreal.") != 0) continue;
        // the plugin's own nodes: placeholders, only the data is checked here
        const std::string kind = n.find("kind")->asString();
        Behaviour b;
        if (kind == "instruction") b.instruction = instructionOf([](InstructionContext&) { return Step::next(); });
        if (kind == "condition") b.condition = [](NodeContext&) { return false; };
        if (kind == "signal") b.signal = [](NodeContext&) { return Value(); };
        behaviours[id] = b;
    }
    Catalog catalog;
    addCoreNodes(catalog);
    catalog.addFromJson(Json::object({{"nodes", own}}), behaviours);
    std::string exported = catalog.toJson("unreal", "strand-unreal", kVersion).dump(2) + "\n";
    if (exported != text) {
        std::size_t at = 0;
        while (at < exported.size() && at < text.size() && exported[at] == text[at]) at++;
        throw Failure{"differs at byte " + std::to_string(at) + ": ..." + exported.substr(at > 40 ? at - 40 : 0, 80)};
    }
}

} // namespace

int main() {
    int passed = 0, failed = 0;
    for (const auto& t : registry()) {
        try {
            t.fn();
            passed++;
            std::cout << "PASS " << t.name << "\n";
        } catch (const Failure& f) {
            failed++;
            std::cout << "FAIL " << t.name << "\n   " << f.message << "\n";
        } catch (const std::exception& e) {
            failed++;
            std::cout << "FAIL " << t.name << "\n   exception: " << e.what() << "\n";
        }
    }
    std::cout << "\n" << passed << " passed, " << failed << " failed\n";
    return failed == 0 ? 0 : 1;
}
