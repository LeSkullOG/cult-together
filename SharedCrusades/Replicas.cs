using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Collections;
using Flock.Game;
using Spine.Unity;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;
using HarmonyLib;
using Object = UnityEngine.Object;

namespace Flock.SharedCrusades;

internal sealed class Snapshot
{
    internal uint Room, Tick;
    internal List<EntityState> Entities = new List<EntityState>();
    internal List<PlayerState> Players = new List<PlayerState>();
    internal void Write(BinaryWriter writer)
    {
        writer.Write(Room); writer.Write(Tick); writer.Write(Entities.Count);
        foreach (var entity in Entities) entity.Write(writer);
        writer.Write((byte)Players.Count);
        foreach (var player in Players) player.Write(writer);
    }
    internal static Snapshot Read(BinaryReader reader)
    {
        var result = new Snapshot { Room = reader.ReadUInt32(), Tick = reader.ReadUInt32() };
        int count = reader.ReadInt32();
        if (count < 0 || count > Wire.MaxEntities) throw new InvalidDataException("Invalid entity count.");
        var ids = new HashSet<int>();
        for (int index = 0; index < count; ++index)
        {
            var entity = EntityState.Read(reader);
            if (!ids.Add(entity.Id)) throw new InvalidDataException("Duplicate entity ID.");
            result.Entities.Add(entity);
        }
        int players = reader.ReadByte();
        if (players > 2) throw new InvalidDataException("Invalid player count.");
        ids.Clear();
        for (int index = 0; index < players; ++index)
        {
            var player = PlayerState.Read(reader);
            if (player.Slot < 0 || player.Slot > 1 || !ids.Add(player.Slot)) throw new InvalidDataException("Invalid player slot.");
            result.Players.Add(player);
        }
        return result;
    }
}

internal sealed class EntityState
{
    internal int Id;
    internal byte Kind;
    internal string Prefab, Name, Animation, Path;
    internal Vector3 Position, Scale;
    internal float Rotation, Hp, Total, AnimationTime;
    internal bool Loop, Addressable;

    internal void Write(BinaryWriter writer)
    {
        writer.Write(Id); writer.Write(Kind); writer.Write(Prefab); writer.Write(Name); writer.Write(Path); writer.Write(Addressable);
        Vec(writer, Position); Vec(writer, Scale); writer.Write(Rotation); writer.Write(Hp); writer.Write(Total);
        writer.Write(Animation); writer.Write(AnimationTime); writer.Write(Loop);
    }
    internal static EntityState Read(BinaryReader reader)
    {
        var entity = new EntityState { Id = reader.ReadInt32(), Kind = reader.ReadByte(), Prefab = Wire.Text(reader, 512), Name = Wire.Text(reader, 512), Path = Wire.Text(reader, 1024), Addressable = reader.ReadBoolean(), Position = Vec(reader), Scale = Vec(reader), Rotation = Wire.Number(reader), Hp = Wire.Number(reader), Total = Wire.Number(reader), Animation = Wire.Text(reader, 512), AnimationTime = Wire.Number(reader), Loop = reader.ReadBoolean() };
        if (entity.Id <= 0 || entity.Kind < 1 || entity.Kind > 3) throw new InvalidDataException("Invalid entity identity.");
        return entity;
    }
    internal static void Vec(BinaryWriter writer, Vector3 vector) { writer.Write(vector.x); writer.Write(vector.y); writer.Write(vector.z); }
    internal static Vector3 Vec(BinaryReader reader) => new Vector3(Wire.Number(reader), Wire.Number(reader), Wire.Number(reader));
}

