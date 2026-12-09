using UnityEngine;

namespace SwishCraft
{
    public enum ActorRole
    {
        TeammateHandler,
        TeammateScreener,
        UserShooter,
        Defender
    }

    /// <summary>
    /// Builds and animates an articulated 3D basketball player on the court:
    /// - Jersey torso, shorts, head, athletic headband, pivoting arms, and running legs
    /// - Procedural dribbling bounce when holding the live basketball
    /// - Defensive closeout arm contest ("hand in the shooter's face")
    /// </summary>
    public class CourtPlayerActor : MonoBehaviour
    {
        public ActorRole Role { get; private set; }
        public string PositionTag { get; private set; }

        private Transform torso;
        private Transform head;
        private Transform leftArmPivot;
        private Transform rightArmPivot;
        private Transform leftLegPivot;
        private Transform rightLegPivot;

        private Vector3 prevWorldPos;
        private float strideCycle = 0f;
        private bool isContestingJump = false;
        private float contestTimer = 0f;

        public Vector3 ChestPassAnchor => transform.position + Vector3.up * 1.32f + transform.forward * 0.28f;
        public Vector3 DribbleHandWorld => transform.position + transform.right * 0.32f + Vector3.up * 0.96f + transform.forward * 0.22f;

        public void BuildVisuals(ActorRole role, string posTag, Color jerseyColor, Color trimColor, Color skinColor)
        {
            Role = role;
            PositionTag = posTag;
            prevWorldPos = transform.position;

            Material jerseyMat = HoopAssembly.CreateLitMaterial(jerseyColor, 0.35f);
            Material trimMat = HoopAssembly.CreateLitMaterial(trimColor, 0.45f);
            Material skinMat = HoopAssembly.CreateLitMaterial(skinColor, 0.40f);
            Material shoeMat = HoopAssembly.CreateLitMaterial(new Color(0.12f, 0.13f, 0.16f), 0.6f);

            // Torso / Jersey
            GameObject torsoObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torsoObj.name = "JerseyTorso";
            torsoObj.transform.SetParent(transform, false);
            torsoObj.transform.localPosition = new Vector3(0f, 1.18f, 0f);
            torsoObj.transform.localScale = new Vector3(0.44f, 0.42f, 0.26f);
            torsoObj.GetComponent<Renderer>().sharedMaterial = jerseyMat;
            Destroy(torsoObj.GetComponent<Collider>());
            torso = torsoObj.transform;

            // Athletic Shorts
            GameObject shortsObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shortsObj.name = "Shorts";
            shortsObj.transform.SetParent(transform, false);
            shortsObj.transform.localPosition = new Vector3(0f, 0.80f, 0f);
            shortsObj.transform.localScale = new Vector3(0.40f, 0.16f, 0.26f);
            shortsObj.GetComponent<Renderer>().sharedMaterial = trimMat;
            Destroy(shortsObj.GetComponent<Collider>());

            // Head + Headband
            GameObject headObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            headObj.name = "Head";
            headObj.transform.SetParent(transform, false);
            headObj.transform.localPosition = new Vector3(0f, 1.74f, 0f);
            headObj.transform.localScale = Vector3.one * 0.25f;
            headObj.GetComponent<Renderer>().sharedMaterial = skinMat;
            Destroy(headObj.GetComponent<Collider>());
            head = headObj.transform;

            GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.name = "Headband";
            band.transform.SetParent(head, false);
            band.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            band.transform.localScale = new Vector3(1.04f, 0.12f, 1.04f);
            band.GetComponent<Renderer>().sharedMaterial = trimMat;
            Destroy(band.GetComponent<Collider>());

            // Arms & Legs with Shoulder/Hip Pivots for Running, Passing, and Contesting!
            leftArmPivot = CreateLimb(new Vector3(-0.28f, 1.46f, 0f), new Vector3(0.11f, 0.28f, 0.11f), skinMat, null);
            rightArmPivot = CreateLimb(new Vector3(0.28f, 1.46f, 0f), new Vector3(0.11f, 0.28f, 0.11f), skinMat, null);
            leftLegPivot = CreateLimb(new Vector3(-0.12f, 0.72f, 0f), new Vector3(0.14f, 0.34f, 0.14f), skinMat, shoeMat);
            rightLegPivot = CreateLimb(new Vector3(0.12f, 0.72f, 0f), new Vector3(0.14f, 0.34f, 0.14f), skinMat, shoeMat);

            // Add real physical CapsuleCollider ONLY to defenders' raised contest block zone or body
            if (role == ActorRole.Defender)
            {
                CapsuleCollider defBody = gameObject.AddComponent<CapsuleCollider>();
                defBody.center = new Vector3(0f, 1.05f, 0f);
                defBody.radius = 0.24f;
                defBody.height = 1.95f;
                gameObject.AddComponent<SurfaceMarker>().Kind = SurfaceKind.Defender;
            }
        }

