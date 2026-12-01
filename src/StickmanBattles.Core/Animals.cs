namespace StickmanBattles.Core;

public enum AnimalKind { Dog, Bird, Rabbit }
public enum AnimalState { Idle, Run, Bite, Hurt, Flee, Fly }

/// <summary>
/// A war dog that fights beside its owner, or a harmless critter (bird, rabbit) that wanders through.
/// Y is the height above the arena floor, like a fighter's.
/// </summary>
public sealed class Animal
{
    public AnimalKind Kind;
    public float X, Y, FloorY, VX, VY, JumpVX;
    public bool Airborne;
    public int Facing = 1;
    public float Hp = 30;
    public Fighter? Owner;
    public AnimalState State;
    public float StateTime, StateDur;
    public float Cooldown;
    public float Phase;          // run/peck animation
    public float Life = 45;      // critters wander off after a while
    public float TargetX;
    public float TargetY;
    public Rgba Color;
    public bool BitThisLunge;
    public bool Gone;

    public void Set(AnimalState s, float dur = 0) { State = s; StateTime = 0; StateDur = dur; }
}
