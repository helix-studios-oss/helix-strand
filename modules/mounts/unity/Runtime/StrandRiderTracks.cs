#nullable enable
using System;
using System.Collections.Generic;
using Strand.Modules.Character;
using UnityEngine;

namespace Strand.Modules.Mounts
{
    /// <summary>
    /// The ways a rider's body takes getting on and off each side of a mount, measured from its animations (in the
    /// units of the body that played them). Each is a list of points in the seat's frame (x right, y up, z forward,
    /// the origin where its feet are once seated) evenly spread over the clip, with the way the body faces. Make one
    /// with Assets &gt; Create &gt; Strand &gt; Mounts &gt; Rider Tracks and press Measure on a Strand Rider.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Mounts/Rider Tracks", fileName = "Rider Tracks", order = 60)]
    public sealed class StrandRiderTracks : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public MountSide side;
            public bool dismount;
            [Min(0.05f)] public float seconds = 1.5f;
            public Vector3[] points = new Vector3[0];
            public float[] yaws = new float[0];
        }

        [SerializeField] List<Entry> entries = new List<Entry>();

        [Tooltip("Where the body's hips are from its root while it sits on a mount (measured from its riding pose).")]
        [SerializeField] Vector3 seatedHips = new Vector3(0f, 0.65f, 0f);

        [Tooltip("The seated hips were measured (they win over the rider's own value).")]
        [SerializeField] bool hipsMeasured;

        public IReadOnlyList<Entry> Entries => entries;

        public Vector3 SeatedHips
        {
            get => seatedHips;
            set
            {
                seatedHips = value;
                hipsMeasured = true;
            }
        }

        public bool HipsMeasured => hipsMeasured;

        /// <summary>Replaces (or adds) the track of a side.</summary>
        public void Set(MountSide side, bool dismount, float seconds, Vector3[] points, float[] yaws)
        {
            var entry = entries.Find(e => e.side == side && e.dismount == dismount);
            if (entry == null)
            {
                entry = new Entry { side = side, dismount = dismount };
                entries.Add(entry);
            }
            entry.seconds = seconds;
            entry.points = points;
            entry.yaws = yaws;
        }

        public void Clear()
        {
            entries.Clear();
            hipsMeasured = false;
        }

        /// <summary>The track of a side, or null when there is none (or it is broken).</summary>
        public MountTrack? Track(MountSide side, bool dismount)
        {
            var e = entries.Find(x => x.side == side && x.dismount == dismount);
            if (e == null || e.points == null || e.points.Length < 2 || e.yaws == null || e.yaws.Length != e.points.Length) return null;
            var points = new Vec3[e.points.Length];
            var yaws = new double[e.yaws.Length];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = StrandCharacter.P(e.points[i]);
                yaws[i] = e.yaws[i];
            }
            return new MountTrack(points, yaws, e.seconds);
        }
    }
}
