using Keen.Game2.Simulation.WorldObjects.Shared.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>Where a ship flies, or somebody with a jetpack: its middle, how fast, how far it reaches ahead of that, and how hard it can brake.</summary>
internal readonly record struct ShipWay(Vector3D Middle, Vector3D Velocity, double Reach, double Braking)
{
    /// <summary>Null: it has no body of its own to fly with.</summary>
    public static ShipWay? Of(Entity ship)
    {
        if (!ship.Data.TryGet<RigidBodyData>(out RigidBodyData body) || !ship.Data.TryGet<WorldTransform>(out WorldTransform at))
            return null;
        Quaternion back = Quaternion.Inverse(at.Orientation);
        Vector3D velocity = body.LinearVelocity, own = Vector3D.Transform(velocity, back);
        BoundingBox box = ship.Data.TryGet<BoundingBoxData>(out BoundingBoxData data) && data.BoundingBox.IsValid ? data.BoundingBox : BoundingBox.CreateFromHalfExtent(Vector3.Zero, 1f);
        Vector3D half = ((Vector3D)box.Max - (Vector3D)box.Min) / 2, middle = ((Vector3D)box.Max + (Vector3D)box.Min) / 2;
        double speed = velocity.Length(), reach = speed > 0 ? (Math.Abs(own.X) * half.X + Math.Abs(own.Y) * half.Y + Math.Abs(own.Z) * half.Z) / speed : 0;
        double braking = ship.Data.TryGet<MaxThrustData>(out MaxThrustData thrust) && ship.Data.TryGet<RigidBodyMassProperties>(out RigidBodyMassProperties weight)
            ? Rules.Braking.Of(thrust.Braking.Positive, thrust.Braking.Negative, weight.Mass, own)
            : Rules.Braking.Unknown;
        return new ShipWay(at.Position + Vector3D.Transform(middle, at.Orientation), velocity, reach, braking);
    }
}
