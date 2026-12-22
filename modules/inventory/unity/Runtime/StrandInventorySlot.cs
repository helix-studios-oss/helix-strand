#nullable enable
#if STRAND_UGUI
using System;
using Strand.Unity;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Strand.Modules.Inventory
{
    /// <summary>One cell of the inventory window: tells the window about the pointer, clicks and drags.</summary>
    [AddComponentMenu("")]
    public sealed class StrandInventorySlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action? Entered;
        public Action? Exited;
        public Action? RightClicked;
        /// <summary>A left click; true while Shift is held.</summary>
        public Action<bool>? Clicked;
        public Action<PointerEventData>? DragStarted;
        public Action<PointerEventData>? Dragged;
        public Action<PointerEventData>? DragEnded;

        public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => Exited?.Invoke();

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right) RightClicked?.Invoke();
            else if (eventData.button == PointerEventData.InputButton.Left) Clicked?.Invoke(StrandInput.IsHeld("left-shift"));
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) DragStarted?.Invoke(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Dragged?.Invoke(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) DragEnded?.Invoke(eventData);
        }
    }
}
#endif
