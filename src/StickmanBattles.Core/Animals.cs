namespace StickmanBattles.Core;

public enum AnimalKind { Dog, Bird, Rabbit, Cat, Skeleton, Drone, Horse, Jeep, MechSuit }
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
    public Fighter? Prey;        // who a dog is going after
    public AnimalState State;
    public float StateTime, StateDur;
    public float Cooldown;
    public float Phase;          // run/peck animation
    public float Life = 45;      // critters wander off after a while
    public float TargetX;
    public float TargetY;
    public Rgba Color;
    public bool BitThisLunge;
    public int Scares;           // critters move somewhere quieter a few times, then give up and leave
    public float Panic;          // running or flying fast after a scare
    public bool Gone;

    /// <summary>Dogs and raised skeletons fight for their owner; the rest are harmless critters.</summary>
    public bool Fights => Kind is AnimalKind.Dog or AnimalKind.Skeleton;

    public void Set(AnimalState s, float dur = 0) { State = s; StateTime = 0; StateDur = dur; }
}
