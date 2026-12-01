using System.Collections;
using EcoElectry.Unity.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static EcoElectry.Unity.Bootstrap.MaintenanceUi;

namespace EcoElectry.Unity.Bootstrap
{
    public sealed partial class CampaignBootstrap
    {
        private CharacterPortrait malePortrait, femalePortrait;
        private bool choosingCharacter;

        private void BuildCharacterChoices(RectTransform sheet)
        {
            SheetText(sheet, "¿Con quién quieres iniciar el turno?", 65, 467, 466, 43, 27);
            var avatars = FirstPersonAvatar.Load();
            malePortrait = AddCharacterChoice(sheet, 64, "Male", FirstPersonAvatar.BodyVariant.Male, avatars, 0);
            femalePortrait = AddCharacterChoice(sheet, 313, "Female", FirstPersonAvatar.BodyVariant.Female, avatars, 1);
        }

        private CharacterPortrait AddCharacterChoice(RectTransform sheet, int x, string name,
            FirstPersonAvatar.BodyVariant variant, FirstPersonAvatar avatars, int index)
        {
            CharacterPortrait portrait = null;
            var entry = ActionTarget(sheet, x, 132, 215, 314, name, () => StartCoroutine(ChooseCharacter(variant, portrait)), PrintedInk);
            Display(Rect(entry, "Nombre", Vector2.zero, 3, 5, 210, 51), name, 36, PrintedInk);
            if (avatars == null || avatars.GetPrefab(variant) == null) return null;

            var plate = Rect(entry, "Retrato", Vector2.zero, 2, 62, 211, 250);
            var image = plate.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            portrait = new CharacterPortrait(avatars.GetPrefab(variant), index, image);
            var trigger = entry.gameObject.AddComponent<EventTrigger>();
            var hover = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            hover.callback.AddListener(_ => { if (!choosingCharacter) portrait.Wave(); });
            trigger.triggers.Add(hover);
            return portrait;
        }

        private IEnumerator ChooseCharacter(FirstPersonAvatar.BodyVariant variant, CharacterPortrait portrait)
        {
            if (choosingCharacter) yield break;
            choosingCharacter = true;
            pageGroup.interactable = false;
            if (portrait != null)
            {
                portrait.Celebrate();
                yield return new WaitForSecondsRealtime(MaintenanceUi.ReducedMotion ? .3f : .74f);
            }
            Play(pendingChapter, variant);
            if (!loading)
            {
                choosingCharacter = false;
                pageGroup.interactable = true;
            }
        }

        private void ReleaseCharacterPreviews()
        {
            malePortrait?.Dispose();
            femalePortrait?.Dispose();
            malePortrait = femalePortrait = null;
        }

        private sealed class CharacterPortrait
        {
            private readonly GameObject stage;
            private readonly Transform model;
            private readonly Camera camera;
            private readonly RenderTexture texture;
            private readonly ProceduralLimb left, right;
            private readonly Vector3 idleLeft, idleRight;
            private readonly float shoulderHeight;
            private float waveAt = -10f, pickedAt = -10f;
            private bool picked;
            private float waveAtPick, flickAtPick;
            private bool needsPaint = true;

            internal CharacterPortrait(GameObject prefab, int index, RawImage image)
            {
                int layer = LayerMask.NameToLayer("InspectionPreview");
                stage = new GameObject("Retrato de " + prefab.name) { hideFlags = HideFlags.HideInHierarchy };
                stage.transform.position = new Vector3(10000f + index * 24f, 0f, 0f);
                model = Instantiate(prefab, stage.transform).transform;
                var animator = model.GetComponent<Animator>();
                animator.enabled = false;
                foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                foreach (var part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = layer;
                // The authored hand bounds cover the rest pose. The portrait waves far outside those bounds.
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin.name.Contains("ManoBase")) skin.updateWhenOffscreen = true;
                left = MakeArm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal);
                right = MakeArm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal);
                shoulderHeight = model.InverseTransformPoint(right.Upper.position).y;
                idleLeft = new Vector3(.254f, shoulderHeight - .438f, -.070f);
                idleRight = new Vector3(-.254f, shoulderHeight - .438f, -.070f);

                camera = new GameObject("Cámara de retrato").AddComponent<Camera>();
                camera.transform.SetParent(stage.transform, false);
                camera.transform.localPosition = new Vector3(0f, shoulderHeight - .12f, -3.5f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(210, 198, 166, 255);
                camera.orthographic = true;
                camera.orthographicSize = .54f;
                camera.farClipPlane = 8f;
                camera.cullingMask = 1 << layer;
                camera.allowHDR = false;
                camera.enabled = false;
                texture = new RenderTexture(344, 408, 24) { name = prefab.name + " · retrato", antiAliasing = 2 };
                camera.targetTexture = texture;
                image.texture = texture;
                AddLight(new Vector3(-1.1f, 2.1f, -1.7f), new Color(1f, .91f, .79f), 10f);
                AddLight(new Vector3(1.4f, 1.6f, -.9f), new Color(.82f, .91f, 1f), 4f);
                Render();
            }

