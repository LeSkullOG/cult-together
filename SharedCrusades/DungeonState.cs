using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using HarmonyLib;
using Map;
using MMBiomeGeneration;
using MMRoomGeneration;
using UnityEngine;

namespace Flock.SharedCrusades;

// Data needed when MapManager.EnterNode regenerates the existing scene instead of loading one.
internal sealed class DungeonState
{
    private bool present, overrideWalk, arrival, spawnedLore;
    private readonly List<BiomeGenerator.OverrideRoom> rooms = new List<BiomeGenerator.OverrideRoom>();
    private string mapName;
    private readonly List<NodeState> nodes = new List<NodeState>();
    private readonly List<Point> path = new List<Point>();

    internal static DungeonState Capture(bool regenerate)
    {
        var state = new DungeonState();
        var generator = BiomeGenerator.Instance;
        if (!regenerate || !generator) return state;
        state.present = true;
        state.overrideWalk = generator.OverrideRandomWalk;
        state.arrival = generator.DoFirstArrivalRoutine;
        state.spawnedLore = generator.SpawnedLoreTotemsThisDungeon;
        if (generator.OverrideRooms != null) state.rooms.AddRange(generator.OverrideRooms);
        var map = MapManager.Instance ? MapManager.Instance.CurrentMap : null;
        if (map == null) return state;
        state.mapName = map.configName ?? "";
        foreach (var node in map.nodes)
            state.nodes.Add(new NodeState
            {
                Type = (int)node.nodeType, Blueprint = node.blueprint ? node.blueprint.name : "", X = node.point.x, Y = node.point.y,
                Position = node.position, Hidden = node.Hidden, CanHide = node.CanBeHidden, Location = (int)node.DungeonLocation,
                Modifier = node.Modifier ? node.Modifier.name : "", Incoming = node.incoming.ToArray(), Outgoing = node.outgoing.ToArray()
            });
        state.path.AddRange(map.path);
        return state;
    }

    internal void Apply()
    {
        if (!present) return;
        var generator = BiomeGenerator.Instance;
        if (!generator) throw new InvalidOperationException("Missing dungeon generator.");
        generator.OverrideRandomWalk = overrideWalk;
        generator.DoFirstArrivalRoutine = arrival;
        generator.SpawnedLoreTotemsThisDungeon = spawnedLore;
        generator.OverrideRooms = new List<BiomeGenerator.OverrideRoom>(rooms);
        if (mapName == null) return;
        var manager = MapManager.Instance;
        if (!manager) throw new InvalidOperationException("Missing crusade map manager.");
        var blueprints = Resources.FindObjectsOfTypeAll<NodeBlueprint>().GroupBy(value => value.name).ToDictionary(group => group.Key, group => group.First());
        var modifiers = Resources.FindObjectsOfTypeAll<DungeonModifier>().GroupBy(value => value.name).ToDictionary(group => group.Key, group => group.First());
        var rebuilt = new List<Node>();
        foreach (var state in nodes)
        {
            if (!blueprints.TryGetValue(state.Blueprint, out var blueprint)) throw new InvalidOperationException("Missing map blueprint: " + state.Blueprint);
            DungeonModifier modifier = null;
            if (state.Modifier.Length != 0 && !modifiers.TryGetValue(state.Modifier, out modifier)) throw new InvalidOperationException("Missing dungeon modifier: " + state.Modifier);
            // Avoid Node's random constructor decisions: all decisions came from the host.
            var node = (Node)FormatterServices.GetUninitializedObject(typeof(Node));
            node.point = new Point(state.X, state.Y); node.nodeType = (NodeType)state.Type;
            node.blueprint = blueprint; node.position = state.Position; node.Modifier = modifier;
            node.Hidden = state.Hidden; node.CanBeHidden = state.CanHide; node.DungeonLocation = (FollowerLocation)state.Location;
            node.incoming = new List<Point>(state.Incoming); node.outgoing = new List<Point>(state.Outgoing);
            rebuilt.Add(node);
        }
        var map = new Map.Map(mapName, rebuilt, new List<Point>(path));
        AccessTools.PropertySetter(typeof(MapManager), nameof(MapManager.CurrentMap)).Invoke(manager, new object[] { map });
        manager.MapGenerated = true;
        MapGenerator.config = manager.DungeonConfig;
        MapGenerator.Nodes.Clear();
        foreach (var group in rebuilt.GroupBy(node => node.point.y).OrderBy(group => group.Key)) MapGenerator.Nodes.Add(group.ToList());
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(present);
        if (!present) return;
        writer.Write(overrideWalk); writer.Write(arrival); writer.Write(spawnedLore);
        writer.Write(rooms.Count);
        foreach (var room in rooms)
        {
            writer.Write(room.x); writer.Write(room.y); writer.Write((int)room.North); writer.Write((int)room.East);
            writer.Write((int)room.South); writer.Write((int)room.West); writer.Write((int)room.Generated);
            writer.Write(room.PrefabPath ?? ""); writer.Write(room.RoomActive);
        }
        writer.Write(mapName != null);
        if (mapName == null) return;
        writer.Write(mapName); writer.Write(nodes.Count);
        foreach (var node in nodes) node.Write(writer);
        Points(writer, path);
    }

