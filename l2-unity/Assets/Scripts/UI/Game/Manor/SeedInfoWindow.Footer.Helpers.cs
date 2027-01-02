using System;
using System.Collections.Generic;
using UnityEngine.UIElements;
using static UnityEngine.InputSystem.LowLevel.InputStateHistory;
using System.Collections;
using UnityEngine;
using VContainer;

public partial class SeedInfoWindow
{
    private void AddContent2Footer(ICreator creatorWindow, VisualElement footerContainer)
    {
        if (footerContainer != null)
        {
            if(_buttonAll1 == null)
            {
                _buttonAll1 = (Button)ToolTipsUtils.CloneOne(_buttonTemplate);
            }



            if (_buttonAll2 == null)
            {
                _buttonAll2 = (Button)ToolTipsUtils.CloneOne(_buttonTemplate);
            }

            UnRegisterAllButtons();

            // Create a container for the buttons
            var buttonContainer = new VisualElement();
            buttonContainer.style.flexDirection = FlexDirection.Row;

            buttonContainer.Add(_buttonAll1);
            buttonContainer.Add(_buttonAll2);


            _buttonAll1.RegisterCallback<ClickEvent>(OnClickAllButton1);
            _buttonAll2.RegisterCallback<ClickEvent>(OnClickAllButton2);

            creatorWindow.InsertFooterIntoContent(buttonContainer, footerContainer);
        }
    }

    private List<TableColumn> GetColumnWindowTab0() => ManorWindowCatalog.BuildSeedStockColumns();

    private List<TableColumn> GetColumnWindowTab1() => ManorWindowCatalog.BuildCropStockColumns();

    private List<TableColumn> GetColumnWindowTab2() => ManorWindowCatalog.BuildCropBasicColumns();
}
