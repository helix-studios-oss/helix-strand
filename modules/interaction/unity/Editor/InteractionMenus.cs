#nullable enable
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Interaction.Editing
{
    /// <summary>GameObject > Strand > Interaction: ready-made interactives built from primitives, set up in the Inspector.</summary>
    static class InteractionMenus
    {
        const string Root = "GameObject/Strand/Interaction/";

        [MenuItem(Root + "Button", false, 40)]
        static void Button(MenuCommand command)
        {
            var go = Make("Button", command, PrimitiveType.Cylinder, new Vector3(0.12f, 0.02f, 0.12f), new Vector3(0, 1.1f, 0), Quaternion.Euler(90, 0, 0));
            var i = Undo.AddComponent<StrandInteractive>(go);
            i.Use<InteractiveButton>();
            Frame(go, new Vector3(0.3f, 0.3f, 0.05f), new Vector3(0, 1.1f, -0.03f));
        }

        [MenuItem(Root + "Lever", false, 41)]
        static void Lever(MenuCommand command)
        {
            var go = Root0("Lever", command);
            Frame(go, new Vector3(0.25f, 0.35f, 0.08f), new Vector3(0, 1.1f, -0.04f));
            var pivot = new GameObject("Handle").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0, 1.1f, 0);
            var arm = Part("Arm", pivot, PrimitiveType.Cube, new Vector3(0.04f, 0.3f, 0.04f), new Vector3(0, 0.15f, 0));
            Part("Knob", arm.parent, PrimitiveType.Sphere, Vector3.one * 0.07f, new Vector3(0, 0.3f, 0));
            var i = Undo.AddComponent<StrandInteractive>(go);
            var s = i.Use<InteractiveSwitch>();
            s.handle = pivot;
            pivot.localEulerAngles = s.offAngles;
        }

        [MenuItem(Root + "Valve", false, 42)]
        static void Valve(MenuCommand command)
        {
            var go = Root0("Valve", command);
            var wheel = new GameObject("Wheel").transform;
            wheel.SetParent(go.transform, false);
            wheel.localPosition = new Vector3(0, 1.1f, 0);
            Part("Rim", wheel, PrimitiveType.Cylinder, new Vector3(0.45f, 0.015f, 0.45f), Vector3.zero).localRotation = Quaternion.Euler(90, 0, 0);
            Part("Bar", wheel, PrimitiveType.Cube, new Vector3(0.45f, 0.03f, 0.03f), Vector3.zero);
            var i = Undo.AddComponent<StrandInteractive>(go);
            i.Use<InteractiveWheel>().wheel = wheel;
        }

        [MenuItem(Root + "Pickup", false, 43)]
        static void Pickup(MenuCommand command)
        {
            var go = Make("Pickup", command, PrimitiveType.Cube, Vector3.one * 0.15f, new Vector3(0, 0.075f, 0), Quaternion.identity, true);
            Undo.AddComponent<StrandInteractive>(go).Use<InteractivePick>();
            Undo.AddComponent<Rigidbody>(go);
        }

        [MenuItem(Root + "Box To Carry", false, 44)]
        static void Box(MenuCommand command)
        {
            var go = Make("Box", command, PrimitiveType.Cube, new Vector3(0.45f, 0.35f, 0.35f), new Vector3(0, 0.175f, 0), Quaternion.identity, true);
            var i = Undo.AddComponent<StrandInteractive>(go);
            i.Use<InteractiveCarry>();
            Undo.AddComponent<Rigidbody>(go);
        }

        [MenuItem(Root + "Crate To Push", false, 45)]
        static void Crate(MenuCommand command)
        {
            var go = Make("Crate", command, PrimitiveType.Cube, Vector3.one, new Vector3(0, 0.5f, 0), Quaternion.identity, true);
            var i = Undo.AddComponent<StrandInteractive>(go);
            i.Use<InteractivePush>();
            var body = Undo.AddComponent<Rigidbody>(go);
            body.isKinematic = true;
        }

        [MenuItem(Root + "Seat", false, 46)]
        static void Seat(MenuCommand command)
        {
            var go = Root0("Seat", command);
            Part("Seat", go.transform, PrimitiveType.Cube, new Vector3(0.5f, 0.08f, 0.5f), new Vector3(0, 0.45f, 0), true);
            Part("Back", go.transform, PrimitiveType.Cube, new Vector3(0.5f, 0.5f, 0.06f), new Vector3(0, 0.72f, -0.22f), true);
            Undo.AddComponent<StrandInteractive>(go).Use<InteractiveSeat>();
        }

        [MenuItem(Root + "Low Cover", false, 47)]
        static void Cover(MenuCommand command)
        {
            var go = Root0("Low Cover", command);
            Part("Wall", go.transform, PrimitiveType.Cube, new Vector3(1.6f, 1f, 0.3f), new Vector3(0, 0.5f, 0), true);
            Undo.AddComponent<StrandInteractive>(go).Use<InteractiveCover>();
        }

        static GameObject Root0(string name, MenuCommand command)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            Place(go, command);
            Selection.activeGameObject = go;
            return go;
        }

        static GameObject Make(string name, MenuCommand command, PrimitiveType shape, Vector3 size, Vector3 at, Quaternion turn, bool keepCollider = false)
        {
            var go = Root0(name, command);
            Part("Mesh", go.transform, shape, size, at, keepCollider).localRotation = turn;
            return go;
        }

        static void Frame(GameObject go, Vector3 size, Vector3 at) => Part("Plate", go.transform, PrimitiveType.Cube, size, at, true);

        static Transform Part(string name, Transform parent, PrimitiveType shape, Vector3 size, Vector3 at, bool keepCollider = false)
        {
            var p = GameObject.CreatePrimitive(shape);
            p.name = name;
            if (!keepCollider) Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.SetParent(parent, false);
            p.transform.localPosition = at;
            p.transform.localScale = size;
            return p.transform;
        }

        static void Place(GameObject go, MenuCommand command)
        {
            if (command.context is GameObject parent)
            {
                GameObjectUtility.SetParentAndAlign(go, parent);
                return;
            }
            var view = SceneView.lastActiveSceneView;
            if (view == null) return;
            var pivot = view.pivot;
            go.transform.position = Physics.Raycast(pivot + Vector3.up * 50f, Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : new Vector3(pivot.x, 0, pivot.z);
        }
    }
}
