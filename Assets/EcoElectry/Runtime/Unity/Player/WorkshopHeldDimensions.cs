using UnityEngine;

namespace EcoElectry.Unity.Player
{
    public sealed class WorkshopHeldDimensions : MonoBehaviour
    {
        [SerializeField] private Vector3 holdEuler = new(3f,42f,20f);
        [SerializeField] private HandGripKind grip = HandGripKind.Multimeter;
        internal Quaternion Rotation => Quaternion.Euler(holdEuler);
        internal HandGripKind Grip => grip;
    }
}
