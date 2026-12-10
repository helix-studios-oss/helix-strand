#nullable enable
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine.UIElements;

namespace Example.Strand.Lights.Editing
{
    /// <summary>
    /// A custom Inspector field for parameters with the hint "flicker-rate": a slider from 1 to 30.
    /// Any module can register drawers for its own hints this way.
    /// </summary>
    [InitializeOnLoad]
    static class FlickerRateField
    {
        static FlickerRateField()
        {
            StrandFieldDrawers.Register("flicker-rate", Draw);
        }

        static VisualElement Draw(StrandFieldContext c)
        {
            float value = c.Value is double d ? (float)d : 12f;
            var slider = new Slider(1, 30) { value = value, showInputField = true };
            slider.style.flexGrow = 1;
            slider.RegisterValueChangedCallback(e => c.Set((double)e.newValue));
            return slider;
        }
    }
}
