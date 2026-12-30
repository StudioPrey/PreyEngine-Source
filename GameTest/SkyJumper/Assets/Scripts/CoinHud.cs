/// <summary>Lights one square per collected coin. Put it on an object whose children are UiImages.</summary>
public class CoinHud : Script
{
    private static readonly UiColor Found = new(255, 205, 40);
    private static readonly UiColor Missing = new(60, 60, 75);

    protected override void OnUpdate(float deltaTime)
    {
        var slots = transform.Children;
        for (int i = 0; i < slots.Count; i++)
        {
            var image = slots[i].Owner.GetComponent<UiImage>();
            if (image != null) image.Color = i < GameProgress.Coins ? Found : Missing;
        }
    }
}
