using System;
using System.Collections;
using UnityEngine.UIElements;
using UnityEngine;
using VContainer;

public partial class DescriptionSkillWindow : L2PopupWindow
{
    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            _dataProvider = new DataProviderWindows();
            WireSkillLearnPacketServices();
        }
        else
        {
            Destroy(this);
        }
    }

    private void Start()
    {
        WireSkillLearnPacketServices();
    }

    private void WireSkillLearnPacketServices()
    {
        SkillLearnPacketServices.Bind(skillDesc: this);
    }

    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset(DescriptionSkillWindowCatalog.UxmlResource);
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        DescriptionSkillWindowChrome.Apply(this, _windowEle, ResolveDescriptionSkillTitle());
        ApplyDescriptionSkillChrome();
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        yield return new WaitForEndOfFrame();

        _content = GetElementById("Content");
        _spLabel = (Label)GetElementById("spCount");
        _backButton = (Button)GetElementById("BackButton");
        _okButton = (Button)GetElementById("LearnButton");
        _backButton.RegisterCallback<ClickEvent>(OnBack);
        _okButton.RegisterCallback<ClickEvent>(OnLearnSkill);

        OnCenterScreen(_root);
    }
}
