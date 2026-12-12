#nullable enable
using System;
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>
    /// The Player slot of a Strand Character: how the player's input moves it. Pick one in the Inspector; add
    /// your own by deriving from it and marking it [Serializable] and [StrandType].
    /// </summary>
    [Serializable]
    public abstract class CharacterPlayer
    {
        /// <summary>The player's input this frame, already in world space.</summary>
        public abstract CharacterInput Read(StrandCharacter character);

        /// <summary>Left-right turning from -1 to 1, for the Tank rotation.</summary>
        public virtual float Turn => 0;
    }

    /// <summary>The Motion slot: speeds, jumps, gravity and body size, turned into the module's settings.</summary>
    [Serializable]
    public abstract class CharacterMotion
    {
        /// <summary>The settings the module moves the character with.</summary>
        public abstract CharacterSettings Build(GameObject self);

        /// <summary>Called every frame: writes the values that read variables into the settings.</summary>
        public abstract void Sync(CharacterSettings settings, GameObject self);
    }

    /// <summary>The Driver slot: what actually moves the character and collides (a Character Controller, a NavMesh Agent…).</summary>
    [Serializable]
    public abstract class CharacterDriver
    {
        /// <summary>Adds and sizes the components it needs. Called when it is picked in the Editor and when playing starts.</summary>
        public abstract void Setup(StrandCharacter character, CharacterSettings settings);

        /// <summary>Moves by <paramref name="motion"/> meters with the given body height and says what it hit.</summary>
        public abstract MoveResult Move(StrandCharacter character, Vector3 motion, float height);

        public abstract void Teleport(StrandCharacter character, Vector3 position, Quaternion rotation);

        /// <summary>True when there is room above the character to be this tall.</summary>
        public virtual bool HasRoom(StrandCharacter character, float height) => true;

        /// <summary>The next point to walk to on the way to <paramref name="to"/>: <paramref name="to"/> itself, or a path corner.</summary>
        public virtual Vector3 NextWaypoint(StrandCharacter character, Vector3 from, Vector3 to) => to;

        /// <summary>Turns its components off while the ragdoll is on, and back on.</summary>
        public abstract void SetActive(StrandCharacter character, bool on);

        /// <summary>A collision of the Character Controller (Unity sends it to the GameObject).</summary>
        public virtual void OnControllerHit(StrandCharacter character, ControllerColliderHit hit) { }

        /// <summary>The middle of the body, in world space (for aiming and looking at it).</summary>
        public virtual Vector3 Center(StrandCharacter character, float height) => character.transform.position + Vector3.up * (height * 0.5f);
    }

    /// <summary>The Rotation slot: where the character turns.</summary>
    [Serializable]
    public abstract class CharacterRotation
    {
        /// <summary>Where to turn this frame; <paramref name="moving"/> is where it moves (zero when it stands). Null keeps its facing.</summary>
        public abstract Vector3? Facing(StrandCharacter character, CharacterState state, Vector3 moving);
    }

    /// <summary>The Animation slot: how the character's movement drives its model.</summary>
    [Serializable]
    public abstract class CharacterAnimation
    {
        /// <summary>The Animator it drives, if any (IK uses it too).</summary>
        public virtual Animator? FindAnimator(StrandCharacter character) => null;

        /// <summary>Called every frame after the character moved.</summary>
        public abstract void Animate(StrandCharacter character, CharacterState state, float dt);

        /// <summary>A jump, landing or footstep happened.</summary>
        public virtual void OnEvent(StrandCharacter character, CharacterState state, CharacterEvent e) { }
    }
}
