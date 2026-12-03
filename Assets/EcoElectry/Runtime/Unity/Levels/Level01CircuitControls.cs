using System;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public abstract class Level01CircuitControls : MonoBehaviour
    {
        public abstract event Action Changed;
        public abstract bool IsPowered(int circuit);
        public abstract bool TryGetControl(Collider target, out string caption, out Action use);
    }
}
