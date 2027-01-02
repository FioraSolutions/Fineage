using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static L2Slot;

public partial class ToolTipSimple
{
    private TemplateContainer SwitchToSkill() =>
        AttachTooltipTemplate(_windowTemplateSkill.CloneTree());

    private TemplateContainer SwitchToAccessories() =>
        AttachTooltipTemplate(_windowTemplateAcccesories.CloneTree());

    private TemplateContainer SwitchToRequiredAccessories() =>
        AttachTooltipTemplate(_windowTemplateRequiredAcccesories.CloneTree());

    private TemplateContainer SwitchToArmor() =>
        AttachTooltipTemplate(_windowTemplateArmor.CloneTree());
}
