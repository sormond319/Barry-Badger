using UnityEngine;

// What an enemy can see, plus a visible cone so the player knows where not to stand.
// Reusable: guards use it now, security cameras can use it later (set Facing from a sweep).
//
// The cone is drawn as a mesh shaped like a fan: one ray per slice, each ray cut short where
// it hits a wall, so the cone visibly stops at walls instead of passing through them.
public class VisionCone : MonoBehaviour
{
    [SerializeField] private float range = 6f;                      // How far the enemy can see
    [SerializeField, Range(1f, 360f)] private float angle = 90f;     // Full width of the cone in degrees
    [SerializeField] private Vector2 eyeOffset = Vector2.zero;       // Where the eyes are, relative to the pivot
    [SerializeField] private LayerMask obstacleMask = ~0;            // Layers that can block sight (~0 = all)


    [Header("Visible cone")]
    [SerializeField] private bool showCone = true;
    [SerializeField] private int rayCount = 30;                      // More rays = smoother edge against walls
    [SerializeField] private Material coneMaterial;                  // Optional; a plain unlit material is made if empty
    [SerializeField] private int sortingOrderOffset = -1;            // Draw just under the enemy's sprite

    // Which way the enemy is looking. Set every frame by whatever controls the enemy.
    public Vector2 Facing { get; set; } = Vector2.down;

    // Tint of the visible cone (the AI changes it with its state: calm / suspicious / alert)
    public Color ConeColor { get; set; } = new Color(1f, 1f, 0.4f, 0.25f);

    public Vector2 EyePosition => (Vector2)transform.position + eyeOffset;

    public float Range => range;
    public float Angle => angle;

    private Mesh mesh;
    private Transform coneTransform;
    private Vector3[] vertices;
    private Color[] colors;

    private void Awake()
    {
        if (showCone)
        {
            CreateConeObject();
        }
    }

    // The cone mesh is on its own child object, so disabling this component wouldn't hide it.
    // Show/hide the child along with the component (e.g. a guard's cone vanishes when it dies).
    private void OnEnable()
    {
        if (coneTransform != null)
        {
            coneTransform.gameObject.SetActive(true);
        }
    }

    private void OnDisable()
    {
        if (coneTransform != null)
        {
            coneTransform.gameObject.SetActive(false);
        }
    }

    // True if 'point' is within range, inside the cone's angle, and not behind a wall
    public bool CanSee(Vector2 point)
    {
        Vector2 eye = EyePosition;
        Vector2 toPoint = point - eye;
        float distance = toPoint.magnitude;

        if (distance > range)
        {
            return false;
        }

        // Vector2.Angle gives the angle between two directions (0-180), so compare to half the cone
        if (distance > 0.01f && Vector2.Angle(Facing, toPoint) > angle * 0.5f)
        {
            return false;
        }

        return Obstacles.HasLineOfSight(eye, point, obstacleMask, transform);
    }

    // True if 'point' is within 'radius' in any direction (ignores the cone's angle) and not
    // behind a wall. Used for "the guard notices you standing right next to it".
    public bool CanSeeNearby(Vector2 point, float radius)
    {
        Vector2 eye = EyePosition;
        if ((point - eye).sqrMagnitude > radius * radius)   // Squared to skip a square root
        {
            return false;
        }
        return Obstacles.HasLineOfSight(eye, point, obstacleMask, transform);
    }

    // A MeshRenderer can't share a GameObject with the enemy's SpriteRenderer (one renderer per
    // object), so the cone lives on a child object created at runtime
    private void CreateConeObject()
    {
        GameObject coneObject = new GameObject("VisionConeMesh");
        coneTransform = coneObject.transform;
        coneTransform.SetParent(transform, false);

        MeshFilter meshFilter = coneObject.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = coneObject.AddComponent<MeshRenderer>();

        if (coneMaterial == null)
        {
            // Sprite shaders multiply by vertex color, which is how the cone gets its tint.
            // Note: Shader.Find only works in a build if the shader is included in it; if the cone
            // is missing in a build, create a material with this shader and assign it above.
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }
            coneMaterial = new Material(shader);
        }
        meshRenderer.sharedMaterial = coneMaterial;

        // Use the same sorting layer as the enemy's sprite so the cone draws above the floor.
        // InParent also checks this object first, then its parents: a security camera's cone
        // lives on a child object (the lens), and the sprite to match is on the camera's root.
        SpriteRenderer sprite = GetComponentInParent<SpriteRenderer>();
        if (sprite != null)
        {
            meshRenderer.sortingLayerID = sprite.sortingLayerID;
            meshRenderer.sortingOrder = sprite.sortingOrder + sortingOrderOffset;
        }

        // Vertex 0 is the eye; vertices 1..rayCount+1 are the ends of each ray
        vertices = new Vector3[rayCount + 2];
        colors = new Color[rayCount + 2];
        int[] triangles = new int[rayCount * 3];
        for (int i = 0; i < rayCount; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 1;
            triangles[i * 3 + 2] = i + 2;
        }

        mesh = new Mesh();
        mesh.name = "VisionCone";
        mesh.MarkDynamic();     // Hint to Unity that we'll rewrite the vertices every frame
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        meshFilter.sharedMesh = mesh;
    }

    // LateUpdate runs after every Update, so the AI has already set Facing for this frame
    private void LateUpdate()
    {
        if (mesh == null)
        {
            return;
        }

        Vector2 eye = EyePosition;
        float facingAngle = Mathf.Atan2(Facing.y, Facing.x) * Mathf.Rad2Deg;
        float startAngle = facingAngle - angle * 0.5f;
        float step = angle / rayCount;

        // Mesh vertices are in the cone object's local space, so convert from world positions
        vertices[0] = coneTransform.InverseTransformPoint(eye);
        Color edgeColor = ConeColor;
        edgeColor.a *= 0.3f;    // Fade toward the far edge
        colors[0] = ConeColor;

        for (int i = 0; i <= rayCount; i++)
        {
            float radians = (startAngle + step * i) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
            float distance = Obstacles.DistanceToObstacle(eye, direction, range, obstacleMask, transform);

            vertices[i + 1] = coneTransform.InverseTransformPoint(eye + direction * distance);
            colors[i + 1] = edgeColor;
        }

        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.RecalculateBounds();   // Otherwise Unity may think the mesh is off-screen and skip drawing it
    }

    private void OnDrawGizmosSelected()
    {
        Vector2 eye = EyePosition;
        float facingAngle = Mathf.Atan2(Facing.y, Facing.x) * Mathf.Rad2Deg;

        Gizmos.color = Color.yellow;
        Vector3 previous = eye;
        int segments = 20;
        for (int i = 0; i <= segments; i++)
        {
            float radians = (facingAngle - angle * 0.5f + angle * i / segments) * Mathf.Deg2Rad;
            Vector3 point = eye + new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * range;
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
        Gizmos.DrawLine(previous, eye);
    }
}