internal sealed class PlayerState
{
    internal int Slot, State;
    internal float Hp, Total, Blue, Black, Fire, Ice, Spirit, SpiritTotal, Ammo;
    internal void Write(BinaryWriter writer)
    {
        writer.Write((byte)Slot); writer.Write(State); writer.Write(Hp); writer.Write(Total); writer.Write(Blue); writer.Write(Black); writer.Write(Fire); writer.Write(Ice); writer.Write(Spirit); writer.Write(SpiritTotal); writer.Write(Ammo);
    }
    internal static PlayerState Read(BinaryReader reader)
    {
        var state = new PlayerState { Slot = reader.ReadByte(), State = reader.ReadInt32(), Hp = Wire.Number(reader), Total = Wire.Number(reader), Blue = Wire.Number(reader), Black = Wire.Number(reader), Fire = Wire.Number(reader), Ice = Wire.Number(reader), Spirit = Wire.Number(reader), SpiritTotal = Wire.Number(reader), Ammo = Wire.Number(reader) };
        if (!Enum.IsDefined(typeof(StateMachine.State), state.State)) throw new InvalidDataException("Invalid player state.");
        return state;
    }
}

internal static class Replicas
{
    private sealed class Mirror
    {
        internal GameObject Body;
        internal EntityState State;
        internal float At;
        internal bool Created;
    }
    private sealed class Frozen
    {
        internal Behaviour Behaviour;
        internal bool Enabled;
    }
    private sealed class FrozenPhysics
    {
        internal Rigidbody2D Body;
        internal bool Simulated;
    }
    private static readonly Dictionary<GameObject, int> HostIds = new Dictionary<GameObject, int>();
    private static readonly Dictionary<int, Mirror> Mirrors = new Dictionary<int, Mirror>();
    private static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
    private static readonly Dictionary<GameObject, (string Path, bool Addressable)> Paths = new Dictionary<GameObject, (string, bool)>();
    private static readonly Dictionary<int, float> Loading = new Dictionary<int, float>();
    private static HashSet<int> expected = new HashSet<int>();
    private static int generation;
    private static float scanAt;
    private static readonly Dictionary<GameObject, List<Frozen>> FrozenObjects = new Dictionary<GameObject, List<Frozen>>();
    private static readonly List<FrozenPhysics> Physics = new List<FrozenPhysics>();
    private static readonly HashSet<GameObject> Claimed = new HashSet<GameObject>();
    private static int nextId;

    private sealed class Candidate
    {
        internal GameObject Body, Prefab;
        internal byte Kind;
    }

    private static GameObject Root(Component component, out GameObject prefab)
    {
        prefab = null;
        if (!component) return null;
        var spawned = ObjectPool.instance.spawnedObjects;
        for (Transform transform = component.transform; transform != null; transform = transform.parent)
        {
            if (spawned.TryGetValue(transform.gameObject, out prefab)) return transform.gameObject;
            if (transform.GetComponent<PlayerFarming>()) break;
        }
        return component.gameObject;
    }

    private static List<Candidate> Candidates()
    {
        var result = new List<Candidate>();
        var seen = new HashSet<GameObject>();
        void Add(Component component, byte kind)
        {
            if (!component || !component.gameObject.activeInHierarchy || component.GetComponentInParent<PlayerFarming>()) return;
            var body = Root(component, out GameObject prefab);
            if (seen.Add(body)) result.Add(new Candidate { Body = body, Prefab = prefab, Kind = kind });
        }
        foreach (var health in Health.allUnits.ToArray())
            if (health && !health.isPlayer && health.team != Health.Team.PlayerTeam) Add(health, 1);
        foreach (var projectile in Projectile.Projectiles.ToArray()) Add(projectile, 2);
        foreach (var pickup in PickUp.PickUps.ToArray()) Add(pickup, 3);
        return result;
    }

