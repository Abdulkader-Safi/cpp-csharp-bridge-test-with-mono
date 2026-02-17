namespace ECS
{
    public static class GameConstants
    {
        public static bool Debug = false;
        public static float FreeCamSensitivity = 0.15f;
        public static float FreeCamSpeed = 5f;

        public static bool CameraSmoothEnabled = true;
        public const float CameraPositionSharpness = 9f;
        public const float CameraTargetSharpness = 11f;
        public const float CameraSnapDistance = 0f;

        public const int ShadowMapSize = 4096;

        public const int KEY_F3 = 292;

        public const int movSpeed = 2;

        public const float PlayerMoveSpeed = 5f;
        public const float PlayerJumpVelocity = 6.5f;
        public const float PlayerTurnSpeedDegPerSec = 540f;
    }
}
