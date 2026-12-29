using System;
using System.IO;
using System.Text;
using Keen.Game2.Game.SessionComponents;                   // WorldSessionComponent
using Keen.Game2.Simulation.RuntimeSystems.Saves;          // IWorldSessionSaveGameListener
using Keen.Game2.Simulation.RuntimeSystems.Serialization;  // EntityContainerSerializer/Deserializer, FileContainerAdapter
using Keen.VRage.Core.Game.Systems;                        // Session
using Keen.VRage.Core.Worlds;                               // WorldSessionSaveGameMetaData
using Keen.VRage.DCS.Builders;                              // EntityBuilder
using Keen.VRage.DCS.Components;                            // Component
using Keen.VRage.Library.Filesystem;                        // FileHandleWritable
using Keen.VRage.Library.Filesystem.StorageManagers;        // Container<T>
using SE2Core;
using VTask = Keen.VRage.Library.Threading.Task;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Keeps the trip journal inside the world save, so restoring a world to an earlier save brings the matching journal back with
/// it and a ship caught mid-trip stays in sync with the world it belongs to. A component on the world entity does the saving and
/// loading; the live <see cref="WormholeDrive.Rules.TripJournal"/> registers how to read its state and learns what a load found.
/// Server worlds only. If this feature can't attach (a game build without the save interface), the journal falls back to its own
/// side file.
/// </summary>
internal static class TripSave
{
    private static readonly SavedText Trips = new("wormholedrive-trips.json", "The trips under way", keeps: false);
    /// <summary>Everybody's places: a file of its own, so that a version without them still reads the trips.</summary>
    public static readonly SavedText Places = new("wormholedrive-places.json", "The lists of places", keeps: true);

    /// <summary>The live journal registers how to dump its state (so a save can hold it) and learns what a load found.</summary>
    public static (bool Loaded, string? Json) Register(Session session, Func<string> dump) => Trips.Register(session, dump);

    /// <summary>Harmony postfix on GameWorldBuilder.CreateBaseGame: puts the save listener on a server world as it is built.</summary>
    public static void AfterBaseGame(ref EntityBuilder builder, bool isServer)
    {
        if (isServer)
            builder.WithComponent<Listener>();
    }

    public sealed class Listener : Component, IWorldSessionSaveGameListener
    {
        public async VTask OnGameSaving(EntityContainerSerializer<WorldSessionSaveGameMetaData> serializer)
        {
            Session? session = Entity.Get<WorldSessionComponent>()?.OwnedSession;
            // Dump to bytes BEFORE the first await: the game has just captured the world, so all of it describes the same moment.
            byte[] trips = Trips.Now(session), places = Places.Now(session);
            Container<WorldSessionSaveGameMetaData> container = ((FileContainerAdapter<WorldSessionSaveGameMetaData>)serializer.Container).Container;
            await Write(container, Trips.File, trips);
            try
            {
                await Write(container, Places.File, places);
            }
            catch (Exception ex)
            {
                Log.Write($"The lists of places couldn't be written into this save; the world and the trips are saved: {ex.Message}");
            }
        }

        private static async VTask Write(Container<WorldSessionSaveGameMetaData> container, string name, byte[] data)
        {
            FileHandleWritable file = await container.GetWritableFileHandleAsync(name);
            file.CreateDirectories();
            using Stream stream = file.Open(FileMode.Create, FileAccess.Write, FileShare.None);
            stream.Write(data);   // written on every save, even with nothing in it, so a stale one can't outlive a save that has none
        }

        public async VTask OnGameLoading(EntityContainerDeserializer<WorldSessionSaveGameMetaData> deserializer)
        {
            Session? session = Entity.Get<WorldSessionComponent>()?.OwnedSession;
            Trips.Found(session, await Read(deserializer, Trips.File));
            string? places = null;
            try
            {
                places = await Read(deserializer, Places.File);
            }
            catch (Exception ex)
            {
                Log.Write($"The lists of places in this save couldn't be opened, so they begin empty: {ex.Message}");
            }
            Places.Found(session, places);
        }

        private static async Keen.VRage.Library.Threading.Task<string?> Read(EntityContainerDeserializer<WorldSessionSaveGameMetaData> deserializer, string name)
        {
            using Stream? stream = await deserializer.Container.TryOpenReadStream(name);
            if (stream == null)
                return null;
            using var mem = new MemoryStream();
            stream.CopyTo(mem);
            return Encoding.UTF8.GetString(mem.ToArray());
        }
    }
}
