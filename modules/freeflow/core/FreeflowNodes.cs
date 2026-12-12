using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Freeflow
{
    /// <summary>Node ids of the freeflow module (spec: modules/freeflow/spec/freeflow-v0.md).</summary>
    public static class FreeflowIds
    {
        public const string Press = "freeflow.fighter.press@1";
        public const string FighterIs = "freeflow.fighter.is@1";
        public const string TakedownReady = "freeflow.fighter.takedown-ready@1";
        public const string Combo = "freeflow.fighter.combo@1";
        public const string BestCombo = "freeflow.fighter.best-combo@1";

        public const string EnemyAttack = "freeflow.enemy.attack@1";
        public const string EnemyIs = "freeflow.enemy.is@1";

        public const string Begin = "freeflow.fight.begin@1";
        public const string SlowEnemies = "freeflow.fight.slow-enemies@1";
        public const string FightIs = "freeflow.fight.is@1";
        public const string EnemiesLeft = "freeflow.fight.enemies-left@1";

        public const string OnHit = "freeflow.event.on-hit@1";
        public const string OnHurt = "freeflow.event.on-hurt@1";
        public const string OnCounter = "freeflow.event.on-counter@1";
        public const string OnEvade = "freeflow.event.on-evade@1";
        public const string OnCombo = "freeflow.event.on-combo@1";
        public const string OnTelegraph = "freeflow.event.on-telegraph@1";
        public const string OnDazed = "freeflow.event.on-dazed@1";
        public const string OnKnockedDown = "freeflow.event.on-knocked-down@1";
        public const string OnFightStart = "freeflow.event.on-fight-start@1";
        public const string OnFightEnd = "freeflow.event.on-fight-end@1";
    }

    /// <summary>Adds the freeflow module's nodes to a catalog. Engines add the world (see <see cref="IFreeflowWorld"/>).</summary>
    public static class FreeflowNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // ---- the fighter
            catalog.Add(NodeDescriptor.Instruction(FreeflowIds.Press, "Freeflow action", () => PressStep.Shared, Fighter(),
                    Enum("action", "strike", "strike", "counter", "evade", "stun", "takedown")
                        .WithOptionLabel("strike", "Strike").WithOptionLabel("counter", "Counter").WithOptionLabel("evade", "Evade")
                        .WithOptionLabel("stun", "Stun").WithOptionLabel("takedown", "Takedown")
                        .WithDescription("What to do, as if its button was pressed."))
                .WithDescription("Presses a freeflow button for a fighter: it is done now, or as soon as the move under way lets it (the press is kept for the fighter's buffer time). For demos, tutorials and AI fighters.")
                .WithIcon("hand-fist").WithSummary("{fighter} does {action}"));
            catalog.Add(NodeDescriptor.ForCondition(FreeflowIds.FighterIs, "Fighter is", c => FreeflowService.PhaseName(Fighter(c).Phase) == c.Enum("state"), Fighter(),
                    Enum("state", "free", "free", "striking", "countering", "evading", "stunning", "takedown", "hit", "dead")
                        .WithOptionLabel("free", "Free").WithOptionLabel("striking", "Striking").WithOptionLabel("countering", "Countering")
                        .WithOptionLabel("evading", "Evading").WithOptionLabel("stunning", "Stunning").WithOptionLabel("takedown", "Doing a takedown")
                        .WithOptionLabel("hit", "Hit").WithOptionLabel("dead", "Dead"))
                .WithDescription("True while a freeflow fighter does that: free (moving on its own), striking, countering, evading, stunning, doing a takedown, reeling from a hit, or dead.")
                .WithIcon("hand-fist").WithSummary("{fighter} is {state}"));
            catalog.Add(NodeDescriptor.ForCondition(FreeflowIds.TakedownReady, "Takedown ready", c => Fighter(c).TakedownReady, Fighter())
                .WithDescription("True when the combo has charged the special takedown: the Takedown button finishes the enemy in front at once.")
                .WithIcon("zap").WithSummary("{fighter} has a takedown ready"));
            catalog.Add(NodeDescriptor.ForSignal(FreeflowIds.Combo, "Combo", ParamType.Number, c => Value.FromNumber(Fighter(c).Combo), Fighter())
                .WithDescription("Blows landed in a row. A miss, a pause longer than the combo window or a hit taken breaks it.")
                .WithIcon("list-ordered").WithSummary("combo of {fighter}"));
            catalog.Add(NodeDescriptor.ForSignal(FreeflowIds.BestCombo, "Best combo", ParamType.Number, c => Value.FromNumber(Fighter(c).BestCombo), Fighter())
                .WithDescription("The longest combo of a fighter so far.")
                .WithIcon("trophy").WithSummary("best combo of {fighter}"));

            // ---- enemies
            catalog.Add(NodeDescriptor.Instruction(FreeflowIds.EnemyAttack, "Enemy attacks", () => EnemyAttackStep.Shared, Enemy())
                .WithDescription("Gives an enemy its turn to attack now, out of the Director's order: its warning goes on and it runs in to strike. Finishes with ok = false when it is busy (stunned, down, attacking) or its fight is not on.")
                .WithIcon("swords").WithSummary("{enemy} attacks"));
            catalog.Add(NodeDescriptor.ForCondition(FreeflowIds.EnemyIs, "Enemy is", c => EnemyIs(c), Enemy(),
                    Enum("state", "circling", "circling", "approach", "attacking", "hit", "stunned", "dazed", "down", "getting-up", "dead")
                        .WithOptionLabel("circling", "Circling").WithOptionLabel("approach", "Running in to attack").WithOptionLabel("attacking", "Attacking")
                        .WithOptionLabel("hit", "Reeling from a blow").WithOptionLabel("stunned", "Stunned").WithOptionLabel("dazed", "Dazed")
                        .WithOptionLabel("down", "Knocked down").WithOptionLabel("getting-up", "Getting up").WithOptionLabel("dead", "Dead"))
                .WithDescription("True while an enemy of a freeflow fight does that. Dazed: stunned because its daze meter broke.")
                .WithIcon("user-round").WithSummary("{enemy} is {state}"));

            // ---- the fight
            catalog.Add(NodeDescriptor.Instruction(FreeflowIds.Begin, "Begin fight", () => BeginStep.Shared, Fight())
                .WithDescription("Starts a freeflow fight now, whatever the distance (fights also start when the fighter comes near an enemy). Finishes with ok = false when it already started or ended, or it has no fighter or no enemy standing.")
                .WithIcon("flag").WithSummary("Begin the fight {fight}"));
            catalog.Add(NodeDescriptor.Instruction(FreeflowIds.SlowEnemies, "Slow enemies", () => SlowStep.Shared, Fight(),
                    Number("scale", 0.2).WithDescription("How fast their time runs: 0.2 is a fifth, 1 is normal."),
                    Number("seconds", 1).WithDescription("For how long, in real seconds."))
                .WithDescription("Slows a fight's enemies (their animations, movement and timers) while the fighter keeps its pace. A perfect dodge does this by itself.")
                .WithIcon("hourglass").WithSummary("Slow the enemies of {fight} to ×{scale} for {seconds} s"));
            catalog.Add(NodeDescriptor.ForCondition(FreeflowIds.FightIs, "Fight is", c => FreeflowService.PhaseName(FightOf(c).Phase) == c.Enum("state"), Fight(),
                    Enum("state", "fighting", "waiting", "fighting", "won", "lost")
                        .WithOptionLabel("waiting", "Waiting to start").WithOptionLabel("fighting", "On").WithOptionLabel("won", "Won").WithOptionLabel("lost", "Lost"))
                .WithDescription("True while a freeflow fight is in that state: waiting for the fighter, on, won (every enemy down for good) or lost (the fighter died).")
                .WithIcon("flag").WithSummary("the fight {fight} is {state}"));
            catalog.Add(NodeDescriptor.ForSignal(FreeflowIds.EnemiesLeft, "Enemies left", ParamType.Number, c => Value.FromNumber(FightOf(c).AliveCount), Fight())
                .WithDescription("How many enemies of a fight are still alive.")
                .WithIcon("users").WithSummary("enemies left in {fight}"));

            // ---- triggers
            catalog.Add(NodeDescriptor.Trigger(FreeflowIds.OnHit, "When its blow lands", KindParam())
                .WithDescription("Fires on a fighter's own Events for every blow that lands. Target is the enemy. Args: kind (strike, heavy, counter, stun, takedown), combo (after the blow), beatdown (a blow on a stunned enemy).")
                .WithIcon("hand-fist").WithSummary("When its[ {kind}] blow lands"));
            catalog.Add(NodeDescriptor.Trigger(FreeflowIds.OnHurt, "When it is hit in a fight")
                .WithDescription("Fires on the Events of whoever a freeflow blow lands on: an enemy hit by the fighter, or the fighter hit by an enemy. Target is who hit it. Args: kind (strike, heavy, counter, stun, takedown, or enemy for the fighter), damage.")
                .WithIcon("zap").WithSummary("When it is hit in a fight"));
            catalog.Add(NodeDescriptor.Trigger(FreeflowIds.OnCounter, "When it counters")
                .WithDescription("Fires on a fighter's own Events when it starts a counter: on a telegraphed attack, or the dodge counter after a perfect dodge. Target is the attacker. Args: dodge (true for the dodge counter).")
                .WithIcon("swords").WithSummary("When it counters"));
            catalog.Add(NodeDescriptor.Trigger(FreeflowIds.OnEvade, "When it evades")
                .WithDescription("Fires on a fighter's own Events when it evades. Target is the enemy it vaults over, if any. Args: perfect (it started just before an enemy blow landed: the enemies slow down and the next strike is a dodge counter), vault.")
                .WithIcon("wind").WithSummary("When it evades"));
            catalog.Add(NodeDescriptor.Trigger(FreeflowIds.OnCombo, "When the combo grows",
                    Enum("event", "any", "any", "freeflow", "takedown-ready", "milestone").WithOptionLabel("any", "Any of them")
                        .WithOptionLabel("freeflow", "Freeflow starts (faster blows)").WithOptionLabel("takedown-ready", "Takedown ready")
                        .WithOptionLabel("milestone", "Every 10 blows").WithDescription("Which moment."))
                .WithDescription("Fires on a fighter's own Events when its combo reaches a moment: freeflow starts, the takedown is charged, or every 10 blows. Args: event, combo.")
                .WithIcon("flame").WithSummary("When the combo reaches[ {event}]"));
            catalog.Add(NodeDescriptor.Trigger(FreeflowIds.OnTelegraph, "When it warns of an attack")
                .WithDescription("Fires on an enemy's own Events when it gets its turn to attack and its warning goes on (it can be countered from now on). Target is the fighter. Args: attack (the state of its blow).")
                .WithIcon("triangle-alert").WithSummary("When it warns of an attack"));
            catalog.Add(NodeDescriptor.Trigger(FreeflowIds.OnDazed, "When it is dazed")
                .WithDescription("Fires on an enemy's own Events when its daze meter breaks: it staggers on the spot, open to blows. Target is the fighter. Args: seconds.")
                .WithIcon("stars").WithSummary("When it is dazed"));
            catalog.Add(NodeDescriptor.Trigger(FreeflowIds.OnKnockedDown, "When it is knocked down")
                .WithDescription("Fires on an enemy's own Events when a heavy blow, a counter or a takedown throws it to the ground (it can be finished there). Target is the fighter.")
                .WithIcon("arrow-down").WithSummary("When it is knocked down"));
            catalog.Add(NodeDescriptor.Trigger(FreeflowIds.OnFightStart, "When the fight starts")
                .WithDescription("Fires on a Freeflow Director's own Events when its fight starts. Target is the fighter.")
                .WithIcon("flag").WithSummary("When the fight starts"));
            catalog.Add(NodeDescriptor.Trigger(FreeflowIds.OnFightEnd, "When the fight ends")
                .WithDescription("Fires on a Freeflow Director's own Events when its fight ends. Target is the fighter. Args: won (true: every enemy is down for good; false: the fighter died).")
                .WithIcon("flag").WithSummary("When the fight ends"));
            return catalog;
        }

        static ParamDescriptor Fighter() => Object("fighter").WithDescription("The fighter (an object with a Strand Freeflow Fighter). Self by default.");
        static ParamDescriptor Enemy() => Object("enemy").WithDescription("The enemy (an object with a Strand Freeflow Enemy). Self by default.");
        static ParamDescriptor Fight() => Object("fight").WithDescription("The fight (an object with a Strand Freeflow Director). Self by default.");

        static ParamDescriptor KindParam() =>
            Enum("kind", "any", "any", "strike", "heavy", "counter", "stun", "takedown").WithOptionLabel("any", "Any blow").WithOptionLabel("strike", "Strike")
                .WithOptionLabel("heavy", "Heavy").WithOptionLabel("counter", "Counter").WithOptionLabel("stun", "Stun").WithOptionLabel("takedown", "Takedown")
                .WithDescription("Only this kind of blow.");

        internal static FreeflowService Service(NodeContext c) => FreeflowService.Of(c.Host);
        internal static FreeflowFighter Fighter(NodeContext c) => Service(c).Fighter(c.RequireObject("fighter"));
        internal static FreeflowFight FightOf(NodeContext c) => Service(c).Fight(c.RequireObject("fight"));

        static bool EnemyIs(NodeContext c)
        {
            var obj = c.RequireObject("enemy");
            var e = Service(c).Enemy(obj);
            if (e == null) throw new StrandException(ErrorCodes.InvalidValue, $"{c.Host.NameOf(obj)} is not an enemy of a freeflow fight. Add a Strand Freeflow Enemy under a Freeflow Director.");
            var state = c.Enum("state");
            return state == "dazed" ? e.IsDazed : FreeflowService.PhaseName(e.Phase) == state;
        }

        internal static FreeflowAction ParseAction(string name) => name switch
        {
            "counter" => FreeflowAction.Counter,
            "evade" => FreeflowAction.Evade,
            "stun" => FreeflowAction.Stun,
            "takedown" => FreeflowAction.Takedown,
            _ => FreeflowAction.Strike,
        };
    }

    sealed class PressStep : Instruction
    {
        public static readonly PressStep Shared = new PressStep();

        protected override Step Enter(InstructionContext ctx)
        {
            FreeflowNodes.Service(ctx).Press(ctx.RequireObject("fighter"), FreeflowNodes.ParseAction(ctx.Enum("action")));
            return Step.Next;
        }
    }

    sealed class EnemyAttackStep : Instruction
    {
        public static readonly EnemyAttackStep Shared = new EnemyAttackStep();

        protected override Step Enter(InstructionContext ctx) =>
            FreeflowNodes.Service(ctx).ForceAttack(ctx.RequireObject("enemy")) ? Step.Next : Step.Fail;
    }

    sealed class BeginStep : Instruction
    {
        public static readonly BeginStep Shared = new BeginStep();

        protected override Step Enter(InstructionContext ctx) =>
            FreeflowNodes.Service(ctx).Begin(ctx.RequireObject("fight")) ? Step.Next : Step.Fail;
    }

    sealed class SlowStep : Instruction
    {
        public static readonly SlowStep Shared = new SlowStep();

        protected override Step Enter(InstructionContext ctx)
        {
            FreeflowNodes.Service(ctx).SlowEnemies(ctx.RequireObject("fight"), ctx.Number("scale"), System.Math.Max(0, ctx.Number("seconds")));
            return Step.Next;
        }
    }
}
