using System;
using System.Collections.Generic;

namespace ECS
{
    public class World
    {
        private int nextEntityId_ = 0;
        private readonly HashSet<int> aliveEntities_ = new HashSet<int>();
        private readonly Dictionary<string, Dictionary<int, object>> components_ = new Dictionary<string, Dictionary<int, object>>();
        private readonly List<IGameSystem> systems_ = new List<IGameSystem>();

        // Time tracking (computed on native side via glfwGetTime)
        public float DeltaTime { get; private set; } = 0.016f;
        public float TotalTime { get; private set; } = 0f;

        public int Spawn()
        {
            int id = nextEntityId_++;
            aliveEntities_.Add(id);
            return id;
        }

        public bool IsAlive(int entity)
        {
            return aliveEntities_.Contains(entity);
        }

        public void Despawn(int entity)
        {
            if (!aliveEntities_.Contains(entity)) return;

            // Clean up physics body if this entity has one
            PhysicsWorld.Instance.RemoveBody(entity);

            // Clean up native renderer entity if this entity has a mesh
            var mc = GetComponent<MeshComponent>(entity);
            if (mc != null && mc._RendererEntityId >= 0)
            {
                NativeBridge.RemoveEntity(mc._RendererEntityId);
                mc._RendererEntityId = -1;
            }

            // Cascade-delete children
            var children = new List<int>();
            Dictionary<int, object> hierarchyStore;
            if (components_.TryGetValue(typeof(Hierarchy).FullName, out hierarchyStore))
            {
                foreach (var kvp in hierarchyStore)
                {
                    var h = (Hierarchy)kvp.Value;
                    if (h.Parent == entity)
                        children.Add(kvp.Key);
                }
            }

            aliveEntities_.Remove(entity);
            foreach (var store in components_.Values)
            {
                store.Remove(entity);
            }

            // Recursively despawn children
            foreach (int child in children)
            {
                Despawn(child);
            }
        }

        public int SpawnMeshEntity(int meshId, Transform transform)
        {
            int entity = Spawn();
            AddComponent(entity, transform);
            var mc = new MeshComponent
            {
                _MeshId = meshId,
                _RendererEntityId = NativeBridge.CreateEntity(meshId)
            };
            AddComponent(entity, mc);
            return entity;
        }

        public void AddComponent<T>(int entity, T component) where T : class
        {
            string key = typeof(T).FullName;
            Dictionary<int, object> store;
            if (!components_.TryGetValue(key, out store))
            {
                store = new Dictionary<int, object>();
                components_[key] = store;
            }
            store[entity] = component;
        }

        public void AddComponent(int entity, object component)
        {
            string key = component.GetType().FullName;
            Dictionary<int, object> store;
            if (!components_.TryGetValue(key, out store))
            {
                store = new Dictionary<int, object>();
                components_[key] = store;
            }
            store[entity] = component;
        }

        public int Spawn(params object[] components)
        {
            int id = Spawn();
            foreach (object c in components)
                AddComponent(id, c);
            return id;
        }

        public T GetComponent<T>(int entity) where T : class
        {
            string key = typeof(T).FullName;
            Dictionary<int, object> store;
            object value;
            if (components_.TryGetValue(key, out store) && store.TryGetValue(entity, out value))
                return (T)value;
            return null;
        }

        public bool HasComponent<T>(int entity) where T : class
        {
            string key = typeof(T).FullName;
            Dictionary<int, object> store;
            return components_.TryGetValue(key, out store) && store.ContainsKey(entity);
        }

        public List<int> Query(params Type[] types)
        {
            // Pre-resolve component stores to avoid repeated dictionary lookups per entity
            var stores = new Dictionary<int, object>[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                Dictionary<int, object> store;
                if (!components_.TryGetValue(types[i].FullName, out store))
                    return new List<int>();
                stores[i] = store;
            }

            var result = new List<int>();
            foreach (int entity in aliveEntities_)
            {
                bool hasAll = true;
                for (int i = 0; i < stores.Length; i++)
                {
                    if (!stores[i].ContainsKey(entity))
                    {
                        hasAll = false;
                        break;
                    }
                }
                if (hasAll) result.Add(entity);
            }
            return result;
        }

        public void AddSystem(Action<World> system)
        {
            if (system == null) throw new ArgumentNullException("system");
            AddSystem(new DelegateGameSystem(system.Method.Name, system));
        }

        public void AddSystem(string name, Action<World> system)
        {
            if (system == null) throw new ArgumentNullException("system");
            AddSystem(new DelegateGameSystem(name, system));
        }

        public void AddSystem(IGameSystem system)
        {
            if (system == null) throw new ArgumentNullException("system");
            systems_.Add(system);
        }

        public void UpdateTime()
        {
            NativeBridge.renderer_update_time();
            DeltaTime = NativeBridge.renderer_get_delta_time();
            TotalTime = NativeBridge.renderer_get_total_time();
        }

        public void RunSystems()
        {
            foreach (var sys in systems_)
            {
                sys.Update(this);
            }
        }

        public void Reset()
        {
            // Remove all physics bodies before despawning entities
            PhysicsWorld.Instance.RemoveAllBodies();

            // Despawn all entities (cleans up native renderer entities via MeshComponent)
            var ids = new List<int>(aliveEntities_);
            foreach (int id in ids)
            {
                Despawn(id);
            }

            // Clear all component stores and systems
            components_.Clear();
            systems_.Clear();

            // Clear all debug wireframe entities on the native side
            NativeBridge.ClearDebugEntities();

            // Clear all 8 light slots on the native side
            for (int i = 0; i < 8; i++)
                NativeBridge.ClearLight(i);

            nextEntityId_ = 0;
        }

        public int ReloadSystems(Dictionary<string, Action<World>> newMethods)
        {
            if (newMethods == null || newMethods.Count == 0)
                return 0;

            int swapped = 0;
            for (int i = 0; i < systems_.Count; i++)
            {
                if (TryReplaceSystem(systems_[i], newMethods))
                    swapped++;
            }
            return swapped;
        }

        private static bool TryReplaceSystem(IGameSystem system, Dictionary<string, Action<World>> newMethods)
        {
            var delegateSystem = system as DelegateGameSystem;
            if (delegateSystem != null)
            {
                Action<World> replacement;
                if (newMethods.TryGetValue(delegateSystem.Name, out replacement))
                {
                    delegateSystem.ReplaceAction(replacement);
                    return true;
                }
                return false;
            }

            var decorated = system as IGameSystemDecorator;
            if (decorated != null && decorated.Inner != null)
                return TryReplaceSystem(decorated.Inner, newMethods);

            return false;
        }
    }
}
