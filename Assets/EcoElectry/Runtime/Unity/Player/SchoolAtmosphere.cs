using System;
using UnityEngine.Rendering;

namespace EcoElectry.Unity.Rendering
{
    [Serializable, VolumeComponentMenu("EcoElectry/Atmósfera del colegio")]
    public sealed class SchoolAtmosphere : VolumeComponent
    {
        public ClampedFloatParameter scattering = new(.0038f, 0f, .06f);
        public ClampedFloatParameter airborneDust = new(.65f, 0f, 1f);
        public ClampedFloatParameter glare = new(.19f, 0f, 1f);
        public ClampedFloatParameter distanceHaze = new(.07f, 0f, .3f);
        public ClampedFloatParameter adaptationEV = new(.13f, 0f, .35f);
        public ClampedFloatParameter bloomBoost = new(.055f, 0f, .25f);
    }
}
