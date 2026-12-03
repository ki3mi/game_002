using System;
using EcoElectry.Unity.Player;
using UnityEngine;

namespace Personajes
{
    [DefaultExecutionOrder(300)]
    [DisallowMultipleComponent]
    public sealed class PlayerLimitesArticulares : MonoBehaviour, IProceduralLegLimits, IProceduralHeldArmLimits, IProceduralGripLimits
    {
        [Serializable]
        public struct Articulacion
        {
            public Transform hueso;
            public Quaternion reposo;
            public Vector3 posicionReposo;
            public Vector3 escalaReposo;
            public Quaternion marcoAnatomico;
            public Vector3 minimo;
            public Vector3 maximo;
            public float respuestaCabello;
            public bool permiteTraslacion;
        }

        [SerializeField] private Articulacion[] articulaciones;
        [SerializeField] private Transform cabeza;
        [SerializeField] private PlayerIndumentaria equipo;
        [SerializeField] private bool cabelloSecundario = true;

        private Vector3 previousPosition;
        private Vector3 previousVelocity;
        private Quaternion previousHead;
        private Vector3 swing;
        private Vector3 swingVelocity;
        private bool hasSample;
        private Transform proceduralPelvis, proceduralLeftLeg, proceduralRightLeg;
        private Transform proceduralHeldArm;
        private Transform leftGripPalm, rightGripPalm;

        public int Cantidad => articulaciones?.Length ?? 0;

        public void DelegarPiernas(Transform pelvis, Transform izquierda, Transform derecha)
        {
            proceduralPelvis = pelvis;
            proceduralLeftLeg = izquierda;
            proceduralRightLeg = derecha;
        }

        public void DelegateHeldArm(Transform upperArm) => proceduralHeldArm = upperArm;

        public void DelegateGripDigits(Transform leftPalm, Transform rightPalm)
        {
            leftGripPalm = leftPalm;
            rightGripPalm = rightPalm;
        }

        public void Configurar(Articulacion[] limites, Transform head, PlayerIndumentaria indumentaria)
        {
            articulaciones = limites;
            cabeza = head;
            equipo = indumentaria;
        }

        private void OnEnable()
        {
            hasSample = false;
            swing = Vector3.zero;
            swingVelocity = Vector3.zero;
        }

        private void LateUpdate()
        {
            AplicarLimites();
            if (cabelloSecundario)
                ActualizarCabello(Time.deltaTime);
        }

        /// <summary>Aplica límites después del Animator, el IK o el gesto de equipamiento.</summary>
        public void AplicarLimites()
        {
            if (articulaciones == null)
                return;
            foreach (var joint in articulaciones)
            {
                if (!joint.hueso)
                    continue;
                if (joint.hueso == proceduralPelvis ||
                    (proceduralLeftLeg && joint.hueso.IsChildOf(proceduralLeftLeg)) ||
                    (proceduralRightLeg && joint.hueso.IsChildOf(proceduralRightLeg)) ||
                    (proceduralHeldArm && joint.hueso.IsChildOf(proceduralHeldArm)) ||
                    (leftGripPalm && joint.hueso != leftGripPalm && joint.hueso.IsChildOf(leftGripPalm)) ||
                    (rightGripPalm && joint.hueso != rightGripPalm && joint.hueso.IsChildOf(rightGripPalm)))
                    continue;
                if (!joint.permiteTraslacion && joint.hueso.localPosition != joint.posicionReposo)
                    joint.hueso.localPosition = joint.posicionReposo;
                if (joint.hueso.localScale != joint.escalaReposo)
                    joint.hueso.localScale = joint.escalaReposo;
                Quaternion delta = Quaternion.Inverse(joint.reposo) * joint.hueso.localRotation;
                Quaternion frame = joint.marcoAnatomico;
                Vector3 angles = AngulosAnatomicos(Quaternion.Inverse(frame) * delta * frame,
                    joint.minimo, joint.maximo);
                Vector3 inside = Recortar(angles, joint.minimo, joint.maximo);
                if ((inside - angles).sqrMagnitude > 0.000001f)
                    joint.hueso.localRotation = joint.reposo * frame * RotacionAnatomica(inside) * Quaternion.Inverse(frame);
            }
        }

