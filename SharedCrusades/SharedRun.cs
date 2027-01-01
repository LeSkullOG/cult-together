using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Flock.Game;
using Flock.Net;
using Flock.UI;
using HarmonyLib;
using MMBiomeGeneration;
using MMTools;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Flock.SharedCrusades;

internal static class SharedRun
{
    internal const int Channel = 42;
    private const string Capability = "flock_shared_crusades";
    private static readonly string Identity = "1/" + typeof(Plugin).Module.ModuleVersionId + "/" + typeof(GameManager).Module.ModuleVersionId + "/" + typeof(Session).Module.ModuleVersionId;
    private static readonly byte[] Scratch = new byte[1048576];
    private static readonly MethodInfo ApplyWorld = AccessTools.Method(typeof(Session), "ApplyWorld");
    private static readonly MethodInfo ResetWorld = AccessTools.Method(typeof(Session), "ResetWorldManagers");
    private static readonly FieldInfo ApplyFailed = AccessTools.Field(typeof(Session), "_applyFailed");
    private static bool shared, compatible, ending, failing, wasActive, acknowledged;
    private static uint epoch, room, tick;
    private static int seed;
    private static float announceAt, frameAt, deadline;
    private static string scene, roomKey;
    private static SceneMessage pendingScene;
    private static RoomMessage pendingRoom;
    private static Snapshot pendingFrame;
    private static ulong lobby;
    internal static bool Replaying;
    internal static bool Ready { get; private set; }
    internal static bool Active => shared && Session.Phase == SessionPhase.InWorld;
    internal static bool Host => Active && Session.IsHost;
    internal static bool Guest => Active && !Session.IsHost;
    internal static bool Compatible => compatible && Session.Phase == SessionPhase.InWorld;
    internal static bool Waiting => Active && !ending && !Ready;
    internal static int Seed => seed;

    internal static void Tick()
    {
        if (!Flock.FlockRuntime.SteamIsUp()) return;
        ulong currentLobby = SteamLobby.LobbyId.m_SteamID;
        if (currentLobby != lobby)
        {
            Reset();
            lobby = currentLobby;
            announceAt = 0;
        }
        if (Session.Active != wasActive)
        {
            if (!Session.Active) Reset();
            wasActive = Session.Active;
        }
        if (Time.unscaledTime >= announceAt)
        {
            announceAt = Time.unscaledTime + 1;
            compatible = false;
            if (SteamLobby.InLobby)
            {
                SteamMatchmaking.SetLobbyMemberData(SteamLobby.LobbyId, Capability, Identity);
                compatible = SteamLobby.Members.Count == 2 && SteamLobby.Members.All(member =>
                    member.IsLocal || SteamMatchmaking.GetLobbyMemberData(SteamLobby.LobbyId, member.SteamId, Capability) == Identity);
            }
        }
        Pump();
        if (!Active) return;
        if (!compatible)
        {
            Fail("Shared Crusades lost a compatible partner.");
            return;
        }
        if (pendingScene != null && !MMTransition.IsPlaying) EnterPendingScene();
        if (pendingScene != null && Time.unscaledTime > deadline) { Fail("Timed out waiting to follow the host."); return; }
        if (ending)
        {
            if (!MMTransition.IsPlaying && SceneManager.GetActiveScene().name == scene) Reset();
            return;
        }
        if (Waiting && Time.unscaledTime > deadline) { Fail("Shared room loading timed out."); return; }
        if (MMTransition.IsPlaying || SceneManager.GetActiveScene().name != scene) return;
        var generator = BiomeGenerator.Instance;
        if (!generator || generator.CurrentRoom == null || generator.CurrentRoom.generateRoom == null || !generator.CurrentRoom.generateRoom.GeneratedDecorations) return;
        string key = seed + "/" + generator.CurrentX + "/" + generator.CurrentY;
        if (Host && roomKey != key)
        {
            roomKey = key;
            Ready = false;
            acknowledged = false;
            deadline = Time.unscaledTime + 45;
            ++room;
            tick = 0;
            Replicas.Reset();
            var message = new RoomMessage { Number = room, X = generator.CurrentX, Y = generator.CurrentY, Layout = Layout() };
            Broadcast(Kind.Room, writer => message.Write(writer));
            Plugin.Log.LogInfo("Shared room " + room + " announced at " + key);
        }
        if (Host && acknowledged && !Ready && PeerPlayers.All.Any(peer => peer.Body && !peer.Away && !peer.Transit && peer.Zone.Matches(PeerPlayers.CurrentZone())))
        {
            Ready = true;
            Plugin.Log.LogInfo("Both players are present; shared combat released.");
        }
        if (Guest && pendingRoom != null)
        {
            if (pendingRoom.Layout != Layout()) { Fail("Dungeon layouts differ; shared combat was stopped."); return; }
            if (generator.CurrentX != pendingRoom.X || generator.CurrentY != pendingRoom.Y)
            {
                int x = pendingRoom.X, y = pendingRoom.Y;
                if (BiomeRoom.GetRoom(x, y) == null) { Fail("The host selected a room missing on the guest."); return; }
                MMTransition.Play(MMTransition.TransitionType.ChangeRoom, MMTransition.Effect.BlackFade, MMTransition.NO_SCENE, 0.5f, "", () =>
                {
                    Replaying = true;
                    try { BiomeGenerator.ChangeRoom(x, y); }
                    finally { Replaying = false; }
                });
                return;
            }
            room = pendingRoom.Number;
            roomKey = key;
            pendingRoom = null;
            Replicas.Reset();
            Ready = true;
            Send(SteamLobby.Host, Kind.Ready, writer => writer.Write(room));
            Plugin.Log.LogInfo("Shared room " + room + " ready; layout verified.");
        }
        if (Guest && pendingFrame != null && Ready)
        {
            Replicas.Accept(pendingFrame);
            pendingFrame = null;
        }
        if (!Ready || Time.unscaledTime < frameAt) return;
        frameAt = Time.unscaledTime + 0.1f;
        if (Host)
        {
            var snapshot = Replicas.Capture(room, ++tick);
            Broadcast(Kind.Frame, snapshot.Write);
        }
        else SendControl();
    }

