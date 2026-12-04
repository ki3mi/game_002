using System.Collections.Generic;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public sealed partial class Level01Maintenance
    {
        private const float MapWallMargin = .21f;
        private static readonly Color DoorInk = new Color32(93,66,42,242);
        private readonly List<Rect> mapWalls = new();
        private readonly List<(Vector2 Hinge, Vector2 Closed, float Swing)> mapDoors = new();
        private readonly List<Rect> mappedFloor = new();
        private readonly List<Vector2> visibleWallRuns = new();

        private void CacheMapArchitecture()
        {
            foreach (MeshRenderer mesh in origin.GetComponentsInChildren<MeshRenderer>())
            {
                Transform piece = mesh.transform;
                Transform support = piece.parent;
                if (support == null) continue;
                string name = piece.name;
                // The ground-plan surface of a wall is the plaster block, above its trim.
                if (support.name == "Muro" && name is ("Yeso" or "Jamba izquierda" or "Jamba derecha") ||
                    support.name == "Ventanal" && name == "Antepecho" ||
                    support.name == "Cuarto de limpieza" && name.EndsWith(" Yeso",System.StringComparison.Ordinal))
                {
                    mapWalls.Add(MapFootprint(mesh.bounds));
                    continue;
                }
                if (name == "PuertaInterior_Marco")
                    AddMapDoor(MapFootprint(mesh.bounds),support.Find("PuertaInterior_PivoteBisagra"));
                else if (name == "PuertaCortafuego_Marco_Dintel" && piece.IsChildOf(upperExit))
                    AddMapDoor(MapFootprint(mesh.bounds),support.Find("PuertaCortafuego_PivoteBisagra"));
                else if (name == "Dintel de entrada" && support.name == "Puertas acristaladas de entrada")
                {
                    Rect opening = MapFootprint(mesh.bounds);
                    Rect left = Rect.MinMaxRect(opening.center.x,opening.yMin,opening.xMax,opening.yMax);
                    Rect right = Rect.MinMaxRect(opening.xMin,opening.yMin,opening.center.x,opening.yMax);
                    AddMapDoor(left,support.Find("Bisagra izquierda"));
                    AddMapDoor(right,support.Find("Bisagra derecha"));
                }
            }
        }

        private Rect MapFootprint(Bounds bounds)
        {
            Vector3 center = origin.InverseTransformPoint(bounds.center);
            Vector3 size = bounds.size;
            return new Rect(center.x - size.x * .5f,center.z - size.z * .5f,size.x,size.z);
        }

        private void AddMapDoor(Rect frame,Transform pivot)
        {
            if (pivot == null) return;
            Vector3 local = origin.InverseTransformPoint(pivot.position);
            Vector2 hinge = new(local.x,local.z);
            bool horizontal = frame.width > frame.height;
            Vector2 closed = horizontal
                ? new Vector2(2f * frame.center.x - hinge.x,hinge.y)
                : new Vector2(hinge.x,2f * frame.center.y - hinge.y);
            if ((closed - hinge).sqrMagnitude < .04f) return;
            float swing = pivot.name.IndexOf("derech",System.StringComparison.OrdinalIgnoreCase) >= 0 ? -90f : 90f;
            mapDoors.Add((hinge,closed,swing));
        }

        private void DrawMapArchitecture(Vector2 pageCenter,Vector2 worldCenter,float density)
        {
            if (Event.current.type != EventType.Repaint) return;
            mappedFloor.Clear();
            for (int i = 0; i < tiles.Length; i++)
            {
                if (!visited[i] || inkProgress[i] <= 0f) continue;
                Rect cell = tiles[i].Floor;
                // Clip the drawing to discovered floor, including the walls on its boundary.
                cell.xMax = cell.xMin + cell.width * inkProgress[i] + MapWallMargin;
                cell.xMin -= MapWallMargin;
                cell.yMin -= MapWallMargin;
                cell.yMax += MapWallMargin;
                mappedFloor.Add(cell);
            }
            Vector2 Plot(Vector2 p) => pageCenter + new Vector2(p.x - worldCenter.x,worldCenter.y - p.y) * density;

            foreach (Rect wall in mapWalls)
            {
                bool horizontal = wall.width > wall.height;
                float axis = horizontal ? wall.center.y : wall.center.x;
                Vector2 a = horizontal ? new Vector2(wall.xMin,axis) : new Vector2(axis,wall.yMin);
                Vector2 b = horizontal ? new Vector2(wall.xMax,axis) : new Vector2(axis,wall.yMax);
                float weight = Mathf.Max(2.3f,(horizontal ? wall.height : wall.width) * density);
                CollectWallRuns(wall,horizontal,axis);
                foreach (Vector2 run in visibleWallRuns)
                {
                    if (horizontal) { a.x = run.x; b.x = run.y; }
                    else { a.y = run.x; b.y = run.y; }
                    PencilStroke(Plot(a),Plot(b),1f,Pencil,weight);
                }
            }
            foreach (var door in mapDoors)
            {
                Vector2 center = (door.Hinge + door.Closed) * .5f;
                if (!MappedFloorContains(center)) continue;
                Vector2 hinge = Plot(door.Hinge), latch = Plot(door.Closed);
                Vector2 leaf = latch - hinge;
                Vector2 last = latch;
                for (int step = 1; step <= 8; step++)
                {
                    Vector2 next = hinge + (Vector2)(Quaternion.Euler(0f,0f,door.Swing * step / 8f) * leaf);
                    PencilStroke(last,next,1f,DoorInk,1.55f);
                    last = next;
                }
                PencilStroke(hinge,last,1f,DoorInk,2.2f);
                Vector2 threshold = leaf.normalized;
                PencilStroke(hinge - threshold * 1.5f,hinge + threshold * 1.5f,1f,DoorInk,2.7f);
                PencilStroke(latch - threshold * 1.5f,latch + threshold * 1.5f,1f,DoorInk,2.7f);
            }
        }

        private bool MappedFloorContains(Vector2 point)
        {
            foreach (Rect floor in mappedFloor)
                if (floor.Contains(point)) return true;
            return false;
        }

        private void CollectWallRuns(Rect wall,bool horizontal,float axis)
        {
            visibleWallRuns.Clear();
            foreach (Rect floor in mappedFloor)
            {
                if (horizontal ? axis < floor.yMin || axis > floor.yMax : axis < floor.xMin || axis > floor.xMax)
                    continue;
                float start = horizontal ? Mathf.Max(wall.xMin,floor.xMin) : Mathf.Max(wall.yMin,floor.yMin);
                float end = horizontal ? Mathf.Min(wall.xMax,floor.xMax) : Mathf.Min(wall.yMax,floor.yMax);
                if (end > start) visibleWallRuns.Add(new Vector2(start,end));
            }
            if (visibleWallRuns.Count < 2) return;
            visibleWallRuns.Sort((left,right) => left.x.CompareTo(right.x));
            int current = 0;
            for (int i = 1; i < visibleWallRuns.Count; i++)
            {
                Vector2 merged = visibleWallRuns[current], next = visibleWallRuns[i];
                if (merged.y >= next.x) visibleWallRuns[current] = new Vector2(merged.x,Mathf.Max(merged.y,next.y));
                else visibleWallRuns[++current] = next;
            }
            visibleWallRuns.RemoveRange(current + 1,visibleWallRuns.Count - current - 1);
        }
    }
}
