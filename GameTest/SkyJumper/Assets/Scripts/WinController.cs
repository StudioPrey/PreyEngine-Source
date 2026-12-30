/// <summary>Returns to the menu on Enter.</summary>
public class WinController : Script
{
    public string MenuScene = "Menu";

    protected override void OnUpdate(float deltaTime)
    {
        if (Input.IsKeyPressed(Keys.Enter)) SceneManager.LoadScene(MenuScene);
    }
}