    // Called before the host enters any real scene while in a shared run.
    internal static bool BeforeTransition(MMTransition.TransitionType type, MMTransition.Effect effect, string target, float duration, ref Action callback)
    {
        if (Replaying || target == MMTransition.NO_SCENE || string.IsNullOrEmpty(target) || !Compatible) return true;
        bool dungeon = WorldSync.IsDungeonScene(target);
        if (!dungeon && !shared) return true;
        if (!Session.IsHost)
        {
            NoteLine.Show("The host chooses the shared crusade route.");
            return false;
        }
        if (MMTransition.IsPlaying) return true;
        if (target == "Dungeon Sandbox")
        {
            NoteLine.Show("Shared Crusades does not support Purgatory yet.");
            return false;
        }
        StartStage(target, dungeon);
        Action original = callback;
        uint stage = epoch;
        // Game callbacks can change run data during the fade. Capture after those changes.
        callback = () =>
        {
            try
            {
                original?.Invoke();
                if (epoch == stage) SendScene(type, effect, duration, false);
            }
            catch (Exception exception) { Fail("Could not transfer the host's new dungeon stage.", exception); }
        };
        return true;
    }

    private static void StartStage(string target, bool dungeon)
    {
        shared = true;
        ending = !dungeon;
        Ready = false;
        ++epoch;
        room = 0;
        tick = 0;
        seed = UnityEngine.Random.Range(1, int.MaxValue);
        scene = target;
        roomKey = null;
        deadline = Time.unscaledTime + 90;
        Replicas.Reset();
    }

