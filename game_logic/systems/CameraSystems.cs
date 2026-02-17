using System;
using System.Collections.Generic;

namespace ECS
{
    public static partial class Systems
    {
        const float MAX_PITCH = 89f;
        const float MIN_SHARPNESS = 0.0001f;

        sealed class CameraSmoothingState
        {
            public bool Initialized;
            public float EyeX, EyeY, EyeZ;
            public float TargetX, TargetY, TargetZ;
        }

        static readonly Dictionary<int, CameraSmoothingState> cameraSmoothingStates_ =
            new Dictionary<int, CameraSmoothingState>();
        static readonly List<int> staleCameraStateKeys_ = new List<int>();

        private static float ClampPitch(float pitch)
        {
            if (pitch > MAX_PITCH) return MAX_PITCH;
            if (pitch < -MAX_PITCH) return -MAX_PITCH;
            return pitch;
        }

        private static float Lerp(float from, float to, float alpha)
        {
            return from + (to - from) * alpha;
        }

        private static float Distance(float ax, float ay, float az, float bx, float by, float bz)
        {
            float dx = ax - bx;
            float dy = ay - by;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static float ComputeDampingAlpha(float sharpness, float dt)
        {
            if (dt <= 0f) return 1f;
            if (sharpness < MIN_SHARPNESS) return 1f;
            return 1f - (float)Math.Exp(-sharpness * dt);
        }

        private static void RemoveStaleCameraStates(World world)
        {
            staleCameraStateKeys_.Clear();
            foreach (var kvp in cameraSmoothingStates_)
            {
                if (!world.IsAlive(kvp.Key))
                    staleCameraStateKeys_.Add(kvp.Key);
            }

            foreach (int entityId in staleCameraStateKeys_)
                cameraSmoothingStates_.Remove(entityId);
        }

        private static void ApplyCameraSmoothing(
            World world, int entityId, Camera cam,
            float rawEyeX, float rawEyeY, float rawEyeZ,
            float rawTargetX, float rawTargetY, float rawTargetZ,
            out float eyeX, out float eyeY, out float eyeZ,
            out float targetX, out float targetY, out float targetZ)
        {
            CameraSmoothingState state;
            if (!cameraSmoothingStates_.TryGetValue(entityId, out state))
            {
                state = new CameraSmoothingState();
                cameraSmoothingStates_[entityId] = state;
            }

            if (!GameConstants.CameraSmoothEnabled)
            {
                state.Initialized = true;
                state.EyeX = rawEyeX;
                state.EyeY = rawEyeY;
                state.EyeZ = rawEyeZ;
                state.TargetX = rawTargetX;
                state.TargetY = rawTargetY;
                state.TargetZ = rawTargetZ;

                eyeX = rawEyeX;
                eyeY = rawEyeY;
                eyeZ = rawEyeZ;
                targetX = rawTargetX;
                targetY = rawTargetY;
                targetZ = rawTargetZ;
                return;
            }

            if (!state.Initialized)
            {
                state.Initialized = true;
                state.EyeX = rawEyeX;
                state.EyeY = rawEyeY;
                state.EyeZ = rawEyeZ;
                state.TargetX = rawTargetX;
                state.TargetY = rawTargetY;
                state.TargetZ = rawTargetZ;

                eyeX = rawEyeX;
                eyeY = rawEyeY;
                eyeZ = rawEyeZ;
                targetX = rawTargetX;
                targetY = rawTargetY;
                targetZ = rawTargetZ;
                return;
            }

            float snapDistance = GameConstants.CameraSnapDistance;
            if (snapDistance > 0f &&
                Distance(state.EyeX, state.EyeY, state.EyeZ, rawEyeX, rawEyeY, rawEyeZ) > snapDistance)
            {
                state.EyeX = rawEyeX;
                state.EyeY = rawEyeY;
                state.EyeZ = rawEyeZ;
                state.TargetX = rawTargetX;
                state.TargetY = rawTargetY;
                state.TargetZ = rawTargetZ;
            }
            else
            {
                float posAlpha = ComputeDampingAlpha(GameConstants.CameraPositionSharpness, world.DeltaTime);
                float targetAlpha = ComputeDampingAlpha(GameConstants.CameraTargetSharpness, world.DeltaTime);

                state.EyeX = Lerp(state.EyeX, rawEyeX, posAlpha);
                state.EyeY = Lerp(state.EyeY, rawEyeY, posAlpha);
                state.EyeZ = Lerp(state.EyeZ, rawEyeZ, posAlpha);

                state.TargetX = Lerp(state.TargetX, rawTargetX, targetAlpha);
                state.TargetY = Lerp(state.TargetY, rawTargetY, targetAlpha);
                state.TargetZ = Lerp(state.TargetZ, rawTargetZ, targetAlpha);
            }

            eyeX = state.EyeX;
            eyeY = state.EyeY;
            eyeZ = state.EyeZ;

            float dirX = state.TargetX - state.EyeX;
            float dirY = state.TargetY - state.EyeY;
            float dirZ = state.TargetZ - state.EyeZ;
            float dirLenSq = dirX * dirX + dirY * dirY + dirZ * dirZ;
            if (dirLenSq < 0.000001f)
            {
                dirX = rawTargetX - rawEyeX;
                dirY = rawTargetY - rawEyeY;
                dirZ = rawTargetZ - rawEyeZ;
                dirLenSq = dirX * dirX + dirY * dirY + dirZ * dirZ;
            }

            if (dirLenSq < 0.000001f)
            {
                targetX = state.TargetX;
                targetY = state.TargetY;
                targetZ = state.TargetZ;
                return;
            }

            float invLen = 1f / (float)Math.Sqrt(dirLenSq);
            dirX *= invLen;
            dirY *= invLen;
            dirZ *= invLen;

            targetX = eyeX + dirX;
            targetY = eyeY + dirY;
            targetZ = eyeZ + dirZ;
        }

        public static void FreeCameraSystem(World world)
        {
            // Key 0: activate free camera (edge-detected)
            bool key0 = NativeBridge.IsKeyPressed(NativeBridge.KEY_0);
            if (key0 && !FreeCameraState.WasKey0Pressed && GameConstants.Debug)
            {
                FreeCameraState.IsActive = true;
                FreeCameraState.MouseInitialized = false;
            }
            FreeCameraState.WasKey0Pressed = key0;

            // Key 1: deactivate free camera (edge-detected)
            bool key1 = NativeBridge.IsKeyPressed(NativeBridge.KEY_1);
            if (key1 && !FreeCameraState.WasKey1Pressed)
            {
                if (FreeCameraState.IsActive)
                {
                    FreeCameraState.IsActive = false;
                    // Reset entity camera mouse state to avoid delta jump on switch back
                    List<int> camEntities = world.Query(typeof(Camera));
                    foreach (int e in camEntities)
                    {
                        var cam = world.GetComponent<Camera>(e);
                        cam._MouseInitialized = false;
                    }
                    NativeBridge.ResetScrollOffset();
                }
            }
            FreeCameraState.WasKey1Pressed = key1;

            if (!FreeCameraState.IsActive) return;

            float dt = world.DeltaTime;

            // ESC toggle cursor lock (edge-detected, reuse entity camera's _WasEscPressed for state)
            bool escPressed = NativeBridge.IsKeyPressed(NativeBridge.KEY_ESCAPE);
            List<int> cameraEntities = world.Query(typeof(Camera));
            foreach (int e in cameraEntities)
            {
                var cam = world.GetComponent<Camera>(e);
                if (escPressed && !cam._WasEscPressed)
                {
                    bool locked = NativeBridge.IsCursorLocked();
                    NativeBridge.SetCursorLocked(!locked);
                    FreeCameraState.MouseInitialized = false;
                }
                cam._WasEscPressed = escPressed;
            }

            // Mouse look when cursor is locked
            if (NativeBridge.IsCursorLocked())
            {
                double mx, my;
                NativeBridge.GetCursorPos(out mx, out my);

                if (!FreeCameraState.MouseInitialized)
                {
                    FreeCameraState.LastMouseX = mx;
                    FreeCameraState.LastMouseY = my;
                    FreeCameraState.MouseInitialized = true;
                }
                else
                {
                    double dx = mx - FreeCameraState.LastMouseX;
                    double dy = my - FreeCameraState.LastMouseY;
                    FreeCameraState.Yaw += (float)dx * GameConstants.FreeCamSensitivity;
                    FreeCameraState.Pitch -= (float)dy * GameConstants.FreeCamSensitivity;
                }

                FreeCameraState.LastMouseX = mx;
                FreeCameraState.LastMouseY = my;
            }

            FreeCameraState.Pitch = ClampPitch(FreeCameraState.Pitch);

            double yawRad = FreeCameraState.Yaw * Transform.DegToRad;
            double pitchRad = FreeCameraState.Pitch * Transform.DegToRad;

            // Forward and right vectors from yaw/pitch (yaw=0 faces -Z)
            float fwdX = (float)(Math.Cos(pitchRad) * Math.Sin(yawRad));
            float fwdY = (float)Math.Sin(pitchRad);
            float fwdZ = -(float)(Math.Cos(pitchRad) * Math.Cos(yawRad));

            // Right vector (perpendicular to forward on XZ plane)
            float rightX = (float)Math.Cos(yawRad);
            float rightZ = (float)Math.Sin(yawRad);

            float speed = GameConstants.FreeCamSpeed * dt;

            // WASD movement
            if (NativeBridge.IsKeyPressed(NativeBridge.KEY_W))
            {
                FreeCameraState.Position.X += fwdX * speed;
                FreeCameraState.Position.Y += fwdY * speed;
                FreeCameraState.Position.Z += fwdZ * speed;
            }
            if (NativeBridge.IsKeyPressed(NativeBridge.KEY_S))
            {
                FreeCameraState.Position.X -= fwdX * speed;
                FreeCameraState.Position.Y -= fwdY * speed;
                FreeCameraState.Position.Z -= fwdZ * speed;
            }
            if (NativeBridge.IsKeyPressed(NativeBridge.KEY_A))
            {
                FreeCameraState.Position.X -= rightX * speed;
                FreeCameraState.Position.Z -= rightZ * speed;
            }
            if (NativeBridge.IsKeyPressed(NativeBridge.KEY_D))
            {
                FreeCameraState.Position.X += rightX * speed;
                FreeCameraState.Position.Z += rightZ * speed;
            }

            // Q down, E up
            if (NativeBridge.IsKeyPressed(NativeBridge.KEY_Q))
                FreeCameraState.Position.Y -= speed;
            if (NativeBridge.IsKeyPressed(NativeBridge.KEY_E))
                FreeCameraState.Position.Y += speed;

            // Set camera: look-at = position + forward direction
            NativeBridge.SetCamera(
                FreeCameraState.Position.X, FreeCameraState.Position.Y, FreeCameraState.Position.Z,
                FreeCameraState.Position.X + fwdX, FreeCameraState.Position.Y + fwdY, FreeCameraState.Position.Z + fwdZ,
                0f, 1f, 0f, FreeCameraState.Fov);
        }

        public static void CameraFollowSystem(World world)
        {
            RemoveStaleCameraStates(world);
            if (FreeCameraState.IsActive) return;

            List<int> entities = world.Query(typeof(Camera), typeof(Transform));
            foreach (int e in entities)
            {
                var cam = world.GetComponent<Camera>(e);
                var tr = world.GetComponent<Transform>(e);

                // ESC toggle cursor lock (edge-detected)
                bool escPressed = NativeBridge.IsKeyPressed(NativeBridge.KEY_ESCAPE);
                if (escPressed && !cam._WasEscPressed)
                {
                    bool locked = NativeBridge.IsCursorLocked();
                    NativeBridge.SetCursorLocked(!locked);
                    cam._MouseInitialized = false;
                }
                cam._WasEscPressed = escPressed;

                // TAB toggle camera mode (edge-detected)
                // bool tabPressed = NativeBridge.IsKeyPressed(NativeBridge.KEY_TAB);
                // if (tabPressed && !cam._WasModeTogglePressed)
                // {
                //     cam.Mode = (cam.Mode == CameraMode.ThirdPerson) ? CameraMode.FirstPerson : CameraMode.ThirdPerson;
                // }
                // cam._WasModeTogglePressed = tabPressed;

                // Mouse look when cursor is locked
                if (NativeBridge.IsCursorLocked())
                {
                    double mx, my;
                    NativeBridge.GetCursorPos(out mx, out my);

                    if (!cam._MouseInitialized)
                    {
                        cam._LastMouseX = mx;
                        cam._LastMouseY = my;
                        cam._MouseInitialized = true;
                    }
                    else
                    {
                        double dx = mx - cam._LastMouseX;
                        double dy = my - cam._LastMouseY;
                        cam.Yaw -= (float)dx * cam.MouseSensitivity;
                        cam.Pitch += (float)dy * cam.MouseSensitivity;
                    }

                    cam._LastMouseX = mx;
                    cam._LastMouseY = my;
                }

                // Q/E orbit yaw, R/F orbit pitch (always works)
                float lookStep = cam.LookSpeed * world.DeltaTime;
                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_Q))
                    cam.Yaw -= lookStep;
                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_E))
                    cam.Yaw += lookStep;
                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_R))
                    cam.Pitch += lookStep;
                if (NativeBridge.IsKeyPressed(NativeBridge.KEY_F))
                    cam.Pitch -= lookStep;

                cam.Pitch = ClampPitch(cam.Pitch);

                double yawRad = cam.Yaw * Transform.DegToRad;
                double pitchRad = cam.Pitch * Transform.DegToRad;

                if (cam.Mode == CameraMode.FirstPerson)
                {
                    // First-person: eye at entity position + eye height, look in yaw/pitch direction
                    float rawEyeX = tr.Position.X;
                    float rawEyeY = tr.Position.Y + cam.EyeHeight;
                    float rawEyeZ = tr.Position.Z;

                    float dirX = (float)(Math.Cos(pitchRad) * Math.Sin(yawRad));
                    float dirY = (float)Math.Sin(pitchRad);
                    float dirZ = (float)(Math.Cos(pitchRad) * Math.Cos(yawRad));

                    float eyeX, eyeY, eyeZ;
                    float targetX, targetY, targetZ;
                    ApplyCameraSmoothing(world, e, cam,
                                         rawEyeX, rawEyeY, rawEyeZ,
                                         rawEyeX + dirX, rawEyeY + dirY, rawEyeZ + dirZ,
                                         out eyeX, out eyeY, out eyeZ,
                                         out targetX, out targetY, out targetZ);

                    NativeBridge.SetCamera(eyeX, eyeY, eyeZ,
                                           targetX, targetY, targetZ,
                                           0f, 1f, 0f, cam.Fov);
                }
                else
                {
                    // Third-person orbit: scroll wheel zooms
                    float scrollX, scrollY;
                    NativeBridge.GetScrollOffset(out scrollX, out scrollY);
                    NativeBridge.ResetScrollOffset();

                    float dist = (float)Math.Sqrt(cam.Offset.X * cam.Offset.X +
                                                   cam.Offset.Y * cam.Offset.Y +
                                                   cam.Offset.Z * cam.Offset.Z);
                    dist -= scrollY * cam.ZoomSpeed;
                    if (dist < cam.MinDistance) dist = cam.MinDistance;
                    if (dist > cam.MaxDistance) dist = cam.MaxDistance;

                    // Store back into offset (along Z for simplicity)
                    cam.Offset.X = 0f;
                    cam.Offset.Y = 0f;
                    cam.Offset.Z = dist;

                    float rawEyeX = tr.Position.X + dist * (float)(Math.Cos(pitchRad) * Math.Sin(yawRad));
                    float rawEyeY = tr.Position.Y + dist * (float)Math.Sin(pitchRad);
                    float rawEyeZ = tr.Position.Z + dist * (float)(Math.Cos(pitchRad) * Math.Cos(yawRad));

                    float eyeX, eyeY, eyeZ;
                    float targetX, targetY, targetZ;
                    ApplyCameraSmoothing(world, e, cam,
                                         rawEyeX, rawEyeY, rawEyeZ,
                                         tr.Position.X, tr.Position.Y, tr.Position.Z,
                                         out eyeX, out eyeY, out eyeZ,
                                         out targetX, out targetY, out targetZ);

                    NativeBridge.SetCamera(eyeX, eyeY, eyeZ,
                                           targetX, targetY, targetZ,
                                           0f, 1f, 0f, cam.Fov);
                }
            }
        }
    }
}
