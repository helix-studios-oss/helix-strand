#nullable enable
using System;
using System.Collections.Generic;
using Strand.Modules.Audio;
using Strand.Modules.Input;
using UnityEngine;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// The guns a character carries: one in its hands at a time, the others put away (inactive). The player changes
    /// guns with the number keys, the scroll wheel or a button; scripts with <see cref="Equip"/>. With Empty Hands it can
    /// carry none (<see cref="PutAway"/>).
    /// </summary>
    [AddComponentMenu("Strand/Loadout")]
    [DisallowMultipleComponent]
    public sealed class StrandLoadout : MonoBehaviour
    {
        [Tooltip("The guns it carries, in order. Empty: the Strand Guns among its children.")]
        [SerializeField] List<StrandGun> guns = new List<StrandGun>();

        [Tooltip("The gun in its hands at the start (0 is the first, -1 none).")]
        [Min(-1)] [SerializeField] int start = 0;

        [Tooltip("Its hands can be empty: the number key of the gun in its hands puts it away, and changing guns passes by empty hands.")]
        [SerializeField] bool emptyHands = false;

        [Tooltip("The player changes guns with the buttons below. Off: only scripts change them.")]
        [SerializeField] bool playerControlled = true;

        [Tooltip("The next gun.")]
        [StrandInput] [SerializeField] string next = "<Gamepad>/buttonNorth";

        [Tooltip("The gun before.")]
        [StrandInput] [SerializeField] string previous = "";

        [Tooltip("The scroll wheel changes guns.")]
        [SerializeField] bool scrollWheel = true;

        [Tooltip("The number keys 1 to 9 pick a gun.")]
        [SerializeField] bool numberKeys = true;

        bool nextHeld, previousHeld, ready;
        int keysHeld;
        float scrolled;
        // The gun being put away (see Stow), until when, and what comes after it: a gun's place, -1 empty hands.
        StrandGun? stowing;
        float stowedAt;
        int after;

        public IReadOnlyList<StrandGun> Guns => guns;

        /// <summary>The gun in its hands (its place in <see cref="Guns"/>), -1 for none.</summary>
        public int Index { get; private set; } = -1;

        public StrandGun? Current => Index >= 0 && Index < guns.Count ? guns[Index] : null;

        public bool PlayerControlled { get => playerControlled; set => playerControlled = value; }
        public string NextInput { get => next; set => next = value; }
        public string PreviousInput { get => previous; set => previous = value; }
        public bool EmptyHands { get => emptyHands; set => emptyHands = value; }

        /// <summary>Whether it may take a gun in its hands (null: any). Equipment sets it: only guns it wears.</summary>
        public Func<StrandGun, bool>? CanTake { get; set; }

        /// <summary>
        /// Starts putting a gun away in its holder's hands (its draw backwards) and returns the seconds that takes: the gun
        /// stays in its hands meanwhile, and then the change goes on. Null, or 0: at once. Strand Character's hands set it.
        /// </summary>
        public Func<StrandGun, float>? Stow { get; set; }

        /// <summary>It took another gun in its hands.</summary>
        public event Action<StrandGun>? Changed;

        void Awake()
        {
            if (guns.Count == 0) guns.AddRange(GetComponentsInChildren<StrandGun>(true));
            guns.RemoveAll(g => g == null);
            if (start < 0) PutAway();
            else Equip(Mathf.Clamp(start, 0, guns.Count - 1));
            ready = true;
        }

        /// <summary>Takes the gun at <paramref name="index"/> in its hands and puts the others away.</summary>
        public void Equip(int index)
        {
            if (index < 0 || index >= guns.Count) return;
            if (CanTake != null && guns[index] != null && !CanTake(guns[index])) return;
            if (Stowed(index)) return;
            for (int i = 0; i < guns.Count; i++)
                if (guns[i] != null) guns[i].gameObject.SetActive(i == index);
            bool changed = index != Index;
            // Not the gun it starts with: that one is in its hands already.
            var draw = guns[index] != null && ready ? guns[index].DrawSound : null;
            Index = index;
            if (!changed) return;
            if (draw != null) StrandAudio.Play(draw, "sfx", guns[index].Volume * 0.7f, 1f, guns[index].transform.position, false, 2f, 18f);
            Changed?.Invoke(guns[index]);
        }

        /// <summary>Puts every gun away: empty hands.</summary>
        public void PutAway()
        {
            if (Stowed(-1)) return;
            foreach (var g in guns) if (g != null) g.gameObject.SetActive(false);
            Index = -1;
        }

        /// <summary>
        /// With <see cref="Stow"/>, the gun in its hands is put away first and <paramref name="then"/> (a gun's place, -1
        /// empty hands) follows once it is: true while that waits.
        /// </summary>
        bool Stowed(int then)
        {
            if (stowing != null) { after = then; return true; }
            var held = Current;
            if (!ready || Stow == null || held == null || !held.gameObject.activeSelf || then == Index) return false;
            float seconds = Stow(held);
            if (seconds <= 0f) return false;
            stowing = held;
            stowedAt = Time.time + seconds;
            after = then;
            return true;
        }

        /// <summary>Takes the next gun (or, with a negative step, the one before), wrapping around; with Empty Hands, empty hands come after the last.</summary>
        public void Cycle(int step)
        {
            int slots = guns.Count + (emptyHands ? 1 : 0);
            if (slots < 2) return;
            // Empty hands are the slot after the last gun; without that slot, the next is the first.
            int at = Index >= 0 ? Index : emptyHands ? guns.Count : step > 0 ? -1 : 0;
            // Past the guns it may not take (see CanTake).
            for (int tries = 0; tries < slots; tries++)
            {
                at = ((at + step) % slots + slots) % slots;
                if (at == guns.Count) { PutAway(); return; }
                if (at == Index) return;
                if (CanTake == null || guns[at] == null || CanTake(guns[at])) { Equip(at); return; }
            }
        }

        void Update()
        {
            if (stowing != null && Time.time >= stowedAt)
            {
                stowing.gameObject.SetActive(false);
                stowing = null;
                if (after >= 0) Equip(after);
                else PutAway();
            }
            if (!playerControlled || guns.Count == 0) return;
            if (Pressed(next, ref nextHeld)) Cycle(1);
            if (Pressed(previous, ref previousHeld)) Cycle(-1);
            if (scrollWheel)
            {
                float y = InputBinding.Vector("<Mouse>/scroll").y;
                if (Mathf.Abs(y) >= 20f) y /= 120f; // some platforms report 120 per notch
                // One gun per notch, however fast the wheel turns.
                scrolled += y;
                if (Mathf.Abs(scrolled) >= 0.5f)
                {
                    Cycle(scrolled > 0 ? -1 : 1);
                    scrolled = 0;
                }
                if (Mathf.Abs(y) < 1e-4f) scrolled = 0;
            }
            if (numberKeys)
            {
                int held = 0;
                for (int i = 0; i < Mathf.Min(9, guns.Count); i++)
                    if (InputBinding.IsHeld("<Keyboard>/" + (i + 1))) held |= 1 << i;
                int down = held & ~keysHeld;
                keysHeld = held;
                for (int i = 0; i < 9; i++)
                    if ((down & (1 << i)) != 0)
                    {
                        // Its own key again puts it away (unless something else already did: then it takes it out).
                        if (emptyHands && i == Index && guns[i] != null && guns[i].gameObject.activeSelf) PutAway();
                        else Equip(i);
                        break;
                    }
            }
        }

        static bool Pressed(string binding, ref bool wasHeld)
        {
            bool held = !string.IsNullOrEmpty(binding) && InputBinding.IsHeld(binding);
            bool pressed = held && !wasHeld;
            wasHeld = held;
            return pressed;
        }
    }
}