    private static void SendScene(MMTransition.TransitionType type, MMTransition.Effect effect, float duration, bool regenerate)
    {
        byte[] blob = WorldCodec.Encode(DataManager.Instance);
        if (blob.Length > Wire.MaxBlob) throw new InvalidDataException("The host world exceeds the shared-crusade transfer limit.");
        var message = new SceneMessage
        {
            Target = scene, Type = (int)type, Effect = (int)effect, Duration = duration, Regenerate = regenerate,
            Seed = seed, Dungeon = !ending, Blob = blob, Run = RunState.Capture(), Generator = DungeonState.Capture(regenerate)
        };
        Broadcast(Kind.Scene, message.Write);
        Plugin.Log.LogInfo("Shared stage " + epoch + ": " + scene + ", seed=" + seed + ", regenerate=" + regenerate);
    }

    internal static bool BeforeRegenerate()
    {
        if (Replaying || !Compatible) return true;
        if (!Session.IsHost) { NoteLine.Show("The host chooses the next crusade node."); return false; }
        StartStage(SceneManager.GetActiveScene().name, true);
        SendScene(MMTransition.TransitionType.ChangeRoomWaitToResume, MMTransition.Effect.BlackFade, 0.5f, true);
        return true;
    }

    private static void EnterPendingScene()
    {
        var message = pendingScene;
        pendingScene = null;
        Replaying = true;
        try
        {
            if (message.Regenerate)
            {
                if (!BiomeGenerator.Instance) throw new InvalidOperationException("There is no dungeon to regenerate on this machine.");
                ApplySceneWorld(message);
                message.Generator.Apply();
                BiomeGenerator.Instance.Regenerate(null);
                return;
            }
            MMTransition.Play((MMTransition.TransitionType)message.Type, (MMTransition.Effect)message.Effect,
                message.Target, message.Duration, "", () =>
                {
                    try
                    {
                        ApplySceneWorld(message);
                    }
                    catch (Exception exception) { Fail("Could not load the host's dungeon world.", exception); }
                });
        }
        finally { Replaying = false; }
    }

    private static void ApplySceneWorld(SceneMessage message)
    {
        var viewer = DataManager.Instance;
        ResetWorld.Invoke(null, null);
        ApplyWorld.Invoke(null, new object[] { message.Blob, (ushort)0, viewer });
        if ((bool)ApplyFailed.GetValue(null)) throw new InvalidOperationException("Flock could not apply the host world.");
        message.Run.Apply();
    }

    private static void Pump()
    {
        int budget = 128;
        while (budget-- > 0 && SteamNetworking.IsP2PPacketAvailable(out uint length, Channel))
        {
            if (length > Scratch.Length)
            {
                SteamNetworking.ReadP2PPacket(Scratch, (uint)Scratch.Length, out _, out _, Channel);
                Fail("Shared-crusade packet exceeded the receive limit.");
                return;
            }
            if (!SteamNetworking.ReadP2PPacket(Scratch, length, out uint read, out CSteamID from, Channel)) break;
            if (!SteamLobby.HasMember(from) || !Session.Active || !compatible) continue;
            byte[] bytes = new byte[read];
            Buffer.BlockCopy(Scratch, 0, bytes, 0, (int)read);
            try
            {
                using var reader = Wire.Open(bytes, out Kind kind, out uint incomingEpoch);
                bool fromHost = from == SteamLobby.Host;
                if (kind == Kind.Scene)
                {
                    if (!fromHost || Session.IsHost || (shared && !Wire.Newer(incomingEpoch, epoch))) continue;
                    var message = SceneMessage.Read(reader);
                    Wire.End(reader);
                    epoch = incomingEpoch;
                    room = 0;
                    tick = 0;
                    shared = true;
                    Ready = false;
                    ending = !message.Dungeon;
                    seed = message.Seed;
                    scene = message.Target;
                    roomKey = null;
                    pendingScene = message;
                    pendingRoom = null;
                    pendingFrame = null;
                    deadline = Time.unscaledTime + 90;
                    Replicas.Reset();
                    continue;
                }
                if (!Active || incomingEpoch != epoch) continue;
                switch (kind)
                {
                    case Kind.Room when fromHost && Guest:
                    {
                        var message = RoomMessage.Read(reader);
                        Wire.End(reader);
                        if (message.Number <= room || (pendingRoom != null && message.Number <= pendingRoom.Number)) break;
                        Ready = false;
                        pendingRoom = message;
                        pendingFrame = null;
                        deadline = Time.unscaledTime + 45;
                        break;
                    }
                    case Kind.Ready when Host:
                        uint readyRoom = reader.ReadUInt32();
                        Wire.End(reader);
                        if (readyRoom == room && room != 0) acknowledged = true;
                        break;
                    case Kind.Frame when fromHost && Guest:
                    {
                        var snapshot = Snapshot.Read(reader);
                        Wire.End(reader);
                        if (snapshot.Room != room || !Wire.Newer(snapshot.Tick, tick)) break;
                        tick = snapshot.Tick;
                        pendingFrame = snapshot;
                        break;
                    }
                    case Kind.Control when Host:
                    {
                        var control = ControlMessage.Read(reader);
                        Wire.End(reader);
                        if (control.Room == room && Ready) ApplyControl(from, control);
                        break;
                    }
                    case Kind.Abort:
                        string reason = Wire.Text(reader, 512);
                        Wire.End(reader);
                        Fail("Partner stopped shared crusades: " + reason);
                        break;
                    case Kind.Revive when Host:
                    {
                        uint reviveRoom = reader.ReadUInt32();
                        int targetSlot = reader.ReadByte();
                        Wire.End(reader);
                        if (Ready && reviveRoom == room) Revive(from, targetSlot);
                        break;
                    }
                }
            }
            catch (Exception exception) { Fail("Could not decode shared-crusade state.", exception); return; }
        }
    }

