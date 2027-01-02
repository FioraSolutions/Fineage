using System;
using System.IO;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

public partial class ClanWindow
{
    VisualElement _crestUploadRoot;
    TextField _crestPathField;
    Label _crestUploadError;

    void OnClickEditCrest(ClickEvent evt)
    {
        int selfId = SelfObjectId();
        if (!L2InterludeCrestPermissions.CanRegisterClanCrest(selfId, NetClanBook.Shared.LocalClanPrivileges))
        {
            ClanUiRequests.RejectLocal(nameof(PledgeCommandKind.SetCrest), "You do not have permission to change the clan crest.");
            return;
        }

        if (NetClanBook.Shared.Level < 3)
        {
            ClanUiRequests.RejectLocal(nameof(PledgeCommandKind.SetCrest), "Clan level must be at least 3 to register a crest.");
            return;
        }

        ShowCrestUploadPanel();
    }

    void ShowCrestUploadPanel()
    {
        EnsureCrestUploadPanel();
        _crestUploadError.text = "";
        _crestPathField.value = "";
        _crestUploadRoot.style.display = DisplayStyle.Flex;
    }

    void EnsureCrestUploadPanel()
    {
        if (_crestUploadRoot != null)
            return;

        _crestUploadRoot = new VisualElement();
        _crestUploadRoot.AddToClassList("il-native-clan-crest-upload-root");
        _crestUploadRoot.style.position = Position.Absolute;
        _crestUploadRoot.style.left = 40;
        _crestUploadRoot.style.top = 60;
        _crestUploadRoot.style.width = 280;
        _crestUploadRoot.style.paddingLeft = 8;
        _crestUploadRoot.style.paddingRight = 8;
        _crestUploadRoot.style.paddingTop = 8;
        _crestUploadRoot.style.paddingBottom = 8;
        _crestUploadRoot.style.backgroundColor = new UnityEngine.Color(0.08f, 0.08f, 0.1f, 0.95f);
        _crestUploadRoot.style.display = DisplayStyle.None;

        var title = new Label("Register clan crest (16×12, 256-color BMP)");
        title.AddToClassList("il-native-clan-crest-upload-title");
        title.style.unityFontStyleAndWeight = FontStyle.Bold;
        _crestUploadRoot.Add(title);

        _crestPathField = new TextField("Path");
        _crestPathField.AddToClassList("il-native-clan-crest-upload-path");
        _crestUploadRoot.Add(_crestPathField);

        _crestUploadError = new Label();
        _crestUploadError.AddToClassList("il-native-clan-crest-upload-error");
        _crestUploadError.style.color = new UnityEngine.Color(1f, 0.45f, 0.45f);
        _crestUploadRoot.Add(_crestUploadError);

        var upload = new Button(() => SubmitCrestUpload()) { text = "Upload" };
        upload.AddToClassList("il-native-clan-crest-upload-submit");
        _crestUploadRoot.Add(upload);

        var remove = new Button(() => SubmitCrestRemove()) { text = "Remove crest" };
        remove.AddToClassList("il-native-clan-crest-upload-remove");
        _crestUploadRoot.Add(remove);

        var close = new Button(() => _crestUploadRoot.style.display = DisplayStyle.None) { text = "Close" };
        close.AddToClassList("il-native-clan-crest-upload-close");
        _crestUploadRoot.Add(close);

        _windowEle?.Add(_crestUploadRoot);
    }

    void SubmitCrestUpload()
    {
        string path = _crestPathField?.value?.Trim();
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            _crestUploadError.text = "Enter the full path to a 16×12, 256-color BMP file.";
            return;
        }

        byte[] bmp;
        try
        {
            bmp = L2InterludeCrestBmp.ReadFileBytes(path);
        }
        catch (Exception ex)
        {
            _crestUploadError.text = "Could not read BMP: " + ex.Message;
            return;
        }

        if (!L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(L2InterludeCrestKind.Pledge, bmp, out byte[] wire, out string error))
        {
            _crestUploadError.text = error;
            return;
        }

        ClanUiRequests.SendPledgeCommand(
            PledgeCommandKind.SetCrest,
            "RequestSetPledgeCrest",
            new PledgeCommandNetMsg { Kind = PledgeCommandKind.SetCrest, Blob = wire });
        _crestUploadRoot.style.display = DisplayStyle.None;
        NetChatFeed.NoteSystem("Clan crest upload sent.");
    }

    void SubmitCrestRemove()
    {
        ClanUiRequests.SendPledgeCommand(
            PledgeCommandKind.SetCrest,
            "RequestSetPledgeCrest",
            new PledgeCommandNetMsg { Kind = PledgeCommandKind.SetCrest, Blob = Array.Empty<byte>() });
        _crestUploadRoot.style.display = DisplayStyle.None;
        NetChatFeed.NoteSystem("Clan crest removal sent.");
    }
}