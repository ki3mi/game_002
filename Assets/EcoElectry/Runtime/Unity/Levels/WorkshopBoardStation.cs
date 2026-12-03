using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    public enum WorkshopProtection { Gloves, Helmet, Boots }

    public interface IWorkshopProtection
    {
        void Equip(WorkshopProtection item);
        void EquipGlove(bool right);
        void SetGloveFit(bool right, bool visible, float slide, float cuff);
    }

    public abstract class WorkshopBoardStation : MonoBehaviour
    {
        public abstract Transform Cabinet(int index);
        public abstract bool Observed(int index);
        public abstract bool CircuitsTested { get; }
        public abstract bool InteriorLit { get; }
        public abstract bool TrainingModuleInstalled { get; }
        public abstract bool PracticeIsolated { get; }
        public abstract bool TryAction(Collider target, WorkshopTraining tutorial, out string prompt, out System.Action action);
        public abstract void PreviewPlacement(Collider target, bool equipped);
        public abstract void BindWallSwitch(Transform wall);
    }
}