    private static void SendControl()
    {
        var player = PeerPlayers.LocalBody();
        if (!player) return;
        Send(SteamLobby.Host, Kind.Control, writer => new ControlMessage
        {
            Room = room, Weapon = (int)player.currentWeapon, WeaponLevel = player.currentWeaponLevel,
            Curse = (int)player.currentCurse, CurseLevel = player.currentCurseLevel,
            Facing = player.state.facingAngle, Look = player.state.LookAngle,
            Cards = player.RunTrinkets.Select(card => ((int)card.CardType, card.UpgradeIndex)).ToArray()
        }.Write(writer));
    }

    private static void ApplyControl(CSteamID from, ControlMessage message)
    {
        var peer = PeerPlayers.All.FirstOrDefault(candidate => candidate.Peer == from);
        if (peer?.Body == null) return;
        var player = peer.Body;
        if (!Enum.IsDefined(typeof(EquipmentType), message.Weapon) || !Enum.IsDefined(typeof(EquipmentType), message.Curse) ||
            message.WeaponLevel < 0 || message.WeaponLevel > 100 || message.CurseLevel < 0 || message.CurseLevel > 100)
            throw new InvalidDataException("Invalid partner equipment.");
        if ((int)player.currentWeapon != message.Weapon || player.currentWeaponLevel != message.WeaponLevel)
            player.playerWeapon.SetWeapon((EquipmentType)message.Weapon, message.WeaponLevel);
        if ((int)player.currentCurse != message.Curse || player.currentCurseLevel != message.CurseLevel)
            player.GetComponent<PlayerSpells>().SetSpell((EquipmentType)message.Curse, message.CurseLevel);
        player.state.facingAngle = message.Facing;
        player.state.LookAngle = message.Look;
        var desiredCards = message.Cards.Select(card => new TarotCards.TarotCard((TarotCards.Card)card.Type, card.Upgrade)).ToArray();
        player.RunTrinkets.RemoveAll(card => !desiredCards.Any(desired => desired.CardType == card.CardType && desired.UpgradeIndex == card.UpgradeIndex));
        foreach (var card in desiredCards)
            if (!player.RunTrinkets.Any(existing => existing.CardType == card.CardType && existing.UpgradeIndex == card.UpgradeIndex)) TrinketManager.AddTrinket(card, player);
    }

    internal static void RequestRevive(PlayerFarming target)
    {
        if (!Guest || !Ready || !target) return;
        int slot = PeerPlayers.LobbySlotFor(target);
        if (slot < 0 || slot > 1) return;
        Send(SteamLobby.Host, Kind.Revive, writer => { writer.Write(room); writer.Write((byte)slot); });
    }

