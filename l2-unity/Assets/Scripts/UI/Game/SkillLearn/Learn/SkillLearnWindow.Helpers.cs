using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UIElements;
using VContainer;
using UnityEngine;

public partial class SkillLearnWindow : L2PopupWindow
{
    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        SkillLearnWindowChrome.Apply(this, _windowEle, ResolveSkillLearnTitle());
        ApplySkillLearnChrome();
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        yield return new WaitForEndOfFrame();

        var content = (VisualElement)GetElementById("content");
        _spLabel = (Label)GetElementById("spCount");

        _creatorWindow.CreateTabs(content, null, _rowsTemplate);
        _creatorWindow.EventLeftClick += ClickItem;

        OnCenterScreen(_root);
    }

    public void AddData(List<OtherModel> list)
    {
        if(_list != null ) _list.Clear();
        _list = list;
        _creatorWindow.AddOtherData(list);
    }

    public void ClickItem(int skillId , ItemCategory category , int position)
    {

       AcquireData model = FilterBySKillId(_list, skillId);

       if(model != null)
       {
            //base.OnlyHideWindow();
            ZoneCommands.Send(new RequestAcquireSkillInfoCommand(model.GetId(), model.GetValue1(), model.GetAcqType()));
        }

    }

    public AcquireData FilterBySKillId(List<OtherModel> list , int skillId)
    {
        foreach (var item in list)
        {
            AcquireData data = (AcquireData)item.GetOtherModel();
            if (data.GetId() == skillId) return data;
        }
        return null;

    }

    public override void ShowWindow()
    {
        UserInfoDto user = StorageNpc.getInstance().GetFirstUser();
        _spLabel.text = user.PlayerInfoInterlude.Stats.Sp.ToString();
        base.ShowWindow();
    }
}
