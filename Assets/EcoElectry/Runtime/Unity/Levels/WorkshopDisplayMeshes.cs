using System.Collections.Generic;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    internal sealed class WorkshopDisplayMeshes : MonoBehaviour
    {
        internal readonly List<Mesh> Meshes = new();

        private void OnDestroy()
        {
            foreach (Mesh mesh in Meshes) Destroy(mesh);
        }
    }
}
