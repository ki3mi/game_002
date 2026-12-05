using EcoElectry.Application.Survival;
using EcoElectry.Unity.Bootstrap;
using UnityEngine;

namespace EcoElectry.Unity.Survival
{
    public sealed partial class SurvivalScene
    {
        private bool InteractWithOutlet(InspectionPreview.Hit hit)
        {
            bool animate = !MaintenanceUi.ReducedMotion;
            if (hit.Kind == InspectionPreview.TargetKind.OutletCover)
            {
                if (cableTool == CableTool.Driver && outletRepair.TrySeatCover())
                    preview.MoveOutletCover(false, animate);
                return true;
            }
            if (hit.Kind == InspectionPreview.TargetKind.OutletTerminal)
            {
                if (cableTool == CableTool.Driver && outletRepair.TryTighten(hit.Index))
                {
                    preview.TightenOutletTerminal(hit.Index, animate);
                    GameplayAudio.Play(cableAudioAnchor, GameplayAudio.Shared?.cableConnect, .46f, 5f);
                }
                return true;
            }
            if (hit.Kind != InspectionPreview.TargetKind.OutletScrew) return false;
            if (cableTool != CableTool.Driver || !outletRepair.TryTurnCoverScrew(hit.Index)) return true;

            preview.SetOutletScrew(hit.Index, outletRepair.IsFastened(hit.Index));
            GameplayAudio.Play(cableAudioAnchor, GameplayAudio.Shared?.partInstall, .43f, 5f);
            if (outletRepair.CoverRemoved) preview.MoveOutletCover(true, animate);
            if (outletRepair.Completed) FinishWiringRepair();
            return true;
        }

        private bool OutletStepDone(int step) => step switch
        {
            0 => outletRepair.CoverRemoved || outletRepair.Measured,
            1 => cableRepair.BridgeInstalled,
            2 => outletRepair.TerminalsTightened,
            3 => outletRepair.Measured,
            _ => cableComplete
        };

        private string OutletHint()
        {
            if (outletRepair.Measured)
            {
                if (cableTool != CableTool.Driver) return "Continuidad confirmada. Selecciona el destornillador para cerrar.";
                return outletRepair.CoverRemoved ? "Haz clic en la tapa retirada para colocarla." :
                    "Aprieta las dos fijaciones de la tapa para finalizar.";
            }
            if (!outletRepair.CoverRemoved)
                return cableTool == CableTool.Driver ? "Haz clic en las dos fijaciones para retirar la tapa." :
                    "Selecciona el destornillador para retirar la tapa.";
            if (!cableRepair.BridgeInstalled || outletRepair.TerminalsTightened || heldProbe.HasValue) return null;
            return cableTool == CableTool.Driver ? "Haz clic en los dos bornes flojos para ajustarlos." :
                "Selecciona el destornillador para ajustar los bornes flojos.";
        }

        private void DrawOutletTags(Rect scene)
        {
            if (cableComplete) return;
            if (!outletRepair.CoverRemoved)
            {
                for (int i = 0; i < 2; i++)
                    if (outletRepair.IsFastened(i) != outletRepair.Measured)
                        DrawScrewOutline(preview.ProjectOutletScrew(i, scene), scene);
                return;
            }
            if (outletRepair.Measured)
            {
                DrawRepairTag(preview.ProjectOutletCover(scene) + Vector2.up * -24, "Tapa", Power, 48, scene);
                return;
            }
            if (!preview.IsMovingRepairPart) DrawCableTags(scene);
            if (!cableRepair.BridgeInstalled) return;
            for (int i = 0; i < 2; i++)
                if (!outletRepair.IsTightened(i))
                    DrawRepairTag(preview.ProjectOutletTerminal(i, scene) + Vector2.down * 18,
                        "Borne flojo", cableTool == CableTool.Driver ? Power : Ink, 74, scene);
        }
    }
}
