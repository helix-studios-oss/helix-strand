// Strand for C++: the Tween, Input, Audio and Save modules, engine-free. They keep the same ids,
// parameters and behaviour as in Unity, Godot, Strand Stage and LÖVE; an engine adapter implements
// strand::modules::Engine (transforms, colors, devices, save storage) and installs them on a Host.
//
//   MyEngine engine;                          // implements strand::modules::Engine
//   strand::modules::install(host, engine);   // services and per-tick work
//   // behaviours: strand::modules::behaviours() (merge with the engine's own for addFromJson)
#pragma once

#include <array>
#include <functional>
#include <memory>
#include <optional>
#include <string>
#include <vector>

#include "strand/catalog.hpp"
#include "strand/runtime.hpp"
#include "strand/value.hpp"

namespace strand {
namespace modules {

struct Vec3 {
    double x = 0, y = 0, z = 0;
};

// A playing sound, as the engine gives it.
class Voice {
public:
    virtual ~Voice() = default;
    virtual void setVolume(double volume) = 0;
    virtual bool isPlaying() const = 0;
    virtual void stop() = 0;
};

// An object whose state a save keeps (in Unity a Save State, in Unreal a Strand Event with a Save ID).
struct SavedObject {
    std::string key;
    Object object;
    bool locals = true;
    bool transform = false;
    bool active = false;
};

// What the modules need from an engine. Objects are those the Host's objectResolver gives.
class Engine {
public:
    virtual ~Engine() = default;

    virtual bool isAlive(const Object& obj) = 0;
    virtual std::string nameOf(const Object& obj) = 0;

    // ---- transforms (engine units; rotations are Euler angles in degrees)
    virtual Vec3 position(const Object& obj, bool local) = 0;
    virtual void setPosition(const Object& obj, const Vec3& p, bool local) = 0;
    virtual Vec3 rotation(const Object& obj, bool local) = 0;
    virtual void setRotation(const Object& obj, const Vec3& r, bool local) = 0;
    virtual Vec3 scale(const Object& obj) = 0;
    virtual void setScale(const Object& obj, const Vec3& s) = 0;
    // The tint of an object (materials, sprites, lights) and its opacity in a.
    virtual Color color(const Object& obj) = 0;
    virtual void setColor(const Object& obj, const Color& c) = 0;
    // Moves an object by a world offset for Move with input; engines stop it at walls when they can.
    virtual void moveBy(const Object& obj, const Vec3& delta);
    // The world offset of an input direction (right, up) on a plane of Move with input: xy (right
    // and up, for side views) or xz (right and forward, on the ground). The default suits y-up
    // engines: xy gives (right, up, 0) and xz gives (right, 0, up).
    virtual Vec3 planeOffset(double right, double up, const std::string& plane);
    // Keeps an object inside the camera's view (Move with input, Stay on screen).
    virtual void keepOnScreen(const Object& obj, double margin);
    virtual bool isActive(const Object& obj) = 0;
    virtual void setActive(const Object& obj, bool active) = 0;

    // ---- input: key names as in bindings (space, a, f5, leftShift, upArrow…), mouse buttons
    // (leftButton…), gamepad controls (buttonSouth, dpad/up…) and axes (leftX, leftY, rightX,
    // rightY, leftTrigger, rightTrigger; y up)
    virtual bool isKeyDown(const std::string& key) = 0;
    virtual bool isMouseDown(const std::string& button) = 0;
    virtual bool isGamepadDown(const std::string& control) = 0;
    virtual double gamepadAxis(const std::string& axis) = 0;
    virtual std::array<double, 2> pointer() = 0;

    // The asset an asset parameter names, for play: "#2" is the third of the Event's references
    // and other paths are the engine's own (/Game/Audio/Door.Door). The default keeps the path.
    virtual std::string assetPath(const EventInstance& event, const std::string& path);

    // ---- audio: plays an asset path; at is the object a 3D sound plays at (nullptr for 2D).
    // Returns nullptr when nothing plays (no device, missing asset).
    virtual std::unique_ptr<Voice> play(const std::string& asset, double volume, double pitch, bool loop, const Object* at) = 0;

    // ---- saves
    virtual bool saveExists(int slot) = 0;
    virtual std::optional<std::string> readSave(int slot) = 0;
    virtual void writeSave(int slot, const std::string& text) = 0;
    virtual void deleteSave(int slot) = 0;
    virtual std::vector<SavedObject> savedObjects() = 0;
    virtual std::string sceneName() = 0;

