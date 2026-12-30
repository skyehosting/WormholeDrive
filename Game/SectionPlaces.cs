using System.Reflection;
using Keen.VRage.Core;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using SE2Core;

namespace WormholeDrive.Game;

/// <summary>
/// A big ship is solid in parts: one body for every 16 m cube of it, all moving as one. The game makes such a part anew when the first
/// block of its cube is built, and when the only block in it breaks, is mended, or is a door that opens. It puts it where the ship is to be
/// next, while the ship's own body, as a player's game has it, is still where it was a step ago. The difference stays for good: 1.7 m at
/// 100 m/s. What is drawn is right, but a look meets the part and not the picture: from 2 cm on, a container's port in it can't be used.
/// So each part is put to its place in the ship right after the game has made it, by the game's own way to move one.
/// </summary>
internal static class SectionPlaces
{
    /// <summary>
    /// Metres. Less than this is rounding (up to 4 mm, 9 km from the middle of the physics) and left alone. At rest it always is less, and on a server too, but for a
    /// ship of some 400 m that is built on as it turns: that was up to 1.8 cm off there.
    /// </summary>
    private const float Rounding = 0.01f;
    /// <summary>Metres, from one corner of a part to the other: so far off is its far end for each radian it is turned.</summary>
    private const float Across = 28;
    /// <summary>A part made in the very step of a jump is off by the whole jump. Brought back over 5,000 km it lands a quarter of a metre off, and right the second time.</summary>
    private const int Goes = 3;
    /// <summary>So often it is written down.</summary>
    private const int Told = 20;

    private delegate RelativeTransform GetLocal<TBody>(ref TBody body);
    private delegate void Pack<TPose>(ref TPose pose, RelativeTransform local);
    private delegate void Collect<TOwner, TId>(TOwner owner, BufferReference<(RelativeTransform, TId)> parts);
    private delegate bool Check<TWorld, TId>(ref TWorld world, TId id);
    private unsafe delegate TWorld* GetWorld<TOwner, TWorld>(TOwner owner) where TWorld : unmanaged;
    private unsafe delegate TBody* GetBody<TWorld, TId, TBody>(ref TWorld world, TId id) where TBody : unmanaged;
    private unsafe delegate TMotion GetMotion<TWorld, TId, TMotion>(TWorld* world, TId id) where TWorld : unmanaged;
    private unsafe delegate void SetLocal<TWorld, TId, TPose, TMode>(TWorld* world, TId body, TPose* local, TMode activation) where TWorld : unmanaged where TPose : unmanaged;

    private static readonly Lazy<Func<object, float>> Put = new(Bind);
    private static int _told;

    /// <summary>
    /// What the game keeps of the parts of one ship. It makes and removes them in one go, once a step, and only where something has changed.
    /// (What a sensor on a ship feels things with is made by the same code. It is left alone: only a server has it, and there it is right.)
    /// </summary>
    public const string Owner = "Keen.VRage.Physics.Havok.MotionSharing.LargeColliderBodyPartProvider", Makes = "DispatchPartUpdatesInternal";

    /// <summary>Whether this build of the game has all that is needed. Says what is missing by its error.</summary>
    public static bool Possible => Put.Value != null;

    /// <summary>Right after the game has made or removed parts of a ship.</summary>
    public static void Made(object owner)
    {
        float far = Put.Value(owner);
        if (far > 0.02f && Interlocked.Increment(ref _told) <= Told)
            Log.Write($"A part of a moving ship became solid {far * 100:0} cm beside its place, and was put back.");
    }

