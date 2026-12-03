using System;
using EcoElectry.Unity.Player;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EcoElectry.Unity.Levels
{
    internal enum WorkshopDressingKind { Glove, Helmet, Boots, Radio, Camera, AttachCamera }

    internal readonly struct WorkshopHandPose
    {
        internal readonly Vector3 Fingers, Back;
        internal readonly float Curl, Pinch;

        internal WorkshopHandPose(Vector3 fingers, Vector3 back, float curl, float pinch = 0f)
        {
            Fingers = fingers;
            Back = back;
            Curl = curl;
            Pinch = pinch;
        }
    }

    internal sealed class WorkshopDressing
    {
        private readonly HorrorCorridorExplorer player;
        private readonly RaycastHit[] obstacles = new RaycastHit[16];
        private Transform source;
        private GameObject held;
        private WorkshopDressingKind kind;
        private Action finish, seat;
        private IWorkshopProtection gloveFit;
        private Vector3 origin, localCenter, rootPoint;
        private Quaternion originRotation;
        private Quaternion rootRotation;
        private Quaternion cuffBasis;
        private Vector3 bootRelease;
        private Vector3 pinchCorrection;
        private float elapsed;
        private bool rightGlove, commit, wasActive;

        internal WorkshopDressing(HorrorCorridorExplorer player) => this.player = player;
        internal bool Active => finish != null;

        internal void Begin(Transform item, WorkshopDressingKind type, Action after, bool rightGlove = false,
            Action onSeat = null, IWorkshopProtection glove = null)
        {
            if (Active || item == null) return;
            source = item;
            kind = type;
            this.rightGlove = rightGlove;
            finish = after;
            seat = onSeat;
            gloveFit = glove;
            rootPoint = player.transform.position;
            rootRotation = player.transform.rotation;
            elapsed = 0f;
            commit = false;
            pinchCorrection = Vector3.zero;
            wasActive = source.gameObject.activeSelf;
            held = Object.Instantiate(source.gameObject);
            held.name = "Equipo en las manos · " + source.name;
            held.SetActive(true);
            held.transform.position = source.position;
            held.transform.rotation = source.rotation;
            held.transform.localScale = source.lossyScale;
            foreach (var collider in held.GetComponentsInChildren<Collider>()) collider.enabled = false;
            foreach (var animator in held.GetComponentsInChildren<Animator>()) animator.enabled = false;
            var renderers = held.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Cancel(); return; }
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            originRotation = held.transform.rotation;
            localCenter = held.transform.InverseTransformPoint(bounds.center);
            origin = kind == WorkshopDressingKind.AttachCamera ? Space(.23f,1.20f,.36f) : bounds.center;
            cuffBasis = Quaternion.identity;
            if (kind == WorkshopDressingKind.Glove && held.transform.Find("Puño del guante") is Transform cuff)
            {
                origin = cuff.position;
                localCenter = cuff.localPosition;
                cuffBasis = cuff.localRotation;
            }
            MoveVisual(origin,originRotation);
            source.gameObject.SetActive(false);
        }

        internal void Tick()
        {
            if (!Active) return;
            if (!player || !player.isActiveAndEnabled) { Cancel(); return; }
            elapsed += Time.deltaTime;
            if (kind == WorkshopDressingKind.Glove)
            {
                AnimateGlove();
                return;
            }
            float duration = kind == WorkshopDressingKind.Boots ? 1.78f : kind == WorkshopDressingKind.Helmet ? 1.40f : .88f;
            float t = Mathf.Clamp01(elapsed / duration);
            float weight = Ease(0,.18f,t) * (1f-Ease(.82f,1,t));
            float crouch = kind == WorkshopDressingKind.Boots ? Ease(.44f,.73f,t) * (1f-Ease(.86f,1,t)) : 0f;
            Vector3 destination = kind switch
            {
                WorkshopDressingKind.Helmet => Space(0,player.WorkshopEyeHeight+.13f,.08f),
                WorkshopDressingKind.Boots => Space(0,.43f,.10f),
                WorkshopDressingKind.Radio => Space(.28f,.94f,.19f),
                WorkshopDressingKind.AttachCamera => Space(.165f,player.WorkshopEyeHeight+.105f,.26f),
                _ => Space(.22f,1.23f,.37f)
            };
            Vector3 clearance = origin + Vector3.up * .19f;
            float sideOffset = Mathf.Clamp(Vector3.Dot(destination-rootPoint,rootRotation*Vector3.right),-.21f,.23f);
            Vector3 front = kind == WorkshopDressingKind.Boots ? Space(0,1.32f,.09f) : Space(sideOffset,1.23f,.53f);
            Vector3 goal = t < .31f ? Vector3.Lerp(origin,clearance,Ease(.03f,.31f,t)) :
                t < .58f ? Vector3.Lerp(clearance,front,Ease(.31f,.58f,t)) : Vector3.Lerp(front,destination,Ease(.58f,.82f,t));
            if (kind == WorkshopDressingKind.Helmet && t > .31f)
                goal += Vector3.up * (.15f * Ease(.37f,.64f,t) * (1f-Ease(.67f,.82f,t)));
            Vector3 at = commit
                ? kind == WorkshopDressingKind.Boots ? Vector3.Lerp(bootRelease,destination,Ease(.82f,.96f,t)) : destination
                : StopAtObstacle(held.transform.TransformPoint(localCenter),goal);
            Quaternion rotation = Quaternion.Slerp(originRotation,rootRotation * Quaternion.Euler(
                kind == WorkshopDressingKind.Radio ? 74f : 0f,180f,0f),Ease(.32f,.78f,t));
            if (!commit) MoveVisual(at,rotation);

            Vector3 side = rootRotation * Vector3.right;
            Vector3 forward = rootRotation * Vector3.forward;
            float spread = kind == WorkshopDressingKind.Helmet ? .157f : kind == WorkshopDressingKind.Boots ? .16f : .075f;
            bool twoHands = kind is WorkshopDressingKind.Helmet or WorkshopDressingKind.Boots;
            Vector3 left = at - side * spread - forward * .063f;
            Vector3 right = at + side * spread - forward * .063f;
            player.SetWorkshopPose(weight,crouch,twoHands ? left : null,right);
            if (!commit && t >= .82f)
            {
                if (kind == WorkshopDressingKind.Boots)
                {
                    // Finish dressing during the crouch, even if the bench limits the visible prop's travel.
                    bootRelease = at;
                    held.SetActive(false);
                }
                else if (Vector3.Distance(at,destination) > .14f) { Cancel(); return; }
                commit = true;
                if (seat != null)
                {
                    held.SetActive(false);
                    seat();
                }
            }
            if (t >= 1f) Complete();
        }

        private void AnimateGlove()
        {
            if (gloveFit == null) { Cancel(); return; }
            float t = Mathf.Clamp01(elapsed / (rightGlove ? 1.80f : 2.02f));
            Vector3 forward = rootRotation * Vector3.forward;
            Vector3 side = rootRotation * Vector3.right * (rightGlove ? 1f : -1f);
            Vector3 fingers = (Vector3.up * .82f + forward * .34f - side * .32f).normalized;
            Vector3 back = Vector3.ProjectOnPlane(-forward + side * .18f, fingers).normalized;
            float entry = Ease(.41f,.69f,t);
            float slide = .66f * (1f - entry);
            float tug = Pulse(.68f,.05f,.13f,t) + .62f * Pulse(.785f,.026f,.085f,t);
            float elastic = t < .76f ? 0f : Mathf.Exp(-(t-.76f)*19f) * Mathf.Sin((t-.76f)*56f);
            float settle = Ease(.85f,.95f,t);
            Vector3 wrist = Space(rightGlove ? .11f : -.11f, player.WorkshopEyeHeight - .30f, .41f) -
                fingers * (.035f * slide + .018f * tug) + side * (.025f * settle);
            Vector3 cuff = wrist + fingers * (.059f * slide - .045f);
            Quaternion gloveRotation = Quaternion.LookRotation(fingers, back) * Quaternion.Inverse(cuffBasis);

            const float transfer = .42f;
            if (t < transfer)
            {
                Vector3 raised = origin + Vector3.up * .12f;
                Vector3 target = t < .18f ? Vector3.Lerp(origin, raised, Ease(.08f,.18f,t)) :
                    Vector3.Lerp(raised, cuff, Ease(.18f,transfer,t));
                float turn = Ease(.12f,transfer,t);
                // The loose glove swings under the pinch before the other hand supports it.
                Quaternion swing = Quaternion.AngleAxis(Mathf.Sin(turn * Mathf.PI) * 19f, forward);
                cuff = StopAtObstacle(held.transform.TransformPoint(localCenter), target);
                MoveVisual(cuff, swing * Quaternion.Slerp(originRotation, gloveRotation, turn));
            }
            else
            {
                if (!commit) held.SetActive(false);
                commit = true;
                float opening = Mathf.Lerp(.92f,.10f,entry) * (1f-settle) + .60f*tug + .16f*elastic;
                gloveFit.SetGloveFit(rightGlove, true, slide, opening);
            }

            // The cuff still covers the wrist as the skinned glove takes over from the loose prop.
            wrist -= fingers * (.10f * (1f-Ease(.23f,transfer,t)));
            float contact = Ease(.43f,.51f,t) * (1f-Ease(.83f,.93f,t));
            if (t >= transfer)
                cuff = Vector3.Lerp(cuff,player.WorkshopCuffCenter(rightGlove,.059f * slide - .045f),contact);
            Vector3 pinchPoint = cuff + back * (.022f + .007f * tug) - side * .018f * contact;
            Vector3 support = pinchPoint - side * (.071f + .11f*settle) -
                forward * (.060f + .028f*settle) - Vector3.up * (.021f + .085f*settle);
            Vector3 contactError = pinchPoint - player.WorkshopPinchCenter(!rightGlove);
            // Let the wrist close the gap left by arm reach limits while the fingertips hold the cuff edge.
            pinchCorrection = Vector3.ClampMagnitude(pinchCorrection +
                Vector3.ClampMagnitude(contactError,.085f) * (1f-Mathf.Exp(-11f*Time.deltaTime)) * contact,.072f);
            support += pinchCorrection * contact;
            float pinch = Ease(.045f,.11f,t) * (1f-Ease(.855f,.96f,t));
            float flex = .07f + .46f * Pulse(.87f,.045f,.084f,t);
            var fitting = new WorkshopHandPose(fingers,back,flex);
            var supporting = new WorkshopHandPose((pinchPoint-support).normalized,forward - Vector3.up*.18f,.24f,pinch);
            float weight = Ease(0,.11f,t) * (1f-Ease(.90f,1f,t));
            player.SetWorkshopPose(weight,0f,rightGlove ? support : wrist,rightGlove ? wrist : support,
                rightGlove ? supporting : fitting,rightGlove ? fitting : supporting);
            if (t >= 1f) Complete();
        }

        private void Complete()
        {
            Action completed = finish;
            Clear();
            completed();
        }

        private static float Pulse(float start, float rise, float release, float t) =>
            Ease(start,start+rise,t) * (1f-Ease(start+rise,start+rise+release,t));

        private Vector3 Space(float x,float y,float z) => rootPoint + rootRotation * new Vector3(x,y,z);

        private Vector3 StopAtObstacle(Vector3 from,Vector3 to)
        {
            Vector3 motion = to-from;
            float distance = motion.magnitude;
            if (distance < .001f) return to;
            Vector3 unit = motion / distance;
            int count = Physics.SphereCastNonAlloc(from,.045f,unit,obstacles,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = obstacles[i];
                if (hit.distance > .005f && !hit.transform.IsChildOf(player.transform))
                    distance = Mathf.Min(distance,Mathf.Max(0f,hit.distance-.012f));
            }
            return from + unit * distance;
        }

        private void MoveVisual(Vector3 center, Quaternion rotation)
        {
            held.transform.rotation = rotation;
            held.transform.position += center - held.transform.TransformPoint(localCenter);
        }

        internal void Cancel()
        {
            if (kind == WorkshopDressingKind.Glove) gloveFit?.SetGloveFit(rightGlove,false,0f,0f);
            if (source != null) source.gameObject.SetActive(wasActive);
            Clear();
        }

        private void Clear()
        {
            if (held != null) Object.Destroy(held);
            held = null;
            finish = null;
            seat = null;
            gloveFit = null;
            player?.SetWorkshopPose(0,0,null,null);
        }

        private static float Ease(float a,float b,float t) => Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(a,b,t));
    }
}
