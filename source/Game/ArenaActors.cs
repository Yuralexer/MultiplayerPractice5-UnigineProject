using System;
using System.Collections.Generic;
using Mp.Core.Movement;

namespace MultiplayerPractice.Game;

public sealed class ArenaActorDescriptor
{
    public ushort Id;
    public Vec3 Spawn;
    public Vec3 Center;
    public bool Static;
    public double Radius;
    public double AngularSpeed;
    public double Phase;
    public float Size;
}

/// <summary>
/// Deterministic arena props for the replication demo. The server owns their
/// state; every client knows the same spawn layout and renders the props.
/// </summary>
public static class ArenaActors
{
    public const int StaticCount = 48;
    public const int DynamicCount = 12;
    public const int TotalCount = StaticCount + DynamicCount;

    public static List<ArenaActorDescriptor> CreateDescriptors()
    {
        var actors = new List<ArenaActorDescriptor>(TotalCount);
        ushort id = 1;

        // 24 crates along the north and south edges.
        for (int i = 0; i < 12; i++)
        {
            float x = -16.5f + i * 3.0f;
            actors.Add(CreateStatic(id++, new Vec3(x, -18.4, 0.6), 1.1f));
            actors.Add(CreateStatic(id++, new Vec3(x, 18.4, 0.6), 1.1f));
        }

        // 16 crates along the west and east edges.
        for (int i = 0; i < 8; i++)
        {
            float y = -14.0f + i * 4.0f;
            actors.Add(CreateStatic(id++, new Vec3(-18.4, y, 0.6), 1.1f));
            actors.Add(CreateStatic(id++, new Vec3(18.4, y, 0.6), 1.1f));
        }

        // 8 stationary columns inside the arena.
        Vec3[] pillars = new[]
        {
            new Vec3(-12, -12, 0), new Vec3(12, -12, 0),
            new Vec3(-12, 12, 0), new Vec3(12, 12, 0),
            new Vec3(-8, 4, 0), new Vec3(8, -4, 0),
            new Vec3(-4, 10, 0), new Vec3(4, -10, 0),
        };
        foreach (Vec3 p in pillars)
            actors.Add(CreateStatic(id++, new Vec3(p.X, p.Y, 0.8), 0.9f));

        // 12 dynamic containers that the server animates.
        Vec3[] centers = new[]
        {
            new Vec3(0, -7, 0), new Vec3(0, 7, 0),
            new Vec3(-7, 0, 0), new Vec3(7, 0, 0),
            new Vec3(-10, -7, 0), new Vec3(10, -7, 0),
            new Vec3(-10, 7, 0), new Vec3(10, 7, 0),
            new Vec3(-4, -13, 0), new Vec3(4, 13, 0),
            new Vec3(14, 4, 0), new Vec3(-14, -4, 0),
        };
        for (int i = 0; i < centers.Length; i++)
        {
            Vec3 center = centers[i];
            actors.Add(new ArenaActorDescriptor
            {
                Id = id++,
                Spawn = center,
                Center = center,
                Static = false,
                Radius = 2.2 + (i % 3) * 0.8,
                AngularSpeed = 0.35 + (i % 4) * 0.08,
                Phase = i * Math.PI / 6.0,
                Size = 0.8f,
            });
        }

        return actors;
    }

    private static ArenaActorDescriptor CreateStatic(ushort id, Vec3 position, float size) => new ArenaActorDescriptor
    {
        Id = id,
        Spawn = position,
        Center = position,
        Static = true,
        Radius = 0,
        AngularSpeed = 0,
        Phase = 0,
        Size = size,
    };
}
