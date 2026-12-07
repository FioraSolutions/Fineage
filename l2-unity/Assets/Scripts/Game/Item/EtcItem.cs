public class EtcItem : AbstractItem
{
    public EtcItemgrp EtcItemgrp { get { return (EtcItemgrp)_itemgrp; } }

    public EtcItem(int id, ItemName itemName, EtcItemgrp etcItemgrp) : base(id, itemName, etcItemgrp, etcItemgrp.Icon)
    {
    }
}
