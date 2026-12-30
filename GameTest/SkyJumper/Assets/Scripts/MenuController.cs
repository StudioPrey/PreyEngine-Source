/// <summary>Starts a new run from the Play button or the Enter key.</summary>
public class MenuController : Script
{
    public string FirstLevel = "Level1";

    private UiButton? _play;

    protected override void Start()
    {
        _play = GetComponentInChildren<UiButton>();
        if (_play != null) _play.Clicked += StartRun;
    }

    protected override void OnUpdate(float deltaTime)
    {
        if (Input.IsKeyPressed(Keys.Enter)) StartRun();
    }

    protected override void OnDestroy()
    {
        if (_play != null) _play.Clicked -= StartRun;
    }

    private void StartRun()
    {
        GameProgress.Reset();
        SceneManager.LoadScene(FirstLevel);
    }
}