    private static void Revive(CSteamID from, int targetSlot)
    {
        var reviver = PeerPlayers.All.FirstOrDefault(peer => peer.Peer == from)?.Body;
        var target = PlayerFarming.players.FirstOrDefault(player => player && PeerPlayers.LobbySlotFor(player) == targetSlot);
        if (!reviver || !target || reviver == target || reviver.IsKnockedOut || !target.IsKnockedOut ||
            (reviver.transform.position - target.transform.position).sqrMagnitude > 64) return;
        var interaction = target.GetComponent<Interaction_CoopRevive>();
        if (interaction && reviver.health.CurrentHP > interaction.reviveCost) interaction.OnInteract(reviver.state);
    }

    internal static string Layout() => string.Join(";", BiomeRoom.BiomeRooms.OrderBy(value => value.x).ThenBy(value => value.y)
        .Select(value => value.x + "," + value.y + "," + value.Seed + "," + value.GameObjectPath));

    private static void Broadcast(Kind kind, Action<BinaryWriter> write)
    {
        byte[] bytes = Wire.Pack(kind, epoch, write);
        foreach (var member in SteamLobby.Members)
            if (!member.IsLocal) SendBytes(member.SteamId, bytes);
    }

    private static void Send(CSteamID to, Kind kind, Action<BinaryWriter> write) => SendBytes(to, Wire.Pack(kind, epoch, write));
    private static void SendBytes(CSteamID to, byte[] bytes)
    {
        if (!SteamNetworking.SendP2PPacket(to, bytes, (uint)bytes.Length, EP2PSend.k_EP2PSendReliable, Channel))
            throw new IOException("Steam rejected a shared-crusade packet.");
    }

    internal static void Fail(string reason, Exception exception = null)
    {
        if (failing) return;
        failing = true;
        try
        {
            Plugin.Log?.LogError(reason + (exception == null ? "" : " " + exception));
            if (shared)
            {
                try { Broadcast(Kind.Abort, writer => writer.Write(reason)); } catch { }
                Session.LeaveSession();
            }
            Reset();
            NoteLine.Show(reason);
        }
        finally { failing = false; }
    }

    internal static void Reset()
    {
        Replicas.Reset();
        shared = ending = Ready = acknowledged = false;
        pendingScene = null;
        pendingRoom = null;
        pendingFrame = null;
        roomKey = scene = null;
        epoch = room = tick = 0;
        Replaying = false;
    }

    internal sealed class RoomMessage
    {
        internal uint Number;
        internal int X, Y;
        internal string Layout;
        internal void Write(BinaryWriter writer) { writer.Write(Number); writer.Write(X); writer.Write(Y); writer.Write(Layout); }
        internal static RoomMessage Read(BinaryReader reader) => new RoomMessage { Number = reader.ReadUInt32(), X = reader.ReadInt32(), Y = reader.ReadInt32(), Layout = Wire.Text(reader, 200000) };
    }

    internal sealed class SceneMessage
    {
        internal string Target;
        internal int Type, Effect, Seed;
        internal float Duration;
        internal bool Dungeon, Regenerate;
        internal byte[] Blob;
        internal RunState Run;
        internal DungeonState Generator;
        internal void Write(BinaryWriter writer)
        {
            writer.Write(Target); writer.Write(Type); writer.Write(Effect); writer.Write(Duration); writer.Write(Seed); writer.Write(Dungeon); writer.Write(Regenerate);
            Run.Write(writer); Generator.Write(writer); writer.Write(Blob.Length); writer.Write(Blob);
        }
        internal static SceneMessage Read(BinaryReader reader)
        {
            var message = new SceneMessage { Target = Wire.Text(reader, 256), Type = reader.ReadInt32(), Effect = reader.ReadInt32(), Duration = Wire.Number(reader), Seed = reader.ReadInt32(), Dungeon = reader.ReadBoolean(), Regenerate = reader.ReadBoolean() };
            if (!Enum.IsDefined(typeof(MMTransition.TransitionType), message.Type) || !Enum.IsDefined(typeof(MMTransition.Effect), message.Effect) || message.Duration < 0 || message.Duration > 10 ||
                message.Dungeon != WorldSync.IsDungeonScene(message.Target)) throw new InvalidDataException("Invalid shared scene.");
            message.Run = RunState.Read(reader);
            message.Generator = DungeonState.Read(reader);
            message.Blob = Wire.Blob(reader);
            return message;
        }
    }

