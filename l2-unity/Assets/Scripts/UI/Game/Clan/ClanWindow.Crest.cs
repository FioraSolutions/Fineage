public partial class ClanWindow
{
    public void RefreshMasterClanCrest()
    {
        if (_windowEle == null || _packet == null)
            return;
        _dataProviderClanInfo.SetMasterClanInfo(_windowEle, _packet);
    }
}