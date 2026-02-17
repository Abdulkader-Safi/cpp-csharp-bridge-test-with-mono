using System;
using System.Collections.Generic;

namespace ECS
{
    public class PhysicsWorld
    {
        public static readonly PhysicsWorld Instance = new PhysicsWorld();

        const uint OBJ_LAYER_NON_MOVING = 0;
        const uint OBJ_LAYER_MOVING = 1;
        const uint NUM_OBJ_LAYERS = 2;
        const byte BP_LAYER_NON_MOVING = 0;
        const byte BP_LAYER_MOVING = 1;
        const uint NUM_BP_LAYERS = 2;

        const float FIXED_TIMESTEP = 1f / 60f;
        const int MAX_STEPS_PER_FRAME = 4;
        const int ALLOWED_DOFS_TRANSLATION_ONLY = 7; // X|Y|Z

        IntPtr jobSystem_;
        IntPtr physicsSystem_;
        IntPtr bodyInterface_;
        IntPtr objectLayerPairFilter_;
        IntPtr broadPhaseLayerInterface_;
        IntPtr objectVsBroadPhaseLayerFilter_;
        bool initialized_;
        float accumulator_;

        readonly Dictionary<int, uint> entityToBody_ = new Dictionary<int, uint>();
        readonly Dictionary<int, IntPtr> entityToShape_ = new Dictionary<int, IntPtr>();
        static readonly bool isRunningOnMono_ = Type.GetType("Mono.Runtime") != null;

        PhysicsWorld() { }

        public void Init()
        {
            if (initialized_) return;

            if (!PhysicsBridge.JPH_Init())
            {
                Console.WriteLine("[PhysicsWorld] JPH_Init failed");
                return;
            }

            var jobConfig = new JobSystemThreadPoolConfig
            {
                maxJobs = 2048,
                maxBarriers = 8,
                numThreads = -1
            };
            jobSystem_ = PhysicsBridge.JPH_JobSystemThreadPool_Create(ref jobConfig);

            // Collision layers: MOVING objects collide with everything, NON_MOVING only with MOVING
            objectLayerPairFilter_ = PhysicsBridge.JPH_ObjectLayerPairFilterTable_Create(NUM_OBJ_LAYERS);
            PhysicsBridge.JPH_ObjectLayerPairFilterTable_EnableCollision(objectLayerPairFilter_, OBJ_LAYER_NON_MOVING, OBJ_LAYER_MOVING);
            PhysicsBridge.JPH_ObjectLayerPairFilterTable_EnableCollision(objectLayerPairFilter_, OBJ_LAYER_MOVING, OBJ_LAYER_MOVING);

            broadPhaseLayerInterface_ = PhysicsBridge.JPH_BroadPhaseLayerInterfaceTable_Create(NUM_OBJ_LAYERS, NUM_BP_LAYERS);
            PhysicsBridge.JPH_BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer(broadPhaseLayerInterface_, OBJ_LAYER_NON_MOVING, BP_LAYER_NON_MOVING);
            PhysicsBridge.JPH_BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer(broadPhaseLayerInterface_, OBJ_LAYER_MOVING, BP_LAYER_MOVING);

            objectVsBroadPhaseLayerFilter_ = PhysicsBridge.JPH_ObjectVsBroadPhaseLayerFilterTable_Create(
                broadPhaseLayerInterface_, NUM_BP_LAYERS, objectLayerPairFilter_, NUM_OBJ_LAYERS);

            var settings = new JPH_PhysicsSystemSettings
            {
                maxBodies = 4096,
                numBodyMutexes = 0,
                maxBodyPairs = 4096,
                maxContactConstraints = 4096,
                _padding = 0,
                broadPhaseLayerInterface = broadPhaseLayerInterface_,
                objectLayerPairFilter = objectLayerPairFilter_,
                objectVsBroadPhaseLayerFilter = objectVsBroadPhaseLayerFilter_
            };
            physicsSystem_ = PhysicsBridge.JPH_PhysicsSystem_Create(ref settings);

            var gravity = new JPH_Vec3(0f, -9.81f, 0f);
            PhysicsBridge.JPH_PhysicsSystem_SetGravity(physicsSystem_, ref gravity);

            bodyInterface_ = PhysicsBridge.JPH_PhysicsSystem_GetBodyInterface(physicsSystem_);

            accumulator_ = 0f;
            initialized_ = true;
            Console.WriteLine("[PhysicsWorld] Initialized");
        }

        public void Step(float frameDeltaTime)
        {
            if (!initialized_) return;

            accumulator_ += frameDeltaTime;
            int steps = 0;
            while (accumulator_ >= FIXED_TIMESTEP && steps < MAX_STEPS_PER_FRAME)
            {
                PhysicsBridge.JPH_PhysicsSystem_Update(physicsSystem_, FIXED_TIMESTEP, 1, jobSystem_);
                accumulator_ -= FIXED_TIMESTEP;
                steps++;
            }
            if (accumulator_ > FIXED_TIMESTEP * MAX_STEPS_PER_FRAME)
                accumulator_ = 0f;
        }

