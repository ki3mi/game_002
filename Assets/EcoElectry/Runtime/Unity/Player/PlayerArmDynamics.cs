using UnityEngine;

namespace EcoElectry.Unity.Player
{
    [DisallowMultipleComponent]
    internal sealed class PlayerArmDynamics : MonoBehaviour
    {
        [SerializeField, Range(3f, 8f)] private float elbowDamping = 4.8f;
        [SerializeField, Range(.3f, 1f)] private float gravityInfluence = .72f;

        internal float ElbowDamping => elbowDamping;
        internal float GravityInfluence => gravityInfluence;
    }
}
