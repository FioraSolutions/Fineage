/// <summary>
/// The production skillgrp table (StreamingAssets/Data/Meta/Skillgrp_Interlude.txt + Skillgrp_Classic.txt), loaded once per
/// test domain and bound where production binds it (TablePacketServices / SkillgrpTable). Every MagicSkillUse is classified
/// from it in MagicSkillUseDto.InitFromNet, which refuses to run without it.
/// </summary>
public static class EditModeSkillgrp
{
    static SkillgrpTable _table;

    public static SkillgrpTable Bind()
    {
        if (_table == null)
        {
            _table = new SkillgrpTable();
            _table.Initialize();
        }
        else
        {
            TablePacketServices.Bind(skillGrps: _table);
        }
        SkillgrpTable.Bind(_table);
        return _table;
    }
}