    virtual void log(const std::string& level, const std::string& text) = 0;
    // Random numbers in [0, 1).
    virtual double random();
};

// Installs the modules on a Host: services for the engine, and the per-tick work (tweens, sound
// fades, On press and On release). The engine must outlive the Host.
void install(Host& host, Engine& engine);

// The engine a Host was installed with (throws when there is none).
Engine& engineOf(Host& host);

// Behaviour of the module nodes: tween.*, input.*, audio.*, save.*.
const Behaviours& behaviours();

// The eased value of x in 0..1 (0 and 1 at the ends, whatever the curve). Unknown names use out-cubic.
double ease(const std::string& name, double x);

// ---- services, for adapters and tests

class Tweens;
class Sounds;
class InputState;

// Tweens: start(target, property, duration, ease, realTime, apply) starts a tween of one property;
// a tween of the same property of the same object ends first.
class TweenHandle {
public:
    bool done = false;
    void kill() { done = true; }
    void complete();

private:
    friend class Tweens;
    Object target_;
    std::string property_;
    double elapsed_ = 0, duration_ = 0;
    std::string ease_;
    bool realTime_ = false;
    std::function<void(double)> apply_;
    Engine* engine_ = nullptr;
};

class Tweens {
public:
    explicit Tweens(Engine& engine) : engine_(&engine) {}
    std::shared_ptr<TweenHandle> start(const Object& target, const std::string& property, double duration, const std::string& ease,
                                       bool realTime, std::function<void(double)> apply);
    int kill(const Object& target);
    bool isTweening(const Object& target) const;
    void step(double dt, double realDt);

private:
    Engine* engine_;
    std::vector<std::shared_ptr<TweenHandle>> active_;
};

// Input bindings written like the Unity Input System's paths ("<Keyboard>/space",
// "<Mouse>/leftButton", "<Gamepad>/buttonSouth"), plus "wasd", "arrows", "<Gamepad>/leftStick",
// "action:name" (held by code: simulate) and several bindings joined with "|".
class InputState {
public:
    explicit InputState(Engine& engine) : engine_(&engine) {}
    bool isHeld(const std::string& binding);
    // A direction: x right, y up, length at most 1.
    std::array<double, 2> vector(const std::string& binding);
    // Holds a binding by code (replays, tests, Blueprint-driven actions such as action:jump).
    void simulate(const std::string& binding, bool held);

private:
    friend void install(Host&, Engine&);
    Engine* engine_;
    std::vector<std::string> simulated_;
    std::vector<std::pair<std::string, bool>> held_;
    bool isSimulated(const std::string& binding) const;
    bool gamepadHeld(const std::string& name);
    std::array<double, 2> keys(const char* up, const char* down, const char* left, const char* right);
    std::array<double, 2> stick(const char* ax, const char* ay);
    void tick(Host& host);
};

class Sounds {
public:
    explicit Sounds(Engine& engine) : engine_(&engine) {}
    struct Playing;
    std::shared_ptr<Playing> play(const std::string& asset, const std::string& channel, double volume, double pitch, const Object* at);
    void playMusic(const std::string& asset, double fade, double volume, bool loop);
    void stopMusic(double fade);
    bool isMusicPlaying(const std::string* asset) const;
    void setVolume(const std::string& channel, double volume);
    double volume(const std::string& channel) const;
    void stopChannel(const std::string& channel, double fade);
    void step(double realDt);
    static bool isPlaying(const Playing& p);

private:
    Engine* engine_;
    std::vector<std::pair<std::string, double>> volumes_;
    std::vector<std::shared_ptr<Playing>> voices_;
    std::shared_ptr<Playing> music_;
    double effective(const Playing& p) const;
    void apply(Playing& p);
};

// The services of a Host the modules were installed on.
Tweens& tweensOf(Host& host);
InputState& inputOf(Host& host);
Sounds& soundsOf(Host& host);

constexpr const char* kSaveFormat = "strand.save/0";
// Saves global variables (when globals) and the engine's saved objects to a slot.
void saveGame(Host& host, int slot, bool globals);
// Restores a slot; false when it is empty.
bool loadGame(Host& host, int slot);

} // namespace modules
} // namespace strand
