// Strand for C++: the Tween, Input, Audio and Save modules, engine-free.
#include "strand/modules.hpp"

#include <algorithm>
#include <cctype>
#include <cmath>
#include <cstdlib>
#include <ctime>

namespace strand {
namespace modules {

namespace {

const char* const kEngineService = "strand.modules.engine";
const char* const kTweenService = "strand.modules.tweens";
const char* const kInputService = "strand.modules.input";
const char* const kSoundService = "strand.modules.sounds";
const char* const kOnPress = "input.button.on-press@1";
const char* const kOnRelease = "input.button.on-release@1";
const char* const kOnLoaded = "save.game.on-load@1";
const char* const kActionPrefix = "action:";
const double kDeadzone = 0.2;
const double kPi = 3.14159265358979323846;

struct EngineRef {
    Engine* engine;
};

std::string lower(std::string s) {
    for (char& c : s) c = static_cast<char>(std::tolower(static_cast<unsigned char>(c)));
    return s;
}

std::string trim(const std::string& s) {
    std::size_t a = s.find_first_not_of(" \t\r\n");
    if (a == std::string::npos) return "";
    std::size_t b = s.find_last_not_of(" \t\r\n");
    return s.substr(a, b - a + 1);
}

std::vector<std::string> split(const std::string& text, char sep) {
    std::vector<std::string> parts;
    std::size_t start = 0;
    for (;;) {
        std::size_t at = text.find(sep, start);
        parts.push_back(text.substr(start, at == std::string::npos ? std::string::npos : at - start));
        if (at == std::string::npos) break;
        start = at + 1;
    }
    return parts;
}

std::array<double, 2> limit(double x, double y) {
    double l2 = x * x + y * y;
    if (l2 > 1) {
        double l = std::sqrt(l2);
        return {x / l, y / l};
    }
    return {x, y};
}

double clamp01(double v) { return (std::max)(0.0, (std::min)(1.0, v)); }

Vec3 vec3Of(const std::vector<double>& c) {
    Vec3 v;
    if (!c.empty()) v.x = c[0];
    if (c.size() > 1) v.y = c[1];
    if (c.size() > 2) v.z = c[2];
    return v;
}

Vec3 lerp(const Vec3& a, const Vec3& b, double k) { return Vec3{a.x + (b.x - a.x) * k, a.y + (b.y - a.y) * k, a.z + (b.z - a.z) * k}; }

double shortestTurn(double from, double to) {
    double d = std::fmod(to - from, 360.0);
    if (d > 180) d -= 360;
    if (d < -180) d += 360;
    return d;
}

double outBounce(double x) {
    const double n = 7.5625, d = 2.75;
    if (x < 1 / d) return n * x * x;
    if (x < 2 / d) {
        x -= 1.5 / d;
        return n * x * x + 0.75;
    }
    if (x < 2.5 / d) {
        x -= 2.25 / d;
        return n * x * x + 0.9375;
    }
    x -= 2.625 / d;
    return n * x * x + 0.984375;
}

Behaviour instructionB(InstructionFactory f) {
    Behaviour b;
    b.instruction = std::move(f);
    return b;
}
Behaviour conditionB(ConditionFn f) {
    Behaviour b;
    b.condition = std::move(f);
    return b;
}
Behaviour signalB(SignalFn f) {
    Behaviour b;
    b.signal = std::move(f);
    return b;
}
template <typename T> InstructionFactory make() {
    return []() -> std::unique_ptr<Instruction> { return std::make_unique<T>(); };
}

std::string bindingOf(const CompiledNode& trigger) {
    auto b = trigger.literal("binding");
    return b && b->isText() ? b->text() : std::string();
}

std::string assetOf(NodeContext& ctx, const char* name, const char* what) {
    auto r = ctx.reference(name);
    if (!r || r->path.empty()) fail("invalid-value", std::string(what) + ": choose a clip");
    return engineOf(ctx.host).assetPath(ctx.event, r->path);
}

} // namespace

// ---------------------------------------------------------------------------------------------
// Engine defaults

void Engine::moveBy(const Object& obj, const Vec3& delta) {
    Vec3 p = position(obj, false);
    setPosition(obj, Vec3{p.x + delta.x, p.y + delta.y, p.z + delta.z}, false);
}

Vec3 Engine::planeOffset(double right, double up, const std::string& plane) {
    if (plane == "xz") return Vec3{right, 0, up};
    return Vec3{right, up, 0};
}

void Engine::keepOnScreen(const Object&, double) {}

std::string Engine::assetPath(const EventInstance&, const std::string& path) { return path; }

double Engine::random() { return static_cast<double>(std::rand()) / (static_cast<double>(RAND_MAX) + 1.0); }

void install(Host& host, Engine& engine) {
    host.service<EngineRef>(kEngineService, [&engine](Host&) { return std::make_shared<EngineRef>(EngineRef{&engine}); });
    Tweens& tweens = tweensOf(host);
    Sounds& sounds = soundsOf(host);
    InputState& input = inputOf(host);
    auto lastReal = std::make_shared<double>(host.realTime());
    Host* h = &host;
    host.onTicked([h, &tweens, &sounds, &input, lastReal](double dt) {
        double realDt = h->realTime() - *lastReal;
        *lastReal = h->realTime();
        tweens.step(dt, realDt);
        sounds.step(realDt);
        input.tick(*h);
    });
}

Tweens& tweensOf(Host& host) {
    return host.service<Tweens>(kTweenService, [](Host& h) { return std::make_shared<Tweens>(engineOf(h)); });
}
InputState& inputOf(Host& host) {
    return host.service<InputState>(kInputService, [](Host& h) { return std::make_shared<InputState>(engineOf(h)); });
}
Sounds& soundsOf(Host& host) {
    return host.service<Sounds>(kSoundService, [](Host& h) { return std::make_shared<Sounds>(engineOf(h)); });
}

Engine& engineOf(Host& host) {
    EngineRef* ref = host.tryService<EngineRef>(kEngineService);
    if (ref == nullptr) throw std::logic_error("strand::modules::install was not called on this Host");
    return *ref->engine;
}

// ---------------------------------------------------------------------------------------------
// Easing

double ease(const std::string& name, double x) {
    if (x <= 0) return 0;
    if (x >= 1) return 1;
    const double c1 = 1.70158, c2 = c1 * 1.525, c3 = c1 + 1, c4 = 2 * kPi / 3, c5 = 2 * kPi / 4.5;
    if (name == "linear") return x;
    if (name == "in-sine") return 1 - std::cos(x * kPi / 2);
    if (name == "out-sine") return std::sin(x * kPi / 2);
    if (name == "in-out-sine") return -(std::cos(kPi * x) - 1) / 2;
    if (name == "in-quad") return x * x;
    if (name == "out-quad") return 1 - (1 - x) * (1 - x);
    if (name == "in-out-quad") return x < 0.5 ? 2 * x * x : 1 - std::pow(-2 * x + 2, 2) / 2;
    if (name == "in-cubic") return x * x * x;
    if (name == "in-out-cubic") return x < 0.5 ? 4 * x * x * x : 1 - std::pow(-2 * x + 2, 3) / 2;
    if (name == "in-quart") return x * x * x * x;
    if (name == "out-quart") return 1 - std::pow(1 - x, 4);
    if (name == "in-out-quart") return x < 0.5 ? 8 * x * x * x * x : 1 - std::pow(-2 * x + 2, 4) / 2;
    if (name == "in-expo") return std::pow(2, 10 * x - 10);
    if (name == "out-expo") return 1 - std::pow(2, -10 * x);
    if (name == "in-out-expo") return x < 0.5 ? std::pow(2, 20 * x - 10) / 2 : (2 - std::pow(2, -20 * x + 10)) / 2;
    if (name == "in-back") return c3 * x * x * x - c1 * x * x;
    if (name == "out-back") return 1 + c3 * std::pow(x - 1, 3) + c1 * std::pow(x - 1, 2);
    if (name == "in-out-back")
        return x < 0.5 ? std::pow(2 * x, 2) * ((c2 + 1) * 2 * x - c2) / 2 : (std::pow(2 * x - 2, 2) * ((c2 + 1) * (x * 2 - 2) + c2) + 2) / 2;
    if (name == "in-elastic") return -std::pow(2, 10 * x - 10) * std::sin((x * 10 - 10.75) * c4);
    if (name == "out-elastic") return std::pow(2, -10 * x) * std::sin((x * 10 - 0.75) * c4) + 1;
    if (name == "in-out-elastic")
        return x < 0.5 ? -(std::pow(2, 20 * x - 10) * std::sin((20 * x - 11.125) * c5)) / 2
                       : std::pow(2, -20 * x + 10) * std::sin((20 * x - 11.125) * c5) / 2 + 1;
    if (name == "in-bounce") return 1 - outBounce(1 - x);
    if (name == "out-bounce") return outBounce(x);
    if (name == "in-out-bounce") return x < 0.5 ? (1 - outBounce(1 - 2 * x)) / 2 : (1 + outBounce(2 * x - 1)) / 2;
    return 1 - std::pow(1 - x, 3); // out-cubic, the default
}

// ---------------------------------------------------------------------------------------------
// Tweens

void TweenHandle::complete() {
    if (done) return;
    if (apply_ && engine_ != nullptr && engine_->isAlive(target_)) apply_(1);
    done = true;
}

std::shared_ptr<TweenHandle> Tweens::start(const Object& target, const std::string& property, double duration, const std::string& easeName,
                                           bool realTime, std::function<void(double)> apply) {
    for (auto& t : active_)
        if (t->target_ == target && t->property_ == property) t->kill();
    auto handle = std::make_shared<TweenHandle>();
    handle->target_ = target;
    handle->property_ = property;
    handle->duration_ = duration;
    handle->ease_ = easeName;
    handle->realTime_ = realTime;
    handle->apply_ = std::move(apply);
    handle->engine_ = engine_;
    active_.push_back(handle);
    if (duration <= 0) handle->complete();
    return handle;
}

int Tweens::kill(const Object& target) {
    int count = 0;
    for (auto& t : active_) {
        if (!t->done && t->target_ == target) {
            t->kill();
            count++;
        }
    }
    return count;
}

bool Tweens::isTweening(const Object& target) const {
    for (const auto& t : active_)
        if (!t->done && t->target_ == target) return true;
    return false;
}

void Tweens::step(double dt, double realDt) {
    auto list = active_;
    for (auto& t : list) {
        if (t->done) continue;
        if (!engine_->isAlive(t->target_)) {
            t->done = true;
            continue;
        }
        t->elapsed_ += t->realTime_ ? realDt : dt;
        double k = t->duration_ <= 0 ? 1 : (std::min)(1.0, t->elapsed_ / t->duration_);
        try {
            if (t->apply_) t->apply_(ease(t->ease_, k));
        } catch (const std::exception& e) {
            t->kill();
            engine_->log("error", std::string("Tween: ") + e.what());
        }
        if (k >= 1) t->done = true;
    }
    active_.erase(std::remove_if(active_.begin(), active_.end(), [](const std::shared_ptr<TweenHandle>& t) { return t->done; }), active_.end());
}

namespace {

// A tween Instruction: begin starts the tween and returns its handle.
class TweenInstruction : public Instruction {
public:
    using Begin = std::function<std::shared_ptr<TweenHandle>(InstructionContext&, Engine&, Tweens&, const Object&, double, const std::string&, bool)>;
    explicit TweenInstruction(const Begin* begin) : begin_(begin) {}
    Step enter(InstructionContext& ctx) override {
        Object target = ctx.requireObject("target");
        handle_ = (*begin_)(ctx, engineOf(ctx.host), tweensOf(ctx.host), target, (std::max)(0.0, ctx.number("duration")), ctx.enumValue("ease"),
                            ctx.enumValue("clock") == "real");
        if (!handle_ || handle_->done || ctx.enumValue("mode") == "continue") return Step::next();
        return Step::running();
    }
    Step tick(InstructionContext&) override { return !handle_ || handle_->done ? Step::next() : Step::running(); }
    // A canceled run stops the tween it was waiting for, so a restarted Event starts clean.
    void cancel(InstructionContext&) override {
        if (handle_) handle_->kill();
    }

private:
    const TweenInstruction::Begin* begin_;
    std::shared_ptr<TweenHandle> handle_;
};

InstructionFactory tweenOf(TweenInstruction::Begin begin) {
    auto shared = std::make_shared<TweenInstruction::Begin>(std::move(begin));
    return [shared]() -> std::unique_ptr<Instruction> { return std::make_unique<TweenInstruction>(shared.get()); };
}

InstructionFactory moveTween(bool absolute) {
    return tweenOf([absolute](InstructionContext& ctx, Engine& engine, Tweens& tweens, const Object& target, double duration, const std::string& easeName,
                              bool realTime) {
        bool local = ctx.enumValue("space") == "local";
        Vec3 v = vec3Of(ctx.vector(absolute ? "position" : "offset"));
        Engine* e = &engine;
        if (!absolute) {
            // Move by adds its offset bit by bit, so it combines with other movement on the same object.
            auto applied = std::make_shared<double>(0);
            return tweens.start(target, "move-by", duration, easeName, realTime, [e, target, v, local, applied](double k) {
                double d = k - *applied;
                *applied = k;
                Vec3 p = e->position(target, local);
                e->setPosition(target, Vec3{p.x + v.x * d, p.y + v.y * d, p.z + v.z * d}, local);
            });
        }
        Vec3 from = engine.position(target, local);
        return tweens.start(target, "position", duration, easeName, realTime,
                            [e, target, from, v, local](double k) { e->setPosition(target, lerp(from, v, k), local); });
    });
}

InstructionFactory rotateTween(bool absolute) {
    return tweenOf([absolute](InstructionContext& ctx, Engine& engine, Tweens& tweens, const Object& target, double duration, const std::string& easeName,
                              bool realTime) {
        bool local = ctx.enumValue("space") == "local";
        Vec3 angles = vec3Of(ctx.vector("angles"));
        Vec3 from = engine.rotation(target, local);
        Vec3 to = absolute ? Vec3{from.x + shortestTurn(from.x, angles.x), from.y + shortestTurn(from.y, angles.y), from.z + shortestTurn(from.z, angles.z)}
                           : Vec3{from.x + angles.x, from.y + angles.y, from.z + angles.z};
        Engine* e = &engine;
        return tweens.start(target, "rotation", duration, easeName, realTime, [e, target, from, to, local](double k) { e->setRotation(target, lerp(from, to, k), local); });
    });
}

} // namespace

// ---------------------------------------------------------------------------------------------
// Input

bool InputState::isSimulated(const std::string& binding) const {
    std::string key = lower(binding);
    return std::find(simulated_.begin(), simulated_.end(), key) != simulated_.end();
}

void InputState::simulate(const std::string& binding, bool held) {
    std::string key = lower(binding);
    auto it = std::find(simulated_.begin(), simulated_.end(), key);
    if (held && it == simulated_.end()) simulated_.push_back(key);
    if (!held && it != simulated_.end()) simulated_.erase(it);
}

bool InputState::isHeld(const std::string& binding) {
    if (binding.empty()) return false;
    if (binding.find('|') != std::string::npos) {
        for (const auto& part : split(binding, '|'))
            if (isHeld(trim(part))) return true;
        return false;
    }
    if (binding == "wasd" || binding == "arrows") {
        auto v = vector(binding);
        return v[0] * v[0] + v[1] * v[1] > 0.01;
    }
    if (!simulated_.empty() && isSimulated(binding)) return true;
    if (binding.compare(0, 7, kActionPrefix) == 0) {
        if (binding.find(',') == std::string::npos) return false;
        auto v = vector(binding);
        return v[0] * v[0] + v[1] * v[1] > 0.01;
    }
    std::size_t slash = binding.find('/');
    if (slash == std::string::npos) return false;
    std::string device = binding.substr(0, slash), name = binding.substr(slash + 1);
    if (device == "<Keyboard>") return engine_->isKeyDown(name);
    if (device == "<Mouse>") return engine_->isMouseDown(name);
    if (device == "<Gamepad>") return gamepadHeld(name);
    return false;
}

std::array<double, 2> InputState::vector(const std::string& binding) {
    if (binding.empty()) return {0, 0};
    if (binding.find('|') != std::string::npos) {
        double sx = 0, sy = 0;
        for (const auto& part : split(binding, '|')) {
            auto v = vector(trim(part));
            sx += v[0];
            sy += v[1];
        }
        return limit(sx, sy);
    }
    if (binding == "wasd") return keys("w", "s", "a", "d");
    if (binding == "arrows") return keys("upArrow", "downArrow", "leftArrow", "rightArrow");
    if (binding.compare(0, 7, kActionPrefix) == 0) {
        auto names = split(binding.substr(7), ',');
        auto s = [this](const std::string& n) { return isSimulated(kActionPrefix + trim(n)) ? 1.0 : 0.0; };
        if (names.size() == 4) return limit(s(names[1]) - s(names[0]), s(names[3]) - s(names[2]));
        return {s(names[0]), 0};
    }
    if (binding.compare(0, 10, "<Gamepad>/") == 0) {
        std::string name = binding.substr(10);
        if (name == "leftStick") return stick("leftX", "leftY");
        if (name == "rightStick") return stick("rightX", "rightY");
        if (name == "dpad") {
            double x = (gamepadHeld("dpad/right") ? 1 : 0) - (gamepadHeld("dpad/left") ? 1 : 0);
            double y = (gamepadHeld("dpad/up") ? 1 : 0) - (gamepadHeld("dpad/down") ? 1 : 0);
            return limit(x, y);
        }
        if (name == "leftTrigger") return {engine_->gamepadAxis("leftTrigger"), 0};
        if (name == "rightTrigger") return {engine_->gamepadAxis("rightTrigger"), 0};
    }
    return {isHeld(binding) ? 1.0 : 0.0, 0};
}

std::array<double, 2> InputState::keys(const char* up, const char* down, const char* left, const char* right) {
    auto held = [this](const char* k) { return isHeld(std::string("<Keyboard>/") + k) ? 1.0 : 0.0; };
    return limit(held(right) - held(left), held(up) - held(down));
}

std::array<double, 2> InputState::stick(const char* ax, const char* ay) {
    double x = engine_->gamepadAxis(ax), y = engine_->gamepadAxis(ay);
    if (std::sqrt(x * x + y * y) < kDeadzone) return {0, 0};
    return limit(x, y);
}

bool InputState::gamepadHeld(const std::string& name) {
    if (name == "leftTrigger") return engine_->gamepadAxis("leftTrigger") > 0.5;
    if (name == "rightTrigger") return engine_->gamepadAxis("rightTrigger") > 0.5;
    if (name == "leftStick") {
        auto v = stick("leftX", "leftY");
        return v[0] != 0 || v[1] != 0;
    }
    if (name == "rightStick") {
        auto v = stick("rightX", "rightY");
        return v[0] != 0 || v[1] != 0;
    }
    return engine_->isGamepadDown(name);
}

void InputState::tick(Host& host) {
    std::vector<std::string> list;
    for (const auto& ev : host.events()) {
        if (!ev->enabled()) continue;
        for (const auto& t : ev->compiled().triggers) {
            if (!t->enabled || (t->desc->id != kOnPress && t->desc->id != kOnRelease)) continue;
            std::string b = bindingOf(*t);
            if (std::find(list.begin(), list.end(), b) == list.end()) list.push_back(b);
        }
    }
    std::vector<std::string> pressed, released;
    for (const auto& b : list) {
        bool now = isHeld(b);
        auto it = std::find_if(held_.begin(), held_.end(), [&b](const std::pair<std::string, bool>& h) { return h.first == b; });
        bool before = it != held_.end() && it->second;
        if (it == held_.end()) held_.emplace_back(b, now);
        else it->second = now;
        if (now && !before) pressed.push_back(b);
        if (!now && before) released.push_back(b);
    }
    auto noArgs = [](EventInstance&) { return Args(); };
    if (!pressed.empty())
        host.fireAll(kOnPress, [&pressed](EventInstance&, const CompiledNode& t) {
            return std::find(pressed.begin(), pressed.end(), bindingOf(t)) != pressed.end();
        }, noArgs);
    if (!released.empty())
        host.fireAll(kOnRelease, [&released](EventInstance&, const CompiledNode& t) {
            return std::find(released.begin(), released.end(), bindingOf(t)) != released.end();
        }, noArgs);
}

namespace {

class MoveWithInput : public Instruction {
public:
    Step enter(InstructionContext& ctx) override {
        target_ = ctx.requireObject("target");
        last_ = ctx.now("game");
        return Step::running();
    }
    Step tick(InstructionContext& ctx) override {
        Engine& engine = engineOf(ctx.host);
        if (!engine.isAlive(target_)) return Step::next();
        double now = ctx.now("game");
        double dt = now - last_;
        last_ = now;
        auto v = inputOf(ctx.host).vector(ctx.text("binding"));
        double k = ctx.number("speed") * dt;
        if (v[0] != 0 || v[1] != 0) engine.moveBy(target_, engine.planeOffset(v[0] * k, v[1] * k, ctx.enumValue("plane")));
        if (ctx.boolean("onScreen")) engine.keepOnScreen(target_, ctx.number("margin"));
        return Step::running();
    }

private:
    Object target_;
    double last_ = 0;
};

} // namespace

// ---------------------------------------------------------------------------------------------
// Audio

struct Sounds::Playing {
    std::unique_ptr<Voice> voice;
    std::string asset, channel;
    double volume = 1, fade = 1, fadeFrom = 1, fadeTo = 1, fadeTime = 0, fadeLength = 0;
    bool stopAfterFade = false, stopped = false;
    void stop() {
        stopped = true;
        if (voice) voice->stop();
    }
};

bool Sounds::isPlaying(const Playing& p) { return !p.stopped && p.voice && p.voice->isPlaying(); }

double Sounds::volume(const std::string& channel) const {
    for (const auto& v : volumes_)
        if (v.first == channel) return v.second;
    return 1;
}

double Sounds::effective(const Playing& p) const { return p.volume * p.fade * volume(p.channel) * volume("master"); }

void Sounds::apply(Playing& p) {
    if (p.voice && !p.stopped) p.voice->setVolume(effective(p));
}

void Sounds::setVolume(const std::string& channel, double v) {
    v = clamp01(v);
    bool found = false;
    for (auto& entry : volumes_)
        if (entry.first == channel) {
            entry.second = v;
            found = true;
        }
    if (!found) volumes_.emplace_back(channel, v);
    for (auto& p : voices_) apply(*p);
}

std::shared_ptr<Sounds::Playing> Sounds::play(const std::string& asset, const std::string& channel, double v, double pitch, const Object* at) {
    auto p = std::make_shared<Playing>();
    p->asset = asset;
    p->channel = channel;
    p->volume = v;
    p->voice = engine_->play(asset, effective(*p), pitch, false, at);
    voices_.push_back(p);
    return p;
}

namespace {
void startFade(Sounds::Playing& p, double from, double to, double seconds, bool stop);
}

void Sounds::playMusic(const std::string& asset, double fade, double v, bool loop) {
    if (music_ && isPlaying(*music_) && music_->asset == asset && !music_->stopAfterFade) return;
    if (music_) startFade(*music_, music_->fade, 0, fade, true);
    auto m = std::make_shared<Playing>();
    m->asset = asset;
    m->channel = "music";
    m->volume = v;
    m->fade = fade > 0 ? 0 : 1;
    m->voice = engine_->play(asset, effective(*m), 1, loop, nullptr);
    music_ = m;
    voices_.push_back(m);
    if (fade > 0) startFade(*m, 0, 1, fade, false);
}

void Sounds::stopMusic(double fade) {
    if (!music_) return;
    if (fade > 0) startFade(*music_, music_->fade, 0, fade, true);
    else music_->stop();
    music_.reset();
}

bool Sounds::isMusicPlaying(const std::string* asset) const { return music_ && isPlaying(*music_) && (asset == nullptr || music_->asset == *asset); }

void Sounds::stopChannel(const std::string& channel, double fade) {
    auto copy = voices_;
    for (auto& p : copy) {
        if (channel != "all" && p->channel != channel) continue;
        if (fade > 0) startFade(*p, p->fade, 0, fade, true);
        else p->stop();
        if (p == music_) music_.reset();
    }
}

void Sounds::step(double realDt) {
    for (std::size_t i = voices_.size(); i-- > 0;) {
        Playing& p = *voices_[i];
        if (p.fadeLength > 0) {
            p.fadeTime += realDt;
            double k = (std::min)(1.0, p.fadeTime / p.fadeLength);
            p.fade = p.fadeFrom + (p.fadeTo - p.fadeFrom) * k;
            apply(p);
            if (k >= 1) {
                p.fadeLength = 0;
                if (p.stopAfterFade) p.stop();
            }
        }
        if (!isPlaying(p)) voices_.erase(voices_.begin() + static_cast<std::ptrdiff_t>(i));
    }
}

namespace {

void startFade(Sounds::Playing& p, double from, double to, double seconds, bool stop) {
    p.fadeFrom = from;
    p.fadeTo = to;
    p.fadeTime = 0;
    p.fadeLength = (std::max)(0.0001, seconds);
    p.stopAfterFade = stop;
    p.fade = from;
}

class PlaySoundInstruction : public Instruction {
public:
    Step enter(InstructionContext& ctx) override {
        std::string clip = assetOf(ctx, "clip", "Play sound");
        Object at;
        bool is3d = ctx.enumValue("space") == "3d";
        if (is3d) at = ctx.resolveObject("at");
        playing_ = soundsOf(ctx.host).play(clip, ctx.enumValue("channel"), ctx.number("volume"), ctx.number("pitch"), is3d && at ? &at : nullptr);
        if (ctx.enumValue("mode") == "wait") return Step::running();
        return Step::next();
    }
    Step tick(InstructionContext&) override { return playing_ && Sounds::isPlaying(*playing_) ? Step::running() : Step::next(); }

private:
    std::shared_ptr<Sounds::Playing> playing_;
};

} // namespace

// ---------------------------------------------------------------------------------------------
// Save

namespace {

double round5(double d) {
    double m = d * 100000;
    double r = m >= 0 ? std::floor(m + 0.5) : std::ceil(m - 0.5);
    return r / 100000;
}

Json vectorJson(const std::vector<double>& c) {
    Json a = Json::array();
    for (double x : c) a.push(Json(round5(x)));
    return a;
}

Json writeValues(const Variables::Store& values) {
    Json o = Json::object();
    for (const auto& v : values) { // a std::map: sorted by name
        const Value& value = v.second;
        if (value.isNumber()) o.set(v.first, Json(value.number()));
        else if (value.isText()) o.set(v.first, Json(value.text()));
        else if (value.isBool()) o.set(v.first, Json(value.boolean()));
        else if (value.isVector()) o.set(v.first, vectorJson(value.components()));
        // references and lists are not saved in v0
    }
    return o;
}

Value valueOf(const Json& j) {
    if (j.isNumber()) return Value(j.asNumber());
    if (j.isString()) return Value(j.asString());
    if (j.isBool()) return Value(j.asBool());
    if (j.isArray()) {
        std::vector<double> c;
        for (const auto& item : j.items()) c.push_back(item.isNumber() ? item.asNumber() : 0);
        return Value::vector(std::move(c));
    }
    return Value();
}

void readValues(Host& host, const Json& values, Scope scope, const Object& owner) {
    auto& vars = host.variables();
    for (const auto& m : values.members()) {
        Value value = valueOf(m.second);
        if (value.isNull()) continue;
        auto current = vars.tryGet(scope, m.first, owner);
        if (current && current->typeName() != value.typeName()) vars.remove(scope, m.first, owner);
        vars.set(scope, m.first, value, owner);
    }
}

std::string utcNow() {
    std::time_t now = std::time(nullptr);
    std::tm tm{};
#if defined(_WIN32)
    gmtime_s(&tm, &now);
#else
    gmtime_r(&now, &tm);
#endif
    char buffer[32];
    std::strftime(buffer, sizeof buffer, "%Y-%m-%dT%H:%M:%SZ", &tm);
    return buffer;
}

const Json* vector3At(const Json& data, const char* key) {
    const Json* v = data.find(key);
    if (v == nullptr || !v->isArray() || v->size() != 3) return nullptr;
    for (const auto& item : v->items())
        if (!item.isNumber()) return nullptr;
    return v;
}

Vec3 toVec3(const Json& v) { return Vec3{v[0].asNumber(), v[1].asNumber(), v[2].asNumber()}; }

} // namespace

void saveGame(Host& host, int slot, bool globals) {
    Engine& engine = engineOf(host);
    Json root = Json::object({{"format", Json(kSaveFormat)}, {"savedAt", Json(utcNow())}, {"scene", Json(engine.sceneName())}});
    if (globals) root.set("globals", writeValues(host.variables().snapshot(Scope::Global)));
    Json objects = Json::object();
    for (const auto& s : engine.savedObjects()) {
        if (s.key.empty() || objects.find(s.key) != nullptr || !engine.isAlive(s.object)) continue;
        Json entry = Json::object();
        if (s.locals) entry.set("locals", writeValues(host.variables().snapshot(Scope::Local, s.object)));
        if (s.transform) {
            Vec3 p = engine.position(s.object, false), r = engine.rotation(s.object, false), sc = engine.scale(s.object);
            entry.set("position", vectorJson({p.x, p.y, p.z}));
            entry.set("rotation", vectorJson({r.x, r.y, r.z}));
            entry.set("scale", vectorJson({sc.x, sc.y, sc.z}));
        }
        if (s.active) entry.set("active", Json(engine.isActive(s.object)));
        objects.set(s.key, entry);
    }
    root.set("objects", objects);
    try {
        engine.writeSave(slot, root.dump());
    } catch (const std::exception& e) {
        fail("invalid-value", "Save game: slot " + std::to_string(slot) + " could not be written (" + e.what() + ")");
    }
}

bool loadGame(Host& host, int slot) {
    Engine& engine = engineOf(host);
    if (!engine.saveExists(slot)) return false;
    auto text = engine.readSave(slot);
    if (!text) return false;
    Json root;
    try {
        root = Json::parse(*text);
    } catch (const JsonError&) {
        fail("invalid-value", "Slot " + std::to_string(slot) + " is not a Strand save file");
    }
    const Json* format = root.find("format");
    if (!root.isObject() || format == nullptr || format->asString() != kSaveFormat)
        fail("invalid-value", "Slot " + std::to_string(slot) + " is not a Strand save file");
    if (const Json* g = root.find("globals"))
        if (g->isObject()) readValues(host, *g, Scope::Global, Object());
    if (const Json* objects = root.find("objects")) {
        auto saved = engine.savedObjects();
        for (const auto& m : objects->members()) {
            auto it = std::find_if(saved.begin(), saved.end(), [&m](const SavedObject& s) { return s.key == m.first; });
            if (it == saved.end() || !m.second.isObject() || !engine.isAlive(it->object)) continue;
            const Json& data = m.second;
            if (const Json* locals = data.find("locals"))
                if (locals->isObject()) readValues(host, *locals, Scope::Local, it->object);
            if (const Json* p = vector3At(data, "position")) engine.setPosition(it->object, toVec3(*p), false);
            if (const Json* r = vector3At(data, "rotation")) engine.setRotation(it->object, toVec3(*r), false);
            if (const Json* s = vector3At(data, "scale")) engine.setScale(it->object, toVec3(*s));
            if (const Json* a = data.find("active"))
                if (a->isBool()) engine.setActive(it->object, a->asBool());
        }
    }
    return true;
}

// ---------------------------------------------------------------------------------------------
// Behaviours

namespace {

Behaviours makeBehaviours() {
    Behaviours b;
    // ---- tween
    b["tween.transform.move-to@1"] = instructionB(moveTween(true));
    b["tween.transform.move-by@1"] = instructionB(moveTween(false));
    b["tween.transform.rotate-to@1"] = instructionB(rotateTween(true));
    b["tween.transform.rotate-by@1"] = instructionB(rotateTween(false));
    b["tween.transform.scale-to@1"] = instructionB(tweenOf([](InstructionContext& ctx, Engine& engine, Tweens& tweens, const Object& target, double duration,
                                                              const std::string& easeName, bool realTime) {
        Vec3 from = engine.scale(target), to = vec3Of(ctx.vector("scale"));
        Engine* e = &engine;
        return tweens.start(target, "scale", duration, easeName, realTime, [e, target, from, to](double k) { e->setScale(target, lerp(from, to, k)); });
    }));
    b["tween.renderer.color-to@1"] = instructionB(tweenOf([](InstructionContext& ctx, Engine& engine, Tweens& tweens, const Object& target, double duration,
                                                             const std::string& easeName, bool realTime) {
        Color from = engine.color(target);
        Color to = parseColor(ctx.color("color")).value_or(from);
        Engine* e = &engine;
        return tweens.start(target, "color", duration, easeName, realTime, [e, target, from, to](double k) {
            e->setColor(target, Color{from.r + (to.r - from.r) * k, from.g + (to.g - from.g) * k, from.b + (to.b - from.b) * k, from.a + (to.a - from.a) * k});
        });
    }));
    b["tween.renderer.fade@1"] = instructionB(tweenOf([](InstructionContext& ctx, Engine& engine, Tweens& tweens, const Object& target, double duration,
                                                         const std::string& easeName, bool realTime) {
        double start = engine.color(target).a;
        double to = clamp01(ctx.number("alpha"));
        Engine* e = &engine;
        return tweens.start(target, "color", duration, easeName, realTime, [e, target, start, to](double k) {
            Color c = e->color(target);
            c.a = start + (to - start) * k;
            e->setColor(target, c);
        });
    }));
    b["tween.control.stop@1"] = instructionB(instructionOf([](InstructionContext& ctx) {
        tweensOf(ctx.host).kill(ctx.requireObject("target"));
        return Step::next();
    }));
    b["tween.control.is-tweening@1"] = conditionB([](NodeContext& ctx) { return tweensOf(ctx.host).isTweening(ctx.requireObject("target")); });

    // ---- input
    b[kOnPress] = Behaviour();
    b[kOnRelease] = Behaviour();
    b["input.button.is-held@1"] = conditionB([](NodeContext& ctx) { return inputOf(ctx.host).isHeld(ctx.text("binding")); });
    b["input.axis.vector@1"] = signalB([](NodeContext& ctx) {
        auto v = inputOf(ctx.host).vector(ctx.text("binding"));
        return Value::vector({v[0], v[1]});
    });
    b["input.pointer.position@1"] = signalB([](NodeContext& ctx) {
        auto p = engineOf(ctx.host).pointer();
        return Value::vector({p[0], p[1]});
    });
    b["input.move.with-input@1"] = instructionB(make<MoveWithInput>());

    // ---- audio
    b["audio.sound.play@1"] = instructionB(make<PlaySoundInstruction>());
    b["audio.music.play@1"] = instructionB(instructionOf([](InstructionContext& ctx) {
        std::string clip = assetOf(ctx, "clip", "Play music");
        soundsOf(ctx.host).playMusic(clip, ctx.number("fade"), ctx.number("volume"), ctx.boolean("loop"));
        return Step::next();
    }));
    b["audio.music.stop@1"] = instructionB(instructionOf([](InstructionContext& ctx) {
        soundsOf(ctx.host).stopMusic(ctx.number("fade"));
        return Step::next();
    }));
    b["audio.channel.set-volume@1"] = instructionB(instructionOf([](InstructionContext& ctx) {
        soundsOf(ctx.host).setVolume(ctx.enumValue("channel"), ctx.number("volume"));
        return Step::next();
    }));
    b["audio.channel.stop@1"] = instructionB(instructionOf([](InstructionContext& ctx) {
        soundsOf(ctx.host).stopChannel(ctx.enumValue("channel"), ctx.number("fade"));
        return Step::next();
    }));
    b["audio.music.is-playing@1"] = conditionB([](NodeContext& ctx) {
        auto r = ctx.reference("clip");
        if (!r || r->path.empty()) return soundsOf(ctx.host).isMusicPlaying(nullptr);
        std::string path = engineOf(ctx.host).assetPath(ctx.event, r->path);
        return soundsOf(ctx.host).isMusicPlaying(&path);
    });

    // ---- save
    b["save.game.save@1"] = instructionB(instructionOf([](InstructionContext& ctx) {
        saveGame(ctx.host, static_cast<int>(ctx.integer("slot")), ctx.boolean("globals"));
        return Step::next();
    }));
    b["save.game.load@1"] = instructionB(instructionOf([](InstructionContext& ctx) {
        if (!loadGame(ctx.host, static_cast<int>(ctx.integer("slot")))) return Step::fail();
        ctx.host.fireAll(kOnLoaded, nullptr, [](EventInstance&) { return Args(); });
        return Step::next();
    }));
    b["save.game.delete@1"] = instructionB(instructionOf([](InstructionContext& ctx) {
        Engine& engine = engineOf(ctx.host);
        int slot = static_cast<int>(ctx.integer("slot"));
        if (engine.saveExists(slot)) engine.deleteSave(slot);
        return Step::next();
    }));
    b["save.game.exists@1"] = conditionB([](NodeContext& ctx) { return engineOf(ctx.host).saveExists(static_cast<int>(ctx.integer("slot"))); });
    b[kOnLoaded] = Behaviour();
    return b;
}

} // namespace

const Behaviours& behaviours() {
    static const Behaviours all = makeBehaviours();
    return all;
}

} // namespace modules
} // namespace strand
