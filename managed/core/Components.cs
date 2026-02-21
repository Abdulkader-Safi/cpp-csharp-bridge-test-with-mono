using System;

namespace ECS
{
    public struct Color
    {
        public float R, G, B, A;

        public Color(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }

        public Color(string hex)
        {
            if (hex.StartsWith("#")) hex = hex.Substring(1);
            R = int.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber) / 255f;
            G = int.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber) / 255f;
            B = int.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber) / 255f;
            A = hex.Length >= 8
                ? int.Parse(hex.Substring(6, 2), System.Globalization.NumberStyles.HexNumber) / 255f
                : 1f;
        }

        public static readonly Color Green = new Color(0f, 1f, 0f);
        public static readonly Color Red = new Color(1f, 0f, 0f);
        public static readonly Color Blue = new Color(0f, 0f, 1f);
        public static readonly Color Yellow = new Color(1f, 1f, 0f);
        public static readonly Color Cyan = new Color(0f, 1f, 1f);
        public static readonly Color White = new Color(1f, 1f, 1f);
    }

    public struct Vec3
    {
        public float X, Y, Z;
        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    public enum LightType { Directional = 0, Point = 1, Spot = 2 }
    public enum ShapeType { Box = 0, Sphere = 1, Capsule = 2, Cylinder = 3, Plane = 4 }
    public enum CameraMode { ThirdPerson = 0, FirstPerson = 1 }

    public struct Transform
    {
        public const double DegToRad = Math.PI / 180.0;

        public Vec3 Position;
        public Vec3 Rotation;
        public Vec3 Scale;

        public Transform()
        {
            Position = new Vec3();
            Rotation = new Vec3();
            Scale = new Vec3(1f, 1f, 1f);
        }

        // Returns a column-major 4x4 matrix (matching GLM layout)
        // Order: Scale -> RotX -> RotY -> RotZ -> Translate
        public float[] ToMatrix()
        {
            float cx = (float)Math.Cos(Rotation.X * DegToRad);
            float sx = (float)Math.Sin(Rotation.X * DegToRad);
            float cy = (float)Math.Cos(Rotation.Y * DegToRad);
            float sy = (float)Math.Sin(Rotation.Y * DegToRad);
            float cz = (float)Math.Cos(Rotation.Z * DegToRad);
            float sz = (float)Math.Sin(Rotation.Z * DegToRad);

            // Combined rotation: Rz * Ry * Rx (same order as glm::rotate chain)
            float r00 = cy * cz;
            float r01 = cz * sx * sy - cx * sz;
            float r02 = sx * sz + cx * cz * sy;

            float r10 = cy * sz;
            float r11 = cx * cz + sx * sy * sz;
            float r12 = cx * sy * sz - cz * sx;

            float r20 = -sy;
            float r21 = cy * sx;
            float r22 = cx * cy;

            // Column-major: mat[col*4 + row]
            return new float[] {
                r00 * Scale.X, r10 * Scale.X, r20 * Scale.X, 0f,  // column 0
                r01 * Scale.Y, r11 * Scale.Y, r21 * Scale.Y, 0f,  // column 1
                r02 * Scale.Z, r12 * Scale.Z, r22 * Scale.Z, 0f,  // column 2
                Position.X,    Position.Y,    Position.Z,    1f   // column 3
            };
        }

        // Column-major 4x4 matrix multiply: result = a * b
        public static float[] MultiplyMatrices(float[] a, float[] b)
        {
            float[] r = new float[16];
            for (int col = 0; col < 4; col++)
            {
                for (int row = 0; row < 4; row++)
                {
                    float sum = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        sum += a[k * 4 + row] * b[col * 4 + k];
                    }
                    r[col * 4 + row] = sum;
                }
            }
            return r;
        }
    }

    public struct Hierarchy
    {
        public int Parent;

        public Hierarchy()
        {
            Parent = -1;  // -1 = root (no parent)
        }
    }

    public struct WorldTransform
    {
        public static readonly float[] Identity = new float[] {
            1,0,0,0,  0,1,0,0,  0,0,1,0,  0,0,0,1
        };

        public float[] Matrix;

        public WorldTransform()
        {
            Matrix = new float[] {
                1,0,0,0,  0,1,0,0,  0,0,1,0,  0,0,0,1
            };
        }
    }

    public struct MeshComponent
    {
        public int _MeshId;
        public int _RendererEntityId;
        public Vec3 RenderOffset;

        public MeshComponent()
        {
            _MeshId = -1;
            _RendererEntityId = -1;
            RenderOffset = new Vec3(0f, 0f, 0f);
        }
    }

    public struct Movable
    {
        public float Speed;

        public Movable()
        {
            Speed = 90f;
        }
    }

    public struct MoveSpeedModifier
    {
        public float Multiplier;

        public MoveSpeedModifier()
        {
            Multiplier = 1f;
        }
    }

    public struct Light
    {
        public LightType Type;
        public Color LightColor;
        public float Intensity;
        public Vec3 Direction;
        public float Radius;
        public float InnerConeDeg;
        public float OuterConeDeg;
        public bool CastShadow;
        public int _LightIndex;

        public Light()
        {
            Type = LightType.Directional;
            LightColor = new Color(1f, 1f, 1f);
            Intensity = 1f;
            Direction = new Vec3(0f, -1f, 0f);
            Radius = 10f;
            InnerConeDeg = 12.5f;
            OuterConeDeg = 17.5f;
            CastShadow = false;
            _LightIndex = -1;
        }
    }

    public struct Timer
    {
        public float Duration;
        public float Elapsed;
        public bool Repeat;
        public bool Finished;
        public string Tag;

        public Timer()
        {
            Duration = 1f;
            Elapsed = 0f;
            Repeat = false;
            Finished = false;
            Tag = "";
        }
    }

    public struct Rigidbody
    {
        public uint _BodyId;
        public bool _BodyCreated;
        public JPH_MotionType MotionType;
        public float Friction;
        public float Restitution;
        public float LinearDamping;
        public float AngularDamping;
        public float GravityFactor;
        public bool LockRotation;

        public Rigidbody()
        {
            _BodyId = 0;
            _BodyCreated = false;
            MotionType = JPH_MotionType.Dynamic;
            Friction = 0.5f;
            Restitution = 0.3f;
            LinearDamping = 0.05f;
            AngularDamping = 0.05f;
            GravityFactor = 1.0f;
            LockRotation = false;
        }
    }

    public struct Collider
    {
        public ShapeType Shape;

        // Box
        public Vec3 BoxHalfExtents;
        // Sphere
        public float SphereRadius;
        // Capsule
        public float CapsuleHalfHeight;
        public float CapsuleRadius;
        // Cylinder
        public float CylinderHalfHeight;
        public float CylinderRadius;
        // Plane
        public Vec3 PlaneNormal;
        public float PlaneDistance;
        public float PlaneHalfExtent;

        // Debug wireframe color (default green)
        public Color DebugColor;

        public Collider()
        {
            Shape = ShapeType.Box;
            BoxHalfExtents = new Vec3(0.5f, 0.5f, 0.5f);
            SphereRadius = 0.5f;
            CapsuleHalfHeight = 0.5f;
            CapsuleRadius = 0.3f;
            CylinderHalfHeight = 0.5f;
            CylinderRadius = 0.5f;
            PlaneNormal = new Vec3(0f, 1f, 0f);
            PlaneDistance = 0f;
            PlaneHalfExtent = 100f;
            DebugColor = Color.Green;
        }
    }

    public struct Animator
    {
        public int _AnimHandle;    // opaque C++ handle (-1 = not yet created)
        public float Speed;
        public bool Loop;
        public bool Playing;
        public string ClipName;    // initial clip to play (set before first frame)
        public string IdleClip;
        public string MoveClip;
        public string _CurrentClipName; // tracks what C++ is playing (internal)

        public Animator()
        {
            _AnimHandle = -1;
            Speed = 1f;
            Loop = true;
            Playing = true;
            ClipName = "";
            IdleClip = "";
            MoveClip = "";
            _CurrentClipName = "";
        }
    }

    public struct Camera
    {
        public Vec3 Offset;
        public float Yaw;
        public float Pitch;
        public float Fov;
        public float LookSpeed;
        public float MouseSensitivity;
        public double _LastMouseX;
        public double _LastMouseY;
        public bool _MouseInitialized;
        public bool _WasEscPressed;

        public CameraMode Mode;
        public float EyeHeight;
        public bool _WasModeTogglePressed;
        public float MinDistance;
        public float MaxDistance;
        public float ZoomSpeed;

        public Camera()
        {
            Offset = new Vec3(0f, 0f, 3f);
            Yaw = 0f;
            Pitch = 0f;
            Fov = 45f;
            LookSpeed = 90f;
            MouseSensitivity = 0.15f;
            _LastMouseX = 0.0;
            _LastMouseY = 0.0;
            _MouseInitialized = false;
            _WasEscPressed = false;
            Mode = CameraMode.ThirdPerson;
            EyeHeight = 0.8f;
            _WasModeTogglePressed = false;
            MinDistance = 1f;
            MaxDistance = 20f;
            ZoomSpeed = 2f;
        }
    }
}
