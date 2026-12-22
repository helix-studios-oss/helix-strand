#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Destruction
{
    /// <summary>
    /// Cuts a humanoid's skinned meshes by their skin weights: every vertex belongs to the limb of the bone that weighs on
    /// it most, a triangle goes with the limb most of its corners belong to. A cut bakes the posed mesh into a separate
    /// piece with physics, and on the body the limb's bone shrinks to nothing, so its part of the skin folds into the
    /// joint (under the cap). Only baked meshes are read: models need no Read/Write. Mend gives the bones back.
    /// </summary>
    sealed class LimbCutter
    {
        static readonly HumanBodyBones[] RootBones =
        {
            HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
        };
        static readonly string[] Names = { "Head", "Left Arm", "Left Forearm", "Right Arm", "Right Forearm", "Left Leg", "Left Shin", "Right Leg", "Right Shin" };
        // Share of the body's mass of each limb with what hangs from it (a forearm with its hand), and its thickness in meters.
        static readonly float[] MassShare = { 0.07f, 0.028f, 0.022f, 0.028f, 0.022f, 0.1f, 0.06f, 0.1f, 0.06f };
        static readonly float[] Thickness = { 0.1f, 0.05f, 0.045f, 0.05f, 0.045f, 0.08f, 0.06f, 0.08f, 0.06f };
        const float TrunkThickness = 0.13f;
        // Not zero: physics and joints dislike a zero scale.
        const float Shrunk = 0.0001f;

        sealed class Part
        {
            public SkinnedMeshRenderer Renderer = null!;
            public int[] VertexLimb = null!;
            // Per submesh: every triangle, and the ones still on the body.
            public int[][] All = null!;
            public int[][] Triangles = null!;
            public Vector2[] Uv = null!;
        }

        readonly StrandDismember owner;
        readonly Animator animator;
        readonly float scale;
        readonly Transform?[] roots = new Transform?[LimbInfo.Count];
        readonly Transform? neck, hips, spine, chest, upperChest, leftHand, rightHand, leftFoot, rightFoot, leftToes, rightToes;
        readonly List<Part> parts = new List<Part>();
        readonly List<Collider> offColliders = new List<Collider>();
        readonly List<Renderer> offRenderers = new List<Renderer>();
        readonly List<GameObject> stumps = new List<GameObject>();
        // The bones shrunk to hide cut limbs, and their own scale.
        readonly List<(Transform Bone, Vector3 Scale)> shrunk = new List<(Transform, Vector3)>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Mesh? baked;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<Vector3> bakedVertices = new List<Vector3>(), bakedNormals = new List<Vector3>();

        public Limbs Severed { get; private set; }

        LimbCutter(StrandDismember owner, Animator animator)
        {
            this.owner = owner;
            this.animator = animator;
            scale = Mathf.Max(0.1f, animator.humanScale);
            for (int i = 0; i < RootBones.Length; i++) roots[i] = animator.GetBoneTransform(RootBones[i]);
            Transform? B(HumanBodyBones b) => animator.GetBoneTransform(b);
            neck = B(HumanBodyBones.Neck);
            hips = B(HumanBodyBones.Hips);
            spine = B(HumanBodyBones.Spine);
            chest = B(HumanBodyBones.Chest);
            upperChest = B(HumanBodyBones.UpperChest);
            leftHand = B(HumanBodyBones.LeftHand);
            rightHand = B(HumanBodyBones.RightHand);
            leftFoot = B(HumanBodyBones.LeftFoot);
            rightFoot = B(HumanBodyBones.RightFoot);
            leftToes = B(HumanBodyBones.LeftToes);
            rightToes = B(HumanBodyBones.RightToes);

            foreach (var smr in owner.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = smr.sharedMesh;
                if (mesh == null) continue;
                // Skin weights stay readable on every mesh; triangles and UVs come from a bake, which is always readable.
                var weights = mesh.boneWeights;
                var bones = smr.bones;
                if (weights.Length != mesh.vertexCount || bones.Length == 0) continue;
                var boneLimb = new int[bones.Length];
                for (int b = 0; b < bones.Length; b++) boneLimb[b] = LimbOf(bones[b]);
                var vertexLimb = new int[weights.Length];
                for (int v = 0; v < weights.Length; v++)
                {
                    var w = weights[v];
                    int top = w.boneIndex0;
                    float most = w.weight0;
                    if (w.weight1 > most) { most = w.weight1; top = w.boneIndex1; }
                    if (w.weight2 > most) { most = w.weight2; top = w.boneIndex2; }
                    if (w.weight3 > most) top = w.boneIndex3;
                    vertexLimb[v] = top >= 0 && top < boneLimb.Length ? boneLimb[top] : -1;
                }
                if (baked == null) baked = new Mesh { name = "Strand Baked Limb" }; // Unity null: the mesh is gone after a Play session even when the field stays
                smr.BakeMesh(baked, true);
                if (baked.vertexCount != weights.Length) continue;
                var triangles = new int[baked.subMeshCount][];
                for (int s = 0; s < triangles.Length; s++) triangles[s] = baked.GetTriangles(s);
                parts.Add(new Part { Renderer = smr, VertexLimb = vertexLimb, All = triangles, Triangles = (int[][])triangles.Clone(), Uv = baked.uv });
            }
        }

        public static LimbCutter? For(StrandDismember owner)
        {
            var animator = owner.FindAnimator();
            if (animator == null || !animator.isHuman)
            {
                Debug.LogWarning($"[Strand] {owner.name}'s Strand Dismember needs a humanoid model (an Animator with a Humanoid avatar).", owner);
                return null;
            }
            var cutter = new LimbCutter(owner, animator);
            return cutter.parts.Count > 0 ? cutter : null;
        }

        /// <summary>The limb a bone belongs to (the nearest limb root above it), -1 for the trunk.</summary>
        int LimbOf(Transform bone)
        {
            for (var t = bone; t != null && t != animator.transform && t != owner.transform; t = t.parent)
                for (int i = 0; i < roots.Length; i++)
                    if (roots[i] == t) return i;
            return -1;
        }

        // ---- where a hit lands

        /// <summary>The limb at a point (null: the trunk), or with <paramref name="sweep"/> the nearest limb, taken at random among the close ones.</summary>
        public Limb? LimbAt(Vector3 point, Limbs among, bool sweep)
        {
            var gap = new float[LimbInfo.Count];
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < gap.Length; i++)
            {
                gap[i] = LimbInfo.Has(among, (Limb)i) && roots[i] != null ? Distance((Limb)i, point) - Thickness[i] * scale : float.PositiveInfinity;
                nearest = Mathf.Min(nearest, gap[i]);
            }
            if (float.IsPositiveInfinity(nearest)) return null;
            if (!sweep)
            {
                if (TrunkDistance(point) - TrunkThickness * scale < nearest) return null;
                return (Limb)System.Array.IndexOf(gap, nearest);
            }
            // A blade or a blast: any limb about as near as the nearest.
            var close = new List<int>();
            for (int i = 0; i < gap.Length; i++) if (gap[i] <= nearest + 0.12f * scale) close.Add(i);
            return (Limb)close[Random.Range(0, close.Count)];
        }

        float Distance(Limb limb, Vector3 p)
        {
            var root = roots[(int)limb]!.position;
            switch (limb)
            {
                case Limb.Head:
                    var up = neck != null ? (root - neck.position).normalized : roots[0]!.up;
                    return Segment(p, root, root + up * 0.22f * scale);
                case Limb.LeftArm: case Limb.RightArm:
                    var elbow = roots[(int)limb + 1];
                    return elbow != null ? Segment(p, root, elbow.position) : Vector3.Distance(p, root);
                case Limb.LeftForearm: case Limb.RightForearm:
                    var hand = limb == Limb.LeftForearm ? leftHand : rightHand;
                    if (hand == null) return Vector3.Distance(p, root);
                    var tip = hand.position + (hand.position - root).normalized * 0.12f * scale;
                    return Mathf.Min(Segment(p, root, hand.position), Segment(p, hand.position, tip));
                case Limb.LeftLeg: case Limb.RightLeg:
                    var knee = roots[(int)limb + 1];
                    return knee != null ? Segment(p, root, knee.position) : Vector3.Distance(p, root);
                default:
                    var foot = limb == Limb.LeftShin ? leftFoot : rightFoot;
                    if (foot == null) return Vector3.Distance(p, root);
                    var toes = limb == Limb.LeftShin ? leftToes : rightToes;
                    var end = toes != null ? toes.position : foot.position + owner.transform.forward * 0.15f * scale;
                    return Mathf.Min(Segment(p, root, foot.position), Segment(p, foot.position, end));
            }
        }

        float TrunkDistance(Vector3 p)
        {
            float best = float.PositiveInfinity;
            void Bone(Transform? a, Transform? b)
            {
                if (a != null && b != null) best = Mathf.Min(best, Segment(p, a.position, b.position));
            }
            var top = upperChest != null ? upperChest : chest != null ? chest : spine;
            Bone(hips, spine);
            Bone(spine, chest);
            Bone(chest, upperChest);
            Bone(top, neck);
            Bone(neck, roots[0]);
            Bone(top, roots[(int)Limb.LeftArm]);
            Bone(top, roots[(int)Limb.RightArm]);
            Bone(hips, roots[(int)Limb.LeftLeg]);
            Bone(hips, roots[(int)Limb.RightLeg]);
            return best;
        }

        static float Segment(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>
        /// The limb (among <paramref name="among"/>) that comes nearest any of <paramref name="points"/> (a blade's path),
        /// and which point did. Null when none of them is on the model.
        /// </summary>
        public Limb? Nearest(IReadOnlyList<Vector3> points, Limbs among, out int at)
        {
            at = -1;
            Limb? best = null;
            float gap = float.PositiveInfinity;
            for (int i = 0; i < LimbInfo.Count; i++)
            {
                if (!LimbInfo.Has(among, (Limb)i) || roots[i] == null) continue;
                for (int k = 0; k < points.Count; k++)
                {
                    float g = Distance((Limb)i, points[k]) - Thickness[i] * scale;
                    if (g >= gap) continue;
                    gap = g;
                    best = (Limb)i;
                    at = k;
                }
            }
            return best;
        }

        // ---- cutting

        /// <summary>One limb's share of a cut: its triangles from the posed mesh, in world space.</summary>
        sealed class Shape
        {
            public readonly List<Vector3> Positions = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<List<int>> Subs = new List<List<int>>();
            public readonly List<Material> Materials = new List<Material>();
        }

        /// <summary>
        /// Cuts <paramref name="cut"/> off at <paramref name="root"/>'s joint: a piece for each limb in it, jointed like a
        /// ragdoll (an arm bends at the elbow). False when nothing of it is left on the model.
        /// </summary>
        public bool Sever(Limb root, Limbs cut, Vector3 direction, float force)
        {
            var rootBone = roots[(int)root];
            if (rootBone == null) return false;
            var inCut = new bool[LimbInfo.Count];
            for (int i = 0; i < inCut.Length; i++) inCut[i] = LimbInfo.Has(cut, (Limb)i);
            bool In(int limb) => limb >= 0 && inCut[limb];

            var shapes = new Shape?[LimbInfo.Count];
            var positions = new List<Vector3>();
            foreach (var part in parts)
            {
                if (part.Renderer == null || !part.Renderer.enabled || !part.Renderer.gameObject.activeInHierarchy) continue;
                var vl = part.VertexLimb;
                int subCount = part.Triangles.Length;
                // Per submesh: the triangles that stay, and those that go with the limb most of their corners are on.
                var goes = new List<(int Limb, int A, int B, int C)>[subCount];
                var stays = new List<int>[subCount];
                bool any = false;
                for (int s = 0; s < subCount; s++)
                {
                    var tris = part.Triangles[s];
                    goes[s] = new List<(int, int, int, int)>();
                    stays[s] = new List<int>(tris.Length);
                    for (int t = 0; t + 2 < tris.Length; t += 3)
                    {
                        int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                        int n = (In(vl[a]) ? 1 : 0) + (In(vl[b]) ? 1 : 0) + (In(vl[c]) ? 1 : 0);
                        if (n < 2)
                        {
                            stays[s].Add(a);
                            stays[s].Add(b);
                            stays[s].Add(c);
                            continue;
                        }
                        int limb = In(vl[a]) && (vl[a] == vl[b] || vl[a] == vl[c] || !In(vl[b])) ? vl[a] : In(vl[b]) ? vl[b] : vl[c];
                        goes[s].Add((limb, a, b, c));
                    }
                    any |= goes[s].Count > 0;
                }
                if (!any) continue;

                // The piece: the posed mesh, in world space (baked with the renderer's scale, so TransformPoint fits).
                if (baked == null) baked = new Mesh { name = "Strand Baked Limb" }; // Unity null: the mesh is gone after a Play session even when the field stays
                part.Renderer.BakeMesh(baked, true);
                baked.GetVertices(bakedVertices);
                baked.GetNormals(bakedNormals);
                var tr = part.Renderer.transform;
                var shared = part.Renderer.sharedMaterials;
                var maps = new Dictionary<int, int>[LimbInfo.Count];
                for (int s = 0; s < subCount; s++)
                {
                    var lists = new List<int>?[LimbInfo.Count];
                    foreach (var (limb, a, b, c) in goes[s])
                    {
                        if (a >= bakedVertices.Count || b >= bakedVertices.Count || c >= bakedVertices.Count) continue;
                        var shape = shapes[limb] ??= new Shape();
                        var map = maps[limb] ??= new Dictionary<int, int>();
                        if (lists[limb] == null)
                        {
                            lists[limb] = new List<int>();
                            shape.Subs.Add(lists[limb]!);
                            shape.Materials.Add(shared.Length > 0 ? shared[Mathf.Min(s, shared.Length - 1)] : DestructionEffects.Cap(Color.gray));
                        }
                        foreach (int v in new[] { a, b, c })
                        {
                            if (!map.TryGetValue(v, out int index))
                            {
                                map.Add(v, index = shape.Positions.Count);
                                var p = tr.TransformPoint(bakedVertices[v]);
                                shape.Positions.Add(p);
                                positions.Add(p);
                                shape.Normals.Add(tr.TransformDirection(v < bakedNormals.Count ? bakedNormals[v] : Vector3.up));
                                shape.Uvs.Add(v < part.Uv.Length ? part.Uv[v] : Vector2.zero);
                            }
                            lists[limb]!.Add(index);
                        }
                    }
                }
                for (int s = 0; s < subCount; s++) part.Triangles[s] = stays[s].ToArray();
            }
            if (positions.Count == 0) return false;

            var joint = rootBone.position;
            var axis = Axis(root, rootBone);
            float radius = Radius(positions, joint, axis, Thickness[(int)root] * scale);
            // A piece per limb, the ones below hanging from the one above at their joint.
            var pieces = new GameObject?[LimbInfo.Count];
            for (int i = 0; i < LimbInfo.Count; i++)
                if (shapes[i] is Shape shape && shape.Positions.Count > 0) pieces[i] = Piece((Limb)i, shape);
            var top = pieces[(int)root];
            if (top == null)
                for (int i = 0; i < LimbInfo.Count && top == null; i++) top = pieces[i];
            Throw(top!, rootBone, joint, axis, direction, force);
            for (int i = 0; i < LimbInfo.Count; i++)
            {
                if (pieces[i] == null || pieces[i] == top) continue;
                var above = Above((Limb)i) is Limb up && pieces[(int)up] != null ? pieces[(int)up]! : top!;
                Hang(pieces[i]!, above, (Limb)i, top!);
            }
            Accessories(rootBone, pieces, top!.transform);
            foreach (var col in rootBone.GetComponentsInChildren<Collider>())
                if (col.enabled)
                {
                    col.enabled = false;
                    offColliders.Add(col);
                }
            // On the body, the limb folds into its joint (last: the joints and models below were read where they were).
            shrunk.Add((rootBone, rootBone.localScale));
            rootBone.localScale = Vector3.one * Shrunk;

            // Close both cuts and bleed.
            var gore = owner.Gore;
            var capMaterial = gore.cap != null ? gore.cap : DestructionEffects.Cap(new Color(gore.blood.r * 0.85f, gore.blood.g * 0.85f, gore.blood.b * 0.85f, 1f));
            var stumpParent = rootBone.parent != null ? rootBone.parent : owner.transform;
            var stump = DestructionEffects.AddCap(stumpParent, joint, axis, radius, capMaterial);
            stumps.Add(stump);
            DestructionEffects.AddCap(top.transform, joint, axis, radius, capMaterial);
            DestructionEffects.Spray(joint, axis, gore.drops, gore.blood);
            DestructionEffects.Spray(joint, -axis, gore.drops / 3, gore.blood, 1.6f);
            DestructionEffects.Bleed(stump.transform, Vector3.forward, gore.bleedSeconds, gore.blood);
            if (gore.effect != null) stumps.Add(Object.Instantiate(gore.effect, joint, Quaternion.LookRotation(axis), stumpParent));
            Severed |= cut;
            return true;
        }

        /// <summary>Along the limb, away from the body: from its joint toward the next one.</summary>
        Vector3 Axis(Limb root, Transform rootBone)
        {
            Transform? next = root switch
            {
                Limb.LeftArm or Limb.RightArm or Limb.LeftLeg or Limb.RightLeg => roots[(int)root + 1],
                Limb.LeftForearm => leftHand,
                Limb.RightForearm => rightHand,
                Limb.LeftShin => leftFoot,
                Limb.RightShin => rightFoot,
                _ => null,
            };
            if (next != null) return (next.position - rootBone.position).normalized;
            return neck != null ? (rootBone.position - neck.position).normalized : rootBone.up;
        }

        /// <summary>The limb's radius at the cut: how far from the axis its skin is near the joint.</summary>
        static float Radius(List<Vector3> points, Vector3 joint, Vector3 axis, float guess)
        {
            float sum = 0f;
            int n = 0;
            foreach (var p in points)
            {
                var d = p - joint;
                float along = Vector3.Dot(d, axis);
                if (along < -0.02f || along > 0.06f) continue;
                sum += (d - axis * along).magnitude;
                n++;
            }
            float r = n >= 3 ? sum / n * 1.1f : guess;
            return Mathf.Clamp(r, guess * 0.5f, guess * 2f);
        }

        /// <summary>The limb a limb hangs from (a forearm from its arm), null for the ones on the trunk.</summary>
        static Limb? Above(Limb limb) => limb switch
        {
            Limb.LeftForearm => Limb.LeftArm,
            Limb.RightForearm => Limb.RightArm,
            Limb.LeftShin => Limb.LeftLeg,
            Limb.RightShin => Limb.RightLeg,
            _ => null,
        };

        /// <summary>
        /// Joins a limb's piece to the one above at its joint, loose like a ragdoll: it bends there (an elbow, a knee) and
        /// twists a little. It leaves moving like the top piece.
        /// </summary>
        void Hang(GameObject piece, GameObject above, Limb limb, GameObject top)
        {
            var bone = roots[(int)limb]!;
            var along = Axis(limb, bone);
            var body = piece.GetComponent<Rigidbody>();
            var topBody = top.GetComponent<Rigidbody>();
#if UNITY_6000_0_OR_NEWER
            body.linearVelocity = topBody.linearVelocity;
#else
            body.velocity = topBody.velocity;
#endif
            body.angularVelocity = topBody.angularVelocity;
            var j = piece.AddComponent<CharacterJoint>();
            j.connectedBody = above.GetComponent<Rigidbody>();
            j.anchor = piece.transform.InverseTransformPoint(bone.position);
            j.axis = piece.transform.InverseTransformDirection(along);
            var side = Vector3.Cross(along, Mathf.Abs(Vector3.Dot(along, Vector3.up)) < 0.9f ? Vector3.up : Vector3.forward).normalized;
            j.swingAxis = piece.transform.InverseTransformDirection(side);
            j.lowTwistLimit = new SoftJointLimit { limit = -20f };
            j.highTwistLimit = new SoftJointLimit { limit = 20f };
            j.swing1Limit = new SoftJointLimit { limit = 80f };
            j.swing2Limit = new SoftJointLimit { limit = 25f };
            j.enableProjection = true;
        }

        GameObject Piece(Limb limb, Shape shape)
        {
            var positions = shape.Positions;
            var subs = shape.Subs;
            var centre = Vector3.zero;
            foreach (var p in positions) centre += p;
            centre /= positions.Count;
            for (int i = 0; i < positions.Count; i++) positions[i] -= centre;
            var mesh = new Mesh { name = "Severed " + Names[(int)limb] };
            if (positions.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(shape.Normals);
            mesh.SetUVs(0, shape.Uvs);
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateBounds();

            var piece = new GameObject("Severed " + Names[(int)limb]);
            piece.layer = owner.gameObject.layer;
            piece.transform.position = centre;
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterials = shape.Materials.ToArray();
            var collider = piece.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;
            var body = piece.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(0.3f, owner.Pieces.bodyMass * MassShare[(int)limb]);
#if UNITY_6000_0_OR_NEWER
            body.linearDamping = 0.05f;
            body.angularDamping = 0.25f;
#else
            body.drag = 0.05f;
            body.angularDrag = 0.25f;
#endif
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            // It starts inside the body: never against the character's own colliders.
            foreach (var own in owner.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(collider, own, true);
            DestructionPiece.On(piece, owner.Pieces.lifetime).Mesh = mesh;
            return piece;
        }

        void Throw(GameObject piece, Transform rootBone, Vector3 joint, Vector3 axis, Vector3 direction, float force)
        {
            var body = piece.GetComponent<Rigidbody>();
            var velocity = Vector3.zero;
            // A limp body passes its motion on.
            if (rootBone.TryGetComponent<Rigidbody>(out var bone) && !bone.isKinematic)
#if UNITY_6000_0_OR_NEWER
                velocity = bone.linearVelocity;
#else
                velocity = bone.velocity;
#endif
            var dir = direction.sqrMagnitude > 1e-6f ? direction.normalized : Outward(joint, axis);
            dir = (dir + Vector3.up * 0.4f).normalized;
#if UNITY_6000_0_OR_NEWER
            body.linearVelocity = velocity + dir * force * owner.Pieces.push;
#else
            body.velocity = velocity + dir * force * owner.Pieces.push;
#endif
            body.angularVelocity = Random.insideUnitSphere * owner.Pieces.spin * Mathf.Deg2Rad;
        }

        /// <summary>Out of the body through the joint (no hit direction: an Instruction).</summary>
        Vector3 Outward(Vector3 joint, Vector3 axis)
        {
            var middle = chest != null ? chest.position : hips != null ? hips.position : owner.transform.position + Vector3.up;
            var away = joint - middle;
            away.y = Mathf.Max(away.y, 0f);
            return (away.normalized + axis * 0.5f).normalized;
        }

        /// <summary>Hats, weapons and other models on the cut bones: hidden on the body, a copy goes with the limb's piece.</summary>
        void Accessories(Transform rootBone, GameObject?[] pieces, Transform top)
        {
            foreach (var r in rootBone.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || !r.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) continue;
                r.enabled = false;
                offRenderers.Add(r);
                int limb = LimbOf(r.transform);
                var piece = limb >= 0 && pieces[limb] != null ? pieces[limb]!.transform : top;
                var copy = new GameObject(r.name);
                copy.transform.SetParent(piece, false);
                copy.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                copy.transform.localScale = r.transform.lossyScale;
                copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                copy.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
            }
        }

        /// <summary>Keeps cut limbs folded (in case an animation scales bones). Every frame, after the Animator.</summary>
        public void Hold()
        {
            foreach (var (bone, _) in shrunk)
                if (bone != null && bone.localScale.x > Shrunk * 2f) bone.localScale = Vector3.one * Shrunk;
        }

        /// <summary>Every limb back on: the bones, colliders and models; the caps go.</summary>
        public void Mend()
        {
            foreach (var part in parts) part.Triangles = (int[][])part.All.Clone();
            for (int i = shrunk.Count - 1; i >= 0; i--)
                if (shrunk[i].Bone != null) shrunk[i].Bone.localScale = shrunk[i].Scale;
            shrunk.Clear();
            foreach (var col in offColliders) if (col != null) col.enabled = true;
            offColliders.Clear();
            foreach (var r in offRenderers) if (r != null) r.enabled = true;
            offRenderers.Clear();
            foreach (var stump in stumps)
            {
                if (stump == null) continue;
                DestructionEffects.StopBleeding(stump.transform);
                Object.Destroy(stump);
            }
            stumps.Clear();
            Severed = Limbs.None;
        }

    }
}
