using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class ShadowItemManaWireEditModeTests
{
    const int ShadowBlade = 8821;

    [Test]
    public void ToItemInstance_maps_wire_mana_into_remaining_time()
    {
        var row = new CharacterInventory.Row
        {
            ObjectId = 42,
            ItemId = ShadowBlade,
            Count = 1,
            EquippedSlot = -1,
            BodySlot = "lrhand",
            Kind = "weapon",
            Mana = 45
        };

        ItemInstance item = NetGearSession.ToItemInstance(row, 0);
        Assert.That(item.RemainingTime, Is.EqualTo(45L));

        row.Mana = ShadowItemWireMana.LifeNotApplicable;
        ItemInstance normal = NetGearSession.ToItemInstance(row, 0);
        Assert.That(normal.RemainingTime, Is.EqualTo(-1L));
    }

    [Test]
    public void Shadow_tooltip_shows_mana_only_for_timed_shadow_items()
    {
        var weaponTip = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipWeapon");
        Assert.That(weaponTip, Is.Not.Null);
        VisualElement root = weaponTip.Instantiate();

        var shadow = new CharacterInventory.Row
        {
            ObjectId = 1,
            ItemId = ShadowBlade,
            Count = 1,
            Kind = "weapon",
            BodySlot = "lrhand",
            Mana = 12
        };
        ItemInstance shadowItem = NetGearSession.ToItemInstance(shadow, 0);
        ShadowItemTooltipMana.Bind(root, shadowItem);
        Assert.That(root.Q<VisualElement>("shadowManaText").style.display, Is.EqualTo(DisplayStyle.Flex));
        Assert.That(root.Q<Label>("shadowManaLabel").text, Is.EqualTo("12"));

        var normal = shadow;
        normal.Mana = ShadowItemWireMana.LifeNotApplicable;
        ItemInstance normalItem = NetGearSession.ToItemInstance(normal, 0);
        ShadowItemTooltipMana.Bind(root, normalItem);
        Assert.That(root.Q<VisualElement>("shadowManaText").style.display, Is.EqualTo(DisplayStyle.None));
    }

    [Test]
    public void ItemList_codec_body_leaves_four_byte_inventory_version_tail_unread()
    {
        var list = new ItemListNetMsg
        {
            Items = new[]
            {
                new ItemListEntryNet { ObjectId = 1, ItemId = 57, Count = 1, BodySlot = "none", Kind = "etc" },
                new ItemListEntryNet
                {
                    ObjectId = 2,
                    ItemId = ShadowBlade,
                    Count = 1,
                    BodySlot = "lrhand",
                    Kind = "weapon",
                    Mana = 3
                }
            }
        };
        byte[] body = NetCodec.EncodeItemList(list);
        byte[] wire = InventoryVersionTail.Append(body, 9);
        ItemListNetMsg decoded = NetCodec.DecodeItemList(wire);
        Assert.That(NetCodec.EncodeItemList(decoded), Is.EqualTo(body));
        Assert.That(CharacterInventory.ReadVersionTail(wire, NetCodec.EncodeItemList(decoded)), Is.EqualTo(9));
    }
}