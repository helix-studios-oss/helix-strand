#nullable enable
#if STRAND_UGUI
using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Strand.Modules.Inventory
{
    /// <summary>One cell of the inventory window: tells the window when the pointer is over it.</summary>
    [AddComponentMenu("")]
    public sealed class StrandInventorySlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action? Entered;
        public Action? Exited;

        public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => Exited?.Invoke();
    }
}
#endif
