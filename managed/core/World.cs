using System;
using System.Collections.Generic;
using Arch.Core;
using Arch.Core.Extensions;

namespace ECS
{
    public class World
    {
        private Arch.Core.World archWorld_;
        private readonly Dictionary<int, Entity> idToEntity_ = new Dictionary<int, Entity>();
        private readonly List<IGameSystem> systems_ = new List<IGameSystem>();

        // Time tracking (computed on native side via glfwGetTime)
        public float DeltaTime { get; private set; } = 0.016f;
        public float TotalTime { get; private set; } = 0f;

        public World()
        {
            archWorld_ = Arch.Core.World.Create();
        }

        public int Spawn()
        {
            var entity = archWorld_.Create();
            idToEntity_[entity.Id] = entity;
            return entity.Id;
        }

        public bool IsAlive(int entityId)
        {
            return idToEntity_.TryGetValue(entityId, out var entity) && archWorld_.IsAlive(entity);
        }

        public void Despawn(int entityId)
        {
            if (!idToEntity_.TryGetValue(entityId, out var entity)) return;
            if (!archWorld_.IsAlive(entity)) { idToEntity_.Remove(entityId); return; }

            // Clean up physics body if this entity has one
            PhysicsWorld.Instance.RemoveBody(entityId);

            // Clean up animator if this entity has one
            if (archWorld_.Has<Animator>(entity))
            {
                ref var anim = ref archWorld_.Get<Animator>(entity);
                if (anim._AnimHandle >= 0)
                {
                    NativeBridge.DestroyAnimator(anim._AnimHandle);
                    anim._AnimHandle = -1;
                }
            }

            // Clean up native renderer entity if this entity has a mesh
            if (archWorld_.Has<MeshComponent>(entity))
            {
                ref var mc = ref archWorld_.Get<MeshComponent>(entity);
                if (mc._RendererEntityId >= 0)
                {
                    NativeBridge.RemoveEntity(mc._RendererEntityId);
                    mc._RendererEntityId = -1;
                }
            }

            // Cascade-delete children
            var children = new List<int>();
            foreach (var kvp in idToEntity_)
            {
                if (kvp.Key == entityId) continue;
                if (!archWorld_.IsAlive(kvp.Value)) continue;
                if (!archWorld_.Has<Hierarchy>(kvp.Value)) continue;
                ref var h = ref archWorld_.Get<Hierarchy>(kvp.Value);
                if (h.Parent == entityId)
                    children.Add(kvp.Key);
            }

            archWorld_.Destroy(entity);
            idToEntity_.Remove(entityId);

            // Recursively despawn children
            foreach (int child in children)
            {
                Despawn(child);
            }
        }

        public int SpawnMeshEntity(int meshId, Transform transform)
        {
            var mc = new MeshComponent
            {
                _MeshId = meshId,
                _RendererEntityId = NativeBridge.CreateEntity(meshId)
            };
            var entity = archWorld_.Create(transform, mc);
            idToEntity_[entity.Id] = entity;
            return entity.Id;
        }

        public int Spawn(params object[] components)
        {
            var entity = archWorld_.Create();
            idToEntity_[entity.Id] = entity;
            foreach (object c in components)
                AddComponentBoxed(entity, c);
            return entity.Id;
        }

        public void AddComponent<T>(int entityId, T component)
        {
            if (!idToEntity_.TryGetValue(entityId, out var entity)) return;
            if (archWorld_.Has<T>(entity))
                archWorld_.Set(entity, component);
            else
                archWorld_.Add(entity, component);
        }

        /// <summary>
        /// Returns a mutable reference to a component. Entity must have the component.
        /// </summary>
        public ref T GetRef<T>(int entityId)
        {
            var entity = idToEntity_[entityId];
            return ref archWorld_.Get<T>(entity);
        }

        /// <summary>
        /// Tries to get a ref to a component. Returns true if entity has it.
        /// </summary>
        public bool TryGetRef<T>(int entityId, out bool exists)
        {
            exists = HasComponent<T>(entityId);
            return exists;
        }

        public bool HasComponent<T>(int entityId)
        {
            if (!idToEntity_.TryGetValue(entityId, out var entity)) return false;
            if (!archWorld_.IsAlive(entity)) return false;
            return archWorld_.Has<T>(entity);
        }

        public List<int> Query(params Type[] types)
        {
            var result = new List<int>();
            foreach (var kvp in idToEntity_)
            {
                if (!archWorld_.IsAlive(kvp.Value)) continue;
                bool hasAll = true;
                for (int i = 0; i < types.Length; i++)
                {
                    if (!HasComponentByType(kvp.Value, types[i]))
                    {
                        hasAll = false;
                        break;
                    }
                }
                if (hasAll) result.Add(kvp.Key);
            }
            return result;
        }

        private bool HasComponentByType(Entity entity, Type type)
        {
            // Implicit conversion from Type to ComponentType
            return archWorld_.Has(entity, (Arch.Core.ComponentType)type);
        }

        private void AddComponentBoxed(Entity entity, object component)
        {
            archWorld_.Add(entity, component);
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

            // Clean up native renderer entities and animators
            foreach (var kvp in idToEntity_)
            {
                if (!archWorld_.IsAlive(kvp.Value)) continue;
                if (archWorld_.Has<Animator>(kvp.Value))
                {
                    ref var anim = ref archWorld_.Get<Animator>(kvp.Value);
                    if (anim._AnimHandle >= 0)
                        NativeBridge.DestroyAnimator(anim._AnimHandle);
                }
                if (archWorld_.Has<MeshComponent>(kvp.Value))
                {
                    ref var mc = ref archWorld_.Get<MeshComponent>(kvp.Value);
                    if (mc._RendererEntityId >= 0)
                        NativeBridge.RemoveEntity(mc._RendererEntityId);
                }
            }

            // Destroy and recreate the Arch world
            Arch.Core.World.Destroy(archWorld_);
            archWorld_ = Arch.Core.World.Create();
            idToEntity_.Clear();
            systems_.Clear();

            // Clear all debug wireframe entities on the native side
            NativeBridge.ClearDebugEntities();

            // Clear all 8 light slots on the native side
            for (int i = 0; i < 8; i++)
                NativeBridge.ClearLight(i);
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
