using UnityEngine;

namespace SwishCraft
{
    /// <summary>
    /// Builds an authentic 3D basketball hoop using a ring of 16 small CapsuleColliders
    /// ("bicycle chain" compound collider) instead of a hollow MeshCollider, plus a bouncy
    /// backboard, visual rim/pole, procedural swaying net strips, and a downward score trigger.
    /// </summary>
    public class HoopAssembly : MonoBehaviour
    {
        [Header("Hoop Dimensions (NBA Scale in Meters)")]
        [SerializeField] private float rimRadius = 0.23f;       // Standard hoop radius (~45cm diameter, slightly generous for mobile fun)
        [SerializeField] private float rimTubeRadius = 0.014f;  // Thickness of the steel iron
        [SerializeField] private int rimSegments = 16;          // Number of capsule links forming the 3D circle
        [SerializeField] private float rimHeight = 3.05f;       // 10 feet in meters

        [Header("Moving Hoop Difficulty")]
        private bool isMovingHoop = false;
        private float moveAmplitude = 0f;
        private float moveSpeed = 1.2f;
        private Vector3 basePosition;
        private float movePhase = 0f;

        private Transform netRoot;
        private float netSwishTimer = 0f;

        public Vector3 RimCenterWorld => transform.position + new Vector3(0f, rimHeight, -0.38f);

        public void BuildHoop(PhysicMaterial rimPhysMat, PhysicMaterial boardPhysMat)
        {
            basePosition = transform.position;

            Material orangeSteelMat = CreateLitMaterial(new Color(0.95f, 0.35f, 0.08f), 0.7f);
            Material backboardMat = CreateLitMaterial(new Color(0.92f, 0.95f, 0.98f), 0.85f);
            Material shooterSquareMat = CreateLitMaterial(new Color(0.9f, 0.22f, 0.12f), 0.4f);
            Material poleMat = CreateLitMaterial(new Color(0.18f, 0.20f, 0.24f), 0.6f);
            Material netMat = CreateLitMaterial(new Color(0.96f, 0.96f, 0.96f), 0.2f);

            // 1. Support Pole & Arm
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "StanchionPole";
            pole.transform.SetParent(transform, false);
            pole.transform.localPosition = new Vector3(0f, 1.85f, 0.45f);
            pole.transform.localScale = new Vector3(0.18f, 1.85f, 0.18f);
            pole.GetComponent<Renderer>().sharedMaterial = poleMat;

            // 2. Backboard (1.8m wide x 1.05m tall)
            GameObject backboard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backboard.name = "Backboard";
            backboard.transform.SetParent(transform, false);
            backboard.transform.localPosition = new Vector3(0f, rimHeight + 0.38f, 0f);
            backboard.transform.localScale = new Vector3(1.80f, 1.05f, 0.06f);
            backboard.GetComponent<Renderer>().sharedMaterial = backboardMat;
            backboard.GetComponent<Collider>().sharedMaterial = boardPhysMat;
            backboard.AddComponent<SurfaceMarker>().Kind = SurfaceKind.Backboard;

            // Shooter's Square target border on the backboard
            CreateBackboardBorder(backboard.transform, shooterSquareMat);

            // Rim Mounting Bracket
            GameObject bracket = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bracket.name = "RimBracket";
            bracket.transform.SetParent(transform, false);
            bracket.transform.localPosition = new Vector3(0f, rimHeight - 0.02f, -0.10f);
            bracket.transform.localScale = new Vector3(0.16f, 0.10f, 0.16f);
            bracket.GetComponent<Renderer>().sharedMaterial = orangeSteelMat;
            Destroy(bracket.GetComponent<Collider>());

            // 3. Compound 3D Rim Ring (16 Capsule Colliders arranged in a circle)
            // WHY: Hollow MeshColliders are slow and glitchy on mobile; compound capsules roll like butter!
            GameObject rimRoot = new GameObject("CompoundRimRing");
            rimRoot.transform.SetParent(transform, false);
            rimRoot.transform.localPosition = new Vector3(0f, rimHeight, -0.38f);

            float arcLengthPerSegment = (2f * Mathf.PI * rimRadius) / rimSegments;

            for (int i = 0; i < rimSegments; i++)
            {
                float angleRad = (i / (float)rimSegments) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Cos(angleRad) * rimRadius, 0f, Mathf.Sin(angleRad) * rimRadius);

                GameObject link = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                link.name = $"RimSegment_{i}";
                link.transform.SetParent(rimRoot.transform, false);
                link.transform.localPosition = pos;

                // Point cylinder tangent to the circle so segments form a seamless torus ring
                Vector3 tangent = new Vector3(-Mathf.Sin(angleRad), 0f, Mathf.Cos(angleRad));
                link.transform.localRotation = Quaternion.FromToRotation(Vector3.up, tangent);
                link.transform.localScale = new Vector3(
                    rimTubeRadius * 2f,
                    (arcLengthPerSegment * 0.58f),
                    rimTubeRadius * 2f
                );

                link.GetComponent<Renderer>().sharedMaterial = orangeSteelMat;

                // Replace default primitive collider with a rounded CapsuleCollider for smooth rim-rolls
                Destroy(link.GetComponent<Collider>());
                CapsuleCollider cap = link.AddComponent<CapsuleCollider>();
                cap.direction = 1; // Y-axis of local cylinder
                cap.sharedMaterial = rimPhysMat;

                link.AddComponent<SurfaceMarker>().Kind = SurfaceKind.Rim;
            }

