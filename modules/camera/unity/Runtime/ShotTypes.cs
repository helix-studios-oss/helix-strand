#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Camera
{
    /// <summary>Names a shot type in the Shot Camera's type picker.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class ShotTypeAttribute : Attribute
    {
        public ShotTypeAttribute(string title) => Title = title;

        public string Title { get; }

        /// <summary>A Lucide icon name.</summary>
        public string Icon { get; set; } = "video";

        public string Description { get; set; } = "";

        /// <summary>Position in the picker.</summary>
        public int Order { get; set; }
    }

    /// <summary>The icon of a shot section (a system class) in the Shot Camera's Inspector.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class ShotSectionAttribute : Attribute
    {
        /// <summary>A Lucide icon name.</summary>
        public string Icon { get; set; } = "circle-dot";
    }

    /// <summary>
    /// How a Shot Camera places the camera. Each type is made of sections (its serialized fields), picked in
    /// the Inspector. Add your own by deriving from it and marking it [Serializable] and [ShotType].
    /// </summary>
    [Serializable]
    public abstract class ShotType
    {
        public abstract ShotKind Kind { get; }

        /// <summary>Writes the type's values into the module's settings; <paramref name="full"/> false: only the values that read variables.</summary>
        public abstract void WriteTo(ShotSettings settings, GameObject self, bool full);

        /// <summary>The player's look and zoom input this frame, for types the player turns.</summary>
        public virtual LookInput ReadLook() => LookInput.None;

        /// <summary>Path points to draw in the Scene view, if the type moves along a path.</summary>
        public virtual IEnumerable<Transform> PathPoints(Transform owner)
        {
            yield break;
        }

        /// <summary>True when the camera stands at the shot object (draw its frustum in the Scene view).</summary>
        public virtual bool StandsAtObject => false;

        /// <summary>True when the camera sits away from what it frames, so the Shot Camera's Clipping section applies.</summary>
        public virtual bool AvoidsWalls => false;

        public static ShotTypeAttribute Info(Type type) =>
            (ShotTypeAttribute?)Attribute.GetCustomAttribute(type, typeof(ShotTypeAttribute)) ?? new ShotTypeAttribute(type.Name);
    }

    [Serializable]
    [ShotType("Third Person", Icon = "orbit", Order = 0,
        Description = "Orbits around the player, who turns it with the mouse or a stick and zooms with the scroll wheel. A Side offset makes it over-the-shoulder.")]
    public sealed class ShotTypeThirdPerson : ShotType
    {
        public OrbitSystem thirdPerson = new OrbitSystem();
        public PlayerLook look = new PlayerLook();
        public ZoomSystem zoom = new ZoomSystem();
        public AlignSystem align = new AlignSystem();

        public override ShotKind Kind => ShotKind.ThirdPerson;

        public override bool AvoidsWalls => true;

        public override void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            thirdPerson.WriteTo(s, self, full);
            look.WriteTo(s, self, full);
            zoom.WriteTo(s, full);
            align.WriteTo(s, full);
        }

        public override LookInput ReadLook()
        {
            var v = look.Read();
            return new LookInput(v.x, v.y, zoom.Read());
        }
    }

    [Serializable]
    [ShotType("First Person", Icon = "eye", Order = 1,
        Description = "At the player's eyes; the player looks around. Head bobbing, leaning and a handheld drift add weight.")]
    public sealed class ShotTypeFirstPerson : ShotType
    {
        public FirstPersonSystem firstPerson = new FirstPersonSystem();
        public PlayerLook look = new PlayerLook();
        public HeadBobSystem headBobbing = new HeadBobSystem();
        public HeadLeanSystem headLeaning = new HeadLeanSystem();
        public NoiseSystem noise = new NoiseSystem();

        public override ShotKind Kind => ShotKind.FirstPerson;

        public override void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            firstPerson.WriteTo(s, self, full);
            look.WriteTo(s, self, full);
            headBobbing.WriteTo(s, self, full);
            headLeaning.WriteTo(s, full);
            noise.WriteTo(s, self, full);
        }

        public override LookInput ReadLook()
        {
            var v = look.Read();
            return new LookInput(v.x, v.y);
        }
    }

    [Serializable]
    [ShotType("Follow Target", Icon = "footprints", Order = 2,
        Description = "Behind and above a target, turning with it, like a chase camera.")]
    public sealed class ShotTypeFollow : ShotType
    {
        public FollowSystem follow = new FollowSystem();

        public override ShotKind Kind => ShotKind.Follow;

        public override bool AvoidsWalls => true;

        public override void WriteTo(ShotSettings s, GameObject self, bool full) => follow.WriteTo(s, self, full);
    }

    [Serializable]
    [ShotType("Fixed Position", Icon = "cctv", Order = 3,
        Description = "Stays where this object is. It looks along its forward, or turns to a target like a security camera.")]
    public sealed class ShotTypeFixed : ShotType
    {
        public LookAtSystem lookAt = new LookAtSystem();
        public NoiseSystem noise = new NoiseSystem();

        public override ShotKind Kind => ShotKind.Fixed;

        public override bool StandsAtObject => true;

        public override void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            lookAt.WriteTo(s, self, full);
            noise.WriteTo(s, self, full);
        }
    }

    [Serializable]
    [ShotType("Lock On", Icon = "crosshair", Order = 4,
        Description = "Behind the player, keeping an enemy in view. Events set the enemy with Set what the shot looks at.")]
    public sealed class ShotTypeLockOn : ShotType
    {
        public LockOnSystem lockOn = new LockOnSystem();
        public ZoomSystem zoom = new ZoomSystem();

        public override ShotKind Kind => ShotKind.LockOn;

        public override bool AvoidsWalls => true;

        public override void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            lockOn.WriteTo(s, self, full);
            zoom.WriteTo(s, full);
        }

        public override LookInput ReadLook() => new LookInput(0, 0, zoom.Read());
    }

    [Serializable]
    [ShotType("Follow Track", Icon = "route", Order = 5,
        Description = "Slides along a track to the point nearest to the target and aims at it, like a camera on a rail beside a corridor.")]
    public sealed class ShotTypeTrack : ShotType
    {
        public TrackSystem track = new TrackSystem();
        public LookAtSystem lookAt = new LookAtSystem();

        public override ShotKind Kind => ShotKind.Track;

        public override void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            track.WriteTo(s, self, full);
            lookAt.WriteTo(s, self, full);
        }

        public override IEnumerable<Transform> PathPoints(Transform owner) => Write.Points(track.path, owner);
    }

    [Serializable]
    [ShotType("Group", Icon = "users", Order = 6,
        Description = "Frames every target (and the player), looking along this object's forward. For fights, races and puzzles with several pieces.")]
    public sealed class ShotTypeGroup : ShotType
    {
        public GroupSystem group = new GroupSystem();

        public override ShotKind Kind => ShotKind.Group;

        public override bool StandsAtObject => true;

        public override void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            group.WriteTo(s, self, full);
        }
    }

    [Serializable]
    [ShotType("Anchor Peek", Icon = "anchor", Order = 7,
        Description = "Stays at a point, or at an offset from a target, and lets the player peek around within limits. It springs back when they let go.")]
    public sealed class ShotTypeAnchor : ShotType
    {
        public AnchorSystem anchor = new AnchorSystem();
        public PlayerLook peek = new PlayerLook { limitYaw = true, maxYaw = 40f };
        public AlignSystem springBack = new AlignSystem { enabled = true, delay = 0.4f, smoothTime = 0.3f };
        public LookAtSystem lookAt = new LookAtSystem();
        public NoiseSystem noise = new NoiseSystem();

        public override ShotKind Kind => ShotKind.Anchor;

        public override bool StandsAtObject => anchor.anchor.Kind == ShotTarget.Mode.Self;

        public override void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            lookAt.WriteTo(s, self, full);
            anchor.WriteTo(s, self, full);
            peek.WriteTo(s, self, full);
            springBack.WriteTo(s, full);
            noise.WriteTo(s, self, full);
        }

        public override LookInput ReadLook()
        {
            var v = peek.Read();
            return new LookInput(v.x, v.y);
        }
    }

    [Serializable]
    [ShotType("Animation", Icon = "clapperboard", Order = 8,
        Description = "Moves along a path over a duration, like a dolly in a cutscene. When it ends, its Events hear When this animation ends.")]
    public sealed class ShotTypeAnimation : ShotType
    {
        public AnimationSystem animation = new AnimationSystem();
        public LookAtSystem lookAt = new LookAtSystem();

        public override ShotKind Kind => ShotKind.Animation;

        public override void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            animation.WriteTo(s, self, full);
            lookAt.WriteTo(s, self, full);
        }

        public override IEnumerable<Transform> PathPoints(Transform owner) => Write.Points(animation.path, owner);
    }
}