    private sealed class ControlMessage
    {
        internal uint Room;
        internal int Weapon, WeaponLevel, Curse, CurseLevel;
        internal float Facing, Look;
        internal (int Type, int Upgrade)[] Cards;
        internal void Write(BinaryWriter writer)
        {
            writer.Write(Room); writer.Write(Weapon); writer.Write(WeaponLevel); writer.Write(Curse); writer.Write(CurseLevel); writer.Write(Facing); writer.Write(Look);
            writer.Write(Cards.Length); foreach (var card in Cards) { writer.Write(card.Type); writer.Write(card.Upgrade); }
        }
        internal static ControlMessage Read(BinaryReader reader)
        {
            var message = new ControlMessage { Room = reader.ReadUInt32(), Weapon = reader.ReadInt32(), WeaponLevel = reader.ReadInt32(), Curse = reader.ReadInt32(), CurseLevel = reader.ReadInt32(), Facing = Wire.Number(reader), Look = Wire.Number(reader) };
            int count = reader.ReadInt32();
            if (count < 0 || count > 128) throw new InvalidDataException("Invalid tarot count.");
            message.Cards = new (int, int)[count];
            for (int index = 0; index < count; ++index)
            {
                int type = reader.ReadInt32(), upgrade = reader.ReadInt32();
                if (!Enum.IsDefined(typeof(TarotCards.Card), type) || upgrade < 0 || upgrade > 10) throw new InvalidDataException("Invalid tarot card.");
                message.Cards[index] = (type, upgrade);
            }
            return message;
        }
    }

    internal sealed class RunState
    {
        private int floor, layer, previous, endless, boss;
        private bool initial;
        private string name;
        private string[] encounters;
        internal static RunState Capture() => new RunState { floor = GameManager.CurrentDungeonFloor, layer = GameManager.CurrentDungeonLayer, previous = GameManager.PreviousDungeonLayer, endless = GameManager.DungeonEndlessLevel, boss = MiniBossManager.CurrentIndex, initial = GameManager.InitialDungeonEnter, name = GameManager.DungeonNameTerm ?? "", encounters = BiomeGenerator.UsedEncounters.ToArray() };
        internal void Apply()
        {
            GameManager.CurrentDungeonFloor = floor; GameManager.CurrentDungeonLayer = layer; GameManager.PreviousDungeonLayer = previous;
            GameManager.DungeonEndlessLevel = endless; MiniBossManager.CurrentIndex = boss; GameManager.InitialDungeonEnter = initial;
            GameManager.DungeonNameTerm = name; BiomeGenerator.UsedEncounters = new List<string>(encounters);
        }
        internal void Write(BinaryWriter writer)
        {
            writer.Write(floor); writer.Write(layer); writer.Write(previous); writer.Write(endless); writer.Write(boss); writer.Write(initial); writer.Write(name);
            writer.Write(encounters.Length); foreach (string entry in encounters) writer.Write(entry);
        }
        internal static RunState Read(BinaryReader reader)
        {
            var state = new RunState { floor = reader.ReadInt32(), layer = reader.ReadInt32(), previous = reader.ReadInt32(), endless = reader.ReadInt32(), boss = reader.ReadInt32(), initial = reader.ReadBoolean(), name = Wire.Text(reader) };
            int count = reader.ReadInt32();
            if (count < 0 || count > 512) throw new InvalidDataException("Invalid encounter count.");
            state.encounters = new string[count];
            for (int index = 0; index < count; ++index) state.encounters[index] = Wire.Text(reader);
            return state;
        }
    }
}