    internal static Snapshot Capture(uint room, uint tick)
    {
        var snapshot = new Snapshot { Room = room, Tick = tick };
        RefreshPrefabs();
        var candidates = Candidates();
        if (candidates.Count > Wire.MaxEntities) throw new InvalidOperationException("The shared room exceeds the entity limit.");
        foreach (var candidate in candidates)
        {
            if (!HostIds.TryGetValue(candidate.Body, out int id)) HostIds[candidate.Body] = id = ++nextId;
            var health = candidate.Body.GetComponentInChildren<Health>();
            var spine = candidate.Body.GetComponentInChildren<SkeletonAnimation>();
            var track = spine?.AnimationState?.GetCurrent(0);
            var path = candidate.Prefab && Paths.TryGetValue(candidate.Prefab, out var knownPath) ? knownPath : ("", false);
            snapshot.Entities.Add(new EntityState
            {
                Id = id, Kind = candidate.Kind, Prefab = candidate.Prefab ? candidate.Prefab.name : "", Name = candidate.Body.name,
                Path = path.Item1, Addressable = path.Item2,
                Position = candidate.Body.transform.position, Rotation = candidate.Body.transform.eulerAngles.z, Scale = candidate.Body.transform.localScale,
                Hp = health ? health.HP : 0, Total = health ? health.totalHP : 0,
                Animation = track?.Animation?.Name ?? "", AnimationTime = track?.TrackTime ?? 0, Loop = track?.Loop ?? false
            });
        }
        foreach (var player in PlayerFarming.players.ToArray())
        {
            if (!player || !player.gameObject.activeInHierarchy || !player.health) continue;
            int slot = PeerPlayers.LobbySlotFor(player);
            if (slot < 0 || slot > 1) continue;
            var hp = player.health;
            snapshot.Players.Add(new PlayerState { Slot = slot, State = (int)player.state.CURRENT_STATE, Hp = hp.HP, Total = hp.totalHP, Blue = hp.BlueHearts, Black = hp.BlackHearts, Fire = hp.FireHearts, Ice = hp.IceHearts, Spirit = hp.SpiritHearts, SpiritTotal = hp.TotalSpiritHearts, Ammo = player.playerSpells.faithAmmo.Ammo });
        }
        return snapshot;
    }

    internal static void Accept(Snapshot snapshot)
    {
        var candidates = Candidates();
        foreach (var candidate in candidates) Freeze(candidate.Body);
        RefreshPrefabs();
        var live = new HashSet<int>(snapshot.Entities.Select(entity => entity.Id));
        expected = live;
        foreach (int gone in Mirrors.Keys.Where(id => !live.Contains(id)).ToArray())
        {
            var mirror = Mirrors[gone];
            if (mirror.Body)
            {
                Claimed.Remove(mirror.Body);
                // Avoid running local death/reward scripts: the host already executed them.
                if (ObjectPool.instance.spawnedObjects.ContainsKey(mirror.Body)) ObjectPool.Recycle(mirror.Body);
                else if (mirror.Created) Object.Destroy(mirror.Body);
                else mirror.Body.SetActive(false);
            }
            Mirrors.Remove(gone);
        }
        foreach (var state in snapshot.Entities)
        {
            if (!Mirrors.TryGetValue(state.Id, out var mirror) || !mirror.Body)
            {
                if (mirror != null) { Claimed.Remove(mirror.Body); Mirrors.Remove(state.Id); }
                var candidate = candidates.Where(candidate => candidate.Kind == state.Kind && !Claimed.Contains(candidate.Body) && Matches(candidate, state))
                    .OrderBy(candidate => (candidate.Body.transform.position - state.Position).sqrMagnitude).FirstOrDefault();
                GameObject body = candidate?.Body;
                bool created = false;
                if (!body && state.Prefab.Length != 0 && Prefabs.TryGetValue(state.Prefab, out var prefab) && prefab)
                {
                    body = ObjectPool.Spawn(prefab, state.Position, Quaternion.Euler(0, 0, state.Rotation));
                    created = true;
                }
                if (!body && state.Path.Length != 0)
                {
                    if (!Loading.TryGetValue(state.Id, out float started))
                    {
                        Loading[state.Id] = Time.unscaledTime;
                        int loadGeneration = generation;
                        ObjectPool.Spawn(state.Path, state.Position, Quaternion.Euler(0, 0, state.Rotation), null, spawned =>
                        {
                            try
                            {
                                if (!spawned) return;
                                if (loadGeneration != generation || !expected.Contains(state.Id)) { ObjectPool.Recycle(spawned); return; }
                                Freeze(spawned);
                                Claimed.Add(spawned);
                                Mirrors[state.Id] = new Mirror { Body = spawned, Created = true, State = state, At = Time.unscaledTime };
                                Loading.Remove(state.Id);
                            }
                            catch (Exception exception) { SharedRun.Fail("Could not load a shared combat entity.", exception); }
                        }, state.Addressable);
                    }
                    else if (Time.unscaledTime - started > 10)
                        throw new InvalidOperationException("Timed out loading host entity " + state.Path);
                    continue;
                }
                if (!body) throw new InvalidOperationException("Cannot mirror host entity " + state.Name + " (prefab " + state.Prefab + ").");
                Freeze(body);
                Claimed.Add(body);
                mirror = new Mirror { Body = body, Created = created };
                Mirrors[state.Id] = mirror;
                body.transform.position = state.Position;
            }
            mirror.State = state;
            mirror.At = Time.unscaledTime;
            var health = mirror.Body.GetComponentInChildren<Health>();
            if (health) { health.totalHP = state.Total; health.HP = state.Hp; }
            var skeleton = mirror.Body.GetComponentInChildren<SkeletonAnimation>();
            if (skeleton && skeleton.AnimationState != null && state.Animation.Length != 0 && skeleton.Skeleton.Data.FindAnimation(state.Animation) != null)
            {
                var track = skeleton.AnimationState.GetCurrent(0);
                if (track?.Animation?.Name != state.Animation || track.Loop != state.Loop)
                    track = skeleton.AnimationState.SetAnimation(0, state.Animation, state.Loop);
                track.TrackTime = state.AnimationTime;
            }
        }
        // A different local encounter roll must never leave independently simulated enemies or loot.
        foreach (var candidate in candidates)
            if (candidate.Body && !Claimed.Contains(candidate.Body)) candidate.Body.SetActive(false);
        foreach (var state in snapshot.Players) ApplyPlayer(state);
    }

