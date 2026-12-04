using EcoElectry.Unity.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoElectry.Unity.Levels
{
    // The encounter controls the root. This component owns the cloned avatar and all bone writes.
    internal sealed class CorridorCreatureRig : MonoBehaviour
    {
        private static readonly Quaternion AvatarForward = Quaternion.Euler(0f,180f,0f);
        private static readonly HumanBodyBones[,] Chains =
        {
            {HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand},
            {HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand},
            {HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot},
            {HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot}
        };
        private static readonly float[] StepOffset = { 0f, .50f, .43f, .94f };

        private sealed class Contact
        {
            internal ProceduralLimb Limb;
            internal bool Planted, Swinging, WasTransfer;
            internal Vector3 Plant, From, To;
            internal Vector3 Normal, GoalNormal;
            internal float Swing;
        }

        private readonly Contact[] contacts = new Contact[4];
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private Transform bodyFrame, hips, spine, chest, head;
        private Quaternion spineRest, chestRest, neckFacing;
        private Vector3 restHips;
        private Mesh maskMesh;
        private Material bodyMaterial, maskMaterial;
        private Renderer faceRenderer;
        private float cycle, elapsed, dragGrip;
        private int dragArm = -1;
        private bool whisperer, wasCrawling;
        private Vector3 lastNormal;

        internal Transform Root => transform;
        internal Transform Face { get; private set; }
        internal Vector3 FaceCenter => faceRenderer != null ? faceRenderer.bounds.center : Face.position;
        internal float FaceRadius => whisperer ? .19f : .15f;
        internal Bounds VisualBounds
        {
            get
            {
                var bounds = new Bounds(hips.position,Vector3.one * .18f);
                bounds.Encapsulate(faceRenderer.bounds);
                foreach (Contact contact in contacts)
                {
                    bounds.Encapsulate(contact.Limb.Upper.position);
                    bounds.Encapsulate(contact.Limb.Lower.position);
                    bounds.Encapsulate(contact.Limb.Tip.position);
                }
                bounds.Expand(.18f);
                return bounds;
            }
        }

        internal static CorridorCreatureRig Create(Transform parent, bool whisperer)
        {
            GameObject template = FirstPersonAvatar.Load()?.GetPrefab(FirstPersonAvatar.BodyVariant.Male);
            if (template == null) return null;
            var root = new GameObject(whisperer ? "Susurrador" : "Parca");
            root.SetActive(false);
            root.transform.SetParent(parent,false);
            var rig = root.AddComponent<CorridorCreatureRig>();
            if (!rig.Configure(template,whisperer))
            {
                Destroy(root);
                return null;
            }
            root.SetActive(true);
            rig.Pose(0f,Vector3.zero,Vector3.down,false,0f);
            return rig;
        }

        private bool Configure(GameObject template, bool ceilingCreature)
        {
            whisperer = ceilingCreature;
            bodyFrame = new GameObject("Orientación del cuerpo").transform;
            bodyFrame.SetParent(transform,false);
            GameObject model = Instantiate(template,bodyFrame,false);
            model.name = "Esqueleto humanoide";
            model.transform.SetLocalPositionAndRotation(Vector3.zero,AvatarForward);
            Animator avatar = model.GetComponent<Animator>();
            if (avatar == null || !avatar.isHuman) return false;
            foreach (Behaviour behaviour in model.GetComponentsInChildren<Behaviour>(true)) behaviour.enabled = false;
            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (Rigidbody rigidBody in model.GetComponentsInChildren<Rigidbody>(true)) rigidBody.isKinematic = true;

            hips = avatar.GetBoneTransform(HumanBodyBones.Hips);
            spine = avatar.GetBoneTransform(HumanBodyBones.Spine);
            chest = avatar.GetBoneTransform(HumanBodyBones.Chest);
            head = avatar.GetBoneTransform(HumanBodyBones.Head);
            if (hips == null || spine == null || chest == null || head == null) return false;
            spineRest = spine.localRotation;
            chestRest = chest.localRotation;
            restHips = bodyFrame.InverseTransformPoint(hips.position);
            neckFacing = Quaternion.Inverse(transform.rotation) * head.rotation;
            for (int i = 0; i < contacts.Length; i++)
            {
                Transform upper = avatar.GetBoneTransform(Chains[i,0]);
                Transform lower = avatar.GetBoneTransform(Chains[i,1]);
                Transform tip = avatar.GetBoneTransform(Chains[i,2]);
                if (upper == null || lower == null || tip == null) return false;
                if (whisperer)
                {
                    float stretch = i < 2 ? 1.32f : 1.23f;
                    lower.localPosition *= stretch;
                    tip.localPosition *= stretch + .07f;
                }
                contacts[i] = new Contact { Limb = new ProceduralLimb(upper,lower,tip,transform.rotation,.016f) };
            }

            bodyMaterial = CorridorCreatureMask.BodyMaterial(whisperer);
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                string name = renderer.name;
                if (name.Contains("Cabello") || name.StartsWith("Casco",System.StringComparison.Ordinal) ||
                    name.StartsWith("Guantes",System.StringComparison.Ordinal) ||
                    name.StartsWith("Botas",System.StringComparison.Ordinal))
                {
                    renderer.enabled = false;
                    continue;
                }
                var finish = renderer.sharedMaterials;
                System.Array.Fill(finish,bodyMaterial);
                renderer.sharedMaterials = finish;
                renderer.receiveShadows = false;
                if (renderer is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
            }

            Face = new GameObject("Rostro volumétrico").transform;
            Face.SetParent(head,false);
            Vector3 maskCenter = head.position + transform.up * (whisperer ? .112f : .103f) +
                transform.forward * (whisperer ? .097f : .122f);
            Face.SetPositionAndRotation(maskCenter,transform.rotation);
            maskMesh = CorridorCreatureMask.Create(whisperer);
            maskMaterial = CorridorCreatureMask.FaceMaterial(whisperer);
            Face.gameObject.AddComponent<MeshFilter>().sharedMesh = maskMesh;
            faceRenderer = Face.gameObject.AddComponent<MeshRenderer>();
            faceRenderer.sharedMaterial = maskMaterial;
            faceRenderer.shadowCastingMode = ShadowCastingMode.Off;
            return true;
        }

        internal void Place(Vector3 position, Quaternion rotation)
        {
            if ((position - transform.position).sqrMagnitude > 1.45f * 1.45f ||
                Quaternion.Angle(rotation,transform.rotation) > 80f)
                ClearContacts();
            transform.SetPositionAndRotation(position,rotation);
        }

        internal void Pose(float speed, Vector3 ceilingPoint, Vector3 surfaceNormal, bool crawling, float dt,
            Vector3? gazeTarget = null)
        {
            elapsed += Mathf.Max(0f,dt);
            crawling &= whisperer;
            if (crawling != wasCrawling) ClearContacts();
            wasCrawling = crawling;
            if (crawling) Crawl(speed,ceilingPoint,surfaceNormal,dt,gazeTarget);
            else Upright(0f,gazeTarget);
        }

        internal void PoseAttack(float effort,float dt,Vector3? focus = null)
        {
            if (wasCrawling) ClearContacts();
            wasCrawling = false;
            dragGrip = 0f;
            dragArm = -1;
            elapsed += Mathf.Max(0f,dt) * (1f + effort);
            Upright(Mathf.Clamp01(effort),focus);
        }

        internal void PoseDrag(Vector3 grip,float effort,float dt)
        {
            if (wasCrawling) ClearContacts();
            wasCrawling = false;
            elapsed += Mathf.Max(0f,dt) * (1f + effort);
            dragGrip = Mathf.MoveTowards(dragGrip,1f,dt * 1.65f);
            float crouch = Mathf.SmoothStep(0f,1f,dragGrip);
            Upright(Mathf.Clamp01(effort),grip,crouch);
            if (dragArm < 0) dragArm = Vector3.Dot(grip - transform.position,transform.right) < 0f ? 0 : 1;
            ProceduralLimb arm = contacts[dragArm].Limb;
            float outward = dragArm == 0 ? -1f : 1f;
            Vector3 hand = Vector3.Lerp(arm.Tip.position,grip,crouch);
            arm.Solve(hand,transform.right * outward - Vector3.up * .49f,transform.rotation);
        }

        internal void PoseLensStrike(Vector3 lens,float progress,float dt)
        {
            float sweep = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.16f,1f,progress));
            elapsed += Mathf.Max(0f,dt) * 1.6f;
            Upright(sweep * .45f,lens,1f,sweep * .13f);
            int striker = dragArm == 0 ? 1 : 0;
            float side = striker == 0 ? -1f : 1f;
            ProceduralLimb reaching = contacts[striker].Limb;
            Vector3 chamber = reaching.Upper.position + transform.right * (side * .29f) -
                transform.up * .22f - transform.forward * .08f;
            Vector3 contact = lens - transform.forward * .034f;
            reaching.Solve(Vector3.Lerp(chamber,contact,sweep),
                transform.right * side - transform.up * .54f,transform.rotation);
        }

        private void Upright(float attack,Vector3? gazeTarget,float crouch = 0f,float nearFloor = 0f)
        {
            Vector3 up = transform.up, ahead = transform.forward, side = transform.right;
            float sway = Mathf.Sin(elapsed * 1.67f) * .012f;
            float snap = Mathf.Sin(elapsed * 12f) * attack;
            Quaternion tilt = Quaternion.Euler(Mathf.Lerp(attack * (whisperer ? 31f : 17f),
                whisperer ? 48f : 34f,crouch),snap * 3.3f,attack * sway * 134f);
            float drop = Mathf.Lerp(attack * (whisperer ? .30f : .10f),
                whisperer ? .57f : .60f,crouch);
            Vector3 pelvis = restHips + new Vector3(sway,-drop - nearFloor,-crouch * .06f);
            bodyFrame.SetLocalPositionAndRotation(pelvis - tilt * restHips,tilt);
            spine.localRotation = spineRest * Quaternion.Euler(sway * 35f,attack * -5f,0f);
            chest.localRotation = chestRest * Quaternion.Euler(-sway * 25f,attack * 8f,snap * 5f);
            for (int i = 0; i < contacts.Length; i++)
            {
                ProceduralLimb limb = contacts[i].Limb;
                float sign = (i & 1) == 0 ? -1f : 1f;
                bool arm = i < 2;
                if (!arm)
                {
                    float step = attack * Mathf.Sin(elapsed * (whisperer ? 7f : 3.6f) + i * Mathf.PI);
                    Vector3 heel = transform.position + side * sign * ((whisperer ? .235f : .13f) + crouch * .045f) +
                        up * (.115f + Mathf.Max(0f,step) * .085f) + ahead * (.024f + step * .23f - crouch * .11f);
                    limb.Solve(heel,ahead + side * sign * .18f,transform.rotation);
                    continue;
                }
                Vector3 relaxed = limb.Upper.position - up * (limb.Reach * .977f) +
                    side * (sign * .044f) + ahead * (.032f + sway * sign);
                Vector3 reaching = gazeTarget.GetValueOrDefault(limb.Upper.position + ahead * .59f)
                    + side * sign * .15f - up * .14f;
                Quaternion palm = Quaternion.AngleAxis(-sign * Mathf.Lerp(82f,18f,attack),ahead) * transform.rotation;
                limb.Solve(Vector3.Lerp(relaxed,reaching,attack * .82f),
                    ahead * .72f + side * (sign * Mathf.Lerp(.04f,.60f,attack)) - up * .24f,palm);
            }
            AimHead(gazeTarget,up,ahead,1.2f + attack * 5f,attack);
        }

        private void Crawl(float speed,Vector3 ceilingPoint,Vector3 normal,float dt,Vector3? gazeTarget)
        {
            normal = normal.sqrMagnitude > .5f ? normal.normalized : Vector3.down;
            if (Vector3.Dot(lastNormal,normal) < .82f) ClearContacts();
            lastNormal = normal;
            Vector3 ahead = Vector3.ProjectOnPlane(transform.forward,normal).normalized;
            if (ahead.sqrMagnitude < .5f) ahead = Vector3.ProjectOnPlane(transform.up,normal).normalized;
            Vector3 side = Vector3.Cross(-normal,ahead).normalized;
            // Pelvis follows the encounter root. Local feet remain pinned through each support phase.
            cycle = Mathf.Repeat(cycle + Mathf.Clamp(speed * 1.38f,0f,9.1f) * Mathf.Max(0f,dt),1f);
            float heave = Mathf.Sin(cycle * Mathf.PI * 4f) * .035f + Mathf.Sin(elapsed * 3.15f) * .012f;
            Quaternion inversion = Quaternion.LookRotation(-normal,ahead);
            Vector3 pelvis = transform.position + normal * heave + side * (Mathf.Sin(cycle * Mathf.PI * 2f) * .035f);
            bodyFrame.SetPositionAndRotation(pelvis - inversion * restHips,inversion);
            spine.localRotation = spineRest * Quaternion.Euler(5f + heave * 40f,0f,Mathf.Sin(cycle * 6.28f) * 4f);
            chest.localRotation = chestRest * Quaternion.Euler(-9f - heave * 20f,0f,-Mathf.Sin(cycle * 6.28f) * 5f);
            for (int i = 0; i < contacts.Length; i++)
            {
                Contact contact = contacts[i];
                float sign = (i & 1) == 0 ? 1f : -1f;
                bool arm = i < 2;
                float phase = Mathf.Repeat(cycle + StepOffset[i],1f);
                bool transfer = speed > .06f && phase > .60f;
                bool lift = transfer && !contact.WasTransfer;
                contact.WasTransfer = transfer;
                ProceduralLimb limb = contact.Limb;
                Vector3 seed = limb.Upper.position + ahead * (arm ? .30f : -.31f) +
                    side * sign * (arm ? .30f : .27f);
                if (!contact.Planted)
                {
                    SampleContact(contact,ceilingPoint,normal,seed,side * sign,arm,out contact.Plant,out contact.Normal);
                    contact.Planted = true;
                }
                bool stretched = (contact.Plant - limb.Upper.position).sqrMagnitude > limb.Reach * limb.Reach * .87f;
                if (!contact.Swinging && (lift || stretched))
                {
                    contact.Swinging = true;
                    contact.Swing = 0f;
                    contact.From = contact.Plant;
                    SampleContact(contact,ceilingPoint,normal,seed + ahead * Mathf.Clamp(speed * .10f,.05f,.33f),
                        side * sign,arm,out contact.To,out contact.GoalNormal);
                }
                Vector3 hand = contact.Plant, contactNormal = contact.Normal;
                if (contact.Swinging)
                {
                    contact.Swing = Mathf.Min(1f,contact.Swing + dt * Mathf.Clamp(3.5f + speed * 1.55f,4.3f,16f));
                    float fraction = Mathf.SmoothStep(0f,1f,contact.Swing);
                    contactNormal = Vector3.Slerp(contact.Normal,contact.GoalNormal,fraction);
                    hand = Vector3.Lerp(contact.From,contact.To,fraction) +
                        contactNormal * (Mathf.Sin(fraction * Mathf.PI) * (arm ? .14f : .12f));
                    if (contact.Swing >= 1f)
                    {
                        contact.Plant = contact.To;
                        contact.Normal = contact.GoalNormal;
                        contact.Swinging = false;
                    }
                }
                Vector3 reachAhead = Vector3.ProjectOnPlane(ahead,contactNormal).normalized;
                if (reachAhead.sqrMagnitude < .5f) reachAhead = side;
                Quaternion tip = Quaternion.LookRotation(reachAhead,-contactNormal);
                limb.Solve(hand,side * (sign * .88f) + normal * .46f - ahead * (arm ? .38f : -.67f),tip);
            }
            AimHead(gazeTarget,Vector3.up,Vector3.Slerp(ahead,normal,.65f),7f,0f);
        }

        private void SampleContact(Contact contact,Vector3 plane,Vector3 normal,Vector3 seed,Vector3 beside,
            bool wallSupport,out Vector3 point,out Vector3 hitNormal)
        {
            ProceduralLimb limb = contact.Limb;
            Vector3 start = limb.Upper.position + normal * .06f;
            if (wallSupport && Probe(start,beside,limb.Reach * .68f,out RaycastHit wall) &&
                Mathf.Abs(Vector3.Dot(wall.normal,normal)) < .55f)
            {
                hitNormal = wall.normal;
                point = wall.point + hitNormal * .048f;
                return;
            }
            Vector3 tangent = Vector3.ProjectOnPlane(seed - plane,normal) + plane;
            Vector3 from = tangent + normal * .49f;
            if (Probe(from,-normal,.77f,out RaycastHit ceiling) && Vector3.Dot(ceiling.normal,normal) > .64f)
            {
                point = ceiling.point + ceiling.normal * .044f;
                hitNormal = ceiling.normal;
                return;
            }
            // Across an actual opening the limb stays tucked instead of planting against an imaginary ceiling.
            hitNormal = normal;
            point = limb.Upper.position + beside * .22f - normal * .10f;
        }

        private bool Probe(Vector3 from,Vector3 direction,float range,out RaycastHit best)
        {
            int count = Physics.RaycastNonAlloc(from,direction,hits,range,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            best = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance >= nearest || hit.collider is CharacterController ||
                    hit.transform.IsChildOf(transform)) continue;
                nearest = hit.distance;
                best = hit;
            }
            return best.collider != null;
        }

        private void AimHead(Vector3? gaze,Vector3 up,Vector3 fallback,float sway,float attack)
        {
            Vector3 direction = gaze.HasValue ? gaze.Value - head.position : fallback;
            if (direction.sqrMagnitude < .001f) direction = fallback;
            direction.Normalize();
            Vector3 headUp = Vector3.ProjectOnPlane(up,direction);
            if (headUp.sqrMagnitude < .004f) headUp = Vector3.ProjectOnPlane(transform.forward,direction);
            Quaternion look = Quaternion.LookRotation(direction,headUp.normalized);
            float rock = Mathf.Sin(elapsed * (attack > .2f ? 17f : 2.7f)) * sway;
            head.rotation = look * Quaternion.Euler(rock * .33f,0f,rock) * neckFacing;
        }

        private void ClearContacts()
        {
            foreach (Contact contact in contacts)
            {
                if (contact == null) continue;
                contact.Planted = contact.Swinging = contact.WasTransfer = false;
            }
        }

        private void OnDestroy()
        {
            Destroy(maskMesh);
            Destroy(maskMaterial);
            Destroy(bodyMaterial);
        }
    }
}
