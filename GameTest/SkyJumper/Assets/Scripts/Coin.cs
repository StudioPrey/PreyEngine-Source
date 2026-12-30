/// <summary>A trigger that counts itself and disappears when the player touches it.</summary>
public class Coin : Script
{
    private bool _taken;

    public override void OnTriggerEnter2D(Collider2D other)
    {
        if (_taken || other.Owner.GetComponent<PlayerController>() == null) return;
        _taken = true;
        GameProgress.Collect();
        DestroySelf();
    }
}
