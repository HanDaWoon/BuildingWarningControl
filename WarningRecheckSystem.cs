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
        private readonly Dictionary<(Entity Building, WarningKind Kind), double> lastAttempt = new Dictionary<(Entity, WarningKind), double>();
        private readonly List<(Entity Building, WarningKind Kind)> work = new List<(Entity, WarningKind)>();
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
            lastAttempt.Clear();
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
            for (int i = 0; i < work.Count && i < RequestsPerScan; i++)
            {
                var key = work[i];
                if (key.Kind == WarningKind.Pedestrian)
                {
                    if (pedestrianRecheck.Request(EntityManager, key.Building)) pedestrian++;
                }
                else if (zoning.Request(key.Building)) zone++;
                lastAttempt[key] = now;
            }
            if (firstScan || pedestrian + zone != 0)
                Debug.Log($"[BuildingWarningControl] Found {active.Count} building warnings. Requested {pedestrian} pedestrian and {zone} zoning rechecks.");
            firstScan = false;
        }

        private void PrepareWork(double now)
        {
            work.Clear();
            foreach (var key in lastAttempt.Keys)
                if (!active.Contains(key)) work.Add(key);
            foreach (var key in work) lastAttempt.Remove(key);

            work.Clear();
            foreach (var key in active)
                if (!lastAttempt.TryGetValue(key, out double last) || now - last >= RetrySeconds) work.Add(key);
            work.Sort(OldestFirst);
        }

        private void CollectWarnings(Entity pedestrian, Entity zone)
        {
            active.Clear();
            using (var list = icons.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity icon in list)
                {
                    Entity prefab = EntityManager.GetComponentData<PrefabRef>(icon).m_Prefab;
                    if (prefab == Entity.Null || (prefab != pedestrian && prefab != zone)) continue;
                    Entity building = EntityManager.GetComponentData<Owner>(icon).m_Owner;
                    if (!EntityManager.HasComponent<Building>(building) || EntityManager.HasComponent<Temp>(building) ||
                        EntityManager.HasComponent<Deleted>(building)) continue;
                    active.Add((building, prefab == pedestrian ? WarningKind.Pedestrian : WarningKind.Zoning));
                }
            }
        }

        private int OldestFirst((Entity, WarningKind) a, (Entity, WarningKind) b)
        {
            double first = lastAttempt.TryGetValue(a, out double x) ? x : double.NegativeInfinity;
            double second = lastAttempt.TryGetValue(b, out double y) ? y : double.NegativeInfinity;
            int order = first.CompareTo(second);
            return order != 0 ? order : a.CompareTo(b);
        }
    }
}