        public float GetInterpolationAlpha()
        {
            if (!initialized_ || FIXED_TIMESTEP <= 0f)
                return 1f;

            float alpha = accumulator_ / FIXED_TIMESTEP;
            if (alpha < 0f) return 0f;
            if (alpha > 1f) return 1f;
            return alpha;
        }

        public bool TryCreateBody(int entityId, IntPtr shape, float posX, float posY, float posZ,
                                  JPH_Quat rotation, JPH_MotionType motionType,
                                  float friction, float restitution, float linearDamping,
                                  float angularDamping, float gravityFactor, bool lockRotation,
                                  out uint bodyId)
        {
            bodyId = 0;
            if (!initialized_ || shape == IntPtr.Zero || bodyInterface_ == IntPtr.Zero) return false;

            uint objLayer = (motionType == JPH_MotionType.Static) ? OBJ_LAYER_NON_MOVING : OBJ_LAYER_MOVING;
            var pos = new JPH_RVec3(posX, posY, posZ);
            IntPtr bodySettings = IntPtr.Zero;
            try
            {
                bodySettings = PhysicsBridge.JPH_BodyCreationSettings_Create3(
                    shape, ref pos, ref rotation, (int)motionType, objLayer);
                if (bodySettings == IntPtr.Zero) return false;

                PhysicsBridge.JPH_BodyCreationSettings_SetFriction(bodySettings, friction);
                PhysicsBridge.JPH_BodyCreationSettings_SetRestitution(bodySettings, restitution);
                PhysicsBridge.JPH_BodyCreationSettings_SetLinearDamping(bodySettings, linearDamping);
                PhysicsBridge.JPH_BodyCreationSettings_SetAngularDamping(bodySettings, angularDamping);
                PhysicsBridge.JPH_BodyCreationSettings_SetGravityFactor(bodySettings, gravityFactor);
                if (lockRotation)
                    PhysicsBridge.JPH_BodyCreationSettings_SetAllowedDOFs(bodySettings, ALLOWED_DOFS_TRANSLATION_ONLY);

                uint createdBodyId = PhysicsBridge.JPH_BodyInterface_CreateAndAddBody(
                    bodyInterface_, bodySettings, (int)JPH_Activation.Activate);
                if (createdBodyId == uint.MaxValue) return false;
                if (!isRunningOnMono_ &&
                    !PhysicsBridge.JPH_BodyInterface_IsAdded(bodyInterface_, createdBodyId))
                    return false;

                entityToBody_[entityId] = createdBodyId;
                entityToShape_[entityId] = shape;
                bodyId = createdBodyId;
                return true;
            }
            finally
            {
                if (bodySettings != IntPtr.Zero)
                    PhysicsBridge.JPH_BodyCreationSettings_Destroy(bodySettings);
            }
        }

        public uint CreateBody(int entityId, IntPtr shape, float posX, float posY, float posZ,
                               JPH_Quat rotation, JPH_MotionType motionType,
                               float friction, float restitution, float linearDamping,
                               float angularDamping, float gravityFactor)
        {
            uint bodyId;
            return TryCreateBody(entityId, shape, posX, posY, posZ, rotation, motionType,
                friction, restitution, linearDamping, angularDamping, gravityFactor, false, out bodyId)
                ? bodyId
                : 0;
        }

        public void RemoveBody(int entityId)
        {
            if (!initialized_) return;
            uint bodyId;
            if (!entityToBody_.TryGetValue(entityId, out bodyId)) return;

            PhysicsBridge.JPH_BodyInterface_RemoveBody(bodyInterface_, bodyId);
            PhysicsBridge.JPH_BodyInterface_DestroyBody(bodyInterface_, bodyId);
            entityToBody_.Remove(entityId);

            IntPtr shape;
            if (entityToShape_.TryGetValue(entityId, out shape))
            {
                PhysicsBridge.JPH_Shape_Destroy(shape);
                entityToShape_.Remove(entityId);
            }
        }

        public void RemoveAllBodies()
        {
            if (!initialized_) return;

            foreach (var kvp in entityToBody_)
            {
                PhysicsBridge.JPH_BodyInterface_RemoveBody(bodyInterface_, kvp.Value);
                PhysicsBridge.JPH_BodyInterface_DestroyBody(bodyInterface_, kvp.Value);
            }
            entityToBody_.Clear();

            foreach (var kvp in entityToShape_)
            {
                PhysicsBridge.JPH_Shape_Destroy(kvp.Value);
            }
            entityToShape_.Clear();
        }

