using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public sealed partial class Level01Maintenance
    {
        private bool ClearSight(Vector3 from,Vector3 to,float surfaceOffset = .06f)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            return distance <= surfaceOffset ||
                !explorer.TryAimHit(new Ray(from,delta / distance),distance - surfaceOffset,
                    QueryTriggerInteraction.Ignore,out _);
        }

        private void RegisterSighting(AnomalySpecies species,Vector3 face)
        {
            if (encounteredAnomalies.Contains(species)) return;
            Vector3 screen = view.WorldToViewportPoint(face);
            if (InsidePicture(screen,.04f) && ClearSight(view.transform.position,face))
                encounteredAnomalies.Add(species);
        }

        private bool FaceOverlapsReticle(Vector3 center,float faceRadius,float viewportRadius)
        {
            Vector2 reticle = explorer.AimScreenPoint();
            float radius = view.pixelHeight * viewportRadius;
            Vector3 nearest = view.WorldToScreenPoint(center);
            if (nearest.z < view.nearClipPlane) return false;
            Vector3 edge = view.WorldToScreenPoint(center + view.transform.right * faceRadius);
            float projected = Mathf.Abs(edge.x - nearest.x);
            Vector2 offset = reticle - (Vector2)nearest;
            float reach = radius + projected;
            if (offset.sqrMagnitude > reach * reach) return false;
            Vector2 intoReticle = offset.sqrMagnitude > 1f ? offset.normalized : Vector2.zero;
            Vector3 direction = (view.transform.right * intoReticle.x + view.transform.up * intoReticle.y);
            Vector3 visiblePart = center + direction * (faceRadius * .86f);
            return ClearSight(view.transform.position,visiblePart);
        }

        internal string CenteredAnomalyForEvidence()
        {
            if (view == null || attackTime >= 0f) return null;
            Vector3 face;
            Bounds bounds;
            AnomalySpecies species = encounterActive ? activeSpecies : AnomalySpecies.Vigia;
            if (species == AnomalySpecies.Vigia)
            {
                if (vigiaRenderer == null || !vigiaRenderer.gameObject.activeInHierarchy) return null;
                face = VigiaFace;
                bounds = vigiaRenderer.bounds;
            }
            else
            {
                if (creature == null || !creature.isActiveAndEnabled) return null;
                face = creature.FaceCenter;
                bounds = creature.VisualBounds;
            }
            if (!ProperlyFramed(bounds,face)) return null;
            encounteredAnomalies.Add(species);
            return species switch
            {
                AnomalySpecies.Susurrador => "susurrador",
                AnomalySpecies.Parca => "parca",
                _ => "vigia"
            };
        }

        private bool ProperlyFramed(Bounds bounds,Vector3 face)
        {
            Vector3 cameraPosition = view.transform.position;
            Vector3 center = view.WorldToViewportPoint(bounds.center);
            Vector2 relativeCenter = new((center.x - .5f) * view.aspect,center.y - .5f);
            if (relativeCenter.sqrMagnitude > .19f * .19f ||
                !InsidePicture(view.WorldToViewportPoint(face),.08f) ||
                !ClearSight(cameraPosition,face) || !ClearSight(cameraPosition,bounds.center)) return false;

            Vector2 minimum = Vector2.one, maximum = Vector2.zero;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,new Vector3(
                    (i & 1) == 0 ? -1f : 1f,(i & 2) == 0 ? -1f : 1f,(i & 4) == 0 ? -1f : 1f));
                Vector3 projected = view.WorldToViewportPoint(corner);
                if (!InsidePicture(projected,.07f)) return false;
                minimum = Vector2.Min(minimum,projected);
                maximum = Vector2.Max(maximum,projected);
            }

            Vector2 extent = maximum - minimum;
            if (Mathf.Max(extent.y,extent.x * view.aspect) < .107f) return false;
            Vector3 lower = bounds.center - Vector3.up * (bounds.extents.y * .67f);
            Vector3 side = view.transform.right * (.50f * Mathf.Max(bounds.extents.x,bounds.extents.z));
            return ClearSight(cameraPosition,lower) && ClearSight(cameraPosition,bounds.center + side) &&
                ClearSight(cameraPosition,bounds.center - side);
        }

        private bool InsidePicture(Vector3 viewport,float margin) =>
            viewport.z > view.nearClipPlane && viewport.x >= margin && viewport.x <= 1f - margin &&
            viewport.y >= margin && viewport.y <= 1f - margin;
    }
}
