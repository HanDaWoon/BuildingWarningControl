using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Game;
using Game.Buildings;
using Game.Common;
using Game.Notifications;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Debug = UnityEngine.Debug;
using Clock = UnityEngine.Time;

namespace BuildingWarningControl
{
    internal enum WarningKind { Pedestrian, Zoning }

    public sealed partial class WarningRecheckSystem : GameSystemBase
    {
        private const double ScanSeconds = 10;
        private const double RetrySeconds = 300;
        private const int RequestsPerScan = 8;

        private readonly HashSet<(Entity Building, WarningKind Kind)> active = new HashSet<(Entity, WarningKind)>();
        private readonly Dictionary<(Entity Building, WarningKind Kind), double> dueAt = new Dictionary<(Entity, WarningKind), double>();
        private readonly List<(Entity Building, WarningKind Kind)> work = new List<(Entity, WarningKind)>();
        private readonly double[] workTimes = new double[RequestsPerScan];
        private readonly PedestrianRecheck pedestrianRecheck = new PedestrianRecheck();
        private EntityQuery icons, trafficSettings, buildingSettings;
        private ZoneRecheckSystem zoning;
        private bool cityLoaded, firstScan;
        private double nextScan;

        protected override void OnCreate()
        {
            base.OnCreate();
            icons = GetEntityQuery(new EntityQueryDesc {
                All = new[] { ComponentType.ReadOnly<Icon>(), ComponentType.ReadOnly<Owner>(), ComponentType.ReadOnly<PrefabRef>() },
                None = new[] { ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Temp>() }
            });
            trafficSettings = GetEntityQuery(ComponentType.ReadOnly<TrafficConfigurationData>());
            buildingSettings = GetEntityQuery(ComponentType.ReadOnly<BuildingConfigurationData>());
            zoning = World.GetOrCreateSystemManaged<ZoneRecheckSystem>();
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            cityLoaded = false;
            dueAt.Clear();
            active.Clear();
            work.Clear();
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            cityLoaded = mode == GameMode.Game;
            firstScan = true;
            nextScan = Clock.realtimeSinceStartupAsDouble + ScanSeconds;
        }

        protected override void OnUpdate()
        {
            if (!cityLoaded) return;
            double now = Clock.realtimeSinceStartupAsDouble;
            if (now < nextScan) return;
            nextScan = now + ScanSeconds;

            if (!trafficSettings.TryGetSingleton(out TrafficConfigurationData traffic) ||
                !buildingSettings.TryGetSingleton(out BuildingConfigurationData buildings)) return;

            CollectWarnings(traffic.m_PedestrianConnectionNotification, buildings.m_CondemnedNotification);
            PrepareWork(now);

            int pedestrian = 0, zone = 0;
            for (int i = 0; i < work.Count; i++)
            {
                var key = work[i];
                if (key.Kind == WarningKind.Pedestrian)
                {
                    if (pedestrianRecheck.Request(EntityManager, key.Building)) pedestrian++;
                }
                else if (zoning.Request(key.Building)) zone++;
                RecordAttempt(key, now);
            }
            if (firstScan || pedestrian + zone != 0)
                Debug.Log($"[BuildingWarningControl] Found {active.Count} building warnings. Requested {pedestrian} pedestrian and {zone} zoning rechecks.");
            firstScan = false;
        }

        private void RecordAttempt((Entity, WarningKind) key, double now) => dueAt[key] = now + RetrySeconds;

        private void PrepareWork(double now)
        {
            work.Clear();
            foreach (var key in dueAt.Keys)
                if (!active.Contains(key)) work.Add(key);
            foreach (var key in work) dueAt.Remove(key);

            work.Clear();
            foreach (var key in active)
            {
                // Record first eligibility even if this scan has no room. A steady stream
                // of new warnings must not starve either older first checks or retries.
                if (!dueAt.TryGetValue(key, out double due)) dueAt[key] = due = now;
                if (due > now) continue;

                // Keep just the earliest batch instead of sorting the entire backlog.
                int slot = work.Count;
                while (slot > 0 && (due < workTimes[slot - 1] ||
                    (due == workTimes[slot - 1] && key.CompareTo(work[slot - 1]) < 0)))
                    --slot;
                if (slot == RequestsPerScan) continue;
                if (work.Count < RequestsPerScan) work.Add(default);
                for (int i = work.Count - 1; i > slot; --i)
                {
                    work[i] = work[i - 1];
                    workTimes[i] = workTimes[i - 1];
                }
                work[slot] = key;
                workTimes[slot] = due;
            }
        }

        private void CollectWarnings(Entity pedestrian, Entity zone)
        {
            active.Clear();
            if (pedestrian == Entity.Null && zone == Entity.Null) return;
            // Read the existing columns in place. Only a matching notification
            // needs a separate check of its owner in the building archetypes.
            var prefabs = GetComponentTypeHandle<PrefabRef>(true);
            var owners = GetComponentTypeHandle<Owner>(true);
            icons.CompleteDependency();
            using (var chunks = icons.ToArchetypeChunkArray(Allocator.Temp))
            {
                foreach (var chunk in chunks)
                {
                    var references = chunk.GetNativeArray(ref prefabs);
                    var iconOwners = chunk.GetNativeArray(ref owners);
                    for (int i = 0; i < chunk.Count; i++)
                    {
                        Entity prefab = references[i].m_Prefab;
                        if (prefab == Entity.Null || (prefab != pedestrian && prefab != zone)) continue;
                        Entity building = iconOwners[i].m_Owner;
                        if (!EntityManager.HasComponent<Building>(building) || EntityManager.HasComponent<Temp>(building) ||
                            EntityManager.HasComponent<Deleted>(building)) continue;
                        active.Add((building, prefab == pedestrian ? WarningKind.Pedestrian : WarningKind.Zoning));
                    }
                }
            }
        }
    }
}
