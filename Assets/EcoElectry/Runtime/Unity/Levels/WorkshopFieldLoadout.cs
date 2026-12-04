using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    internal sealed class WorkshopFieldLoadout : ScriptableObject
    {
        [SerializeField] private GameObject[] maleGear, femaleGear;
        [SerializeField] private GameObject practiceBreaker;

        internal GameObject[] Gear(bool female) => female ? femaleGear : maleGear;
        internal GameObject PracticeBreaker => practiceBreaker;
    }
}