        public void SetBodyPosition(int entityId, float x, float y, float z)
        {
            if (!initialized_) return;
            uint bodyId;
            if (!entityToBody_.TryGetValue(entityId, out bodyId)) return;
            var pos = new JPH_RVec3(x, y, z);
            PhysicsBridge.JPH_BodyInterface_SetPosition(bodyInterface_, bodyId, ref pos, (int)JPH_Activation.Activate);
        }

        public void MoveKinematic(int entityId, float x, float y, float z, float deltaTime)
        {
            if (!initialized_) return;
            uint bodyId;
            if (!entityToBody_.TryGetValue(entityId, out bodyId)) return;
            var target = new JPH_RVec3(x, y, z);
            var rot = JPH_Quat.Identity;
            PhysicsBridge.JPH_BodyInterface_MoveKinematic(bodyInterface_, bodyId, ref target, ref rot, deltaTime);
        }

        public void GetBodyPosition(uint bodyId, out float x, out float y, out float z)
        {
            JPH_RVec3 pos;
            PhysicsBridge.JPH_BodyInterface_GetPosition(bodyInterface_, bodyId, out pos);
            x = (float)pos.x;
            y = (float)pos.y;
            z = (float)pos.z;
        }

        public void GetBodyRotation(uint bodyId, out JPH_Quat rotation)
        {
            PhysicsBridge.JPH_BodyInterface_GetRotation(bodyInterface_, bodyId, out rotation);
        }

        public bool IsBodyActive(uint bodyId)
        {
            if (!initialized_) return false;
            return PhysicsBridge.JPH_BodyInterface_IsActive(bodyInterface_, bodyId);
        }

        public void ActivateBody(int entityId)
        {
            if (!initialized_) return;
            uint bodyId;
            if (!entityToBody_.TryGetValue(entityId, out bodyId)) return;
            PhysicsBridge.JPH_BodyInterface_ActivateBody(bodyInterface_, bodyId);
        }

        public void SetLinearVelocity(int entityId, float x, float y, float z)
        {
            if (!initialized_) return;
            uint bodyId;
            if (!entityToBody_.TryGetValue(entityId, out bodyId)) return;
            PhysicsBridge.JPH_BodyInterface_ActivateBody(bodyInterface_, bodyId);
            var vel = new JPH_Vec3(x, y, z);
            PhysicsBridge.JPH_BodyInterface_SetLinearVelocity(bodyInterface_, bodyId, ref vel);
        }

        public void GetLinearVelocity(int entityId, out float x, out float y, out float z)
        {
            x = 0f; y = 0f; z = 0f;
            if (!initialized_) return;
            uint bodyId;
            if (!entityToBody_.TryGetValue(entityId, out bodyId)) return;
            JPH_Vec3 vel;
            PhysicsBridge.JPH_BodyInterface_GetLinearVelocity(bodyInterface_, bodyId, out vel);
            x = vel.x; y = vel.y; z = vel.z;
        }

        public void AddImpulse(int entityId, float x, float y, float z)
        {
            if (!initialized_) return;
            uint bodyId;
            if (!entityToBody_.TryGetValue(entityId, out bodyId)) return;
            PhysicsBridge.JPH_BodyInterface_ActivateBody(bodyInterface_, bodyId);
            var impulse = new JPH_Vec3(x, y, z);
            PhysicsBridge.JPH_BodyInterface_AddImpulse(bodyInterface_, bodyId, ref impulse);
        }

        public void SetAngularVelocity(int entityId, float x, float y, float z)
        {
            if (!initialized_) return;
            uint bodyId;
            if (!entityToBody_.TryGetValue(entityId, out bodyId)) return;
            var vel = new JPH_Vec3(x, y, z);
            PhysicsBridge.JPH_BodyInterface_SetAngularVelocity(bodyInterface_, bodyId, ref vel);
        }

        public void OptimizeBroadPhase()
        {
            if (!initialized_) return;
            PhysicsBridge.JPH_PhysicsSystem_OptimizeBroadPhase(physicsSystem_);
        }

        public void Shutdown()
        {
            if (!initialized_) return;

            RemoveAllBodies();

            if (physicsSystem_ != IntPtr.Zero)
            {
                PhysicsBridge.JPH_PhysicsSystem_Destroy(physicsSystem_);
                physicsSystem_ = IntPtr.Zero;
            }
            if (jobSystem_ != IntPtr.Zero)
            {
                PhysicsBridge.JPH_JobSystem_Destroy(jobSystem_);
                jobSystem_ = IntPtr.Zero;
            }

            PhysicsBridge.JPH_Shutdown();

            bodyInterface_ = IntPtr.Zero;
            objectLayerPairFilter_ = IntPtr.Zero;
            broadPhaseLayerInterface_ = IntPtr.Zero;
            objectVsBroadPhaseLayerFilter_ = IntPtr.Zero;

            initialized_ = false;
            Console.WriteLine("[PhysicsWorld] Shut down");
        }
    }
}
