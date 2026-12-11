// Strand for C++: behaviour of the core catalog. Titles, parameters and presentation come from
// core_catalog.inc, generated from the C# core's catalog, so every engine shows the same nodes.
#include "strand/core_nodes.hpp"

#include "strand/runtime.hpp"

namespace strand {

namespace {

#include "core_catalog.inc"

class WhileInstruction : public Instruction {
public:
    Step enter(InstructionContext& ctx) override {
        if (ctx.checkAll("conditions")) return Step::push("body");
        return Step::next();
    }
    Step child(InstructionContext& ctx, Outcome outcome) override {
        if (outcome == Outcome::Break) return Step::next();
        if (outcome == Outcome::Stop) return Step::jumpTo(Jump::Stop);
        return enter(ctx);
    }
};

class RepeatInstruction : public Instruction {
public:
    Step enter(InstructionContext& ctx) override {
        left_ = ctx.integer("count");
        return nextRound();
    }
    Step child(InstructionContext&, Outcome outcome) override {
        if (outcome == Outcome::Break) return Step::next();
        if (outcome == Outcome::Stop) return Step::jumpTo(Jump::Stop);
        return nextRound();
    }

private:
    long long left_ = 0;
    Step nextRound() {
        if (left_ <= 0) return Step::next();
        left_--;
        return Step::push("body");
    }
};

class WaitSecondsInstruction : public Instruction {
public:
    Step enter(InstructionContext& ctx) override {
        seconds_ = ctx.number("seconds");
        clock_ = ctx.enumValue("clock");
        start_ = ctx.now(clock_);
        if (seconds_ <= 0) return Step::next();
        return Step::running();
    }
    Step tick(InstructionContext& ctx) override {
        if (ctx.now(clock_) - start_ >= seconds_ - kEpsilon) return Step::next();
        return Step::running();
    }

private:
    double seconds_ = 0, start_ = 0;
    std::string clock_;
};

class WaitFramesInstruction : public Instruction {
public:
    Step enter(InstructionContext& ctx) override {
        frames_ = ctx.integer("frames");
        start_ = ctx.host.frame();
        if (frames_ <= 0) return Step::next();
        return Step::running();
    }
    Step tick(InstructionContext& ctx) override {
        if (ctx.host.frame() - start_ >= frames_) return Step::next();
        return Step::running();
    }

private:
    long long frames_ = 0, start_ = 0;
};

template <typename T> InstructionFactory factoryOf() {
    return []() -> std::unique_ptr<Instruction> { return std::make_unique<T>(); };
}

Behaviour instructionBehaviour(InstructionFactory f) {
    Behaviour b;
    b.instruction = std::move(f);
    return b;
}

Behaviour conditionBehaviour(ConditionFn f) {
    Behaviour b;
    b.condition = std::move(f);
    return b;
}

Behaviour signalBehaviour(SignalFn f) {
    Behaviour b;
    b.signal = std::move(f);
    return b;
}

Behaviours makeCoreBehaviours() {
    Behaviours b;
    // Triggers: the runtime fires them.
    b[ids::kOnStart] = Behaviour();
    b[ids::kOnTick] = Behaviour();
    b[ids::kOnCommand] = Behaviour();
    b[ids::kOnChange] = Behaviour();

    // ---- control flow
    b["core.control.if@1"] = instructionBehaviour(instructionOf([](InstructionContext& ctx) {
        if (ctx.checkAll("conditions")) return Step::push("then");
        return Step::fail();
    }));
    b["core.control.else-if@1"] = instructionBehaviour(instructionOf([](InstructionContext& ctx) {
        if (ctx.prev.ok) return Step::next();
        if (ctx.checkAll("conditions")) return Step::push("then");
        return Step::fail();
    }));
    b["core.control.else@1"] = instructionBehaviour(instructionOf([](InstructionContext& ctx) {
        if (ctx.prev.ok) return Step::next();
        return Step::push("then");
    }));
    b["core.control.while@1"] = instructionBehaviour(factoryOf<WhileInstruction>());
    b["core.control.repeat@1"] = instructionBehaviour(factoryOf<RepeatInstruction>());
    const std::pair<const char*, Jump> jumps[] = {
        {"exit", Jump::Exit}, {"restart", Jump::Restart}, {"break", Jump::Break}, {"continue", Jump::Continue}, {"stop", Jump::Stop}};
    for (const auto& j : jumps) {
        Jump jump = j.second;
        b[std::string("core.control.") + j.first + "@1"] = instructionBehaviour(instructionOf([jump](InstructionContext& ctx) {
            if (ctx.checkAll("conditions")) return Step::jumpTo(jump);
            return Step::next();
        }));
    }

    // ---- waiting
    b["core.control.wait-seconds@1"] = instructionBehaviour(factoryOf<WaitSecondsInstruction>());
    b["core.control.wait-frames@1"] = instructionBehaviour(factoryOf<WaitFramesInstruction>());
    StepFn waitUntil = [](InstructionContext& ctx) { return ctx.checkAll("conditions") ? Step::next() : Step::running(); };
    b["core.control.wait-until@1"] = instructionBehaviour(instructionOf(waitUntil, waitUntil));
    StepFn waitWhile = [](InstructionContext& ctx) { return ctx.checkAll("conditions") ? Step::running() : Step::next(); };
    b["core.control.wait-while@1"] = instructionBehaviour(instructionOf(waitWhile, waitWhile));

    // ---- data and debug
    b["core.variables.set@1"] = instructionBehaviour(instructionOf([](InstructionContext& ctx) {
        ctx.host.variables().set(parseScope(ctx.enumValue("scope")), ctx.text("name"), ctx.any("value"), ctx.event.localScope());
        return Step::next();
    }));
    b["core.debug.log@1"] = instructionBehaviour(instructionOf([](InstructionContext& ctx) {
        if (ctx.host.tracer || ctx.host.logHandler) ctx.log(ctx.any("text").toText(), ctx.enumValue("level"));
        return Step::next();
    }));

    // ---- conditions
    b["core.logic.true@1"] = conditionBehaviour([](NodeContext&) { return true; });
    b["core.logic.false@1"] = conditionBehaviour([](NodeContext&) { return false; });
    b["core.logic.is-true@1"] = conditionBehaviour([](NodeContext& ctx) { return ctx.boolean("value"); });
    b["core.logic.all@1"] = conditionBehaviour([](NodeContext& ctx) { return ctx.checkAll("conditions"); });
    b["core.logic.any@1"] = conditionBehaviour([](NodeContext& ctx) { return ctx.checkAny("conditions"); });
    b["core.compare.number@1"] = conditionBehaviour([](NodeContext& ctx) {
        double a = ctx.number("a"), c = ctx.number("b");
        std::string op = ctx.enumValue("op");
        if (op == "eq") return a == c;
        if (op == "ne") return a != c;
        if (op == "lt") return a < c;
        if (op == "le") return a <= c;
        if (op == "gt") return a > c;
        return a >= c;
    });
    b["core.compare.text@1"] = conditionBehaviour([](NodeContext& ctx) {
        std::string a = ctx.text("a"), c = ctx.text("b");
        std::string op = ctx.enumValue("op");
        if (op == "eq") return a == c;
        if (op == "ne") return a != c;
        return a.find(c) != std::string::npos;
    });

    // ---- signals
    b["core.variables.get@1"] = signalBehaviour([](NodeContext& ctx) {
        return ctx.host.variables().get(parseScope(ctx.enumValue("scope")), ctx.text("name"), ctx.event.localScope());
    });
    b["core.math.add@1"] = signalBehaviour([](NodeContext& ctx) { return Value(ctx.number("a") + ctx.number("b")); });
    b["core.math.subtract@1"] = signalBehaviour([](NodeContext& ctx) { return Value(ctx.number("a") - ctx.number("b")); });
    b["core.math.multiply@1"] = signalBehaviour([](NodeContext& ctx) { return Value(ctx.number("a") * ctx.number("b")); });
    b["core.text.concat@1"] = signalBehaviour([](NodeContext& ctx) {
        std::string out;
        for (const auto& part : ctx.values("parts")) out += part.toText();
        return Value(out);
    });
    b["core.args.param@1"] = signalBehaviour([](NodeContext& ctx) {
        const Value* v = ctx.args.param(ctx.text("name"));
        return v != nullptr ? *v : Value();
    });
    b["core.time.now@1"] = signalBehaviour([](NodeContext& ctx) { return Value(ctx.now(ctx.enumValue("clock"))); });
    b["core.time.frame@1"] = signalBehaviour([](NodeContext& ctx) { return Value(static_cast<double>(ctx.host.frame())); });
    return b;
}

} // namespace

const Behaviours& coreBehaviours() {
    static const Behaviours behaviours = makeCoreBehaviours();
    return behaviours;
}

std::string coreCatalogJson() {
    std::string text;
    for (const char* piece : kCoreCatalogPieces) text += piece;
    return text;
}

Catalog& addCoreNodes(Catalog& catalog) { return catalog.addFromJson(Json::parse(coreCatalogJson()), coreBehaviours()); }

} // namespace strand
