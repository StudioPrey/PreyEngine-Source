/// <summary>Loads <see cref="NextScene"/> when the player reaches it.</summary>
public class Goal : Script
{
    public string NextScene = "Win";

    public override void OnTriggerEnter2D(Collider2D other)
    {
        if (other.Owner.GetComponent<PlayerController>() != null) SceneManager.LoadScene(NextScene);
    }
}