    internal static DungeonState Read(BinaryReader reader)
    {
        var state = new DungeonState { present = reader.ReadBoolean() };
        if (!state.present) return state;
        state.overrideWalk = reader.ReadBoolean(); state.arrival = reader.ReadBoolean(); state.spawnedLore = reader.ReadBoolean();
        int count = Count(reader);
        for (int index = 0; index < count; ++index)
        {
            var room = new BiomeGenerator.OverrideRoom
            {
                x = reader.ReadInt32(), y = reader.ReadInt32(), North = (GenerateRoom.ConnectionTypes)reader.ReadInt32(), East = (GenerateRoom.ConnectionTypes)reader.ReadInt32(),
                South = (GenerateRoom.ConnectionTypes)reader.ReadInt32(), West = (GenerateRoom.ConnectionTypes)reader.ReadInt32(), Generated = (BiomeGenerator.FixedRoom.Generate)reader.ReadInt32(),
                PrefabPath = Wire.Text(reader, 1024), RoomActive = reader.ReadBoolean()
            };
            if (!Enum.IsDefined(typeof(GenerateRoom.ConnectionTypes), room.North) || !Enum.IsDefined(typeof(GenerateRoom.ConnectionTypes), room.East) ||
                !Enum.IsDefined(typeof(GenerateRoom.ConnectionTypes), room.South) || !Enum.IsDefined(typeof(GenerateRoom.ConnectionTypes), room.West) ||
                !Enum.IsDefined(typeof(BiomeGenerator.FixedRoom.Generate), room.Generated)) throw new InvalidDataException("Invalid room connection.");
            state.rooms.Add(room);
        }
        if (!reader.ReadBoolean()) return state;
        state.mapName = Wire.Text(reader, 256);
        count = Count(reader);
        var points = new HashSet<string>();
        for (int index = 0; index < count; ++index)
        {
            var node = NodeState.Read(reader);
            if (!points.Add(node.X + "/" + node.Y)) throw new InvalidDataException("Duplicate map node.");
            state.nodes.Add(node);
        }
        state.path.AddRange(Points(reader));
        if (state.path.Any(point => !points.Contains(point.x + "/" + point.y))) throw new InvalidDataException("Invalid map path.");
        return state;
    }

    private static int Count(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        if (count < 0 || count > 512) throw new InvalidDataException("Invalid dungeon record count.");
        return count;
    }
    private static void Points(BinaryWriter writer, ICollection<Point> points)
    {
        writer.Write(points.Count);
        foreach (var point in points) { writer.Write(point.x); writer.Write(point.y); }
    }
    private static Point[] Points(BinaryReader reader)
    {
        int count = Count(reader);
        var points = new Point[count];
        for (int index = 0; index < count; ++index) points[index] = new Point(reader.ReadInt32(), reader.ReadInt32());
        return points;
    }

    private sealed class NodeState
    {
        internal int Type, X, Y, Location;
        internal Vector2 Position;
        internal bool Hidden, CanHide;
        internal string Blueprint, Modifier;
        internal Point[] Incoming, Outgoing;
        internal void Write(BinaryWriter writer)
        {
            writer.Write(Type); writer.Write(X); writer.Write(Y); writer.Write(Location); writer.Write(Position.x); writer.Write(Position.y);
            writer.Write(Hidden); writer.Write(CanHide); writer.Write(Blueprint); writer.Write(Modifier); Points(writer, Incoming); Points(writer, Outgoing);
        }
        internal static NodeState Read(BinaryReader reader)
        {
            var node = new NodeState { Type = reader.ReadInt32(), X = reader.ReadInt32(), Y = reader.ReadInt32(), Location = reader.ReadInt32(), Position = new Vector2(Wire.Number(reader), Wire.Number(reader)), Hidden = reader.ReadBoolean(), CanHide = reader.ReadBoolean(), Blueprint = Wire.Text(reader, 512), Modifier = Wire.Text(reader, 512), Incoming = Points(reader), Outgoing = Points(reader) };
            if (!Enum.IsDefined(typeof(NodeType), node.Type) || !Enum.IsDefined(typeof(FollowerLocation), node.Location)) throw new InvalidDataException("Invalid map node.");
            return node;
        }
    }
}
