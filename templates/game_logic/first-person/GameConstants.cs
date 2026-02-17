namespace ECS
{
    public static class GameConstants
    {
        public static bool Debug = true;

        public static float FreeCamSensitivity = 0.15f;
        public static float FreeCamSpeed = 8f;

        public static bool CameraSmoothEnabled = true;
        public const float CameraPositionSharpness = 12f;
        public const float CameraTargetSharpness = 14f;
        public const float CameraSnapDistance = 6f;

        public const float PlayerMoveSpeed = 7.5f;
        public const float PlayerJumpVelocity = 6.0f;

        public const int ShadowMapSize = 4096;
        public const int KEY_F3 = 292;
    }
}
