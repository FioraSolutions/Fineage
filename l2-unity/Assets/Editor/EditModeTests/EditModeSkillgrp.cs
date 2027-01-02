/// <summary>
/// The production skillgrp table (StreamingAssets/Data/Meta/Skillgrp_Interlude.txt + Skillgrp_Supplement.txt), loaded once per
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

        TablePacketServices.Bind(skillGrps: _table);
        SkillgrpTable.Bind(_table);
        BindSkillNameTable();
        return _table;
    }

    static void BindSkillNameTable()
    {
        var names = new SkillNameTable();
        names.Initialize();
        TablePacketServices.Bind(skillNames: names);
        SkillNameTable.Bind(names);
    }
}