    private static Func<object, float> Bind()
    {
        static Type Havok(string name) => typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok." + name, true)!;
        return (Func<object, float>)typeof(SectionPlaces).GetMethod(nameof(Create), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(typeof(IPhysics).Assembly.GetType(Owner, true)!, Havok("Core.HknpWorld"), Havok("Core.HknpBodyId"), Havok("Core.HknpMotionId"), Havok("Core.HknpBody"), Havok("Core.HkQTransform"), Havok("Core.HknpWorldWriter+ActivationMode"))
            .Invoke(null, [Havok("HkWorld")])!;
    }

    private static unsafe Func<object, float> Create<TOwner, TWorld, TId, TMotion, TBody, TPose, TMode>(Type hkWorld)
        where TOwner : class where TWorld : unmanaged where TId : unmanaged where TMotion : unmanaged where TBody : unmanaged where TPose : unmanaged where TMode : unmanaged, Enum
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Type world = typeof(TWorld).MakePointerType();
        var worldOf = Getter<GetWorld<TOwner, TWorld>>("World");
        var entityOf = Getter<Func<TOwner, DEntityContext>>("MainEntity");
        var collect = Its(typeof(TOwner), "CollectBodiesForStaticMove", typeof(BufferReference<(RelativeTransform, TId)>)).CreateDelegate<Collect<TOwner, TId>>();
        var idOf = Its(typeof(TId), "op_Implicit", typeof(DEntity)).CreateDelegate<Func<DEntity, TId>>();
        var valid = Its(typeof(TWorld), "isBodyValid", typeof(TId)).CreateDelegate<Check<TWorld, TId>>();
        var added = Its(typeof(TWorld), "isBodyAdded", typeof(TId)).CreateDelegate<Check<TWorld, TId>>();
        var bodyOf = Its(typeof(TWorld), "getBody", typeof(TId)).CreateDelegate<GetBody<TWorld, TId, TBody>>();
        var localOf = Its(typeof(TBody), "GetMotionToWorldTransform").CreateDelegate<GetLocal<TBody>>();
        var pack = Its(typeof(TPose), "Set", typeof(RelativeTransform)).CreateDelegate<Pack<TPose>>();
        var setLocal = Its(hkWorld, "SetBodyToMotionTransform", world, typeof(TId), typeof(TPose).MakePointerType(), typeof(TMode)).CreateDelegate<SetLocal<TWorld, TId, TPose, TMode>>();
        var motionOf = Its(hkWorld, "GetBodyMotionId", world, typeof(TId)).CreateDelegate<GetMotion<TWorld, TId, TMotion>>();
        var none = (TMotion)(typeof(TMotion).GetField("Invalid") ?? throw new MissingFieldException(typeof(TMotion).Name, "Invalid")).GetValue(null)!;
        TMode activate = Enum.Parse<TMode>("ACTIVATE");
        return them =>
        {
            var owner = (TOwner)them;
            using Buffer<(RelativeTransform, TId)> parts = default;
            collect(owner, parts);
            TWorld* its = worldOf(owner);
            if (parts.Count == 0 || its == null)
                return 0;
            TId main = idOf(entityOf(owner).Entity);
            if (!valid(ref *its, main) || !added(ref *its, main))
                return 0;
            TMotion motion = motionOf(its, main);
            if (motion.Equals(default(TMotion)) || motion.Equals(none)) // (a station: it has no motion, and its parts are right)
                return 0;
            RelativeTransform root = localOf(ref *bodyOf(ref *its, main));
            byte* room = stackalloc byte[sizeof(TPose) + 15];
            var pose = (TPose*)(((nuint)room + 15) & ~(nuint)15);
            float most = 0;
            foreach ((RelativeTransform inShip, TId id) in parts.Data)
            {
                if (!valid(ref *its, id)) // (the game lists none like that; what isn't there must never be read)
                    continue;
                RelativeTransform place = root * inShip; // (the parent comes first here, unlike with a place in the world)
                float far = Apart(localOf(ref *bodyOf(ref *its, id)), place);
                most = Math.Max(most, far);
                for (int go = 0; far > Rounding && go < Goes; go++)
                {
                    *pose = default;
                    pack(ref *pose, place);
                    setLocal(its, id, pose, activate);
                    far = Apart(localOf(ref *bodyOf(ref *its, id)), place);
                }
            }
            return most;
        };

        static TGet Getter<TGet>(string name) where TGet : Delegate =>
            (typeof(TOwner).GetProperty(name, All)?.GetMethod ?? throw new MissingMemberException(typeof(TOwner).Name, name)).CreateDelegate<TGet>();
    }

    private static MethodInfo Its(Type type, string name, params Type[] takes) => type.GetMethod(name, takes) ?? throw new MissingMethodException(type.Name, name);

    /// <summary>Metres the far end of a part is off at most. (A part at the ship's own origin that is made while the ship turns lies in its place, but askew.)</summary>
    private static float Apart(RelativeTransform its, RelativeTransform place)
    {
        Quaternion turned = Quaternion.Conjugate(place.Orientation) * its.Orientation;
        float angle = 2 * MathF.Asin(MathF.Min(1, new Vector3(turned.X, turned.Y, turned.Z).Length()));
        return (its.Position - place.Position).Length() + Across * angle;
    }
}
