using System;
using UnityEngine;

namespace Personajes
{
    [DisallowMultipleComponent]
    public sealed class PlayerIndumentaria : MonoBehaviour, EcoElectry.Unity.Levels.IWorkshopProtection
    {
        [SerializeField] private SkinnedMeshRenderer[] guantes;
        [SerializeField] private SkinnedMeshRenderer[] botas;
        [SerializeField] private SkinnedMeshRenderer[] casco;
        [SerializeField] private SkinnedMeshRenderer cabello;
        [SerializeField] private SkinnedMeshRenderer[] manosBase;
        [SerializeField] private Renderer[] calzadoBase;
        [SerializeField] private Transform pecho, cabeza, pieIzquierdo, puntaIzquierda;
        [SerializeField] private Transform[] brazos, antebrazos, manos;
        [SerializeField, Min(0.25f)] private float duracion = 1.65f;

        private readonly Quaternion[] rotations = new Quaternion[6];
        private bool puttingOn;
        private float elapsed;

        public bool GuantesPuestos { get; private set; }
        public bool BotasPuestas { get; private set; }
        public bool CascoPuesto { get; private set; }
        public bool PoniendoGuantes => puttingOn;
        public event Action AlCambiarEquipo;

        public void Equip(EcoElectry.Unity.Levels.WorkshopProtection item)
        {
            switch (item)
            {
                case EcoElectry.Unity.Levels.WorkshopProtection.Gloves: SetGuantes(true); break;
                case EcoElectry.Unity.Levels.WorkshopProtection.Helmet: SetCasco(true); break;
                case EcoElectry.Unity.Levels.WorkshopProtection.Boots: SetBotas(true); break;
            }
        }

        public void EquipGlove(bool right) => SetGloveFit(right, true, 0f, 0f);

        public void SetGloveFit(bool right, bool visible, float slide, float cuff)
        {
            int i = right ? 1 : 0;
            if (guantes == null || guantes.Length <= i || guantes[i] == null) return;
            guantes[i].enabled = visible;
            if (manosBase != null && manosBase.Length > i && manosBase[i] != null)
                manosBase[i].enabled = !visible;
            Peso(guantes[i],"Deslizar",Mathf.Clamp01(slide) * 100f);
            Peso(guantes[i],"PunoAbierto",Mathf.Clamp01(cuff) * 100f);
        }

        public void Configurar(SkinnedMeshRenderer[] guantesPorLado,
            SkinnedMeshRenderer[] botasSeguridad, SkinnedMeshRenderer[] cascoSeguridad,
            Renderer[] zapatos, SkinnedMeshRenderer pelo, SkinnedMeshRenderer[] pielManos,
            Transform torso, Transform head, Transform pie, Transform punta,
            Transform[] upperArms, Transform[] lowerArms, Transform[] hands)
        {
            guantes = guantesPorLado;
            botas = botasSeguridad;
            casco = cascoSeguridad;
            calzadoBase = zapatos;
            cabello = pelo;
            manosBase = pielManos;
            pecho = torso;
            cabeza = head;
            pieIzquierdo = pie;
            puntaIzquierda = punta;
            brazos = upperArms;
            antebrazos = lowerArms;
            manos = hands;
            AplicarGuantes(false);
            SetBotas(false);
            SetCasco(false);
        }

        public void SetGuantes(bool puesto)
        {
            if (puttingOn)
            {
                RestaurarBrazos();
                puttingOn = false;
            }
            AplicarGuantes(puesto);
        }

        public void SetBotas(bool puesto)
        {
            BotasPuestas = puesto;
            Visibles(botas, puesto);
            Visibles(calzadoBase, !puesto);
            AlCambiarEquipo?.Invoke();
        }

        public void SetCasco(bool puesto)
        {
            CascoPuesto = puesto;
            Visibles(casco, puesto);
            Peso(cabello, "AjusteCasco", puesto ? 100 : 0);
            AlCambiarEquipo?.Invoke();
        }

        public bool PonerGuantesAnimado()
        {
            if (puttingOn || GuantesPuestos || guantes == null || guantes.Length != 2 || pecho == null)
                return false;
            for (int i = 0; i < 2; i++)
            {
                rotations[i * 3] = brazos[i].localRotation;
                rotations[i * 3 + 1] = antebrazos[i].localRotation;
                rotations[i * 3 + 2] = manos[i].localRotation;
            }
            elapsed = 0;
            puttingOn = true;
            return true;
        }

        private void LateUpdate()
        {
            if (puttingOn)
                AvanzarGuantes(Time.deltaTime);
        }

        // The caller can also step the animation deterministically in a sequencer or test.
        public void AvanzarGuantes(float segundos)
        {
            if (!puttingOn)
                return;

            elapsed += Mathf.Max(0, segundos);
            float t = Mathf.Clamp01(elapsed / duracion);
            RestaurarBrazos();
            if (t >= 1)
            {
                puttingOn = false;
                AplicarGuantes(true);
                return;
            }

            PesarGuante(0, t, 0.18f, 0.42f);
            PesarGuante(1, t, 0.57f, 0.81f);
            float poseWeight = Ease(0, 0.18f, t) * (1 - Ease(0.82f, 1, t));
            float changeHands = Ease(0.42f, 0.57f, t);
            EnsayarBrazos(poseWeight, changeHands);
        }

        private static float Ease(float desde, float hasta, float valor)
        {
            float u = Mathf.InverseLerp(desde, hasta, valor);
            return u * u * (3 - 2 * u);
        }