            // 4. Visual Procedural Net (12 hanging cords that flare when a shot swishes through!)
            netRoot = new GameObject("ProceduralNet").transform;
            netRoot.SetParent(rimRoot.transform, false);
            netRoot.localPosition = Vector3.zero;

            int cords = 12;
            float netHeight = 0.40f;
            for (int i = 0; i < cords; i++)
            {
                float angle = (i / (float)cords) * Mathf.PI * 2f;
                Vector3 top = new Vector3(Mathf.Cos(angle) * (rimRadius * 0.94f), 0f, Mathf.Sin(angle) * (rimRadius * 0.94f));
                Vector3 bottom = new Vector3(Mathf.Cos(angle) * (rimRadius * 0.58f), -netHeight, Mathf.Sin(angle) * (rimRadius * 0.58f));

                GameObject cord = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cord.name = $"NetCord_{i}";
                cord.transform.SetParent(netRoot, false);
                cord.transform.localPosition = (top + bottom) * 0.5f;
                cord.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (top - bottom).normalized);
                cord.transform.localScale = new Vector3(0.012f, (top - bottom).magnitude * 0.5f, 0.012f);
                cord.GetComponent<Renderer>().sharedMaterial = netMat;
                Destroy(cord.GetComponent<Collider>());
            }

            // 5. Net Score Sensor (Trigger Collider placed slightly below the rim plane)
            GameObject scoreSensor = new GameObject("NetScoreTrigger");
            scoreSensor.transform.SetParent(rimRoot.transform, false);
            scoreSensor.transform.localPosition = new Vector3(0f, -0.14f, 0f);

            SphereCollider trigger = scoreSensor.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = rimRadius * 0.62f;

            NetTriggerSensor sensor = scoreSensor.AddComponent<NetTriggerSensor>();
            sensor.OwnerHoop = this;
        }

        private void CreateBackboardBorder(Transform board, Material mat)
        {
            // Shooter's box (0.61m wide x 0.45m tall above the rim)
            float w = 0.34f;
            float h = 0.42f;
            float t = 0.025f;
            float yCenter = -0.14f;
            float zFront = -0.52f;

            CreateBar(board, "TopBar", new Vector3(0f, yCenter + h * 0.5f, zFront), new Vector3(w, t, 0.02f), mat);
            CreateBar(board, "BottomBar", new Vector3(0f, yCenter - h * 0.5f, zFront), new Vector3(w, t, 0.02f), mat);
            CreateBar(board, "LeftBar", new Vector3(-w * 0.5f, yCenter, zFront), new Vector3(t, h, 0.02f), mat);
            CreateBar(board, "RightBar", new Vector3(w * 0.5f, yCenter, zFront), new Vector3(t, h, 0.02f), mat);
        }

        private void CreateBar(Transform parent, string barName, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = barName;
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = localPos;
            bar.transform.localScale = localScale;
            bar.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(bar.GetComponent<Collider>());
        }

        public void ConfigureDifficulty(int streak, int totalMakes)
        {
            // Start swaying the hoop horizontally once the player warms up (5+ total makes or 3+ streak)
            if (totalMakes >= 5 || streak >= 3)
            {
                isMovingHoop = true;
                moveAmplitude = Mathf.Clamp(0.45f + (totalMakes - 5) * 0.08f, 0.45f, 1.35f);
                moveSpeed = Mathf.Clamp(1.0f + streak * 0.12f, 1.0f, 2.3f);
            }
            else
            {
                isMovingHoop = false;
                moveAmplitude = 0f;
                transform.position = basePosition;
            }
        }

        public void TriggerNetSwishRipple(bool cleanSwish)
        {
            netSwishTimer = cleanSwish ? 0.45f : 0.28f;
        }

        private void Update()
        {
            if (isMovingHoop)
            {
                movePhase += Time.deltaTime * moveSpeed;
                transform.position = basePosition + new Vector3(Mathf.Sin(movePhase) * moveAmplitude, 0f, 0f);
            }

            // Animate net flare ("splash" visual feedback!) when the ball drops through
            if (netRoot != null)
            {
                if (netSwishTimer > 0f)
                {
                    netSwishTimer -= Time.deltaTime;
                    float wave = Mathf.Sin(netSwishTimer * 24f) * 0.22f + 1.15f;
                    netRoot.localScale = new Vector3(wave, 0.88f, wave);
                }
                else
                {
                    netRoot.localScale = Vector3.Lerp(netRoot.localScale, Vector3.one, Time.deltaTime * 10f);
                }
            }
        }

        public static Material CreateLitMaterial(Color color, float smoothness)
        {
            // Works across Built-in Render Pipeline AND URP automatically!
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Diffuse");

            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }
    }

    public enum SurfaceKind
    {
        Floor,
        Rim,
        Backboard,
        Defender
    }

    public class SurfaceMarker : MonoBehaviour
    {
        public SurfaceKind Kind;
    }

    public class NetTriggerSensor : MonoBehaviour
    {
        public HoopAssembly OwnerHoop;
    }
}
