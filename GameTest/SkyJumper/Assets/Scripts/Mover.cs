/// <summary>Moves back and forth between its start point and start + Travel.</summary>
public class Mover : Script
{
    public Vector2 Travel = new(200f, 0f);
    public float Period = 3f;

    private Vector2 _home;
    private float _time;

    protected override void Start() => _home = transform.Position;

    protected override void FixedUpdate(float fixedDeltaTime)
    {
        _time += fixedDeltaTime;
        float t = (1f - MathF.Cos(_time / Period * MathF.Tau)) * 0.5f;
        transform.Position = _home + Travel * t;
    }
}
