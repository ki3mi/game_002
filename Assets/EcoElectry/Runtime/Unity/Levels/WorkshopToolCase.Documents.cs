using System;
using System.Collections.Generic;
using EcoElectry.Unity.Bootstrap;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EcoElectry.Unity.Levels
{
    internal sealed partial class WorkshopToolCase
    {
        private static readonly Color DocumentInk = new Color32(48,45,38,255);
        private static readonly Color DocumentNote = new Color32(93,76,55,255);
        private static readonly Color Mat = new Color32(225,216,193,255);
        private static readonly Color PhotoWell = new Color32(17,20,25,255);
        private const int StripLength = 5;
        private List<WorkshopEvidence> evidence;
        private readonly List<(WorkshopManual.Page Page,WorkshopEvidence? Image)> manualPages = new();
        private readonly Button[] stripControls = new Button[StripLength];
        private readonly Text[] stripNumbers = new Text[StripLength], stripCaptions = new Text[StripLength];
        private readonly Image[] stripSelections = new Image[StripLength];
        private readonly Text[] instructions = new Text[3], instructionNumbers = new Text[3];
        private RectTransform album, manual, documentIndex;
        private Button manualButton, noteButton, manualBack, previousPhoto, nextPhoto, previousPage, nextPage;
        private RawImage photograph, sheetPaper, manualPhoto;
        private WorkshopManualIllustration manualDiagram, annexWear;
        private Text albumMessage, photoCount, photoCaption, photoIndexTitle, photoInfo;
        private Text pageCaption, pageTitle, illustrationCaption, pageSection;
        private Texture2D photoTexture, manualTexture;
        private int photoIndex, pageIndex, stripOffset;

        private void BuildDocuments()
        {
            documentIndex = Place(caseBody, "Índice de documentos", 44, 35, 1268, 620);
            Label(documentIndex, "Documentos del turno", 24, 509, 635, 78, 44, Paper, print:true);
            Area(documentIndex, "Línea del índice", 24, 504, 619, 1, Seam);
            manualButton = Control(documentIndex, "Manual técnico", 24, 418, 616, 66, false, ShowManual);
            noteButton = Control(documentIndex, "Nota de la caja de repuestos", 24, 338, 616, 66, false, ReadSupplyNote);
            BuildAlbum();
            BuildManual();
            HideDocuments();
        }

        private RectTransform DocumentCover(string title)
        {
            const int width = 1240, height = 720;
            const float scale = .89f;
            var surface = Place(caseBody, title, (1356 - width * scale) * .5f, 23, width, height);
            surface.localScale = Vector3.one * scale;
            Cut(surface,0,0,width,height,21,Shell);
            Cut(surface,0,0,width,height,21,Rim,1.7f);
            Area(surface,"Costura del lomo",24,27,2,666,Seam);
            Label(surface,title,54,641,775,58,46,Paper,print:true);
            return surface;
        }

        private void BuildAlbum()
        {
            album = DocumentCover("Álbum de evidencias");
            Label(album,"Registro fotográfico M-01",57,599,289,38,26,Paper,print:true);
            Area(album,"Regla del índice",57,595,275,1,Seam);
            photoIndexTitle = Label(album,"",57,537,278,54,20,Muted);
            photoIndexTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            for (int slot = 0; slot < StripLength; slot++)
            {
                int index = slot;
                float y = 462 - slot * 68f;
                var tab = Place(album,"Ficha de fotograma",52,y,285,62);
                var target = Area(tab,"Papel del índice",0,0,285,62,Tray);
                target.raycastTarget = true;
                stripSelections[slot] = Area(tab,"Fotograma seleccionado",2,9,2,44,Brass);
                stripNumbers[slot] = Label(tab,"",12,8,50,46,20,Brass);
                stripCaptions[slot] = Label(tab,"",65,3,211,56,19,Paper);
                var button = tab.gameObject.AddComponent<Button>();
                button.targetGraphic = target;
                button.colors = ButtonColors();
                button.onClick.AddListener(() => ShowPhoto(stripOffset + index));
                stripControls[slot] = button;
            }
            Area(album,"Separador del índice",349,112,1,496,Seam);
            Cut(album,371,172,818,436,9,Mat);
            Area(album,"Encuadre del fotograma",385,188,790,408,PhotoWell);
            photograph = DocumentPhoto(album,"Fotograma guardado",780,392);
            albumMessage = Label(album,"",424,314,712,144,26,Paper,align:TextAnchor.MiddleCenter);
            photoCaption = Label(album,"",373,120,818,49,27,Paper,print:true);
            photoInfo = Label(album,"",375,89,810,29,18,Muted);
            photoCount = Label(album,"",519,27,378,47,21,Muted,align:TextAnchor.MiddleCenter);
            previousPhoto = Control(album,"‹  Anterior",376,25,146,46,false,() => MovePhoto(-1));
            nextPhoto = Control(album,"Siguiente  ›",1018,25,171,46,false,() => MovePhoto(1));
            album.gameObject.SetActive(false);
        }

        private void BuildManual()
        {
            manual = DocumentCover("Manual técnico");
            manualBack = Control(manual, "‹  Documentos  [Esc]", 931, 646, 260, 45, false, ShowDocumentIndex);
            var page = Place(manual,"Papel del manual",49,100,1140,518);
            sheetPaper = MaintenanceUi.Fill(page,"Papel de la orden de mantenimiento").gameObject.AddComponent<RawImage>();
            sheetPaper.texture = Resources.Load<Texture2D>("WorkshopUi/OrdenPapel");
            sheetPaper.raycastTarget = false;
            if (sheetPaper.texture == null)
            {
                sheetPaper.enabled = false;
                Area(page,"Fondo de papel",0,0,1140,518,Mat);
            }
            annexWear = MaintenanceUi.Fill(page,"Manchas del anexo").gameObject.AddComponent<WorkshopManualIllustration>();
            annexWear.Page = WorkshopManual.Plate.Stains;
            annexWear.color = new Color32(83,41,20,105);
            annexWear.raycastTarget = false;
            Area(page,"Marcas del lomo",567,64,1,373,new Color32(90,70,42,68));
            pageSection = Print(page,"",50,434,1036,30,18,DocumentNote);
            pageTitle = Print(page,"",49,380,1044,54,45,DocumentInk, true);
            Area(page,"Línea de folio",50,376,1040,1,new Color32(90,70,42,85));
            manualDiagram = Place(page,"Ilustración de la tarea",48,120,488,238)
                .gameObject.AddComponent<WorkshopManualIllustration>();
            manualDiagram.color = new Color32(54,52,44,255);
            manualDiagram.raycastTarget = false;
            manualPhoto = DocumentPhoto(page,"Evidencia incorporada al anexo",293,224);
            illustrationCaption = Print(page,"",49,61,483,52,18,DocumentNote);
            for (int i = 0; i < instructions.Length; i++)
            {
                float baseline = 267 - i * 101f;
                instructionNumbers[i] = Print(page,"",602,baseline,35,92,25,DocumentNote,true,TextAnchor.UpperLeft);
                instructions[i] = Print(page,"",643,baseline,435,92,22,DocumentInk,false,TextAnchor.UpperLeft);
                instructions[i].lineSpacing = 1.13f;
            }
            pageCaption = Label(manual,"",429,29,388,48,20,Muted,align:TextAnchor.MiddleCenter);
            previousPage = Control(manual,"‹  Anterior",64,26,165,50,false,() => ShowPage(pageIndex-1));
            nextPage = Control(manual,"Siguiente  ›",1029,26,158,50,false,() => ShowPage(pageIndex+1));
            Control(manual,"Ir al anexo",831,26,165,50,false,() => ShowPage(WorkshopManual.Routine.Length));
            manual.gameObject.SetActive(false);
        }

        private static Text Print(Transform parent,string text,float x,float y,float w,float h,int size,Color color,
            bool serif = false,TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var label = Label(parent,text,x,y,w,h,size,color,serif,anchor);
            if (label.TryGetComponent(out Shadow shadow)) shadow.enabled = false;
            return label;
        }

        private static RawImage DocumentPhoto(Transform parent,string name,float x,float y)
        {
            var image = Place(parent,name,x,y,1,1).gameObject.AddComponent<RawImage>();
            image.rectTransform.pivot = new Vector2(.5f,.5f);
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        private void ShowAlbum()
        {
            evidence = WorkshopEvidence.Read();
            stripOffset = 0;
            album.gameObject.SetActive(true);
            ShowPhoto(0);
        }

        private void MovePhoto(int delta) => ShowPhoto(photoIndex+delta);

        private void ShowPhoto(int index)
        {
            ClearPhoto();
            photoIndex = Mathf.Clamp(index,0,Mathf.Max(0,evidence.Count-1));
            stripOffset = Mathf.Clamp(stripOffset,photoIndex - StripLength + 1,photoIndex);
            previousPhoto.interactable = photoIndex > 0;
            nextPhoto.interactable = photoIndex + 1 < evidence.Count;
            photoIndexTitle.text = evidence.Count == 0 ? "Aún no hay fotogramas" : "Del más reciente al más antiguo";
            photoCount.text = evidence.Count == 0 ? "" : $"Fotograma {photoIndex+1} de {evidence.Count}";
            photoCaption.text = photoInfo.text = "";
            albumMessage.text = "";
            for (int slot=0;slot<StripLength;slot++)
            {
                int item = stripOffset + slot;
                stripControls[slot].gameObject.SetActive(item < evidence.Count);
                if (item >= evidence.Count) continue;
                WorkshopEvidence frame = evidence[item];
                stripNumbers[slot].text = frame.Number;
                stripCaptions[slot].text = (WorkshopEvidence.DisplayName(frame.Subject) ?? "Registro visual") +
                    $"\n{frame.Taken:dd/MM  HH:mm}";
                stripSelections[slot].enabled = item == photoIndex;
            }
            if (evidence.Count == 0)
            {
                albumMessage.text = "Con la cámara equipada, pulsa K para archivar un fotograma del turno.";
                return;
            }
            WorkshopEvidence selected = evidence[photoIndex];
            photoCaption.text = WorkshopEvidence.DisplayName(selected.Subject) ?? "Registro del turno";
            photoInfo.text = $"{selected.Taken:dd/MM/yyyy  HH:mm}" +
                (string.IsNullOrEmpty(selected.Scene) ? "" : $"    ·    {selected.Scene}") +
                (string.IsNullOrEmpty(selected.Clock) ? "" : $"    ·    TC {selected.Clock}");
            photoTexture = selected.LoadPortrait();
            if (photoTexture != null) FitPhoto(photograph,photoTexture,790,408);
            else albumMessage.text = "Este fotograma no se pudo leer.";
        }

        private void ShowManual()
        {
            manualPages.Clear();
            foreach (WorkshopManual.Page page in WorkshopManual.Routine) manualPages.Add((page,null));
            manualPages.Add((WorkshopManual.Index,null));
            var confirmed = new HashSet<string>(StringComparer.Ordinal);
            foreach (WorkshopEvidence frame in WorkshopEvidence.Read())
            {
                if (frame.Subject == null || confirmed.Contains(frame.Subject)) continue;
                Texture2D test = frame.LoadPortrait();
                if (test == null) continue;
                Object.Destroy(test);
                confirmed.Add(frame.Subject);
                manualPages.Add((WorkshopManual.Appendix(frame.Subject),frame));
            }
            documentIndex.gameObject.SetActive(false);
            manual.gameObject.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(manualBack.gameObject);
            ShowPage(pageIndex);
        }

        private void ShowPage(int index)
        {
            ClearManualPhoto();
            pageIndex = Mathf.Clamp(index,0,manualPages.Count-1);
            var entry = manualPages[pageIndex];
            WorkshopManual.Page page = entry.Page;
            bool appendix = pageIndex >= WorkshopManual.Routine.Length;
            bool recovered = entry.Image.HasValue;
            pageSection.text = recovered ? "ANEXO · TESTIMONIO RECUPERADO" : appendix ? "ANEXO · REGISTRO DE CAMPO" : "PROCEDIMIENTOS DEL TURNO";
            pageTitle.text = page.Title;
            pageCaption.text = $"Hoja {pageIndex+1:00} / {manualPages.Count:00}";
            previousPage.interactable = pageIndex > 0;
            nextPage.interactable = pageIndex + 1 < manualPages.Count;
            sheetPaper.color = appendix ? new Color32(202,171,130,255) : Color.white;
            annexWear.enabled = appendix;
            manualDiagram.enabled = !recovered;
            manualDiagram.Page = page.Art;
            illustrationCaption.text = page.Caption;
            if (recovered)
            {
                WorkshopEvidence shot = entry.Image.Value;
                manualTexture = shot.LoadPortrait();
                illustrationCaption.text = $"{shot.Taken:dd/MM/yyyy} · Fotograma {shot.Number}" +
                    (string.IsNullOrEmpty(shot.Clock) ? "" : $" · TC {shot.Clock}");
                if (manualTexture != null) FitPhoto(manualPhoto,manualTexture,470,247);
                else illustrationCaption.text = "Fotograma ilegible. Vuelve al álbum para revisar el archivo.";
            }
            for (int i=0;i<instructions.Length;i++)
            {
                instructionNumbers[i].text = appendix ? "—" : $"{i+1:00}";
                instructions[i].text = page.Steps[i];
            }
        }

        internal bool CloseDocument()
        {
            if (!ReadingSupplyNote && !manual.gameObject.activeSelf) return false;
            ShowDocumentIndex();
            return true;
        }

        private void ReadSupplyNote()
        {
            if (!owner.HasSupplyNote) return;
            ReadingSupplyNote = true;
            documentIndex.gameObject.SetActive(false);
            caseBody.gameObject.SetActive(false);
            inventoryShade.enabled = false;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void ShowDocumentIndex()
        {
            HideDocuments();
            noteButton.gameObject.SetActive(owner.HasSupplyNote);
            documentIndex.gameObject.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(manualButton.gameObject);
        }

        private void HideDocuments()
        {
            ClearPhoto();
            ClearManualPhoto();
            album.gameObject.SetActive(false);
            manual.gameObject.SetActive(false);
            documentIndex.gameObject.SetActive(false);
            if (ReadingSupplyNote)
            {
                caseBody.gameObject.SetActive(true);
                inventoryShade.enabled = true;
            }
            ReadingSupplyNote = false;
        }

        private static void FitPhoto(RawImage image,Texture2D texture,float w,float h)
        {
            float scale = Mathf.Min(w/texture.width,h/texture.height);
            image.rectTransform.sizeDelta = new Vector2(texture.width*scale,texture.height*scale);
            image.texture = texture;
            image.enabled = true;
        }

        private void ClearPhoto() => ClearPhoto(photograph,ref photoTexture);
        private void ClearManualPhoto() => ClearPhoto(manualPhoto,ref manualTexture);

        private static void ClearPhoto(RawImage image,ref Texture2D texture)
        {
            image.texture = null;
            image.enabled = false;
            if (texture != null) Object.Destroy(texture);
            texture = null;
        }
    }
}
