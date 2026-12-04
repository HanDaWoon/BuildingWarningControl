using System.Collections.Generic;
using Game.Buildings;
using Game.Common;
using Game.Notifications;
using Game.Objects;
using Game.Prefabs;
using Game.Routes;
using Game.Tools;
using Unity.Entities;
using Takeoff = Game.Routes.TakeoffLocation;
using Spawn = Game.Objects.SpawnLocation;
using SubObject = Game.Objects.SubObject;

namespace BuildingWarningControl
{
    internal sealed class PedestrianRecheck
    {
        private readonly HashSet<Entity> entrances = new HashSet<Entity>();
        private readonly HashSet<Entity> visited = new HashSet<Entity>();
        private readonly HashSet<Entity> ownerChain = new HashSet<Entity>();
        private readonly Stack<Entity> pending = new Stack<Entity>();

        internal bool Request(EntityManager manager, Entity building)
        {
            if (!IsLive(manager, building) || !manager.HasComponent<Building>(building))
                return false;

            entrances.Clear();
            visited.Clear();
            pending.Clear();
            visited.Add(building);
            pending.Push(building);
            while (pending.Count > 0)
            {
                Entity parent = pending.Pop();
                if (!manager.HasBuffer<SubObject>(parent)) continue;
                var children = manager.GetBuffer<SubObject>(parent, true);
                for (int i = 0; i < children.Length; i++)
                {
                    Entity child = children[i].m_SubObject;
                    if (!IsLive(manager, child) || !manager.HasComponent<Owner>(child) ||
                        manager.GetComponentData<Owner>(child).m_Owner != parent || !visited.Add(child))
                        continue;
                    if (IsPedestrianEntrance(manager, child)) entrances.Add(child);
                    pending.Push(child);
                }
            }

            // A notification can retain a valid target outside the current SubObject buffers.
            if (manager.HasBuffer<IconElement>(building))
            {
                var icons = manager.GetBuffer<IconElement>(building, true);
                for (int i = 0; i < icons.Length; i++)
                {
                    Entity icon = icons[i].m_Icon;
                    if (!IsLive(manager, icon) || !manager.HasComponent<Target>(icon)) continue;
                    Entity target = manager.GetComponentData<Target>(icon).m_Target;
                    if (visited.Contains(target) || !IsLive(manager, target) || !IsPedestrianEntrance(manager, target)) continue;
                    ownerChain.Clear();
                    Entity owner = target;
                    while (manager.HasComponent<Owner>(owner) && ownerChain.Add(owner))
                    {
                        owner = manager.GetComponentData<Owner>(owner).m_Owner;
                        if (owner == building) { entrances.Add(target); break; }
                        if (!IsLive(manager, owner)) break;
                    }
                }
            }

            // Structural changes must wait until all live buffers above have been read.
            foreach (Entity entrance in entrances)
                if (!manager.HasComponent<Updated>(entrance)) manager.AddComponent<Updated>(entrance);
            return entrances.Count > 0;
        }

        private static bool IsLive(EntityManager manager, Entity entity)
        {
            return manager.Exists(entity) && !manager.HasComponent<Deleted>(entity) && !manager.HasComponent<Temp>(entity);
        }

        private static bool IsPedestrianEntrance(EntityManager manager, Entity entity)
        {
            if (!manager.HasComponent<Transform>(entity) || !manager.HasComponent<PrefabRef>(entity)) return false;
            Entity prefab = manager.GetComponentData<PrefabRef>(entity).m_Prefab;
            if (manager.HasComponent<Takeoff>(entity) && manager.HasComponent<AccessLane>(entity) &&
                manager.HasComponent<RouteLane>(entity) && manager.HasComponent<RouteConnectionData>(prefab))
            {
                var route = manager.GetComponentData<RouteConnectionData>(prefab);
                return route.m_AccessConnectionType == RouteConnectionType.Pedestrian ||
                    route.m_RouteConnectionType == RouteConnectionType.Pedestrian;
            }

            // Updated causes the vanilla spawn job to clear MovedLocation. Leave an active move alone.
            return manager.HasComponent<Spawn>(entity) && !manager.HasComponent<MovedLocation>(entity) &&
                manager.HasComponent<SpawnLocationData>(prefab) &&
                manager.GetComponentData<SpawnLocationData>(prefab).m_ConnectionType == RouteConnectionType.Pedestrian;
        }
    }
}
