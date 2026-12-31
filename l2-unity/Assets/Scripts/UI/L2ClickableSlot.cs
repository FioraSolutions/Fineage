using System;
using System.Linq;
using UnityEngine.UIElements;
using static L2Slot;
using System.Collections;
using UnityEngine;

public partial class L2ClickableSlot : L2Slot
{
    private bool _leftMouseUp;
    private bool _rightMouseup;
    private const float doubleClickThreshold = 0.3f; //Time Double click event
    private float clickTime;

    protected void ResetDoubleClickTiming()
    {
        clickTime = -doubleClickThreshold;
    }

   /// public L2ClickableSlot(VisualElement slotElement, int position, SlotType type) : base(slotElement, position,  type)
   //{
        
   // }


    private VisualElement slotFrame;








}