    private static bool Matches(Candidate candidate, EntityState state) => state.Prefab.Length != 0
        ? candidate.Prefab && candidate.Prefab.name == state.Prefab
        : candidate.Body.name == state.Name;

    private static void RefreshPrefabs()
    {
        foreach (var prefab in ObjectPool.instance.pooledObjects.Keys)
            if (prefab) Prefabs[prefab.name] = prefab;
        foreach (var prefab in ObjectPool.instance.spawnedObjects.Values)
            if (prefab) Prefabs[prefab.name] = prefab;
        if (Time.unscaledTime < scanAt) return;
        scanAt = Time.unscaledTime + 1;
        // These assets are already loaded by the user's game; no external asset retrieval is involved.
        var addressables = AccessTools.Field(typeof(ObjectPool), "loadedAddressables").GetValue(ObjectPool.instance) as IDictionary;
        if (addressables != null)
            foreach (DictionaryEntry entry in addressables)
                if (entry.Value is AsyncOperationHandle<GameObject> handle && handle.IsValid() && handle.IsDone && handle.Result)
                {
                    Paths[handle.Result] = ((string)entry.Key, true);
                    Prefabs[handle.Result.name] = handle.Result;
                }
        var resources = AccessTools.Field(typeof(ObjectPool), "loadedFromResources").GetValue(ObjectPool.instance) as IDictionary;
        if (resources != null)
            foreach (DictionaryEntry entry in resources)
                if (entry.Value is GameObject asset && asset)
                {
                    Paths[asset] = ((string)entry.Key, false);
                    Prefabs[asset.name] = asset;
                }
        foreach (var asset in Resources.FindObjectsOfTypeAll<GameObject>())
            if (asset && !asset.scene.IsValid() && (asset.GetComponent<Health>() || asset.GetComponent<Projectile>() || asset.GetComponent<PickUp>()))
                Prefabs[asset.name] = asset;
    }

