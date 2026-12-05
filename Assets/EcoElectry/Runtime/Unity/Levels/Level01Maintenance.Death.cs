using System;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace EcoElectry.Unity.Levels
{
    public sealed partial class Level01Maintenance
    {
        private enum DeathShot { CloseUp, Drag, LensImpact, Television, Report }

        private const float CloseUpSeconds = .88f;
        private const float LungeSeconds = .065f;
        private const float SignalRecoverySeconds = .18f;
        private const float DragSeconds = 5.85f;
        private const float LensImpactSeconds = .14f;
        private const float SnowSeconds = .10f;
        private const float PowerOffSeconds = .12f;
        private const float BlackHoldSeconds = .08f;
        private const string DeathAudioPath = "Level01/Defeat/";
        private float attackTime = -1f;
        private DeathShot deathShot;
        private float shotTime;
        private bool leaving, reducedDeath, floorContact, signalRecovered, lensSoundPlayed;
        private AnomalySpecies deathSpecies;
        private string deathReason, deathRecording;
        private int deathEncounters, deathEvidence, deathIdentified;
        private Transform assailant, attackFace;
        private Vector3 attackFaceOffset, lungeStart, captureDirection, corpseStart, assailantStart;
        private Pose closeUpCamera, floorCamera;
        private float closeUpFov,floorFov;
        private WorkshopTraining deathEquipment;
        private Rigidbody bodyProxy;
        private PhysicsMaterial bodyDragMaterial;
        private Light attackLight;
        private FilmGrain attackGrain;
        private float originalGrain, originalResponse, originalGrainInterference, defeatVolume;
        private AudioSource defeatMusic, defeatEffects;
        private AudioClip defeatTrack, returnCue, returnClick;
        private double loadAfter;
        private AsyncOperation returnScene;
        private GUIStyle deathTitle, deathHeading, deathLabel, deathStatLabel, deathValue, deathButton;
        private static readonly Color32 ReportBackground = new(4,4,6,255);
        private static readonly Color32 ReportWhite = new(248,250,255,255);
        private static readonly Color32 ReportGray = new(177,184,200,255);

        private void BeginAttack(AnomalySpecies species,Transform entity,Transform face,string reason = null)
        {
            if (attackTime >= 0f || entity == null) return;
            attackTime = shotTime = 0f;
            deathShot = DeathShot.CloseUp;
            deathSpecies = species;
            deathReason = string.IsNullOrWhiteSpace(reason) ? CauseOfDeath(species) : reason;
            reducedDeath = MaintenanceUi.ReducedMotion;
            assailant = entity;
            attackFace = face;
            attackFaceOffset = Vector3.up * 1.85f;
            Renderer figure = assailant.GetComponentInChildren<Renderer>();
            if (figure != null)
            {
                Bounds bounds = figure.bounds;
                attackFaceOffset = assailant.InverseTransformPoint(bounds.center +
                    Vector3.up * bounds.extents.y * .68f);
            }

            deathEquipment = explorer.GetComponentInChildren<WorkshopTraining>();
            deathEquipment?.SetCinematicRecording(false);
            PrepareDefeatAudio();
            ReleaseLadderForAttack();
            pulseSource?.Stop();
            breathSource?.Stop();
            survival.SetExternalMenu(true);
            explorer.BeginFieldFall();
            explorer.ShowFieldCaptureBody(false);
            explorer.PresentBeam(false);
            HorrorCorridorExplorer.SetCursorLocked(true);
            SetHudVisible(false);
            waypoint.Hide();

            closeUpCamera = new Pose(view.transform.position,view.transform.rotation);
            closeUpFov = view.fieldOfView;
            Vector3 observedFace = view.transform.InverseTransformPoint(FacePosition);
            lungeStart = new Vector3(Mathf.Clamp(observedFace.x,-.38f,.38f),
                Mathf.Clamp(observedFace.y,-.32f,.32f),Mathf.Clamp(observedFace.z,.80f,1.65f));
            Vector3 flat = Vector3.ProjectOnPlane(view.transform.forward,Vector3.up);
            captureDirection = DragDirection(explorer.transform.position,
                flat.sqrMagnitude > .01f ? flat.normalized : explorer.transform.forward);
            Volume volume = view.GetComponentInChildren<Volume>();
            if (volume != null && volume.profile.TryGet(out attackGrain))
            {
                originalGrain = attackGrain.intensity.value;
                originalResponse = attackGrain.response.value;
                if (!reducedDeath) SetAttackGrain(1f,0f);
            }

            attackLight = new GameObject("Luz residual del objetivo").AddComponent<Light>();
            attackLight.transform.SetParent(view.transform,false);
            attackLight.transform.localPosition = new Vector3(.22f,.16f,-.09f);
            attackLight.transform.localRotation = Quaternion.Euler(9f,-14f,0f);
            attackLight.type = LightType.Spot;
            attackLight.range = 4.5f;
            attackLight.spotAngle = 74f;
            attackLight.innerSpotAngle = 51f;
            attackLight.color = new Color(.88f,.78f,.72f);
            attackLight.bounceIntensity = 0f;
            attackLight.intensity = reducedDeath ? 1.5f : 3.4f;
            originalGrainInterference = Mathf.Pow(Mathf.InverseLerp(.65f,1f,originalGrain),2f);
            SetScareSignal(1f);
            DrawCloseUp(0f);
            if (scream != null) defeatEffects.PlayOneShot(scream,reducedDeath ? .43f : 1f);
        }

        private static string DeathName(AnomalySpecies species) => species switch
        {
            AnomalySpecies.Susurrador => "Susurrador",
            AnomalySpecies.Parca => "Parca",
            _ => "El Vigía"
        };

        private static string CauseOfDeath(AnomalySpecies species) => species switch
        {
            AnomalySpecies.Susurrador => "El rostro entró en el encuadre sobre el jugador.",
            AnomalySpecies.Parca => "La Parca detectó al jugador.",
            _ => "El Vigía alcanzó al jugador al perder la cordura."
        };

        private void RecordDeathStats()
        {
            var stats = deathEquipment?.RecordingStats;
            TimeSpan duration = stats?.Duration ?? TimeSpan.Zero;
            deathRecording = $"{(int)duration.TotalHours:00}:{duration.Minutes:00}:{duration.Seconds:00}";
            deathEvidence = stats?.EvidenceCount ?? 0;
            deathIdentified = stats?.IdentifiedCount ?? 0;
            deathEncounters = encounteredAnomalies.Count;
        }

        private void PrepareDefeatAudio()
        {
            var host = new GameObject("Audio de la grabación interrumpida");
            host.transform.SetParent(transform,false);
            defeatMusic = GameplayAudio.AddSource(host,0f);
            defeatEffects = GameplayAudio.AddSource(host,0f);
        }

        private void LoadReportAudio()
        {
            (string music,string cue) = deathSpecies switch
            {
                AnomalySpecies.Susurrador => ("OldDollSimplified","PianoSong"),
                AnomalySpecies.Parca => ("OldDollSad","EchoEfect"),
                _ => ("OldDollMusicBox","MusicBox1")
            };
            defeatTrack = Resources.Load<AudioClip>(DeathAudioPath + music);
            returnCue = Resources.Load<AudioClip>(DeathAudioPath + cue);
            returnClick = Resources.Load<AudioClip>(DeathAudioPath + "ClickonStart");
        }

        private bool AdvanceAttack()
        {
            if (attackTime < 0f) return false;
            float dt = Time.unscaledDeltaTime;
            attackTime += dt;
            float previousShotTime = shotTime;
            shotTime += dt;
            switch (deathShot)
            {
                case DeathShot.CloseUp:
                    if (previousShotTime < LungeSeconds && shotTime >= CloseUpSeconds)
                        shotTime = CloseUpSeconds - .08f;
                    DrawCloseUp(dt);
                    if (shotTime >= CloseUpSeconds) BeginDrag();
                    break;
                case DeathShot.Drag:
                    PoseDrag(dt);
                    if (shotTime >= DragSeconds) BeginLensImpact();
                    break;
                case DeathShot.LensImpact:
                    StrikeLens(dt);
                    if (shotTime >= LensImpactSeconds) BeginTelevision();
                    break;
                case DeathShot.Television:
                    if (signal != null && !reducedDeath)
                    {
                        if (previousShotTime < SnowSeconds && shotTime >= SnowSeconds + PowerOffSeconds)
                            shotTime = SnowSeconds + PowerOffSeconds * .76f;
                        signal.TelevisionPowerOff = Mathf.Clamp01((shotTime - SnowSeconds) / PowerOffSeconds);
                    }
                    if (shotTime >= SnowSeconds + PowerOffSeconds + BlackHoldSeconds) BeginReport();
                    break;
                case DeathShot.Report:
                    if (!leaving && defeatMusic != null)
                        defeatMusic.volume = defeatVolume * ReportFade(.24f,1.25f);
                    if (leaving && returnScene != null && AudioSettings.dspTime >= loadAfter)
                        returnScene.allowSceneActivation = true;
                    break;
            }
            return true;
        }

        private void SetScareSignal(float strength)
        {
            if (signal == null) return;
            signal.GrainInterference = Mathf.Lerp(originalGrainInterference,reducedDeath ? .12f : 1f,strength);
            signal.ScareInterference = strength * (reducedDeath ? .14f : 1f);
            signal.DarkSpecks = strength * (reducedDeath ? .035f : 1f);
            signal.TrackingLoss = reducedDeath ? 0f : strength;
        }

        private void SetAttackGrain(float intensity,float response)
        {
            if (attackGrain == null) return;
            attackGrain.intensity.Override(intensity);
            attackGrain.response.Override(response);
        }

        private Vector3 FacePosition => creature != null ? creature.FaceCenter :
            attackFace != null ? attackFace.position : assailant.TransformPoint(attackFaceOffset);

        private void DrawCloseUp(float dt)
        {
            float impact = 1f - Mathf.Clamp01(shotTime / CloseUpSeconds);
            Quaternion jitter = Quaternion.Euler(Mathf.Sin(shotTime * 67f) * .8f,
                Mathf.Sin(shotTime * 51f) * 1.0f,Mathf.Sin(shotTime * 71f) * .6f);
            view.transform.SetPositionAndRotation(closeUpCamera.position,
                reducedDeath ? closeUpCamera.rotation : closeUpCamera.rotation * jitter);
            float lunge = Mathf.Clamp01(shotTime / LungeSeconds);
            Vector3 lensOffset = reducedDeath ? Vector3.forward * 1.08f :
                Vector3.Lerp(lungeStart,Vector3.forward * .49f,lunge * lunge * lunge);
            Vector3 rayDirection = view.transform.TransformDirection(lensOffset.normalized);
            float distance = lensOffset.magnitude;
            if (explorer.TryAimHit(new Ray(view.transform.position,rayDirection),distance+.10f,
                QueryTriggerInteraction.Ignore,out RaycastHit wall))
                distance = Mathf.Max(view.nearClipPlane * 3f,wall.distance - .11f);
            Vector3 face = view.transform.position + rayDirection * distance;
            Quaternion facing = Quaternion.LookRotation(-rayDirection,view.transform.up);
            assailant.rotation = facing;
            creature?.PoseAttack(.8f + .2f * impact,dt);
            if (attackFace != null)
                attackFace.rotation = facing *
                    Quaternion.Euler(0f,0f,reducedDeath ? 0f : Mathf.Sin(shotTime * 35f) * 3f);
            assailant.position += face - FacePosition;
        }

        private Vector3 DragDirection(Vector3 body,Vector3 forward)
        {
            Vector3 left = Vector3.Cross(forward,Vector3.up);
            float best = -1f;
            Vector3 direction = forward;
            foreach (Vector3 candidate in new[] { forward,-forward,left,-left })
            {
                Ray test = new(body + Vector3.up * .47f,candidate);
                float clearance = explorer.TryAimHit(test,3.25f,QueryTriggerInteraction.Ignore,out RaycastHit wall)
                    ? wall.distance : 3.25f;
                if (clearance <= best) continue;
                best = clearance;
                direction = candidate;
            }
            return direction;
        }

        private float FloorHeight(Vector3 point,float fallback)
        {
            Ray down = new(point + Vector3.up * .6f,Vector3.down);
            return explorer.TryAimHit(down,4f,QueryTriggerInteraction.Ignore,out RaycastHit hit) &&
                hit.normal.y > .55f ? hit.point.y : fallback;
        }

        private void BeginDrag()
        {
            deathShot = DeathShot.Drag;
            shotTime = 0f;
            attackLight.transform.localPosition = new Vector3(.11f,.17f,-.16f);
            attackLight.transform.localRotation = Quaternion.Euler(10f,1f,0f);
            attackLight.intensity = 2.35f;
            foreach (Renderer part in assailant.GetComponentsInChildren<Renderer>(true))
                part.forceRenderingOff = true;
            Vector3 side = Vector3.Cross(Vector3.up,captureDirection);
            Vector3 start = explorer.transform.position;
            float floor = FloorHeight(start,start.y);
            corpseStart = start + captureDirection * .24f;
            corpseStart.y = floor + .34f;
            assailantStart = corpseStart + captureDirection * 1.18f;
            assailantStart.y = floor;
            var proxy = new GameObject("Cuerpo arrastrado · apoyo físico");
            proxy.transform.SetParent(transform,false);
            proxy.transform.SetPositionAndRotation(corpseStart,Quaternion.LookRotation(captureDirection));
            var contact = proxy.AddComponent<CapsuleCollider>();
            contact.direction = 2;
            contact.radius = .18f;
            contact.height = 1.50f;
            bodyDragMaterial = new PhysicsMaterial("Roce de la ropa tendida")
            {
                staticFriction = .035f,
                dynamicFriction = .075f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
            contact.sharedMaterial = bodyDragMaterial;
            if (explorer.TryGetComponent(out CharacterController playerCollider))
                Physics.IgnoreCollision(contact,playerCollider);
            bodyProxy = proxy.AddComponent<Rigidbody>();
            bodyProxy.mass = 66f;
            bodyProxy.constraints = RigidbodyConstraints.FreezeRotation;
            bodyProxy.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            bodyProxy.interpolation = RigidbodyInterpolation.Interpolate;
            bodyProxy.linearDamping = 1.1f;
            explorer.ShowFieldCaptureBody(true);
            explorer.PoseFieldCapture(corpseStart,captureDirection,floor,0f,0f);
            floorCamera = PlaceFloorCamera(explorer.FieldCaptureLegCenter,side,floor);
            PoseDrag(0f);
        }

        private Pose PlaceFloorCamera(Vector3 knees,Vector3 side,float floor)
        {
            Vector3 placement = side * 1.34f;
            Vector3 opposite = -placement;
            Vector3 pivot = knees - captureDirection * .36f;
            pivot.y = floor + .18f;
            float space = FloorCameraClearance(pivot,placement);
            float alternative = FloorCameraClearance(pivot,opposite);
            if (alternative > space)
            {
                placement = opposite;
                space = alternative;
            }
            Vector3 camera = pivot + placement.normalized * space;
            float profileOffset = .19f;
            Vector3 rear = -captureDirection * profileOffset;
            camera += rear.normalized * FloorCameraClearance(camera,rear);
            camera.y = FloorHeight(camera,floor) + .16f;
            Vector3 aim = pivot;
            aim.y = floor + .17f;
            float roll = reducedDeath ? 0f : 2f * Mathf.Sign(Vector3.Dot(placement,side));
            const float halfFrameWidth = .535f;
            floorFov = 2f * Mathf.Atan(halfFrameWidth / (Mathf.Max(.14f,space) * view.aspect)) * Mathf.Rad2Deg;
            return new Pose(camera,Quaternion.LookRotation(aim - camera) * Quaternion.Euler(0f,0f,roll));
        }

        private float FloorCameraClearance(Vector3 pivot,Vector3 offset)
        {
            return explorer.TryAimHit(new Ray(pivot,offset.normalized),offset.magnitude,
                QueryTriggerInteraction.Ignore,out RaycastHit wall)
                ? Mathf.Max(.08f,wall.distance-.10f) : offset.magnitude;
        }

        private void PoseDrag(float dt)
        {
            if (!signalRecovered) RecoverRecordingSignal();
            const float landing = .56f;
            float settled = Mathf.Clamp01(shotTime / landing);
            float falling = reducedDeath ? 1f : settled * settled;
            view.fieldOfView = Mathf.Lerp(closeUpFov,floorFov,falling);
            if (falling < 1f)
            {
                view.transform.SetPositionAndRotation(
                    Vector3.Lerp(closeUpCamera.position,floorCamera.position,falling),
                    Quaternion.Slerp(closeUpCamera.rotation,floorCamera.rotation,falling));
            }
            else
            {
                if (!floorContact)
                {
                    floorContact = true;
                    AudioClip impact = Resources.Load<AudioClip>("Pisadas/Impactos/Aterrizaje_Concreto_Fuerte");
                    if (impact != null) defeatEffects.PlayOneShot(impact,.61f);
                }
                float ring = !reducedDeath ? Mathf.Sin((shotTime - landing) * 48f) *
                    Mathf.Exp(-Mathf.Max(0f,shotTime - landing) * 17f) : 0f;
                view.transform.SetPositionAndRotation(floorCamera.position + Vector3.up * (.021f * ring),
                    floorCamera.rotation * Quaternion.Euler(ring * .48f,0f,ring * .76f));
            }

            float traction = .32f * Pulse(shotTime,2.02f,2.72f) +
                1.12f * Pulse(shotTime,3.03f,4.59f) + .88f * Pulse(shotTime,4.48f,5.15f);
            float speed = Vector3.Dot(bodyProxy.linearVelocity,captureDirection);
            float traveled = Vector3.Dot(bodyProxy.position - corpseStart,captureDirection);
            if (traveled >= 1.93f) traction = 0f;
            bodyProxy.linearVelocity += captureDirection * ((traction - speed) * (1f - Mathf.Exp(-dt * 12f)));
            float floor = bodyProxy.position.y - .18f;
            float effort = Mathf.Clamp01(traction / 2.3f);
            if (!reducedDeath) attackLight.intensity = Mathf.Lerp(2.35f, 1.66f, effort);
            Vector3 grip = explorer.PoseFieldCapture(bodyProxy.transform.position,captureDirection,floor,effort,shotTime);
            float reach = Mathf.SmoothStep(0f,1f,(shotTime-.40f)/.70f);
            Vector3 grabbed = grip + captureDirection * (.39f + .05f * effort);
            grabbed.y = floor;
            Vector3 basePosition = Vector3.Lerp(assailantStart,grabbed,reach);
            Quaternion facing = Quaternion.LookRotation(-captureDirection);
            if (creature == null) facing *= Quaternion.Euler(Mathf.Lerp(4f,34f,reach) + 5f * effort,0f,0f);
            assailant.SetPositionAndRotation(basePosition,facing);
            creature?.PoseDrag(grip,effort,dt);
        }

        private void RecoverRecordingSignal()
        {
            float recovery = Mathf.SmoothStep(0f,1f,shotTime / SignalRecoverySeconds);
            float remaining = 1f - recovery;
            SetScareSignal(remaining * .35f);
            if (!reducedDeath)
                SetAttackGrain(Mathf.Lerp(originalGrain,1f,remaining),originalResponse * recovery);
            if (signal != null)
            {
                signal.TelevisionSnow = remaining > 0f ? (reducedDeath ? .48f : .86f) : 0f;
                signal.TelevisionSnowBlend = (reducedDeath ? .28f : .94f) * remaining;
            }
            if (shotTime < SignalRecoverySeconds) return;
            signalRecovered = true;
            deathEquipment?.SetCinematicRecording(true);
        }

        private static float Pulse(float time,float start,float end) =>
            Mathf.Sin(Mathf.PI * Mathf.Clamp01((time-start)/(end-start)));

        private void BeginLensImpact()
        {
            deathShot = DeathShot.LensImpact;
            shotTime = 0f;
            assailantStart = assailant.position;
            bodyProxy.linearVelocity = Vector3.zero;
            bodyProxy.isKinematic = true;
        }

        private void StrikeLens(float dt)
        {
            float strike = Mathf.SmoothStep(0f,1f,shotTime / LensImpactSeconds);
            if (!lensSoundPlayed && strike >= .65f)
            {
                lensSoundPlayed = true;
                var fracture = GameplayAudio.Shared?.cableConnect;
                if (fracture != null) defeatEffects.PlayOneShot(fracture,reducedDeath ? .32f : .87f);
            }
            if (reducedDeath) return;
            Vector3 lens = floorCamera.position;
            Vector3 flat = Vector3.ProjectOnPlane(lens - assailantStart,Vector3.up);
            if (flat.sqrMagnitude < .02f) flat = -captureDirection;
            Vector3 forward = flat.normalized;
            Vector3 end = lens - forward * .40f;
            end.y = assailantStart.y;
            assailant.SetPositionAndRotation(Vector3.Lerp(assailantStart,end,strike),Quaternion.LookRotation(forward));
            creature?.PoseLensStrike(lens,strike,dt);
            view.transform.rotation = floorCamera.rotation *
                Quaternion.Euler(Mathf.Sin(strike * Mathf.PI) * 1.7f,0f,strike * 4.5f);
        }

        private void BeginTelevision()
        {
            deathShot = DeathShot.Television;
            shotTime = 0f;
            attackLight.enabled = false;
            RecordDeathStats();
            deathEquipment?.SetCinematicRecording(false);
            if (signal != null)
            {
                signal.TelevisionSnow = reducedDeath ? .48f : 1f;
                signal.TelevisionSnowBlend = 1f;
            }
        }

        private void BeginReport()
        {
            deathShot = DeathShot.Report;
            shotTime = 0f;
            if (signal != null) signal.TelevisionPowerOff = 0f;
            if (signal != null) signal.TelevisionSnow = 0f;
            HorrorCorridorExplorer.SetCursorLocked(false);
            LoadReportAudio();
            if (defeatTrack == null) return;
            defeatMusic.clip = defeatTrack;
            defeatMusic.loop = true;
            defeatVolume = .56f * Mathf.Clamp01(GamePreferences.Read(GamePreferences.Music,1f));
            defeatMusic.volume = 0f;
            defeatMusic.Play();
        }

        private void DrawGameOver()
        {
            if (deathShot != DeathShot.Report)
            {
                if (deathShot == DeathShot.Television && (signal == null || reducedDeath && shotTime >= SnowSeconds))
                    MaintenanceUi.Paint(new Rect(0,0,Screen.width,Screen.height),Color.black);
                return;
            }
            PrepareReportStyle();
            MaintenanceUi.Paint(new Rect(0,0,Screen.width,Screen.height),ReportBackground);
            Matrix4x4 previous = GUI.matrix;
            const float width = 748f, height = 530f;
            float scale = Mathf.Min(1.32f,(Screen.width - 32f) / width,(Screen.height - 32f) / height);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - width * scale) * .5f,
                (Screen.height - height * scale) * .5f,0f),Quaternion.identity,Vector3.one * scale);

            Color originalColor = GUI.color;
            GUI.color = originalColor * new Color(1f,1f,1f,ReportFade(.23f,1.22f));
            GUI.Label(new Rect(0,39,width,98),"Grabación interrumpida",deathTitle);
            GUI.color = originalColor * new Color(1f,1f,1f,ReportFade(.88f,1.06f));
            GUI.Label(new Rect(0,145,width,52),DeathName(deathSpecies),deathHeading);
            GUI.Label(new Rect(0,199,width,48),deathReason,deathLabel);

            GUI.color = originalColor * new Color(1f,1f,1f,ReportFade(1.58f,1.18f));
            DrawDeathStat(281,"Tiempo de grabación",deathRecording);
            DrawDeathStat(316,"Anomalías encontradas",deathEncounters.ToString("00"));
            DrawDeathStat(351,"Evidencias guardadas",deathEvidence.ToString("00"));
            DrawDeathStat(386,"Identificadas en el manual",deathIdentified.ToString("00"));

            float actionAlpha = ReportFade(2.37f,.94f);
            GUI.color = originalColor * new Color(1f,1f,1f,actionAlpha);
            if (leaving)
                GUI.Label(new Rect(0,445,width,50),"Cargando…",deathLabel);
            else if (actionAlpha > 0f)
            {
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && actionAlpha >= .95f;
                if (ReportButton(new Rect(132,440,278,52),"Volver al punto de partida",true))
                    EndRun(gameObject.scene.buildIndex,true);
                if (ReportButton(new Rect(433,440,183,52),"Volver al menú",false))
                    EndRun(SceneUtility.GetBuildIndexByScenePath(CampaignBootstrap.StartupScene),false);
                GUI.enabled = enabled;
            }
            GUI.color = originalColor;
            GUI.matrix = previous;
        }

        private float ReportFade(float delay,float seconds) =>
            Mathf.SmoothStep(0f,1f,Mathf.Clamp01((shotTime - delay) / seconds));

        private void DrawDeathStat(float y,string title,string value)
        {
            GUI.Label(new Rect(156,y,328,32),title,deathStatLabel);
            GUI.Label(new Rect(487,y,105,32),value,deathValue);
        }

        private bool ReportButton(Rect rect,string label,bool primary)
        {
            deathButton.normal.textColor = primary ? ReportWhite : ReportGray;
            GUI.SetNextControlName(primary ? "Reiniciar grabación" : "Menú principal");
            return GUI.Button(rect,label,deathButton);
        }

        private void PrepareReportStyle()
        {
            if (deathTitle?.fontSize == 66) return;
            deathTitle = new GUIStyle(GUI.skin.label)
                { font = MaintenanceUi.PrintFont, fontSize = 66, alignment = TextAnchor.MiddleCenter };
            deathTitle.normal.textColor = ReportWhite;
            deathHeading = new GUIStyle(deathTitle) { fontSize = 41 };
            deathLabel = new GUIStyle(GUI.skin.label)
                { fontSize = 20, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            deathLabel.normal.textColor = ReportGray;
            deathStatLabel = new GUIStyle(deathLabel) { alignment = TextAnchor.MiddleLeft };
            deathValue = new GUIStyle(deathTitle) { fontSize = 24, alignment = TextAnchor.MiddleRight };
            deathButton = new GUIStyle(GUIStyle.none)
                { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            deathButton.hover.textColor = deathButton.focused.textColor = new Color32(193,226,255,255);
            deathButton.active.textColor = ReportWhite;
        }

        private void EndRun(int index,bool retry)
        {
            if (index < 0 || leaving) return;
            leaving = true;
            defeatMusic.Stop();
            defeatEffects.Stop();
            if (returnClick != null) defeatEffects.PlayOneShot(returnClick,.57f);
            if (retry && returnCue != null) defeatEffects.PlayOneShot(returnCue,.68f);
            loadAfter = AudioSettings.dspTime +
                Mathf.Max(returnClick != null ? returnClick.length : .15f,retry && returnCue != null ? returnCue.length : .15f);
            if (retry) survival.RetainFieldEquipment();
            returnScene = SceneManager.LoadSceneAsync(index,LoadSceneMode.Single);
            if (returnScene != null) returnScene.allowSceneActivation = false;
            else leaving = false;
        }
    }
}
