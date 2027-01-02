/// <summary>Sysstring / UI keys for static chrome on item/skill tooltip UXML templates.</summary>
public static class ToolTipWindowCatalog
{
    public readonly struct LabelBinding
    {
        public readonly string ControlName;
        public readonly int SysstringId;
        public readonly string UiKey;
        public readonly string Suffix;

        public LabelBinding(string controlName, int sysstringId, string suffix = "")
        {
            ControlName = controlName;
            SysstringId = sysstringId;
            UiKey = null;
            Suffix = suffix;
        }

        public LabelBinding(string controlName, string uiKey, string suffix = "")
        {
            ControlName = controlName;
            SysstringId = 0;
            UiKey = uiKey;
            Suffix = suffix;
        }

        public bool UsesUiKey => !string.IsNullOrEmpty(UiKey);
    }

    public const string UiKeyCastingTime = "ui.tooltip.casting_time";
    public const string UiKeyReuseTime = "ui.tooltip.reuse_time";
    public const string UiKeyTimeLeft = "ui.tooltip.time_left";
    public const string UiKeyRequired = "ui.tooltip.required";
    public const string UiKeyInStock = "ui.tooltip.in_stock";
    public const string UiKeyShadowMana = "ui.tooltip.shadow_mana";
    public const string UiKeySetPiece = "ui.tooltip.set_piece";
    public const string UiKeyNoSetEffect = "ui.tooltip.no_set_effect";

    public static readonly LabelBinding[] SharedItemLabels =
    {
        new LabelBinding("PriceName", 142, " :"),
        new LabelBinding("WeightLabel", 52, " :"),
        new LabelBinding("MpLabel", 388, " :"),
        new LabelBinding("MDefLabel", 99, " :"),
        new LabelBinding("PDefLabel", 95, " :"),
        new LabelBinding("ChanceDefLabel", 317, " :"),
        new LabelBinding("DexfLabel", 97, " :"),
        new LabelBinding("PhisName", 94, " : "),
        new LabelBinding("MagName", 98, " : "),
        new LabelBinding("SpeedLabel", 111, " :"),
        new LabelBinding("CritLabel", 113, " :"),
        new LabelBinding("SoulLabel", 404, " :"),
        new LabelBinding("SpiritLabel", 496, " :"),
        new LabelBinding("ShadowManaName", UiKeyShadowMana, " :"),
        new LabelBinding("RequredName", UiKeyRequired),
        new LabelBinding("InStockName", UiKeyInStock),
    };

    public static readonly LabelBinding[] SkillLabels =
    {
        new LabelBinding("LvlLabel", 88),
        new LabelBinding("typeSkill", 311),
        new LabelBinding("HpName", 90, " :"),
        new LabelBinding("MpName", 91, " :"),
        new LabelBinding("RadiusLabel", 321, " :"),
        new LabelBinding("TimeLabel", UiKeyCastingTime),
        new LabelBinding("TimeLeftLabel", UiKeyTimeLeft),
    };

    public static readonly LabelBinding[] SetEffectLabels =
    {
        new LabelBinding("labelSetName", UiKeySetPiece),
        new LabelBinding("labelSetText", UiKeyNoSetEffect),
    };

    public static readonly LabelBinding[] AbnormalLabels =
    {
        new LabelBinding("levelPrefix", 88),
        new LabelBinding("remainPrefix", 1199),
    };
}