using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EcoElectry.Unity.Bootstrap;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EcoElectry.Unity.Levels
{
    internal sealed class WorkshopToolCase
    {
        private static readonly Color Rim = new Color32(172, 174, 168, 112);
        private static readonly Color Shell = new Color32(26, 32, 39, 165);
        private static readonly Color Lining = new Color32(20, 24, 30, 205);
        private static readonly Color Tray = new Color32(89, 98, 110, 51);
        private static readonly Color Seam = new Color32(200, 200, 184, 67);
        private static readonly Color Paper = MaintenanceUi.Paper;
        private static readonly Color Brass = MaintenanceUi.Brass;
        private static readonly Color Muted = MaintenanceUi.Muted;

        private readonly WorkshopTraining owner;
        private readonly RectTransform root, pockets, detail, caseBody, album;
        private readonly Button albumButton, albumBack, previousPhoto, nextPhoto;
        private readonly RawImage photograph;
        private readonly Text photoCaption, albumMessage;
        private string[] evidence = Array.Empty<string>();
        private Texture2D photoTexture;
        private int photoIndex;
        private readonly Button close, equip, inspect;
        private readonly Text equipLabel, name, status, help;
        private readonly RawImage modelView;
        private readonly Dictionary<string, Image> selections = new(StringComparer.Ordinal);
        private readonly WorkshopCaseModels models = new();
        private EventSystem ownedInput;
        private WorkshopInventory.Item selected;
        private string lastSelected;

        internal bool Visible => root.gameObject.activeSelf;

        internal WorkshopToolCase(Transform parent, WorkshopTraining owner)
        {
            this.owner = owner;
            root = MaintenanceUi.CanvasFor(parent, "Estuche del turno", 70, interactive: true);
            MaintenanceUi.Tint(MaintenanceUi.Fill(root, "Penumbra"), new Color(.025f, .034f, .048f, .26f));
            caseBody = MaintenanceUi.Rect(root, "Maletín de mantenimiento", new Vector2(.5f, .5f), -678, -350, 1356, 700);
            Cut(caseBody, 0, 0, 1356, 700, 25, Shell);
            Cut(caseBody, 0, 0, 1356, 700, 25, Rim, 1.7f);

            Label(caseBody, "Estuche de mantenimiento", 44, 617, 813, 56, 49, Paper, print: true);
            close = Control(caseBody, "Cerrar  [I / Esc]", 1126, 619, 183, 49, false, () => owner.SetInventory(false));
            albumButton = Control(caseBody,"Álbum de evidencias",865,619,245,49,false,ShowAlbum);
            Area(caseBody, "Refuerzo de la bisagra", 38, 603, 1280, 2, Seam);
            Area(caseBody, "Marca izquierda", 97, 601, 93, 3, Brass);

            pockets = Place(caseBody, "Bandejas", 34, 56, 803, 530);
            detail = Place(caseBody, "Ficha de la pieza", 869, 52, 441, 536);
            Area(caseBody, "Divisor cosido", 850, 66, 2, 506, Seam);
            Label(caseBody, "Elige una pieza para examinarla o equiparla.", 45, 19, 782, 30, 20, Muted);

            var viewer = Cut(detail, 0, 247, 441, 283, 17, Tray);
            Area(viewer, "Base de la pieza", 32, 16, 377, 1, Seam);
            modelView = Place(viewer, "Modelo 3D", 11, 9, 419, 266).gameObject.AddComponent<RawImage>();
            modelView.raycastTarget = true;
            var drag = modelView.gameObject.AddComponent<EventTrigger>();
            var orbit = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            orbit.callback.AddListener(data =>
            {
                if (data is PointerEventData pointer && selected != null)
                    models.Orbit(pointer.delta, modelView);
            });
            drag.triggers.Add(orbit);
            Label(detail, "Arrastra para girar el modelo", 8, 221, 427, 24, 18, Muted);
            name = Label(detail, "", 4, 170, 433, 53, 36, Paper, print: true);
            status = Label(detail, "", 6, 143, 430, 29, 19, Brass);
            help = Label(detail, "", 6, 73, 425, 64, 21, Paper);
            equip = Control(detail, "", 3, 10, 208, 53, true, Toggle);
            equipLabel = equip.GetComponentInChildren<Text>();
            inspect = Control(detail, "Abrir compartimento", 220, 10, 218, 53, false, owner.OpenFlashlight);

            album = MaintenanceUi.Rect(root,"Álbum de evidencias",new Vector2(.5f,.5f),-590,-353,1180,706);
            Cut(album,0,0,1180,706,18,Shell);
            Cut(album,0,0,1180,706,18,Rim,1.7f);
            Area(album,"Costura del lomo",45,22,1,655,Seam);
            Label(album,"Álbum de evidencias",76,625,740,60,45,Paper,print:true);
            albumBack = Control(album,"Volver al estuche",913,630,220,45,false,() => CloseAlbum());
            Area(album,"Montura fotográfica",82,116,1044,482,new Color32(11,15,22,206));
            photograph = Place(album,"Fotograma guardado",604,356,1,1).gameObject.AddComponent<RawImage>();
            photograph.rectTransform.pivot = new Vector2(.5f,.5f);
            photograph.raycastTarget = false;
            albumMessage = Label(album,"",132,306,944,100,28,Paper,align:TextAnchor.MiddleCenter);
            photoCaption = Label(album,"",267,34,678,48,24,Paper,align:TextAnchor.MiddleCenter);
            previousPhoto = Control(album,"‹  Anterior",76,32,168,51,false,() => ShowPhoto(photoIndex-1));
            nextPhoto = Control(album,"Siguiente  ›",958,32,175,51,false,() => ShowPhoto(photoIndex+1));
            album.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        internal void SetVisible(bool visible)
        {
            root.gameObject.SetActive(visible);
            if (!visible)
            {
                CloseAlbum();
                return;
            }
            if (EventSystem.current == null && ownedInput == null)
            {
                var host = new GameObject("Entrada del estuche", typeof(EventSystem), typeof(InputSystemUIInputModule));
                host.transform.SetParent(root.parent, false);
                ownedInput = host.GetComponent<EventSystem>();
            }
            Refresh();
        }

        private void ShowAlbum()
        {
            try
            {
                evidence = Directory.Exists(WorkshopRecorder.EvidenceRoot)
                    ? Directory.GetFiles(WorkshopRecorder.EvidenceRoot,"Evidencia-*.png",SearchOption.AllDirectories)
                        .OrderByDescending(path => path,StringComparer.Ordinal).ToArray()
                    : Array.Empty<string>();
            }
            catch (IOException) { evidence = Array.Empty<string>(); }
            catch (UnauthorizedAccessException) { evidence = Array.Empty<string>(); }
            caseBody.gameObject.SetActive(false);
            album.gameObject.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(albumBack.gameObject);
            ShowPhoto(0);
        }

        internal bool CloseAlbum()
        {
            if (!album.gameObject.activeSelf) return false;
            ClearPhoto();
            album.gameObject.SetActive(false);
            caseBody.gameObject.SetActive(true);
            if (Visible) EventSystem.current?.SetSelectedGameObject(albumButton.gameObject);
            return true;
        }

        private void ShowPhoto(int index)
        {
            ClearPhoto();
            photoIndex = Mathf.Clamp(index,0,Mathf.Max(0,evidence.Length-1));
            previousPhoto.interactable = photoIndex > 0;
            nextPhoto.interactable = photoIndex + 1 < evidence.Length;
            albumMessage.text = "";
            photoCaption.text = "";
            if (evidence.Length == 0)
            {
                albumMessage.text = "Aún no hay fotografías. Con la cámara equipada, pulsa K para guardar una evidencia.";
                return;
            }

            string file = evidence[photoIndex];
            try
            {
                photoCaption.text = $"{photoIndex+1} de {evidence.Length}   ·   {File.GetLastWriteTime(file):dd/MM/yyyy HH:mm}";
                var image = new Texture2D(2,2,TextureFormat.RGB24,false);
                photoTexture = image;
                if (image.LoadImage(File.ReadAllBytes(file),true))
                {
                    float scale = Mathf.Min(1028f/image.width,468f/image.height);
                    photograph.rectTransform.sizeDelta = new Vector2(image.width*scale,image.height*scale);
                    photograph.texture = image;
                    photograph.enabled = true;
                    return;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            ClearPhoto();
            albumMessage.text = "Esta fotografía no se pudo abrir.";
        }

        private void ClearPhoto()
        {
            photograph.texture = null;
            photograph.enabled = false;
            if (photoTexture != null) Object.Destroy(photoTexture);
            photoTexture = null;
        }

        private void Refresh()
        {
            foreach (Transform old in pockets)
            {
                old.gameObject.SetActive(false);
                Object.Destroy(old.gameObject);
            }
            selections.Clear();
            var items = owner.Inventory.Items.ToArray();
            Button first = null;
            for (int i = 0; i < 3; i++)
            {
                WorkshopItemSize size = (WorkshopItemSize)i;
                string caption = size == WorkshopItemSize.Pocket ? "Bolsillo" :
                    size == WorkshopItemSize.Sleeve ? "Fundas" : "Equipo personal";
                int capacity = owner.Inventory.Capacity(size);
                float y = 352 - i * 172;
                var zone = Place(pockets, caption, 0, y, 802, 167);
                Label(zone, caption, 10, 131, 450, 34, 29, Paper, print: true);
                Label(zone, $"{owner.Inventory.Used(size)} / {capacity}", 724, 131, 70, 34, 19, Muted,
                    align: TextAnchor.MiddleRight);
                float spacing = 787f / capacity;
                WorkshopInventory.Item[] contained = items.Where(item => item.Size == size).ToArray();
                int index = 0, inStack = 0;
                for (int cell = 0; cell < capacity; cell++)
                {
                    bool occupied = index < contained.Length;
                    var slot = Cut(zone, 8 + cell * spacing, 2, spacing - 5, 124, 9, occupied ? Tray : Color.clear);
                    Cut(slot, 0, 0, spacing - 5, 124, 9, Seam, 1f);
                    if (index >= contained.Length) continue;
                    WorkshopInventory.Item item = contained[index];
                    int amount = Mathf.Min(item.Quantity - inStack, item.PerSlot);
                    inStack += amount;
                    if (inStack == item.Quantity) { index++; inStack = 0; }
                    var highlight = Area(slot, "Selección", 10, 113, spacing - 25, 3, Brass);
                    highlight.enabled = false;
                    selections.TryAdd(item.Id, highlight);
                    var image = Place(slot, "Miniatura 3D", 3, 24, spacing - 11, 90).gameObject.AddComponent<RawImage>();
                    image.texture = models.Thumbnail(owner.PreviewModel(item), item.Id);
                    image.enabled = image.texture != null;
                    image.raycastTarget = false;
                    string shortName = item.Id switch
                    {
                        "baterias" => "Repuesto",
                        "proteccion-2" => "Botas",
                        "camara" => "Cámara",
                        _ => item.Label
                    };
                    Label(slot, amount > 1 ? $"{shortName} ×{amount}" : shortName,
                        6, 1, spacing - 17, 31, spacing < 150 ? 16 : 18, Paper, align: TextAnchor.MiddleCenter);
                    var button = slot.gameObject.AddComponent<Button>();
                    button.targetGraphic = slot.GetComponent<Graphic>();
                    button.targetGraphic.raycastTarget = true;
                    button.colors = ButtonColors();
                    button.onClick.AddListener(() => Select(item));
                    first ??= button;
                }
            }
            Select(items.FirstOrDefault(item => item.Id == lastSelected) ??
                items.FirstOrDefault(item => item.Id == "linterna") ?? items.FirstOrDefault());
            (EventSystem.current != null ? EventSystem.current : ownedInput)?.SetSelectedGameObject((first ?? close).gameObject);
        }

        private void Select(WorkshopInventory.Item item)
        {
            selected = item;
            lastSelected = item?.Id;
            foreach (var entry in selections) entry.Value.enabled = entry.Key == lastSelected;
            models.Select(item == null ? null : owner.PreviewModel(item), item?.Id, modelView);
            UpdateDetails();
        }

        private void Toggle()
        {
            if (selected != null && owner.Inventory.TryEquip(selected.Id)) UpdateDetails();
        }

        private void UpdateDetails()
        {
            string id = selected?.Id;
            bool equipped = id != null && owner.IsEquipped(id);
            name.text = selected?.Label ?? "Estuche vacío";
            status.text = selected == null ? "" : equipped ? "Equipado" : id == "camara" ?
                "Pendiente de montar en el casco" : selected.Equip != null ? "Guardado" : $"Cantidad · {selected.Quantity}";
            help.text = id switch
            {
                "linterna" => "F equipa la linterna y controla el haz. Abre el compartimento para colocar o medir baterías.",
                "interruptor" => "Equípalo y apunta al riel libre. El fantasma verde indica dónde puedes anclarlo con E.",
                "baterias" => "Puedes colocar estos repuestos desde el compartimento de la linterna.",
                "camara" => "Al montar la cámara, su visor muestra la carga de la linterna debajo.",
                "radio" => "Pulsa C para llamar al personal de mantenimiento.",
                "fusible-f02" => $"F-02 cerámico para la caja de Limpieza. Tienes {selected.Quantity} en el estuche.",
                _ when selected?.Equip != null => "Si lo equipas, queda visible en la mano. Vuelve al estuche para guardarlo.",
                _ => ""
            };
            equip.gameObject.SetActive(selected?.Equip != null);
            equipLabel.text = equipped ? "Guardar en estuche" : "Equipar en mano";
            inspect.gameObject.SetActive(id == "linterna");
        }

        internal void Dispose()
        {
            ClearPhoto();
            models.Dispose();
            if (ownedInput != null) Object.Destroy(ownedInput.gameObject);
        }

        private static RectTransform Place(Transform parent, string title, float x, float y, float w, float h) =>
            MaintenanceUi.Rect(parent, title, Vector2.zero, x, y, w, h);

        private static Image Area(Transform parent, string title, float x, float y, float w, float h, Color tint) =>
            MaintenanceUi.Tint(Place(parent, title, x, y, w, h), tint);

        private static RectTransform Cut(Transform parent, float x, float y, float w, float h, float c, Color tint, float outline = 0f)
        {
            var rect = Place(parent, "Corte del estuche", x, y, w, h);
            var shape = rect.gameObject.AddComponent<WorkshopCaseShape>();
            shape.color = tint;
            shape.raycastTarget = false;
            shape.Inset = outline;
            shape.Outline = new Vector2[] { new(0,c),new(c,0),new(w-c,0),new(w,c),new(w,h-c),new(w-c,h),new(c,h),new(0,h-c) };
            return rect;
        }

        private static Text Label(Transform parent, string value, float x, float y, float w, float h, int size,
            Color color, bool print = false, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var text = Place(parent, "Texto", x, y, w, h).gameObject.AddComponent<Text>();
            text.font = print && MaintenanceUi.PrintFont != null ? MaintenanceUi.PrintFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.color = color;
            text.text = value;
            text.alignment = align;
            if (print) text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            MaintenanceUi.ShadowText(text,1);
            return text;
        }

        private static Button Control(Transform parent, string value, float x, float y, float w, float h, bool primary, Action call)
        {
            var rect = Cut(parent, x, y, w, h, 8, primary ? Brass : new Color32(88, 95, 106, 105));
            if (!primary) Cut(rect,0,0,w,h,8,Seam,1f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Graphic>();
            button.targetGraphic.raycastTarget = true;
            button.colors = ButtonColors();
            button.onClick.AddListener(() => call());
            var label = Label(rect, value, 6, 0, w - 12, h, 22, primary ? Lining : Paper, align: TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            return button;
        }

        private static ColorBlock ButtonColors()
        {
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = new Color(.88f, .88f, .84f);
            colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.78f, .82f, .70f);
            colors.colorMultiplier = 1.12f;
            return colors;
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class WorkshopCaseShape : MaskableGraphic
    {
        internal Vector2[] Outline { private get; set; }
        internal float Inset { private get; set; }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (Outline == null) return;
            foreach (Vector2 point in Outline) vertices.AddVert(point, color, Vector2.zero);
            if (Inset > 0f)
            {
                Vector2 size = rectTransform.rect.size;
                Vector2 inner = size - Vector2.one * (2f * Inset);
                foreach (Vector2 point in Outline)
                    vertices.AddVert(new Vector2(Inset + point.x * inner.x / size.x,
                        Inset + point.y * inner.y / size.y),color,Vector2.zero);
                for (int i = 0; i < Outline.Length; i++)
                {
                    int next = (i+1)%Outline.Length;
                    vertices.AddTriangle(i,next,next+Outline.Length);
                    vertices.AddTriangle(i,next+Outline.Length,i+Outline.Length);
                }
                return;
            }
            for (int i = 1; i < Outline.Length - 1; i++) vertices.AddTriangle(0, i, i + 1);
        }
    }

    // The inventory renders its own mesh-only copies. Gameplay colliders, scripts and lights stay in the scene.
    internal sealed class WorkshopCaseModels
    {
        private const int Layer = 30;
        private readonly Dictionary<GameObject, RenderTexture> thumbnails = new();
        private readonly Dictionary<Material, Material> previewMaterials = new();
        private GameObject stage, display;
        private Camera eye;
        private Transform orbit;
        private RenderTexture focus;
        private Shader previewShader;
        private Vector2 viewAngles;
        private GameObject source;
        private float drawAfter;

        internal Texture Thumbnail(GameObject model, string id)
        {
            if (model == null) return null;
            if (thumbnails.TryGetValue(model, out RenderTexture saved)) return saved;
            EnsureStage();
            var picture = Target(232, 164);
            if (Load(model))
            {
                SetAngle(Angles(id));
                Draw(picture);
            }
            else { Release(picture); picture = null; }
            thumbnails.Add(model, picture);
            source = null;
            return picture;
        }

        internal void Select(GameObject model, string id, RawImage view)
        {
            view.enabled = false;
            if (model == null) return;
            EnsureStage();
            if (source != model)
            {
                if (!Load(model)) return;
                source = model;
                viewAngles = Angles(id);
            }
            focus ??= Target(620, 392);
            SetAngle(viewAngles);
            Draw(focus);
            view.texture = focus;
            view.enabled = true;
        }

        internal void Orbit(Vector2 delta, RawImage view)
        {
            if (!view.enabled || source == null) return;
            viewAngles.x = Mathf.Repeat(viewAngles.x - delta.x * .65f, 360f);
            viewAngles.y = Mathf.Clamp(viewAngles.y + delta.y * .48f, -75f, 75f);
            if (Time.unscaledTime < drawAfter) return;
            drawAfter = Time.unscaledTime + 1f / 40f;
            SetAngle(viewAngles);
            Draw(focus);
        }

        private static Vector2 Angles(string id) => id == "linterna" || id == "baterias" ? new(-24f, 18f) : new(147f, 23f);

        private void EnsureStage()
        {
            if (stage != null) return;
            stage = new GameObject("Mesa de modelos del estuche") { hideFlags = HideFlags.HideInHierarchy };
            stage.transform.position = new Vector3(12000, -25, 0);
            orbit = new GameObject("Giro del objeto").transform;
            orbit.SetParent(stage.transform, false);
            var cameraObject = new GameObject("Cámara del estuche");
            cameraObject.transform.SetParent(stage.transform, false);
            eye = cameraObject.AddComponent<Camera>();
            eye.enabled = false;
            eye.orthographic = true;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = Color.clear;
            eye.nearClipPlane = .05f;
            eye.farClipPlane = 10f;
            eye.allowHDR = false;
            eye.cullingMask = 1 << Layer;
            eye.transform.localPosition = Vector3.back * 4f;
            var settings = eye.GetUniversalAdditionalCameraData();
            settings.renderPostProcessing = false;
            settings.renderShadows = false;
            settings.requiresColorOption = CameraOverrideOption.Off;
            settings.requiresDepthOption = CameraOverrideOption.Off;
            previewShader = Resources.Load<Shader>("WorkshopUi/ItemPreview");
        }

        private bool Load(GameObject model)
        {
            if (display != null) { display.SetActive(false); Object.Destroy(display); }
            orbit.localRotation = Quaternion.identity;
            display = new GameObject(model.name);
            display.transform.SetParent(orbit, false);
            Transform from = model.transform;
            var meshes = display.AddComponent<WorkshopDisplayMeshes>();
            Bounds bounds = default;
            bool found = false;
            foreach (Renderer original in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!original.enabled) continue;
                Mesh mesh;
                if (original is SkinnedMeshRenderer skin)
                {
                    if (skin.sharedMesh == null) continue;
                    mesh = new Mesh();
                    skin.BakeMesh(mesh);
                    meshes.Meshes.Add(mesh);
                }
                else if (original is MeshRenderer && original.TryGetComponent(out MeshFilter filter))
                    mesh = filter.sharedMesh;
                else continue;
                if (mesh == null) continue;
                var piece = new GameObject(original.name) { layer = Layer };
                piece.transform.SetParent(display.transform, false);
                Matrix4x4 relative = from.worldToLocalMatrix * original.localToWorldMatrix;
                piece.transform.SetLocalPositionAndRotation(relative.GetPosition(), relative.rotation);
                piece.transform.localScale = relative.lossyScale;
                piece.AddComponent<MeshFilter>().sharedMesh = mesh;
                var visual = piece.AddComponent<MeshRenderer>();
                Material[] materials = original.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = PreviewMaterial(materials[i]);
                visual.sharedMaterials = materials;
                visual.shadowCastingMode = ShadowCastingMode.Off;
                var properties = new MaterialPropertyBlock();
                original.GetPropertyBlock(properties);
                visual.SetPropertyBlock(properties);
                if (!found) { bounds = visual.bounds; found = true; }
                else bounds.Encapsulate(visual.bounds);
            }
            if (!found) return false;
            Vector3 center = orbit.InverseTransformPoint(bounds.center);
            float size = Mathf.Max(.001f, bounds.size.magnitude);
            display.transform.localScale = Vector3.one * (1.55f / size);
            display.transform.localPosition = -center * display.transform.localScale.x;
            return true;
        }

        private void SetAngle(Vector2 angle) => orbit.localRotation = Quaternion.Euler(angle.y, angle.x, 0);

        private void Draw(RenderTexture picture)
        {
            eye.aspect = (float)picture.width / picture.height;
            eye.orthographicSize = .75f;
            RenderPipeline.SubmitRenderRequest(eye, new UniversalRenderPipeline.SingleCameraRequest { destination = picture });
        }

        private Material PreviewMaterial(Material original)
        {
            if (original == null || previewShader == null) return original;
            if (previewMaterials.TryGetValue(original, out Material cached)) return cached;
            var material = new Material(previewShader)
            {
                mainTexture = original.mainTexture,
                mainTextureScale = original.mainTextureScale,
                mainTextureOffset = original.mainTextureOffset,
                color = original.HasProperty("_BaseColor") || original.HasProperty("_Color") ? original.color : Color.white
            };
            if (original.HasProperty("_AlphaClip") && original.GetFloat("_AlphaClip") > .5f && original.HasProperty("_Cutoff"))
                material.SetFloat("_Cutoff", original.GetFloat("_Cutoff"));
            previewMaterials.Add(original, material);
            return material;
        }

        private static RenderTexture Target(int width, int height) => new(width, height, 24, RenderTextureFormat.ARGB32)
            { name = "Modelo 3D del estuche", antiAliasing = 2 };

        private static void Release(RenderTexture texture)
        {
            if (texture == null) return;
            texture.Release();
            Object.Destroy(texture);
        }

        internal void Dispose()
        {
            foreach (var picture in thumbnails.Values) Release(picture);
            foreach (var material in previewMaterials.Values) Object.Destroy(material);
            Release(focus);
            if (stage != null) Object.Destroy(stage);
        }
    }
}
