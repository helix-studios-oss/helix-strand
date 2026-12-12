using System;
using System.Linq;
using Strand.Modules.Character;
using Strand.Modules.Ragdoll;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

/// <summary>The Ragdoll module (spec ragdoll-v0).</summary>
public class RagdollTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(c => RagdollNodes.AddTo(CharacterNodes.AddTo(c)));
    RagdollService Service => RagdollService.Of(w.Host);
    CharacterService Chars => CharacterService.Of(w.Host);
    SimpleCharacterWorld Bodies => (SimpleCharacterWorld)Chars.World;
    SimpleRagdollWorld World => (SimpleRagdollWorld)Service.World;

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    SimpleRagdollWorld.Body Hero(RagdollSettings? settings = null)
    {
        Bodies.Add("Hero", Vec3.Zero, new CharacterSettings(), true);
        var body = World.Add("Hero", settings);
        Run(0.1);
        return body;
    }

    [Fact]
    public void TheStateMachineSwingsFallsSettlesAndRecovers()
    {
        var m = new RagdollStateMachine();
        Assert.Equal(RagdollMode.Off, m.Hit(10));
        Assert.Equal(RagdollMode.Partial, m.Hit(50));
        m.Tick(0.6, 0);
        Assert.Equal(RagdollMode.Recovering, m.Mode);
        Assert.True(m.RecoveringLimb);
        m.Tick(0.31, 0);
        Assert.Equal(RagdollMode.Off, m.Mode);

        Assert.Equal(RagdollMode.Full, m.Hit(300));
        Assert.Equal(RagdollMode.Off, m.Hit(300)); // already down
        m.Tick(1.0, 2); // still sliding
        Assert.False(m.ReadyToGetUp);
        for (int i = 0; i < 10; i++) m.Tick(0.1, 0);
        Assert.True(m.ReadyToGetUp);
        m.StayDown = true;
        Assert.False(m.ReadyToGetUp);
        m.StayDown = false;
        Assert.True(m.BeginRecovery());
        Assert.Equal(1, m.RecoveryWeight, 3);
        m.Tick(0.3, 0);
        Assert.InRange(m.RecoveryWeight, 0.1, 0.9);
        m.Tick(0.31, 0);
        Assert.Equal(RagdollMode.Off, m.Mode);
    }

    [Fact]
    public void AMediumHitSwingsALimbThatComesBack()
    {
        var body = Hero();
        w.On("Hero", RagdollIds.OnChange, "{\"mode\":\"any\"}", LogSignal(Arg("mode")));
        Assert.Equal(RagdollMode.Partial, Service.Hit("Hero", new Vec3(0, 0, -60)));
        Assert.NotNull(body.Swinging);
        Assert.False(Chars.Character("Hero").Ragdoll);
        Run(0.6);
        Assert.Null(body.Swinging);
        Run(0.4);
        Assert.Equal(RagdollMode.Off, Service.ModeOf("Hero"));
        Assert.Equal(new[] { "partial", "recovering", "off" }, w.Log.ToArray());
    }

    [Fact]
    public void AHardHitKnocksTheBodyDownAndItGetsUpOnceStill()
    {
        var body = Hero();
        w.On("Hero", RagdollIds.OnGetUp, "{}", LogSignal(Arg("faceUp")));
        body.FaceUp = false;
        Assert.Equal(RagdollMode.Full, Service.Hit("Hero", new Vec3(0, 0, -400)));
        var state = Chars.Character("Hero");
        Assert.True(state.Ragdoll);
        Assert.Equal(CharacterService.RagdollController, state.Controller);
        Assert.Single(body.Pushes);
        Assert.True(body.Speed > 1);

        Run(2); // still sliding
        Assert.Equal(RagdollMode.Full, Service.ModeOf("Hero"));
        body.Speed = 0;
        Run(1);
        Assert.Equal(RagdollMode.Recovering, Service.ModeOf("Hero"));
        Assert.False(state.Ragdoll);
        Assert.Equal(RagdollService.GetUpController, state.Controller); // held for the get-up
        Assert.Equal(new[] { "false" }, w.Log.ToArray());
        Assert.False(Service.Get("Hero")!.FaceUp);
        Run(1.7);
        Assert.Null(state.Controller);
        Assert.Equal(RagdollMode.Off, Service.ModeOf("Hero"));
    }

    [Fact]
    public void StayDownWaitsForGetUp()
    {
        Hero();
        Assert.True(Service.Fall("Hero", default, stayDown: true));
        Run(6);
        Assert.Equal(RagdollMode.Full, Service.ModeOf("Hero"));
        w.OnCommand("Hero", "revive", Node(RagdollIds.GetUp) + "," + LogNode("up"));
        w.Send("revive");
        Run(0.7);
        Assert.Equal(RagdollMode.Off, Service.ModeOf("Hero"));
        Assert.Empty(w.Log); // still getting up
        Run(1.1);
        Assert.Equal(new[] { "up" }, w.Log.ToArray());
    }

    [Fact]
    public void AHeldPartStaysLimpUntilLetGo()
    {
        var body = Hero();
        Assert.True(Service.Limp("Hero", RagdollChain.LeftArm));
        Assert.Equal(RagdollChain.LeftArm, body.Swinging);
        Run(2);
        Assert.Equal(RagdollMode.Partial, Service.ModeOf("Hero"));
        Assert.Equal(RagdollMode.Off, Service.Hit("Hero", new Vec3(0, 0, 60))); // a light hit does not start another swing
        Assert.True(Service.Unlimp("Hero"));
        Assert.Null(body.Swinging);
        Run(0.4);
        Assert.Equal(RagdollMode.Off, Service.ModeOf("Hero"));
        Assert.False(Service.Unlimp("Hero"));
    }

    [Fact]
    public void AHeldCharacterOnlySwingsAndAHardLandingKnocksDown()
    {
        Hero(new RagdollSettings { LandingSpeed = 6 });
        Assert.True(Chars.TakeControl("Hero", "Ladder"));
        Assert.Equal(RagdollMode.Partial, Service.Hit("Hero", new Vec3(0, 0, -500)));
        Assert.False(Service.Fall("Hero"));
        Chars.ReleaseControl("Hero", "Ladder", Vec3.Zero);
        Run(1);

        Bodies.Find("Hero")!.Position = new Vec3(0, 3, 0); // a 3 m drop lands at about 7.7 m/s
        Run(1.5);
        Assert.Equal(RagdollMode.Full, Service.ModeOf("Hero"));
        Assert.True(Chars.Character("Hero").Ragdoll);
    }

    [Fact]
    public void TheCharacterModulesRagdollNodesStayInStep()
    {
        Hero();
        Assert.True(Chars.Ragdoll("Hero"));
        Run(0.1);
        Assert.Equal(RagdollMode.Full, Service.ModeOf("Hero"));
        Run(6);
        Assert.Equal(RagdollMode.Full, Service.ModeOf("Hero")); // Start ragdoll lies until Recover
        Assert.True(Chars.Recover("Hero"));
        Run(0.1);
        Assert.Equal(RagdollMode.Recovering, Service.ModeOf("Hero"));
    }

    [Fact]
    public void HitNodesPushAwayFromTheAttacker()
    {
        var body = Hero();
        Bodies.Add("Ogre", new Vec3(0, 0, 2), new CharacterSettings(), false);
        w.OnCommand("Hero", "smash", Node(RagdollIds.Hit, "{\"force\":400,\"from\":{\"object\":\"Ogre\"}}"));
        w.On("Hero", RagdollIds.OnHit, "{}", LogSignal(Arg("reaction")));
        w.Send("smash");
        Run(0.1);
        Assert.Equal(new[] { "full" }, w.Log.ToArray());
        Assert.True(body.Pushes[0].Z < -300);
        Assert.Equal(RagdollMode.Full, Service.ModeOf("Hero"));
    }

    [Fact]
    public void CharactersWithoutARagdollAreLeftAlone()
    {
        Bodies.Add("Hero", Vec3.Zero, new CharacterSettings(), true);
        Run(0.1);
        Assert.Null(Service.Get("Hero"));
        Assert.Equal(RagdollMode.Off, Service.Hit("Hero", new Vec3(0, 0, 500)));
        Assert.False(Service.Fall("Hero"));
        Assert.False(Chars.Character("Hero").Ragdoll);
    }
}