        private Transform CreateLimb(Vector3 shoulderOrHipPos, Vector3 limbScale, Material skinMat, Material shoeMat)
        {
            GameObject pivot = new GameObject("LimbPivot");
            pivot.transform.SetParent(transform, false);
            pivot.transform.localPosition = shoulderOrHipPos;

            GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            seg.transform.SetParent(pivot.transform, false);
            seg.transform.localPosition = new Vector3(0f, -limbScale.y, 0f);
            seg.transform.localScale = limbScale;
            seg.GetComponent<Renderer>().sharedMaterial = skinMat;
            Destroy(seg.GetComponent<Collider>());

            if (shoeMat != null)
            {
                GameObject shoe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shoe.transform.SetParent(pivot.transform, false);
                shoe.transform.localPosition = new Vector3(0f, -limbScale.y * 2f, 0.05f);
                shoe.transform.localScale = new Vector3(0.14f, 0.09f, 0.25f);
                shoe.GetComponent<Renderer>().sharedMaterial = shoeMat;
                Destroy(shoe.GetComponent<Collider>());
            }

            return pivot.transform;
        }

        public void TriggerContestJump()
        {
            isContestingJump = true;
            contestTimer = 0.55f;
        }

        public void ResetPose()
        {
            isContestingJump = false;
            contestTimer = 0f;
            if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.identity;
            if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.identity;
        }

        public void MoveToward(Vector3 targetWorldPos, float speed, Vector3 lookTargetWorld, bool raiseContestHands = false, bool isSettingScreen = false)
        {
            Vector3 current = transform.position;
            targetWorldPos.y = 0f;
            Vector3 next = Vector3.MoveTowards(current, targetWorldPos, speed * Time.deltaTime);

            // Vertical contest hop when defender closes out on the shooter's release!
            if (isContestingJump)
            {
                contestTimer -= Time.deltaTime;
                if (contestTimer <= 0f)
                {
                    isContestingJump = false;
                    next.y = 0f;
                }
                else
                {
                    float norm = 1f - (contestTimer / 0.55f);
                    next.y = Mathf.Sin(norm * Mathf.PI) * 0.52f;
                }
            }
            else
            {
                next.y = 0f;
            }

            transform.position = next;

            // Smoothly face movement direction or look target (e.g., ball / hoop)
            Vector3 flatLook = lookTargetWorld - next;
            flatLook.y = 0f;
            if (flatLook.sqrMagnitude > 0.01f)
            {
                Quaternion desiredRot = Quaternion.LookRotation(flatLook.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, Time.deltaTime * 10f);
            }

            // Animate running stride based on actual ground speed
            float planarSpeed = Vector3.Distance(new Vector3(current.x, 0f, current.z), new Vector3(next.x, 0f, next.z)) / Mathf.Max(0.0001f, Time.deltaTime);
            prevWorldPos = next;

            if (planarSpeed > 0.2f)
            {
                strideCycle += Time.deltaTime * (planarSpeed * 3.4f);
                float legSwing = Mathf.Sin(strideCycle) * 34f;
                leftLegPivot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
                rightLegPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);

                if (!raiseContestHands && !isSettingScreen)
                {
                    leftArmPivot.localRotation = Quaternion.Euler(-legSwing * 0.8f, 0f, 8f);
                    rightArmPivot.localRotation = Quaternion.Euler(legSwing * 0.8f, 0f, -8f);
                }
            }
            else
            {
                leftLegPivot.localRotation = Quaternion.Slerp(leftLegPivot.localRotation, Quaternion.identity, Time.deltaTime * 10f);
                rightLegPivot.localRotation = Quaternion.Slerp(rightLegPivot.localRotation, Quaternion.identity, Time.deltaTime * 10f);
            }

            if (raiseContestHands || isContestingJump)
            {
                // High defensive closeout hand in shooter's vision!
                rightArmPivot.localRotation = Quaternion.Slerp(rightArmPivot.localRotation, Quaternion.Euler(-158f, 0f, -8f), Time.deltaTime * 14f);
                leftArmPivot.localRotation = Quaternion.Slerp(leftArmPivot.localRotation, Quaternion.Euler(-135f, 0f, 12f), Time.deltaTime * 14f);
            }
            else if (isSettingScreen)
            {
                // Screener sets a sturdy wide base with arms crossed over chest
                leftArmPivot.localRotation = Quaternion.Slerp(leftArmPivot.localRotation, Quaternion.Euler(-55f, 35f, 0f), Time.deltaTime * 12f);
                rightArmPivot.localRotation = Quaternion.Slerp(rightArmPivot.localRotation, Quaternion.Euler(-55f, -35f, 0f), Time.deltaTime * 12f);
            }
        }
    }
}
