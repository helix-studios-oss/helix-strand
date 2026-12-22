using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Strand.Catalog;
using Strand.Modules.Behavior;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Perception
{
    /// <summary>
    /// The Perception module on one Host. Every tick each perceiver senses the targets it watches: sight
    /// (cones, distance, light, cover), touch and scent raise its awareness of them; noises raise it when they
    /// are made. Awareness fades after a while without news. Stage changes, noises heard and evidence noticed
    /// fire the perceiver's own Triggers.
    /// </summary>
    public sealed class PerceptionService
    {
        public const double SuspiciousAt = 0.2;
        public const double AlertAt = 0.6;

        /// <summary>Noises and scent make a perceiver alert at most: only sight and touch make it aware.</summary>
        public const double HeardCap = 0.75;

        const double PeripheralFactor = 0.35;
        const double FeelSpeed = 3;
        const double SmellSpeed = 0.35;
        const double HearGain = 0.35;
        const double StepEvery = 0.45;
        const double NoticeVisibility = 0.15;

        /// <summary>Below this visibility a target is not seen at all (a crouched shadow far away).</summary>
        public const double SeenAt = 0.12;

        readonly Host host;
        readonly Dictionary<object, Perceiver> perceivers = new Dictionary<object, Perceiver>();
        readonly List<Perceiver> order = new List<Perceiver>();
        readonly Dictionary<object, EvidenceState> evidence = new Dictionary<object, EvidenceState>();
        readonly Dictionary<object, List<ScentPoint>> scents = new Dictionary<object, List<ScentPoint>>();
        readonly Dictionary<object, double> lastDrop = new Dictionary<object, double>();
        readonly Dictionary<object, double> lastStep = new Dictionary<object, double>();
        readonly Dictionary<string, List<object>> watched = new Dictionary<string, List<object>>(StringComparer.Ordinal);
        readonly ConditionalWeakTable<EventInstance, object?[]> ownerOf = new ConditionalWeakTable<EventInstance, object?[]>();
        readonly Queue<Action> pending = new Queue<Action>();
        readonly List<EventInstance> eventBuffer = new List<EventInstance>();
        bool flushing;

        PerceptionService(Host host)
        {
            this.host = host;
            host.Ticked += OnTicked;
        }

        public static PerceptionService Of(Host host) => host.Service(h => new PerceptionService(h));

        public Host Host => host;

        /// <summary>The engine's world. Defaults to a <see cref="SimplePerceptionWorld"/>.</summary>
        public IPerceptionWorld World { get; set; } = new SimplePerceptionWorld();

        /// <summary>Light everywhere, 0 (pitch dark) to 1, added to the lights' own.</summary>
        public double AmbientLight { get; set; } = 0.25;

        /// <summary>Din everywhere, 0 to 1: noises are heard that much less far.</summary>
        public double AmbientDin { get; set; }

        public IReadOnlyList<Perceiver> Perceivers => order;
        public IReadOnlyCollection<EvidenceState> Evidence => evidence.Values;

        /// <summary>Raised when a perceiver's awareness of a target changes stage (with the previous stage).</summary>
        public event Action<Perceiver, Awareness, AwarenessStage>? StageChanged;

        /// <summary>Raised for every noise made: source, position, radius, tag.</summary>
        public event Action<object?, Point3, double, string>? NoiseMade;

        // ---- perceivers

        public Perceiver Perceiver(object obj)
        {
            if (obj == null) throw new ArgumentNullException(nameof(obj));
            if (!perceivers.TryGetValue(obj, out var p))
            {
                p = new Perceiver(obj);
                perceivers[obj] = p;
                order.Add(p);
            }
            return p;
        }

        public bool TryGetPerceiver(object obj, out Perceiver perceiver) => perceivers.TryGetValue(obj, out perceiver!);

        /// <summary>The awareness a perceiver has of a target, or null when it never sensed it.</summary>
        public Awareness? AwarenessOf(object perceiver, object target) =>
            perceivers.TryGetValue(perceiver, out var p) && p.targets.TryGetValue(target, out var a) ? a : null;

        /// <summary>The object an Event belongs to (its Self).</summary>
        public object? OwnerOf(EventInstance ev)
        {
            if (!ownerOf.TryGetValue(ev, out var box))
            {
                box = new[] { host.ResolveObject(ev, RunArgs.Empty, null) };
                ownerOf.Add(ev, box);
            }
            return box[0];
        }

        public static AwarenessStage StageOf(double value) =>
            value >= 1 - 1e-9 ? AwarenessStage.Aware : value >= AlertAt ? AwarenessStage.Alert : value >= SuspiciousAt ? AwarenessStage.Suspicious : AwarenessStage.None;

        public static string Name(AwarenessStage stage) => stage switch
        {
            AwarenessStage.Suspicious => "suspicious",
            AwarenessStage.Alert => "alert",
            AwarenessStage.Aware => "aware",
            _ => "none",
        };

        // ---- awareness

        /// <summary>Sets a perceiver's awareness of a target (0 to 1), as if it just sensed it there.</summary>
        public void SetAwareness(object perceiver, object target, double value)
        {
            var a = Perceiver(perceiver).Of(target);
            a.Value = Clamp01(value);
            a.SensedAt = host.Time;
            if (World.TryGetPosition(target, out var at)) a.LastKnown = at;
            Restage(Perceiver(perceiver), a);
            Flush();
        }

        /// <summary>Clears what a perceiver knows about a target: awareness 0, no last known position.</summary>
        public void ForgetTarget(object perceiver, object target)
        {
            if (!perceivers.TryGetValue(perceiver, out var p) || !p.targets.TryGetValue(target, out var a)) return;
            a.Value = 0;
            a.LastKnown = null;
            a.Seen = false;
            Restage(p, a);
            Flush();
        }

        /// <summary>
        /// Shares a perceiver's awareness with the others within a radius (a shout): each takes the sender's
        /// awareness times <paramref name="amount"/> when it is higher than its own, and its last known position.
        /// Returns how many were told.
        /// </summary>
        public int Share(object from, double radius, double amount)
        {
            var src = Perceiver(from);
            if (!World.TryGetPosition(from, out var at)) return 0;
            int told = 0;
            foreach (var p in order.ToArray())
            {
                if (p == src || !World.IsPresent(p.Object) || !World.TryGetPosition(p.Object, out var pos)) continue;
                if (Point3.Distance(at, pos) > radius) continue;
                foreach (var a in new List<Awareness>(src.targets.Values))
                {
                    if (a.Value <= 0) continue;
                    var b = p.Of(a.Target);
                    double v = Clamp01(a.Value * amount);
                    if (v > b.Value) b.Value = v;
                    if (a.LastKnown != null) b.LastKnown = a.LastKnown;
                    b.SensedAt = host.Time;
                    Restage(p, b);
                }
                told++;
            }
            Flush();
            return told;
        }

        // ---- noise, light, din and scent

        public double LightAt(Point3 at, object? ignore = null) => Clamp01(AmbientLight + World.LightAt(at, ignore));

        /// <summary>The light on an object (at the middle of its body), 0 to 1.</summary>
        public double LightOn(object obj) => LightAt(World.AimPoint(obj), obj);

        public double DinAt(Point3 at) => Clamp01(Math.Max(AmbientDin, World.DinAt(at)));

        /// <summary>
        /// Makes a noise heard up to <paramref name="radius"/> meters: less through walls and over din, more by
        /// perceivers with keen hearing. Perceivers that hear it remember where (Last heard position) and fire
        /// "When it hears"; when the source is a target they watch, their awareness of it rises (up to alert).
        /// The source does not hear itself. Returns how many heard it.
        /// </summary>
        public int MakeNoise(object? source, Point3 position, double radius, string tag)
        {
            tag ??= "";
            NoiseMade?.Invoke(source, position, radius, tag);
            if (radius <= 0) return 0;
            var heard = new Dictionary<object, (double loud, double distance)>();
            foreach (var p in order.ToArray())
            {
                if (Equals(p.Object, source) || !World.IsPresent(p.Object) || !World.TryGetPosition(p.Object, out var pos)) continue;
                var settings = World.SettingsOf(p.Object);
                if (!settings.Hearing || p.off.Contains("hearing")) continue;
                var ear = pos + Point3.Up * settings.EyeHeight;
                double d = Point3.Distance(ear, position);
                double reach = radius * settings.HearingFactor * (1 - DinAt(ear));
                if (reach <= 0 || d > reach) continue;
                reach *= World.SoundThrough(source, position, p.Object, ear);
                if (reach <= 0 || d > reach) continue;
                double loud = 1 - d / reach;
                p.LastHeard = position;
                p.LastHeardTag = tag;
                p.LastHeardAt = host.Time;
                if (source != null && (p.targets.ContainsKey(source) || World.HasTag(source, settings.Watch)))
                {
                    var a = p.Of(source);
                    Raise(a, HearGain * Math.Max(0.25, loud), HeardCap);
                    a.LastKnown = position;
                    a.SensedAt = host.Time;
                    Restage(p, a);
                }
                heard[p.Object] = (loud, d);
            }
            if (heard.Count > 0)
            {
                pending.Enqueue(() => host.FireAll(PerceptionIds.OnHear,
                    (ev, node) => OwnerOf(ev) is object o && heard.ContainsKey(o) && Matches(node, "tag", tag),
                    ev =>
                    {
                        // FireAll builds Args for every listening Event before matching, so the owner may not have heard it.
                        heard.TryGetValue(OwnerOf(ev) ?? this, out var h);
                        var (loud, distance) = h;
                        return new RunArgs(null, source, new Dictionary<string, Value>
                        {
                            ["tag"] = Value.FromText(tag),
                            ["position"] = position.ToValue(),
                            ["loudness"] = Value.FromNumber(loud),
                            ["distance"] = Value.FromNumber(distance),
                        });
                    }));
            }
            Flush();
            return heard.Count;
        }

        /// <summary>
        /// The freshest point of a target's scent trail within a perceiver's smell range: walking there again and
        /// again follows the trail to the target. Null when it smells nothing.
        /// </summary>
        public Point3? ScentToFollow(object perceiver, object target)
        {
            if (!scents.TryGetValue(target, out var trail) || !World.TryGetPosition(perceiver, out var pos)) return null;
            double range = World.SettingsOf(perceiver).SmellRange;
            ScentPoint? best = null;
            foreach (var s in trail)
                if (s.Strength(host.Time) > 0 && Point3.Distance(pos, s.Position) <= range && (best == null || s.Time > best.Value.Time)) best = s;
            return best?.Position;
        }

        // ---- evidence

        public EvidenceState EvidenceOf(object obj)
        {
            if (!evidence.TryGetValue(obj, out var e)) evidence[obj] = e = new EvidenceState(obj);
            return e;
        }

        public bool TryGetEvidence(object obj, out EvidenceState state) => evidence.TryGetValue(obj, out state!);

        /// <summary>Marks evidence as tampered with: perceivers that see it notice it (again). False when it already was.</summary>
        public bool Tamper(object obj)
        {
            var e = EvidenceOf(obj);
            if (e.Tampered) return false;
            e.Tampered = true;
            e.Count++;
            return true;
        }

        /// <summary>Puts evidence back as it was. False when it was not tampered with.</summary>
        public bool Restore(object obj)
        {
            var e = EvidenceOf(obj);
            if (!e.Tampered) return false;
            e.Tampered = false;
            return true;
        }

        /// <summary>Sets evidence as loaded from a save, without anyone noticing it again.</summary>
        public void Load(object obj, bool tampered)
        {
            var e = EvidenceOf(obj);
            e.Tampered = tampered;
        }

        // ---- the tick

        void OnTicked(double dt)
        {
            double now = host.Time;
            for (int i = order.Count - 1; i >= 0; i--)
            {
                var p = order[i];
                if (!World.Exists(p.Object))
                {
                    perceivers.Remove(p.Object);
                    order.RemoveAt(i);
                    continue;
                }
                List<object>? gone = null;
                foreach (var t in p.targets.Keys)
                    if (!World.Exists(t)) (gone ??= new List<object>()).Add(t);
                if (gone != null) foreach (var t in gone) p.targets.Remove(t);
            }
            RemoveGone(evidence);
            RemoveGone(scents);

            // Objects with Events that react to perception are perceivers too.
            eventBuffer.Clear();
            eventBuffer.AddRange(host.Events);
            foreach (var ev in eventBuffer)
            {
                if (!ev.IsEnabled || ev.IsDestroyed) continue;
                if (!ev.Listens(PerceptionIds.OnChange) && !ev.Listens(PerceptionIds.OnHear) && !ev.Listens(PerceptionIds.OnNotice)) continue;
                if (OwnerOf(ev) is object owner && World.Exists(owner)) Perceiver(owner);
            }
            eventBuffer.Clear();

            // The targets: whatever the perceivers watch. They leave scent and make footsteps.
            watched.Clear();
            var targets = new HashSet<object>();
            foreach (var p in order)
            {
                string tag = World.SettingsOf(p.Object).Watch;
                if (watched.ContainsKey(tag)) continue;
                var list = new List<object>(World.Tagged(tag));
                watched[tag] = list;
                targets.UnionWith(list);
            }
            foreach (var t in targets)
            {
                if (!World.TryGetPosition(t, out var at)) continue;
                if (World.ScentOf(t) is ScentSettings scent && scent.Interval > 0)
                {
                    if (!lastDrop.TryGetValue(t, out double last) || now - last >= scent.Interval)
                    {
                        lastDrop[t] = now;
                        if (!scents.TryGetValue(t, out var trail)) scents[t] = trail = new List<ScentPoint>();
                        trail.Add(new ScentPoint(at, now, scent.Lifetime));
                    }
                }
                double steps = World.StepNoise(t);
                if (steps > 0 && (!lastStep.TryGetValue(t, out double step) || now - step >= StepEvery))
                {
                    lastStep[t] = now;
                    MakeNoise(t, at, steps, "footsteps");
                }
            }
            foreach (var trail in scents.Values) trail.RemoveAll(s => s.Strength(now) <= 0);

            foreach (var p in order.ToArray()) Sense(p, dt, now);
            Flush();
        }

        void Sense(Perceiver p, double dt, double now)
        {
            if (!World.IsPresent(p.Object) || !World.TryGetPosition(p.Object, out var pos)) return;
            var settings = World.SettingsOf(p.Object);
            var forward = World.Forward(p.Object);
            var eyes = pos + Point3.Up * settings.EyeHeight;
            bool sight = settings.Sight && !p.off.Contains("sight");
            bool feel = settings.Feel && !p.off.Contains("feel");
            bool smell = settings.Smell && !p.off.Contains("smell");

            foreach (var a in p.targets.Values)
            {
                a.Seen = false;
                a.Visibility = 0;
            }
            if (watched.TryGetValue(settings.Watch, out var targets))
            {
                foreach (var target in targets)
                {
                    if (Equals(target, p.Object) || !World.IsPresent(target) || !World.TryGetPosition(target, out var at)) continue;
                    if (sight)
                    {
                        double vis = SightOf(p.Object, settings, eyes, forward, target, World.VisibilityOf(target));
                        if (vis >= SeenAt)
                        {
                            var a = p.Of(target);
                            a.Seen = true;
                            a.Visibility = vis;
                            // Squared: half as visible takes four times longer to notice.
                            Raise(a, settings.SightSpeed * vis * vis * dt, 1);
                            Sensed(a, at, now);
                        }
                    }
                    if (feel && Point3.FlatDistance(pos, at) <= settings.FeelRadius && Math.Abs(at.Y - pos.Y) < 2)
                    {
                        var a = p.Of(target);
                        Raise(a, FeelSpeed * dt, 1);
                        Sensed(a, at, now);
                    }
                    if (smell && scents.TryGetValue(target, out var trail))
                    {
                        double strength = 0;
                        Point3 where = default;
                        foreach (var s in trail)
                        {
                            double k = s.Strength(now);
                            if (k > strength && Point3.Distance(pos, s.Position) <= settings.SmellRange)
                            {
                                strength = k;
                                where = s.Position;
                            }
                        }
                        if (strength > 0)
                        {
                            var a = p.Of(target);
                            Raise(a, SmellSpeed * strength * dt, HeardCap);
                            if (a.SensedAt < now) Sensed(a, where, now);
                        }
                    }
                }
            }

            foreach (var a in p.targets.Values)
            {
                if (a.SensedAt < now && now - a.SensedAt > settings.ForgetDelay && a.Value > 0)
                    a.Value = Math.Max(0, a.Value - settings.ForgetSpeed * dt);
                Restage(p, a);
            }

            if (!sight) return;
            foreach (var e in evidence.Values)
            {
                if (!e.Tampered || (p.noticed.TryGetValue(e.Object, out int count) && count == e.Count)) continue;
                if (SightOf(p.Object, settings, eyes, forward, e.Object, 1) < NoticeVisibility) continue;
                p.noticed[e.Object] = e.Count;
                var found = e.Object;
                World.TryGetPosition(found, out var where);
                pending.Enqueue(() => host.FireAll(PerceptionIds.OnNotice, (ev, node) => Equals(OwnerOf(ev), p.Object),
                    _ => new RunArgs(null, found, new Dictionary<string, Value> { ["position"] = where.ToValue() })));
            }
        }

        /// <summary>
        /// How well a viewer sees a target right now, 0 to 1: its view cones, the distance, the light on the
        /// target, how visible the target makes itself and what stands in between.
        /// </summary>
        public double SightOf(object viewer, PerceiverSettings settings, Point3 eyes, Point3 forward, object target, double visibility)
        {
            if (!World.IsPresent(target) || visibility <= 0) return 0;
            var aim = World.AimPoint(target);
            double d = Point3.Distance(eyes, aim);
            if (d > settings.SightRange) return 0;
            double angle = Point3.FlatAngle(forward, aim - eyes);
            double cone = angle <= settings.PrimaryAngle / 2 ? 1 : angle <= Math.Max(settings.PrimaryAngle, settings.PeripheralAngle) / 2 ? PeripheralFactor : 0;
            if (cone <= 0) return 0;
            double distance = settings.SightRange > 0 ? 1 - 0.75 * d / settings.SightRange : 1;
            double light = settings.LightNeeded <= 0 ? 1 : Math.Min(1, LightAt(aim, target) / settings.LightNeeded);
            if (light <= 0) return 0;
            double through = World.SightThrough(viewer, eyes, target);
            return Clamp01(cone * distance * light * visibility * through);
        }

        /// <summary>Whether a viewer sees a target right now, as its sight sense would (with its own settings).</summary>
        public double SightOf(object viewer, object target)
        {
            if (!World.TryGetPosition(viewer, out var pos)) return 0;
            var settings = World.SettingsOf(viewer);
            return SightOf(viewer, settings, pos + Point3.Up * settings.EyeHeight, World.Forward(viewer), target, World.VisibilityOf(target));
        }

        void Sensed(Awareness a, Point3 at, double now)
        {
            a.LastKnown = at;
            a.SensedAt = now;
        }

        static void Raise(Awareness a, double amount, double cap)
        {
            if (a.Value < cap) a.Value = Math.Min(cap, a.Value + Math.Max(0, amount));
        }

        void Restage(Perceiver p, Awareness a)
        {
            var stage = StageOf(a.Value);
            if (stage == a.Stage) return;
            var previous = a.Stage;
            a.Stage = stage;
            double value = a.Value;
            pending.Enqueue(() =>
            {
                StageChanged?.Invoke(p, a, previous);
                host.FireAll(PerceptionIds.OnChange, (ev, node) => Equals(OwnerOf(ev), p.Object) && Matches(node, "stage", Name(stage)),
                    _ => new RunArgs(null, a.Target, new Dictionary<string, Value>
                    {
                        ["stage"] = Value.FromText(Name(stage)),
                        ["previous"] = Value.FromText(Name(previous)),
                        ["awareness"] = Value.FromNumber(value),
                    }));
            });
        }

        /// <summary>Fires what changed, after the senses ran: a Trigger's run may change awareness again.</summary>
        void Flush()
        {
            if (flushing) return;
            flushing = true;
            try
            {
                for (int guard = 0; pending.Count > 0 && guard < 1000; guard++) pending.Dequeue()();
                pending.Clear();
            }
            finally { flushing = false; }
        }

        static bool Matches(CompiledNode trigger, string param, string value)
        {
            if (!trigger.TryGetLiteral(param, out var v) || v.Kind != ValueKind.Text) return true;
            return v.AsText.Length == 0 || v.AsText == "any" || v.AsText == value;
        }

        void RemoveGone<T>(Dictionary<object, T> map)
        {
            List<object>? gone = null;
            foreach (var key in map.Keys)
                if (!World.Exists(key)) (gone ??= new List<object>()).Add(key);
            if (gone != null) foreach (var key in gone) map.Remove(key);
        }

        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}
