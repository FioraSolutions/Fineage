using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class SkillbarWindow : L2PopupWindow
{
    private void OnDestroy()
    {
        SkillToggleState.Changed -= OnToggleStateChanged;
        _instance = null;
    }

    void OnEnable()
    {
        SkillToggleState.Changed -= OnToggleStateChanged;
        SkillToggleState.Changed += OnToggleStateChanged;
        OnToggleStateChanged();
    }

    void OnDisable()
    {
        SkillToggleState.Changed -= OnToggleStateChanged;
    }

    void OnToggleStateChanged()
    {
        if (_skillbars == null || !IsReady)
            return;
        _skillbars.ForEach(skillbar => skillbar.RefreshSlotMarks());
    }

    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/Skillbar/SkillbarWindow");
        _skillbarHorizontalTemplate = LoadAsset("Data/UI/_Elements/Game/Skillbar/SkillBarHorizontal");
        _skillbarVerticalTemplate = LoadAsset("Data/UI/_Elements/Game/Skillbar/SkillBarVertical");
        _barSlotTemplate = LoadAsset("Data/UI/_Elements/Template/SkillbarSlot");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        // Repeated AddWindow on the root this window is already attached to: keep the bars,
        // just re-apply the layout. If the window is attached to another (old) root, rebuild.
        if (IsAttachedToRoot(_windowEle, root))
        {
            RegisterLayoutGeometryHooks();
            ApplyLayout();
            if (IsReady)
                UpdateAllShortcuts();
            yield break;
        }

        if (_windowEle != null && _windowEle.parent != null)
        {
            _windowEle.RemoveFromHierarchy();
            _windowEle = null;
            _layoutGeometryHooked = false;
        }

        InitWindow(root);
        if (_windowEle == null)
            yield break;

        // Not laid out yet: never show the default (0,0) placement.
        _windowEle.style.visibility = Visibility.Hidden;

        yield return new WaitForEndOfFrame();

        RegisterClickWindowEvent(_windowEle, null);
        _skillbarContainerHorizontal = GetElementById("SkillbarContainerHorizontal");
        _skillbarContainerVertical = GetElementById("SkillbarContainerVertical");

        LoadPersistedState();
        SetOrientation(_vertical, preserveBottomRightAnchor: false);
        RegisterLayoutGeometryHooks();
        ApplyLayout();

        _skillbars = new List<AbstractSkillbar>();
        InitializeSkillbars();

        yield return new WaitForEndOfFrame();

        ApplyRestoredStateToBars();

        yield return new WaitForEndOfFrame();
        ApplyLayout();
    }

    public void LoadPersistedState()
    {
        _locked = PlayerPrefs.GetInt(PrefLocked, 0) != 0;
        _vertical = PlayerPrefs.GetInt(PrefVertical, 0) != 0;
        int defaultExpanded = Mathf.Clamp(_defaultSkillbarCount, 0, PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT - 1);
        _expandedSkillbarCount = Mathf.Clamp(
            PlayerPrefs.GetInt(PrefExpandedCount, defaultExpanded),
            0,
            PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT - 1);
    }

    private void ApplyRestoredStateToBars()
    {
        if (_skillbars == null)
            return;

        int maxPerAxis = PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT;
        bool atMax = _expandedSkillbarCount >= maxPerAxis - 1;
        for (int x = 0; x < 2; x++)
        {
            if (x * maxPerAxis >= _skillbars.Count)
                break;

            var main = (SkillbarMain)_skillbars[x * maxPerAxis];
            main.UpdateExpandInput(atMax ? 1 : 0);
            main.UpdateLockVisual(_locked);

            for (int i = 1; i < maxPerAxis; i++)
            {
                var extra = (SkillbarMin)_skillbars[i + maxPerAxis * x];
                extra.SetExpandedImmediate(i <= _expandedSkillbarCount);
            }
        }
    }

    /// <summary>Synchronous test harness initializer (no coroutines / WaitForEndOfFrame).</summary>
    public void BuildForEditModeTests(VisualElement hostRoot)
    {
        if (IsAttachedToRoot(_windowEle, hostRoot))
        {
            RegisterLayoutGeometryHooks();
            ApplyLayout();
            return;
        }

        if (_windowEle != null && _windowEle.parent != null)
            _windowEle.RemoveFromHierarchy();
        _layoutGeometryHooked = false;

        if (_cooldownAnimationService == null)
            _cooldownAnimationService = new CooldownAnimationService();
        if (_expandCoroutines == null)
            _expandCoroutines = new List<Coroutine>();
        if (_minimizeCoroutines == null)
            _minimizeCoroutines = new List<Coroutine>();

        LoadAssets();
        _windowEle = _windowTemplate.Instantiate()[0];
        hostRoot.Add(_windowEle);

        _skillbarContainerHorizontal = _windowEle.Q<VisualElement>("SkillbarContainerHorizontal");
        _skillbarContainerVertical = _windowEle.Q<VisualElement>("SkillbarContainerVertical");

        LoadPersistedState();
        SetOrientation(_vertical, preserveBottomRightAnchor: false);
        _windowEle.style.visibility = Visibility.Hidden;
        RegisterLayoutGeometryHooks();

        _skillbars = new List<AbstractSkillbar>();
        for (int x = 0; x < 2; x++)
        {
            bool horizontalBar = x == 0;
            VisualTreeAsset template = horizontalBar ? _skillbarHorizontalTemplate : _skillbarVerticalTemplate;
            VisualElement container = horizontalBar ? _skillbarContainerHorizontal : _skillbarContainerVertical;
            for (int i = 0; i < PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT; i++)
            {
                AbstractSkillbar bar = CreateSkillbar(i, horizontalBar);
                bar.BuildImmediate(template, container);
                _skillbars.Add(bar);
            }
        }

        ApplyRestoredStateToBars();
        ApplyLayout();
    }
}
