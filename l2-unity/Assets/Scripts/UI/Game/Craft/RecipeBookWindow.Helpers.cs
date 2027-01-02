using UnityEngine.UIElements;

public partial class RecipeBookWindow
{
    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        RecipeBookWindowChrome.Apply(this, _windowEle, ResolveRecipeBookTitle());
        ApplyRecipeBookChrome();
    }
}