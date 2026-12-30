/// <summary>Sends the player back to the start of the level on touch.</summary>
public class Hazard : Script
{
    public override void OnTriggerEnter2D(Collider2D other) => other.Owner.GetComponent<PlayerController>()?.Respawn();
}
