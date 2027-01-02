using Org.BouncyCastle.Bcpg;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public partial class DataProviderClanInfo : AbstractDataFunction
{
    public void SetMasterClanInfo(VisualElement container, PledgeShowMemberListAllDto packet)
    {
        if (container != null)
        {
            Label leaderLabel = container.Q<Label>("labelLeaderName");
            AddElementIfNotEmpty(leaderLabel, leaderLabel, packet.SubPledgeLeaderName);

            Label titleLabel = container.Q<Label>("labelClanName");
            AddElementIfNotEmpty(titleLabel, titleLabel, packet.PledgeName);

            VisualElement clanCrest = container.Q<VisualElement>("texMasterClanCrest");
            if (clanCrest == null && titleLabel?.parent != null)
            {
                clanCrest = new VisualElement { name = "texMasterClanCrest" };
                clanCrest.AddToClassList("il-native-master-clan-crest");
                clanCrest.style.position = Position.Absolute;
                clanCrest.style.left = 4;
                clanCrest.style.top = 2;
                titleLabel.parent.Insert(0, clanCrest);
            }

            L2InterludeCrestUi.BindCrestBackground(clanCrest, L2InterludeCrestKind.Pledge, packet.CrestId, 16, 12);


            Label lvllabel = container.Q<Label>("lvlName");
            AddElementIfNotEmpty(lvllabel, lvllabel, packet.Level.ToString());

            int countOnline = 0;
            int allOnline = 0;

            if (packet.Members != null)
            {
                 countOnline = packet.Members.Count(x => x.Online > 0);
                 allOnline = packet.Members.Count;
            }

            Label onlineLabel = container.Q<Label>("labelCountOnline");
            AddElementIfNotEmpty(onlineLabel, onlineLabel, "(" + countOnline + "/"+ allOnline + ")");

            var icon = container.Q<VisualElement>("ImageOnline");

            bool onlineOk = countOnline > 0
                ? ClanUiTextures.SetIcon(icon, IMG_ONLINE, "PConline_up")
                : ClanUiTextures.SetIcon(icon, IMG_OFFLINE, "PConline_down");
            if (!onlineOk && icon != null)
                icon.style.display = DisplayStyle.None;


        }
    }

    public void UpdateClanInfo(VisualElement container, PledgeInfoDto packet)
    {
        Label titleLabel = container.Q<Label>("labelClanName");
        AddElementIfNotEmpty(titleLabel, titleLabel, packet.ClanName);
    }
}