        private void PesarGuante(int lado, float t, float inicio, float fin)
        {
            var guante = guantes[lado];
            guante.enabled = t >= inicio;
            float puesta = Ease(inicio, fin, t);
            Peso(guante, "Deslizar", 100 * (1 - puesta));
            Peso(guante, "PunoAbierto", 95 * Mathf.Sin(Mathf.PI * puesta));
            if (manosBase != null && lado < manosBase.Length && manosBase[lado] != null)
                manosBase[lado].enabled = puesta < .73f;
        }

        private void EnsayarBrazos(float peso, float cambio)
        {
            Vector3 arriba = (cabeza.position - pecho.position).normalized;
            Vector3 izquierda = Vector3.ProjectOnPlane(brazos[0].position - brazos[1].position, arriba).normalized;
            Vector3 frente = Vector3.ProjectOnPlane(puntaIzquierda.position - pieIzquierdo.position, arriba).normalized;
            if (frente.sqrMagnitude < 0.5f || izquierda.sqrMagnitude < 0.5f)
                return;

            float ancho = Vector3.Distance(brazos[0].position, brazos[1].position);
            Vector3 centro = pecho.position + frente * (ancho * 0.73f) - arriba * (ancho * 0.28f);
            Vector3 manoPuestaL = centro + izquierda * ancho * 0.48f + frente * ancho * 0.13f;
            Vector3 manoPuestaR = centro - izquierda * ancho * 0.48f + frente * ancho * 0.13f;
            Vector3 agarreL = manoPuestaR + izquierda * ancho * 0.12f - frente * ancho * 0.17f;
            Vector3 agarreR = manoPuestaL - izquierda * ancho * 0.12f - frente * ancho * 0.17f;

            ResolverBrazo(0, Vector3.Lerp(manoPuestaL, agarreL, cambio), izquierda, arriba, peso);
            ResolverBrazo(1, Vector3.Lerp(agarreR, manoPuestaR, cambio), -izquierda, arriba, peso);
        }

        private void ResolverBrazo(int lado, Vector3 objetivo, Vector3 exterior, Vector3 arriba, float peso)
        {
            Transform brazo = brazos[lado], antebrazo = antebrazos[lado], mano = manos[lado];
            Vector3 hombro = brazo.position;
            float a = Vector3.Distance(hombro, antebrazo.position);
            float b = Vector3.Distance(antebrazo.position, mano.position);
            Vector3 vector = objetivo - hombro;
            if (vector.sqrMagnitude < 1e-8f || a < 0.01f || b < 0.01f)
                return;

            Vector3 direccion = vector.normalized;
            float distancia = Mathf.Clamp(vector.magnitude, Mathf.Abs(a - b) + 0.001f, a + b - 0.002f);
            Vector3 plano = Vector3.ProjectOnPlane(exterior - arriba * 0.70f, direccion).normalized;
            if (plano.sqrMagnitude < 0.5f)
                plano = Vector3.ProjectOnPlane(arriba, direccion).normalized;
            float proyeccion = (a * a + distancia * distancia - b * b) / (2 * distancia);
            float altura = Mathf.Sqrt(Mathf.Max(0, a * a - proyeccion * proyeccion));
            Vector3 codo = hombro + direccion * proyeccion + plano * altura;
            Vector3 muneca = hombro + direccion * distancia;

            Quaternion inicialBrazo = brazo.localRotation;
            Quaternion inicialAntebrazo = antebrazo.localRotation;
            brazo.rotation = Quaternion.FromToRotation(antebrazo.position - hombro, codo - hombro) * brazo.rotation;
            antebrazo.rotation = Quaternion.FromToRotation(mano.position - antebrazo.position, muneca - codo) * antebrazo.rotation;
            brazo.localRotation = Quaternion.Slerp(inicialBrazo, brazo.localRotation, peso);
            antebrazo.localRotation = Quaternion.Slerp(inicialAntebrazo, antebrazo.localRotation, peso);
        }

        private void OnDisable()
        {
            if (puttingOn)
                SetGuantes(false);
        }

        private void RestaurarBrazos()
        {
            for (int i = 0; i < 2; i++)
            {
                brazos[i].localRotation = rotations[i * 3];
                antebrazos[i].localRotation = rotations[i * 3 + 1];
                manos[i].localRotation = rotations[i * 3 + 2];
            }
        }

        private void AplicarGuantes(bool puesto)
        {
            GuantesPuestos = puesto;
            Visibles(guantes, puesto);
            Visibles(manosBase, !puesto);
            if (guantes != null)
                foreach (var guante in guantes)
                {
                    Peso(guante, "PunoAbierto", 0);
                    Peso(guante, "Deslizar", 0);
                }
            AlCambiarEquipo?.Invoke();
        }

        private static void Visibles(Renderer[] lista, bool visible)
        {
            if (lista == null)
                return;
            foreach (var item in lista)
                if (item != null)
                    item.enabled = visible;
        }

        private static void Peso(SkinnedMeshRenderer pieza, string forma, float valor)
        {
            if (pieza == null || pieza.sharedMesh == null)
                return;
            Mesh malla = pieza.sharedMesh;
            for (int i = 0; i < malla.blendShapeCount; i++)
            {
                string nombre = malla.GetBlendShapeName(i);
                if (nombre == forma || nombre.EndsWith("." + forma, StringComparison.Ordinal))
                    pieza.SetBlendShapeWeight(i, valor);
            }
        }
    }
}