    private static void Freeze(GameObject body)
    {
        if (!body || FrozenObjects.ContainsKey(body)) return;
        var frozen = new List<Frozen>();
        foreach (var behaviour in body.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!(behaviour is UnitObject) && !(behaviour is Projectile) && !(behaviour is PickUp)) continue;
            frozen.Add(new Frozen { Behaviour = behaviour, Enabled = behaviour.enabled });
            behaviour.StopAllCoroutines();
            behaviour.enabled = false;
        }
        foreach (var rigidbody in body.GetComponentsInChildren<Rigidbody2D>(true))
        {
            Physics.Add(new FrozenPhysics { Body = rigidbody, Simulated = rigidbody.simulated });
            rigidbody.simulated = false;
        }
        FrozenObjects[body] = frozen;
    }

    private static void ApplyPlayer(PlayerState state)
    {
        var player = PlayerFarming.players.FirstOrDefault(player => player && PeerPlayers.LobbySlotFor(player) == state.Slot);
        if (!player || !player.health) return;
        var hp = player.health;
        float desired = state.Hp + state.Blue + state.Black + state.Fire + state.Ice + state.Spirit;
        if (player.IsKnockedOut && desired > 0 && state.State != (int)StateMachine.State.KnockedOut)
            CoopManager.WakeKnockedOutPlayer(player, 0, null, Interaction_HeartPickupBase.HeartPickupType.Red, false);
        // Let the game's co-op death and hit callbacks run before applying the authoritative totals.
        if (hp.CurrentHP > desired + 0.01f)
        {
            bool invincible = hp.invincible;
            DamagePatch.Applying = true;
            try
            {
                hp.invincible = false;
                hp.DealDamage(hp.CurrentHP - desired, player.gameObject, player.transform.position, true, Health.AttackTypes.NoKnockBack, true);
            }
            finally { hp.invincible = invincible; DamagePatch.Applying = false; }
        }
        hp.totalHP = state.Total;
        hp.TotalSpiritHearts = state.SpiritTotal;
        hp.HP = state.Hp; hp.BlueHearts = state.Blue; hp.BlackHearts = state.Black;
        hp.FireHearts = state.Fire; hp.IceHearts = state.Ice; hp.SpiritHearts = state.Spirit;
        if (Mathf.Abs(player.playerSpells.faithAmmo.Ammo - state.Ammo) > 0.01f) player.playerSpells.faithAmmo.Ammo = state.Ammo;
        var target = (StateMachine.State)state.State;
        if (target == StateMachine.State.KnockedOut || target == StateMachine.State.Dead || target == StateMachine.State.GameOver)
            player.state.CURRENT_STATE = target;
    }

    internal static void Render()
    {
        foreach (var mirror in Mirrors.Values)
        {
            if (!mirror.Body || mirror.State == null) continue;
            Transform transform = mirror.Body.transform;
            transform.position = Vector3.Lerp(transform.position, mirror.State.Position, Mathf.Clamp01(Time.unscaledDeltaTime * 25));
            transform.rotation = Quaternion.Euler(0, 0, mirror.State.Rotation);
            transform.localScale = mirror.State.Scale;
        }
    }

    internal static void Reset()
    {
        ++generation;
        foreach (var entry in FrozenObjects.Values)
            foreach (var frozen in entry)
                if (frozen.Behaviour) frozen.Behaviour.enabled = frozen.Enabled;
        foreach (var frozen in Physics)
            if (frozen.Body) frozen.Body.simulated = frozen.Simulated;
        foreach (var mirror in Mirrors.Values)
            if (mirror.Created && mirror.Body)
            {
                if (ObjectPool.instance.spawnedObjects.ContainsKey(mirror.Body)) ObjectPool.Recycle(mirror.Body);
                else Object.Destroy(mirror.Body);
            }
        FrozenObjects.Clear(); Physics.Clear(); Claimed.Clear(); Mirrors.Clear(); HostIds.Clear(); Prefabs.Clear(); Paths.Clear(); Loading.Clear(); expected.Clear(); nextId = 0; scanAt = 0;
    }
}