            private void AddLight(Vector3 position, Color color, float intensity)
            {
                var light = new GameObject("Luz de retrato").AddComponent<Light>();
                light.transform.SetParent(stage.transform, false);
                light.transform.localPosition = position;
                light.type = LightType.Point;
                light.range = 5f;
                light.cullingMask = camera.cullingMask;
                light.color = color;
                light.intensity = intensity;
            }

            private static ProceduralLimb MakeArm(Animator animator, HumanBodyBones shoulder, HumanBodyBones elbow,
                HumanBodyBones wrist, HumanBodyBones finger)
            {
                var hand = animator.GetBoneTransform(wrist);
                var forward = animator.GetBoneTransform(finger).position - hand.position;
                return new ProceduralLimb(animator.GetBoneTransform(shoulder), animator.GetBoneTransform(elbow),
                    hand, Quaternion.LookRotation(forward, Vector3.up));
            }

            internal void Wave()
            {
                if (!picked && Time.unscaledTime - waveAt >= 1.05f) waveAt = Time.unscaledTime;
            }

            internal void Celebrate()
            {
                float waveAge = Time.unscaledTime - waveAt;
                waveAtPick = WaveWeight(waveAge);
                flickAtPick = Mathf.Sin(waveAge * 19f);
                picked = true;
                pickedAt = Time.unscaledTime;
            }

            private static float WaveWeight(float age) => Mathf.SmoothStep(0f, 1f, age / .22f) *
                (1f - Mathf.SmoothStep(0f, 1f, (age - .72f) / .28f));

            internal void Render()
            {
                float waveAge = Time.unscaledTime - waveAt;
                float choiceAge = Time.unscaledTime - pickedAt;
                bool moving = picked ? choiceAge < .54f : waveAge < 1.02f;
                if (!moving && !needsPaint) return;
                needsPaint = moving;
                float handsOnHips = picked ? Mathf.SmoothStep(0f, 1f, choiceAge / .34f) : 0f;
                bool reduced = MaintenanceUi.ReducedMotion;
                float wave = (reduced ? .72f : 1f) * (picked ? waveAtPick : WaveWeight(waveAge));
                float flick = reduced ? 0f : (picked ? flickAtPick : Mathf.Sin(waveAge * 19f)) * wave;
                float bounce = picked && !reduced ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(choiceAge / .53f)) : 0f;
                model.localPosition = Vector3.up * (.024f * bounce);
                model.localRotation = Quaternion.Euler(-2f * bounce, -4f * handsOnHips, 0f);
                var headward = Vector3.up * shoulderHeight;
                var waveHand = headward + new Vector3(-.34f - .052f * flick, .234f, -.095f);
                var leftHip = headward + new Vector3(.174f, -.359f, -.014f);
                var rightHip = headward + new Vector3(-.174f, -.349f, -.023f);
                Solve(left, Vector3.Lerp(idleLeft, leftHip, handsOnHips), 1f, handsOnHips, 0f, 0f);
                Solve(right, Vector3.Lerp(Vector3.Lerp(idleRight, waveHand, wave), rightHip, handsOnHips),
                    -1f, handsOnHips, wave, flick);
                camera.Render();
            }

            private void Solve(ProceduralLimb arm, Vector3 position, float side, float handsOnHips, float wave, float flick)
            {
                Vector3 fingers = Vector3.Slerp(new Vector3(-side * .12f, -1f, -.065f), new Vector3(-.21f * flick, 1f, .065f), wave);
                fingers = Vector3.Slerp(fingers, new Vector3(-side * .33f, -.38f, -.87f), handsOnHips);
                Vector3 back = Vector3.Slerp(Vector3.right * side, Vector3.forward, wave);
                back = Vector3.Slerp(back, new Vector3(side * .85f, .35f, -.2f), handsOnHips);
                Vector3 pole = Vector3.Lerp(new Vector3(side * .6f, -1f, -.24f), new Vector3(side, -.34f, .34f), handsOnHips);
                arm.Solve(model.TransformPoint(position), model.TransformDirection(pole),
                    model.rotation * Quaternion.LookRotation(fingers, back));
            }

            internal void Dispose()
            {
                if (camera != null) camera.targetTexture = null;
                if (texture != null)
                {
                    texture.Release();
                    Destroy(texture);
                }
                if (stage != null) Destroy(stage);
            }
        }
    }
}
