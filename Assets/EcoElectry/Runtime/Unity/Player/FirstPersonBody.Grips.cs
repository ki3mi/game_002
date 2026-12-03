using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal enum HandGripKind
    {
        None, Flashlight, Cassette, Battery, Screwdriver, Pliers, Wrench, Multimeter, Bottle, Cable, Key, GloveCuff
    }

    internal sealed partial class FirstPersonBody
    {
        private readonly struct FingerPose
        {
            internal readonly Vector3 Thumb, Index, Middle, Ring, Little;
            internal readonly float Opposition;

            internal FingerPose(float opposition, Vector3 thumb, Vector3 index, Vector3 middle, Vector3 ring, Vector3 little)
            {
                Opposition = opposition;
                Thumb = thumb;
                Index = index;
                Middle = middle;
                Ring = ring;
                Little = little;
            }

            internal Vector3 GetDigit(int digit) => digit switch
            {
                0 => Thumb,
                1 => Index,
                2 => Middle,
                3 => Ring,
                _ => Little
            };
        }

        private HandGripKind practiceGrip;
        private Transform practiceSurface;
        private HandGripKind rightGrip;
        private float leftGripWeight, rightGripWeight;

        internal void SetPracticeGrip(HandGripKind kind, Transform surface)
        {
            practiceGrip = kind;
            practiceSurface = surface;
        }

        private sealed class GripContact
        {
            private struct Surface
            {
                internal Transform Part;
                internal Bounds Bounds;
                internal bool Cylinder;
                internal Matrix4x4 WorldToLocal;
                internal Vector3 InverseScale;

                internal float Penetration(Vector3 sample, float radius)
                {
                    Vector3 p = WorldToLocal.MultiplyPoint3x4(sample) - Bounds.center;
                    Vector3 e = Bounds.extents;
                    // Convert local distances into metres, even when the mesh was scaled into a tool.
                    Vector3 offset = new(Mathf.Abs(p.x) - e.x, Mathf.Abs(p.y) - e.y, Mathf.Abs(p.z) - e.z);
                    if (Cylinder)
                    {
                        if (offset.x > radius * InverseScale.x || offset.y > radius * InverseScale.y ||
                            offset.z > radius * InverseScale.z) return 0f;
                        float radial = new Vector2(p.x / e.x, p.z / e.z).magnitude - 1f;
                        float radialScale = Mathf.Min(e.x / InverseScale.x, e.z / InverseScale.z);
                        return radius - Mathf.Max(radial * radialScale, offset.y / InverseScale.y);
                    }
                    Vector3 metres = new(offset.x / InverseScale.x, offset.y / InverseScale.y, offset.z / InverseScale.z);
                    float face = Mathf.Max(metres.x, Mathf.Max(metres.y, metres.z));
                    if (face >= radius) return 0f;
                    return radius - (face > 0f ? Vector3.Max(metres, Vector3.zero).magnitude : face);
                }
            }

            private Transform source;
            private Surface[] surfaces = System.Array.Empty<Surface>();
            private int count;
            internal bool Active => source != null && count > 0;

            internal bool SetSource(Transform current)
            {
                if (current != source)
                {
                    source = current;
                    count = 0;
                    if (source != null)
                    {
                        MeshFilter[] filters = source.GetComponentsInChildren<MeshFilter>(true);
                        surfaces = new Surface[filters.Length];
                        foreach (MeshFilter filter in filters)
                        {
                            Mesh mesh = filter.sharedMesh;
                            if (mesh == null || filter.GetComponent<MeshRenderer>()?.enabled != true ||
                                !filter.gameObject.activeSelf) continue;
                            Bounds bounds = mesh.bounds;
                            if (bounds.size.sqrMagnitude < .0000001f) continue;
                            surfaces[count++] = new Surface
                            {
                                Part = filter.transform,
                                Bounds = bounds,
                                Cylinder = mesh.name == "Cylinder" && bounds.extents.x > .0001f &&
                                    bounds.extents.z > .0001f
                            };
                        }
                    }
                }
                if (source == null || count == 0) return false;
                for (int i = 0; i < count; i++)
                {
                    ref Surface surface = ref surfaces[i];
                    surface.WorldToLocal = surface.Part.worldToLocalMatrix;
                    surface.InverseScale = new Vector3(
                        new Vector3(surface.WorldToLocal.m00, surface.WorldToLocal.m01, surface.WorldToLocal.m02).magnitude,
                        new Vector3(surface.WorldToLocal.m10, surface.WorldToLocal.m11, surface.WorldToLocal.m12).magnitude,
                        new Vector3(surface.WorldToLocal.m20, surface.WorldToLocal.m21, surface.WorldToLocal.m22).magnitude);
                }
                return true;
            }

            internal float Penetration(Vector3 sample, float radius)
            {
                float deepest = 0f;
                for (int i = 0; i < count; i++)
                    deepest = Mathf.Max(deepest, surfaces[i].Penetration(sample, radius));
                return deepest;
            }
        }

        private static FingerPose ContactPose(HandGripKind kind) => kind switch
        {
            HandGripKind.Flashlight => new(20, new(14, 19, 17), new(18, 55, 38), new(22, 59, 37), new(24, 55, 35), new(21, 49, 31)),
            HandGripKind.Cassette => new(10, new(10, 13, 11), new(12, 39, 22), new(17, 43, 23), new(22, 45, 24), new(29, 47, 23)),
            HandGripKind.Battery => new(25, new(19, 22, 12), new(16, 36, 26), new(31, 54, 25), new(40, 64, 30), new(46, 64, 33)),
            HandGripKind.Screwdriver => new(17, new(10, 22, 16), new(27, 50, 24), new(49, 65, 34), new(55, 67, 34), new(59, 65, 31)),
            HandGripKind.Pliers => new(23, new(12, 18, 18), new(22, 42, 23), new(33, 47, 26), new(42, 56, 27), new(48, 60, 29)),
            HandGripKind.Wrench => new(18, new(13, 23, 14), new(34, 59, 27), new(49, 70, 30), new(52, 72, 31), new(56, 67, 31)),
            HandGripKind.Multimeter => new(8, new(8, 10, 7), new(10, 19, 13), new(13, 23, 15), new(18, 28, 18), new(24, 32, 20)),
            HandGripKind.Bottle => new(10, new(9, 16, 13), new(19, 31, 20), new(24, 38, 22), new(31, 43, 21), new(38, 47, 24)),
            HandGripKind.Cable => new(31, new(24, 22, 18), new(30, 49, 28), new(32, 48, 28), new(50, 59, 28), new(54, 61, 30)),
            HandGripKind.Key => new(34, new(22, 21, 14), new(37, 44, 27), new(22, 41, 22), new(41, 56, 29), new(46, 61, 30)),
            HandGripKind.GloveCuff => new(28, new(15, 18, 15), new(28, 38, 23), new(35, 54, 29), new(40, 62, 36), new(44, 65, 34)),
            _ => default
        };

        private static void PoseFingers(Hand hand, float relaxedCurl, HandGripKind kind, float weight, Transform surface)
        {
            FingerPose pose = ContactPose(kind);
            bool checkContact = hand.gripContact.SetSource(surface);
            for (int digit = 0; digit < 5; digit++)
            {
                Vector3 target = Vector3.Lerp(Vector3.one * (relaxedCurl * (digit == 0 ? 24f : 68f)), pose.GetDigit(digit), weight);
                float opposition = digit == 0 ? pose.Opposition * weight : 0f;
                SetDigit(hand, digit, target, opposition);
                if (!checkContact) continue;
                ConstrainDigit(hand, digit, target, opposition);
            }
        }

        private static void SetDigit(Hand hand, int digit, Vector3 flex, float opposition) =>
            SetDigitPose(hand, digit, flex, opposition, 0f);

        private static void SetDigitPose(Hand hand, int digit, Vector3 flex, float opposition, float spread)
        {
            int first = digit * 3;
            for (int i = first; i < first + 3; i++)
            {
                Transform joint = hand.fingers[i];
                if (joint == null) continue;
                Quaternion turn = i == 0 ? Quaternion.AngleAxis(opposition, hand.thumbOppositionAxis) : Quaternion.identity;
                if (i == first && spread != 0f) turn *= Quaternion.AngleAxis(spread, hand.splayAxes[digit]);
                joint.localRotation = hand.rests[i] * turn * Quaternion.AngleAxis(flex[i - first], hand.curlAxes[i]);
            }
        }

        private static float DigitPenetration(Hand hand, int digit)
        {
            int first = digit * 3;
            float deepest = 0f;
            // Scale the envelope for each skinned digit from the measured palm length
            // of the two avatars. The fingertips taper relative to the base joint.
            float baseRadius = hand.palmLength * (digit switch
            {
                0 => .193f,
                1 => .144f,
                2 => .145f,
                3 => .132f,
                _ => .116f
            });
            for (int i = first; i < first + 3; i++)
            {
                Transform joint = hand.fingers[i];
                if (joint == null) continue;
                Vector3 start = joint.position;
                Transform next = i < first + 2 ? hand.fingers[i + 1] : null;
                Vector3 end = next != null ? next.position : joint.TransformPoint(hand.distalTips[digit]);
                float radius = baseRadius * (1f - .11f * (i - first));
                for (int sample = 0; sample < 3; sample++)
                    deepest = Mathf.Max(deepest, hand.gripContact.Penetration(Vector3.Lerp(start, end, (sample + .5f) / 3f), radius));
            }
            return deepest;
        }

        private static void ConstrainDigit(Hand hand, int digit, Vector3 target, float opposition)
        {
            if (DigitPenetration(hand, digit) <= 0f) return;
            // Back off at each digit. The skin radius stops the joint centres before the object surface.
            Vector3 open = new(-24f, -8f, 0f);
            float bestDepth = float.PositiveInfinity;
            float best = 0f;
            float bestSpread = 0f;
            float blocked = 1f;
            for (int sample = 1; sample <= 8; sample++)
            {
                float t = 1f - sample / 8f;
                SetDigit(hand, digit, Vector3.Lerp(open, target, t), opposition * t);
                float depth = DigitPenetration(hand, digit);
                if (depth < bestDepth)
                {
                    bestDepth = depth;
                    best = t;
                }
                if (depth > 0f)
                {
                    blocked = t;
                    continue;
                }
                // Settle on the nearest clear edge instead of leaving one sampled increment of visible space.
                for (int refine = 0; refine < 5; refine++)
                {
                    float mid = (best + blocked) * .5f;
                    SetDigit(hand, digit, Vector3.Lerp(open, target, mid), opposition * mid);
                    if (DigitPenetration(hand, digit) > 0f) blocked = mid;
                    else best = mid;
                }
                SetDigit(hand, digit, Vector3.Lerp(open, target, best), opposition * best);
                return;
            }

            // A wide edge sometimes blocks the entire curl arc. Allow the base joint
            // to open sideways around the edge, keeping the other two flex axes intact.
            for (int sample = 0; sample <= 4 && bestDepth > 0f; sample++)
            {
                float t = 1f - sample / 4f;
                for (int offset = 0; offset < 4; offset++)
                {
                    float spread = (offset < 2 ? 10f : 19f) * (offset % 2 == 0 ? -1f : 1f);
                    SetDigitPose(hand, digit, Vector3.Lerp(open, target, t), opposition * t, spread);
                    float depth = DigitPenetration(hand, digit);
                    if (depth >= bestDepth) continue;
                    bestDepth = depth;
                    best = t;
                    bestSpread = spread;
                    if (depth <= 0f) break;
                }
            }
            SetDigitPose(hand, digit, Vector3.Lerp(open, target, best), opposition * best, bestSpread);
        }
    }
}
