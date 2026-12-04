using System.Collections.Generic;
using Colossal.Mathematics;
using Colossal.Serialization.Entities;
using Game;
using Game.Buildings;
using Game.Common;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using ObjectSearch = Game.Objects.SearchSystem;
using ZoneUpdates = Game.Zones.UpdateCollectSystem;

namespace BuildingWarningControl
{
    public sealed partial class ZoneRecheckSystem : GameSystemBase
    {
        private readonly HashSet<Entity> pending = new HashSet<Entity>();
        private ObjectSearch objects;
        private ZoneUpdates zones;

        protected override void OnCreate()
        {
            base.OnCreate();
            objects = World.GetOrCreateSystemManaged<ObjectSearch>();
            zones = World.GetOrCreateSystemManaged<ZoneUpdates>();
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            pending.Clear();
        }

        internal bool Request(Entity building)
        {
            return IsCandidate(building) && pending.Add(building);
        }

        private bool IsCandidate(Entity building)
        {
            if (!EntityManager.HasComponent<Condemned>(building) || !EntityManager.HasComponent<Building>(building) ||
                EntityManager.HasComponent<Deleted>(building) || EntityManager.HasComponent<Temp>(building) ||
                EntityManager.HasComponent<Destroyed>(building) || EntityManager.HasComponent<Abandoned>(building) ||
                !EntityManager.HasComponent<PrefabRef>(building)) return false;

            Entity prefab = EntityManager.GetComponentData<PrefabRef>(building).m_Prefab;
            return EntityManager.HasComponent<SpawnableBuildingData>(prefab) &&
                !EntityManager.HasComponent<SignatureBuildingData>(prefab);
        }

        protected override void OnUpdate()
        {
            if (pending.Count == 0) return;

            var tree = objects.GetStaticSearchTree(true, out var treeDependency);
            treeDependency.Complete();
            NativeList<Bounds2> bounds = default;
            foreach (Entity building in pending)
            {
                if (!IsCandidate(building) || !tree.TryGet(building, out var item)) continue;

                // ZoneCheckSystem finds buildings by intersection with this same static tree.
                // A small box inside the building is enough to request its full lot check.
                float2 center = (item.m_Bounds.min.xz + item.m_Bounds.max.xz) * 0.5f;
                if (!math.all(math.isfinite(center))) continue;
                if (!bounds.IsCreated)
                {
                    // The writable accessor raises isUpdated even when there were no road edits.
                    bounds = zones.GetUpdatedBounds(false, out var boundsDependency);
                    boundsDependency.Complete();
                }
                bounds.Add(new Bounds2(center - 0.25f, center + 0.25f));
            }
            if (bounds.IsCreated) zones.AddBoundsWriter(default);
            pending.Clear();
        }
    }
}
