#nullable enable
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine.UIElements;

namespace Strand.Modules.Input.Editing
{
    /// <summary>The "input" field: a binding text with a menu of keys, buttons and project Input Actions.</summary>
    [InitializeOnLoad]
    internal static class BindingField
    {
        static BindingField()
        {
            StrandFieldDrawers.Register("input", Draw);
            StrandFieldDrawers.RegisterDescriber("input", InputBinding.Describe);
        }

        static VisualElement Draw(StrandFieldContext c) => StrandFieldDrawers.TextWithMenu(c, () =>
        {
            var menu = new GenericMenu();
            foreach (var pair in InputBinding.Suggestions())
            {
                string binding = pair.Value;
                menu.AddItem(new UnityEngine.GUIContent(pair.Key), Equals(c.Value, binding), () => c.SetAndRedraw(binding));
            }
#if STRAND_INPUT_SYSTEM && STRAND_INPUT_ACTIONS
            var actions = UnityEngine.InputSystem.InputSystem.actions;
            if (actions != null)
                foreach (var map in actions.actionMaps)
                    foreach (var action in map.actions)
                    {
                        string binding = InputBinding.ActionPrefix + map.name + "/" + action.name;
                        menu.AddItem(new UnityEngine.GUIContent("Input Actions/" + map.name + "/" + action.name), Equals(c.Value, binding), () => c.SetAndRedraw(binding));
                    }
            else menu.AddDisabledItem(new UnityEngine.GUIContent("Input Actions/No project-wide actions"));
#else
            menu.AddDisabledItem(new UnityEngine.GUIContent("Input Actions/Needs Input System 1.8 or newer"));
#endif
            return menu;
        }, "A key, button or action: <Keyboard>/space, <Mouse>/leftButton, <Gamepad>/buttonSouth, wasd or action:Player/Jump. ▾ lists common ones.");
    }
}