        /// <summary>Evalúa la inercia de los mechones desde el desplazamiento y giro de la cabeza.</summary>
        public void ActualizarCabello(float dt)
        {
            if (!cabeza || articulaciones == null || dt <= 0)
                return;
            Vector3 pos = cabeza.position;
            Quaternion rot = cabeza.rotation;
            Vector3 target = Vector3.zero;
            if (hasSample && dt < .15f && (pos - previousPosition).sqrMagnitude < .25f &&
                Quaternion.Angle(previousHead, rot) < 55f)
            {
                Vector3 velocity = (pos - previousPosition) / dt;
                Vector3 acceleration = cabeza.InverseTransformDirection((velocity - previousVelocity) / dt);
                Quaternion change = Quaternion.Inverse(previousHead) * rot;
                change.ToAngleAxis(out float degrees, out Vector3 axis);
                Vector3 angular = degrees < .005f ? Vector3.zero : axis * (Mathf.DeltaAngle(0, degrees) / dt);
                target = Vector3.ClampMagnitude(-angular * .074f + new Vector3(acceleration.z, 0, -acceleration.x) * .11f, 21);
                previousVelocity = velocity;
            }
            else
            {
                previousVelocity = Vector3.zero;
            }
            previousPosition = pos;
            previousHead = rot;
            hasSample = true;
            swing = Vector3.SmoothDamp(swing, target, ref swingVelocity, .17f, 145f, dt);
            float factor = equipo && equipo.CascoPuesto ? .16f : 1;
            foreach (var joint in articulaciones)
            {
                if (joint.respuestaCabello <= 0 || !joint.hueso)
                    continue;
                var frame = joint.marcoAnatomico;
                Quaternion parentRotation = joint.hueso.parent ? joint.hueso.parent.rotation : Quaternion.identity;
                Quaternion restFrame = parentRotation * joint.reposo * frame;
                Vector3 localSwing = Quaternion.Inverse(restFrame) * (rot * swing);
                var angles = Recortar(localSwing * (factor * joint.respuestaCabello), joint.minimo, joint.maximo);
                joint.hueso.localRotation = joint.reposo * frame * RotacionAnatomica(angles) * Quaternion.Inverse(frame);
            }
        }

        public static Quaternion RotacionAnatomica(Vector3 xyz)
        {
            return Quaternion.AngleAxis(xyz.z, Vector3.forward) * Quaternion.AngleAxis(xyz.y, Vector3.up) *
                   Quaternion.AngleAxis(xyz.x, Vector3.right);
        }

        private static Vector3 Recortar(Vector3 angles, Vector3 min, Vector3 max)
        {
            return new Vector3(Mathf.Clamp(angles.x, min.x, max.x), Mathf.Clamp(angles.y, min.y, max.y),
                Mathf.Clamp(angles.z, min.z, max.z));
        }

        private static Vector3 AngulosAnatomicos(Quaternion q, Vector3 min, Vector3 max)
        {
            Matrix4x4 m = Matrix4x4.Rotate(q);
            float sinY = Mathf.Clamp(-m.m20, -1, 1);
            float b = Mathf.Asin(sinY) * Mathf.Rad2Deg;
            float a, c;
            if (Mathf.Abs(sinY) < .999999f)
            {
                a = Mathf.Atan2(m.m21, m.m22) * Mathf.Rad2Deg;
                c = Mathf.Atan2(m.m10, m.m00) * Mathf.Rad2Deg;
            }
            else
            {
                a = Mathf.Atan2(-m.m12, m.m11) * Mathf.Rad2Deg;
                c = 0;
            }
            var primary = new Vector3(a, b, c);
            var alternate = new Vector3(Mathf.DeltaAngle(0, a + 180), Mathf.DeltaAngle(0, 180 - b),
                Mathf.DeltaAngle(0, c + 180));
            float costPrimary = (Recortar(primary, min, max) - primary).sqrMagnitude;
            float costAlternate = (Recortar(alternate, min, max) - alternate).sqrMagnitude;
            return costPrimary <= costAlternate ? primary : alternate;
        }
    }
}
