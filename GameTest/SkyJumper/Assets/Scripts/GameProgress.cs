/// <summary>Score carried between levels. Reset when a new run starts from the menu.</summary>
public static class GameProgress
{
    public static int Coins { get; private set; }
    public static int Deaths { get; private set; }

    public static void Collect() => Coins++;
    public static void Die() => Deaths++;

    public static void Reset()
    {
        Coins = 0;
        Deaths = 0;
    }
}
