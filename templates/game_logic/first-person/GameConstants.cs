namespace ECS
{
    public static class GameConstants
    {
        public static bool Debug = false;

        public static float FreeCamSensitivity = 0.15f;
        public static float FreeCamSpeed = 8f;

        public static bool CameraSmoothEnabled = true;
        public const float CameraPositionSharpness = 9f;
        public const float CameraTargetSharpness = 11f;
        public const float CameraSnapDistance = 0f;
        public const bool CameraSmoothingTrace = false;
        public const int CameraSmoothingTraceEveryNFrames = 60;

        public const float PlayerMoveSpeed = 7.5f;
        public const float PlayerJumpVelocity = 6.0f;
        public const float PlayerTurnSpeedDegPerSec = 540f;

        public const int ShadowMapSize = 4096;
        public const int KEY_F3 = 292;
    }
}
