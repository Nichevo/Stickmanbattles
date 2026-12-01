namespace StickmanBattles.Core;

/// <summary>The 12 points of a stick figure, in world (screen-down) coordinates.</summary>
public struct Skeleton
{
    public Vec2 Head, Neck, Shoulder, Hip, KneeF, FootF, KneeB, FootB, ElbowF, HandF, ElbowB, HandB;
    public Vec2 WeaponDir;
    public float BodyRot;
    public float Draw;      // bow draw 0..1

    public const int Count = 12;

    public Vec2 this[int i]
    {
        readonly get => i switch
        {
            0 => Head, 1 => Neck, 2 => Shoulder, 3 => Hip, 4 => KneeF, 5 => FootF,
            6 => KneeB, 7 => FootB, 8 => ElbowF, 9 => HandF, 10 => ElbowB, _ => HandB,
        };
        set
        {
            switch (i)
            {
                case 0: Head = value; break; case 1: Neck = value; break; case 2: Shoulder = value; break;
                case 3: Hip = value; break; case 4: KneeF = value; break; case 5: FootF = value; break;
                case 6: KneeB = value; break; case 7: FootB = value; break; case 8: ElbowF = value; break;
                case 9: HandF = value; break; case 10: ElbowB = value; break; default: HandB = value; break;
            }
        }
    }

    public static readonly (int A, int B)[] Bones =
    {
        (3, 6), (6, 7), (3, 4), (4, 5), (3, 1), (2, 10), (10, 11), (2, 8), (8, 9), (1, 0),
    };
}

/// <summary>A floppy verlet ragdoll for knockouts.</summary>
public sealed class Ragdoll
{
    private readonly Vec2[] _pos = new Vec2[Skeleton.Count];
    private readonly Vec2[] _prev = new Vec2[Skeleton.Count];
    private readonly (int a, int b, float len)[] _links;
    public float Age;

    public Ragdoll(Skeleton s, Vec2 impulse, Random rng)
    {
        for (int i = 0; i < Skeleton.Count; i++)
        {
            _pos[i] = s[i];
            // Upper body flies harder than the feet; a little randomness so no two falls are the same.
            float k = i is 0 or 1 or 2 or 8 or 9 or 10 or 11 ? 1f : i == 3 ? 0.7f : 0.35f;
            var v = impulse * k + new Vec2(rng.Range(-40f, 40f), rng.Range(-40f, 20f));
            _prev[i] = _pos[i] - v * (1f / 60f);
        }
        var links = Skeleton.Bones.Select(b => (b.A, b.B, (s[b.A] - s[b.B]).Length)).ToList();
        // Keep the torso and shoulders roughly rigid.
        links.Add((2, 3, (s.Shoulder - s.Hip).Length));
        links.Add((0, 2, (s.Head - s.Shoulder).Length));
        _links = links.ToArray();
    }

    /// <param name="floorAt">Screen y of the floor under (x, y).</param>
    public void Step(float dt, Func<float, float, float> floorAt, float width)
    {
        Age += dt;
        for (int i = 0; i < Skeleton.Count; i++)
        {
            var p = _pos[i];
            var v = (p - _prev[i]) * 0.995f;
            _prev[i] = p;
            _pos[i] = p + v + new Vec2(0, Fighter.Gravity * dt * dt);
        }
        for (int iter = 0; iter < 5; iter++)
        {
            foreach (var (a, b, len) in _links)
            {
                var d = _pos[b] - _pos[a];
                float l = Math.Max(0.01f, d.Length);
                var corr = d * ((l - len) / l * 0.5f);
                _pos[a] += corr;
                _pos[b] -= corr;
            }
            for (int i = 0; i < Skeleton.Count; i++)
            {
                float r = i == 0 ? 7 : 1.5f;
                float floor = floorAt(_pos[i].X, _pos[i].Y) - r;
                if (_pos[i].Y > floor)
                {
                    float vy = _pos[i].Y - _prev[i].Y;
                    float vx = _pos[i].X - _prev[i].X;
                    _pos[i] = new Vec2(_pos[i].X, floor);
                    // small bounce and ground friction
                    _prev[i] = new Vec2(_pos[i].X - vx * 0.7f, floor + Math.Max(0, vy) * 0.2f);
                }
                if (_pos[i].X < 2) _pos[i] = new Vec2(2, _pos[i].Y);
                if (_pos[i].X > width - 2) _pos[i] = new Vec2(width - 2, _pos[i].Y);
            }
        }
    }

    public Skeleton Pose()
    {
        var s = new Skeleton();
        for (int i = 0; i < Skeleton.Count; i++) s[i] = _pos[i];
        s.WeaponDir = (_pos[9] - _pos[8]).Normalized;
        return s;
    }

    public Vec2 Center => _pos[3];
}
