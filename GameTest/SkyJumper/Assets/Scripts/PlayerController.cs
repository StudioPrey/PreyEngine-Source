/// <summary>Run with A/D or arrows, jump with Space/W/Up, restart the level position with R.</summary>
public class PlayerController : Script
{
    public float MoveSpeed = 260f;
    public float JumpSpeed = 520f;
    [Tooltip("How long after leaving a ledge a jump still works.")]
    public float CoyoteTime = 0.1f;
    [Tooltip("How early a jump press is remembered before landing.")]
    public float JumpBufferTime = 0.12f;
    public float KillHeight = 700f;
    public Vector2 HalfSize = new(16f, 22f);

    private Rigidbody2D _body = null!;
    private Vector2 _spawn;
    private float _move;
    private float _coyote;
    private float _buffered;

    protected override void Start()
    {
        _body = GetComponent<Rigidbody2D>()!;
        _spawn = transform.Position;
    }

    // Input is read once per frame here; the physics is driven from FixedUpdate.
    protected override void OnUpdate(float deltaTime)
    {
        _move = 0f;
        if (Input.IsKeyDown(Keys.Left) || Input.IsKeyDown(Keys.A)) _move -= 1f;
        if (Input.IsKeyDown(Keys.Right) || Input.IsKeyDown(Keys.D)) _move += 1f;

        bool jumpPressed = Input.IsKeyPressed(Keys.Space) || Input.IsKeyPressed(Keys.Up) || Input.IsKeyPressed(Keys.W);
        _buffered = jumpPressed ? JumpBufferTime : _buffered - deltaTime;

        if (Input.IsKeyPressed(Keys.R) || transform.Position.Y > KillHeight) Respawn();
    }

    protected override void FixedUpdate(float fixedDeltaTime)
    {
        _coyote = IsGrounded() ? CoyoteTime : _coyote - fixedDeltaTime;

        var velocity = _body.LinearVelocity;
        velocity.X = _move * MoveSpeed;
        if (_buffered > 0f && _coyote > 0f)
        {
            velocity.Y = -JumpSpeed;
            _buffered = 0f;
            _coyote = 0f;
        }
        _body.LinearVelocity = velocity;
    }

    public void Respawn()
    {
        GameProgress.Die();
        transform.Position = _spawn;
        _body.LinearVelocity = Vector2.Zero;
    }

    // Two short rays from just under the feet, so standing on a ledge edge still counts.
    private bool IsGrounded()
    {
        var feet = transform.Position + new Vector2(0f, HalfSize.Y + 0.5f);
        var side = new Vector2(HalfSize.X * 0.8f, 0f);
        return physics.Raycast(feet - side, Vector2.UnitY, out _, 5f)
            || physics.Raycast(feet + side, Vector2.UnitY, out _, 5f);
    }
}
