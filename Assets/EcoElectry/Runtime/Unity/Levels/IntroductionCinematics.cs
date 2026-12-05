using System.Collections.Generic;
using EcoElectry.Unity.Bootstrap;
using EcoElectry.Unity.Player;
using EcoElectry.Unity.Survival;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Video;

namespace EcoElectry.Unity.Levels
{
    [DisallowMultipleComponent]
    public sealed class IntroductionCinematics : MonoBehaviour
    {
        public const float ParkingMoveDuration = 2.4f;
        public const float ArrivalCabinDuration = 5f;
        public const float ArrivalParkedTime = 11f;
        public const float GuardShotStart = 13.65f;
        public const float GuardShotEnd = 16.25f;

        private const float DrivingGuideDuration = 3.5f;

        private enum Phase { Opening, DrivingGuide, Driving, Arrival, Walking }

        [SerializeField] private IntroductionTruckDrive truck;
        [SerializeField] private IntroductionSkyCycle sky;
        [SerializeField] private VehicleArrivalTransition arrival;
        [SerializeField] private PlayableDirector opening;
        [SerializeField] private PlayableDirector arrivalSequence;
        [SerializeField] private Camera openingView;
        [SerializeField] private Camera arrivalView;
        [SerializeField] private GameObject cockpit;
        [SerializeField] private AudioSource motor;
        [SerializeField] private AudioClip vehicleImpact;
        [SerializeField] private AudioClip[] rainClips;
        [SerializeField] private AudioSource forest;
        [SerializeField] private AudioClip[] guilleCallClips;
        [SerializeField] private Transform guardWaypoint;
        [SerializeField] private Transform maintenanceWaypoint;
        [SerializeField] private SurvivalSettings tutorialSettings;
        [SerializeField] private InspectionModels tutorialModels;
        [SerializeField] private Material tutorialPreviewMaterial;
        [SerializeField, Min(1f)] private float openingSpeedKmh = 100f;

        private Phase phase;
        private Camera cabinCamera;
        private AudioListener cabinListener;
        private float laneOffset, roadHeightOffset;
        private float openingLens;
        private float arrivalLens;
        private bool exitShot;
        private bool settled;
        private bool highwayArrival;
        private IntroductionDrivingCall guilleCall;
        private ChapterPresentation presentation;
        private IntroductionDashboard dashboard;
        private IntroductionRain rain;
        private float guideStartTime;
        private float guideStartDistance;
        private Camera walkingView;
        private IntroductionGuard guard;
        private WorkshopTraining training;
        private SchoolEntranceTransition schoolEntrance;
        private IntroductionVhs vhs;
        private WorkshopInduction induction;
        private HorrorCorridorExplorer walkingExplorer;
        private SurvivalScene workshopTutorial;
        private Transform workshopRoom;
        private bool cheatsOpen;
        private float cheatTimeScale;
        private CursorLockMode savedCursorLock;
        private bool savedCursorVisible;
        private BoxCollider maintenanceLock;
        private Transform maintenanceHinge;
        private Quaternion maintenanceOpenRotation;
        private readonly HashSet<AudioSource> vehicleAudio = new();
        private AudioSource impactAudio;
        private readonly List<AudioSource> parkedAudio = new();

        internal bool IsDriving => phase == Phase.Driving;
        private float OpeningSpeed => openingSpeedKmh / 3.6f;

        private void Start()
        {
            phase = Phase.Opening;
            cabinCamera = cockpit.GetComponent<Camera>();
            cabinListener = cockpit.GetComponent<AudioListener>();
            // Bring the camera to the seated driver's eye line. The scene sets the windshield framing.
            cabinCamera.transform.localPosition += Vector3.forward * .25f;
            openingLens = openingView.fieldOfView;
            arrivalLens = arrivalView.fieldOfView;
            sky.SampleRoad(0f, out Vector3 center, out Vector3 tangent);
            Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;
            Vector3 offset = truck.transform.position - center;
            laneOffset = Vector3.Dot(offset, side);
            roadHeightOffset = offset.y;
            truck.BeginCinematicMotion();
            ShowView(openingView.gameObject);
            opening.stopped += OpeningStopped;
            arrivalSequence.stopped += ArrivalStopped;
            vehicleAudio.UnionWith(truck.GetComponentsInChildren<AudioSource>(true));
            vehicleAudio.Add(motor);
            if (vehicleImpact != null)
            {
                impactAudio = truck.gameObject.AddComponent<AudioSource>();
                impactAudio.playOnAwake = false;
                impactAudio.spatialBlend = .25f;
                impactAudio.clip = vehicleImpact;
                vehicleAudio.Add(impactAudio);
                truck.Impacted += PlayVehicleImpact;
            }
            // This loop is the road ambience heard from the cabin.
            vehicleAudio.Add(forest);
            if (motor.clip != null)
            {
                foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
                    if (source.gameObject.scene == gameObject.scene && source.clip == motor.clip) vehicleAudio.Add(source);
            }
            if (motor.clip != null) motor.Play();
            if (forest.clip != null) forest.Play();
            guilleCall = new IntroductionDrivingCall(transform, guilleCallClips);
            presentation = ChapterPresentation.Attach(transform);
            presentation.Show("Camino al colegio", true);
            workshopRoom = maintenanceWaypoint != null ? maintenanceWaypoint.parent.parent : null;
            workshopTutorial = IntroductionWorkshop.Setup(workshopRoom, arrival.Walker, tutorialSettings,
                tutorialModels, tutorialPreviewMaterial);
            training = workshopRoom?.GetComponent<WorkshopTraining>();
            training?.Bind(arrival.Walker.GetComponent<HorrorCorridorExplorer>(), workshopTutorial, guilleCall);
            Transform entranceMarker = null;
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                entranceMarker = System.Array.Find(root.GetComponentsInChildren<Transform>(true),
                    candidate => candidate.name == "Level1Door");
                if (entranceMarker != null) break;
            }
            if (entranceMarker != null)
                schoolEntrance = new SchoolEntranceTransition(entranceMarker,
                    workshopRoom?.GetComponentInChildren<MaintenanceSupplyPanel>(true)?.SchoolScene);
            Transform videoBench = workshopRoom?.Find("Banco de trabajo y vídeo");
            induction = new WorkshopInduction(Resources.Load<TextAsset>("Level00/Black_Cues"), training?.Recordings,
                videoBench?.Find("Televisor CRT"));
            vhs = IntroductionVhs.Create(videoBench, Resources.Load<VideoClip>("Level00/Induccion_M01"));
            dashboard = IntroductionDashboard.Create(truck.transform);
            rain = new IntroductionRain(transform, truck.transform, rainClips);
            if (guardWaypoint != null)
            {
                guard = new IntroductionGuard(guardWaypoint);
                LockMaintenanceAccess();
            }
            opening.Play();
        }

        private void OnDisable()
        {
            if (cheatsOpen) SetCheatsOpen(false);
            guilleCall?.Stop();
            guilleCall?.ShowGuide(false);
            guilleCall?.Waypoint.Hide();
            guard?.Stop();
            induction?.Stop();
            vhs?.SetMenuPaused(true);
            vhs?.HidePrompt();
        }

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys?.lKey.wasPressedThisFrame == true || (cheatsOpen && keys?.escapeKey.wasPressedThisFrame == true))
            {
                if (!cheatsOpen && (truck.ImageMenuOpen || walkingExplorer?.IsImageMenuOpen == true || Time.timeScale <= 0f))
                    return;
                SetCheatsOpen(!cheatsOpen);
            }
        }

        private void OnGUI()
        {
            if (!cheatsOpen)
            {
                vhs?.DrawPrompt();
                return;
            }

            bool canChange = phase == Phase.Walking && walkingExplorer?.CanChangePerspective == true;
            int destination = IntroductionDevelopmentMenu.Draw(walkingExplorer?.IsThirdPerson == true, canChange);
            if (destination < 0) return;
            SetCheatsOpen(false);
            if (destination == IntroductionDevelopmentMenu.ChangeView) walkingExplorer.TogglePerspective();
            else if (destination == IntroductionDevelopmentMenu.SkipTutorial)
            {
                JumpTo(2);
                training?.SkipTutorial();
            }
            else if (destination != IntroductionDevelopmentMenu.Close) JumpTo(destination);
        }

        private void SetCheatsOpen(bool value)
        {
            cheatsOpen = value;
            if (value)
            {
                cheatTimeScale = Time.timeScale;
                savedCursorLock = Cursor.lockState;
                savedCursorVisible = Cursor.visible;
                Time.timeScale = 0f;
            }
            else Time.timeScale = cheatTimeScale;
            if (value && training?.InventoryOpen == true) training.SetInventory(false);
            vhs?.SetMenuPaused(value);
            if (workshopTutorial != null && workshopTutorial.IsReady) workshopTutorial.SetExternalMenu(value);
            else
            {
                Cursor.lockState = value ? CursorLockMode.None : savedCursorLock;
                Cursor.visible = value || savedCursorVisible;
            }
        }

        private void JumpTo(int destination)
        {
            if (phase != Phase.Walking)
            {
                if (phase != Phase.Driving)
                {
                    phase = Phase.Driving;
                    opening.Stop();
                    arrivalSequence.Stop();
                    guilleCall.ShowGuide(false);
                    ResumeAfterObstruction();
                }
                if (!arrival.GoToParking()) return;
                if (destination == 0) return;
                phase = Phase.Arrival;
                sky.BeginNight();
                DeliverWalking();
            }
            else if (destination == 0)
            {
                arrival.GoToParking();
                return;
            }

            if (phase != Phase.Walking || workshopRoom == null ||
                !arrival.MoveWalker(workshopRoom.TransformPoint(new Vector3(0f, .25f, destination == 2 ? 1.38f : -1.28f)),
                    workshopRoom.forward)) return;
            workshopTutorial?.CloseWorkshopInspection();
            guilleCall.Stop();
            guard?.Skip();
            OpenMaintenanceAccess();
            guilleCall.Waypoint.Complete();
            if (destination == 2 || vhs == null)
            {
                induction?.Stop();
                vhs?.JumpToTutorial(true);
                training?.EndGuidedSession(finished:false);
                StartWorkshopTraining();
            }
        }

        private void OnDestroy()
        {
            if (opening != null) opening.stopped -= OpeningStopped;
            if (arrivalSequence != null) arrivalSequence.stopped -= ArrivalStopped;
            if (truck != null) truck.Impacted -= PlayVehicleImpact;
            guilleCall?.Dispose();
            rain?.Dispose();
            dashboard?.Dispose();
            vhs?.Dispose();
            induction?.Stop();
        }

        private void LateUpdate()
        {
            if (guilleCall == null) return;
            if (cheatsOpen || workshopTutorial?.IsPaused == true)
            {
                if (vhs != null) induction.Tick(vhs,training,guilleCall,true);
                return;
            }
            guilleCall.Animate();
            if (IsDriving)
            {
                dashboard?.UpdateReadouts(truck.transform.position, truck.Speed);
            }
            if (phase == Phase.Opening)
            {
                float time = (float)opening.time;
                ApplyOpeningPose(time * OpeningSpeed);
                openingView.fieldOfView = MaintenanceUi.ReducedMotion ? openingLens :
                    Mathf.Lerp(openingLens + 5f, openingLens, Mathf.SmoothStep(0f, 1f, time / 4.6f));
            }
            else if (phase == Phase.DrivingGuide)
            {
                float elapsed = Mathf.Clamp(Time.time - guideStartTime, 0f, DrivingGuideDuration);
                Vector3 direction = ApplyOpeningPose(guideStartDistance + elapsed * OpeningSpeed);
                if (elapsed >= DrivingGuideDuration) StartDriving(direction);
            }
            else if (phase == Phase.Arrival)
            {
                if (!settled)
                {
                    float time = (float)arrivalSequence.time;
                    float progress = Mathf.Clamp01((time - ArrivalCabinDuration) / ParkingMoveDuration);
                    bool clear = highwayArrival
                        ? arrival.AdvanceHighwayArrival(time, ArrivalCabinDuration, ArrivalParkedTime)
                        : arrival.MoveIntoParking(progress, ParkingMoveDuration);
                    if (!clear)
                    {
                        ResumeAfterObstruction();
                        return;
                    }
                    settled = highwayArrival ? time >= ArrivalParkedTime : progress >= 1f;
                    if (settled) MuteParkedVehicle();
                }
                float shotTime = (float)arrivalSequence.time;
                arrivalView.fieldOfView = arrivalLens;
                if (guardWaypoint != null && shotTime >= GuardShotStart && shotTime < GuardShotEnd)
                {
                    float progress = Mathf.InverseLerp(GuardShotStart, GuardShotEnd, shotTime);
                    Pose pose = GuardShotPose(guardWaypoint, progress);
                    arrivalView.transform.SetPositionAndRotation(pose.position, pose.rotation);
                    if (!MaintenanceUi.ReducedMotion)
                        arrivalView.fieldOfView = arrivalLens - 4f * Mathf.Sin(Mathf.PI * progress);
                }
                else if (exitShot && arrival.TryGetExitView(out Vector3 eyes, out Quaternion rotation))
                    arrivalView.transform.SetPositionAndRotation(eyes, rotation);
            }

            bool walking = phase == Phase.Walking;
            Transform rainAnchor = walking && walkingView != null ? walkingView.transform : truck.transform;
            bool insideCabin = !walking && cabinCamera.isActiveAndEnabled;
            rain?.Tick(rainAnchor, sky.DrivingProgress, insideCabin, walking);
            if ((IsDriving || phase == Phase.Arrival || walking) && guard?.Started != true)
                guilleCall.Tick(sky.RemainingRoadDistance, (IsDriving && !truck.ImageMenuOpen) || phase == Phase.Arrival || walking,
                    phase == Phase.Arrival || walking,
                    walking || (phase == Phase.Arrival && settled), walking);
            if (walking)
            {
                Vector3 position = arrival.Walker.position;
                guard?.Tick(position, guilleCall);
                if (guard?.Finished == true && maintenanceLock != null && maintenanceLock.enabled)
                    OpenMaintenanceAccess(playSound: true);
                guilleCall.Waypoint.Update(walkingView, position, guardWaypoint, maintenanceWaypoint,
                    guard == null || guard.Finished);
                if ((guard == null || guard.Finished) && workshopRoom != null)
                {
                    Vector3 local = workshopRoom.InverseTransformPoint(position);
                    bool inWorkshop = Mathf.Abs(local.x) < 4.75f && Mathf.Abs(local.z) < 3.69f && local.y < 3f;
                    if (inWorkshop)
                    {
                        if (vhs == null || vhs.Finished) StartWorkshopTraining();
                        else
                        {
                            vhs.Tick(walkingView, walkingExplorer?.IsImageMenuOpen != true && training?.WaitingForFilmAction != true,
                                walkingExplorer);
                            if (vhs.Screening)
                            {
                                if (training?.Started != true) guilleCall.Waypoint.Complete();
                                induction.Tick(vhs,training,guilleCall,false);
                            }
                            else if (vhs.TryGetTutorialTarget(out Vector3 focus, out string label, out string step))
                                guilleCall.Waypoint.ShowTutorial(walkingView,focus,label,step);
                        }
                    }
                    else if (vhs != null)
                    {
                        vhs.HidePrompt();
                        induction.Tick(vhs,training,guilleCall,true);
                    }
                }
                if (walkingView != null)
                {
                    training?.Tick(walkingView, guilleCall.Waypoint, !cheatsOpen && schoolEntrance?.Entering != true);
                    if (!cheatsOpen && training?.Completed == true && walkingExplorer != null)
                        schoolEntrance?.Tick(walkingExplorer, guilleCall.Waypoint, training, workshopTutorial);
                }
            }

            if (motor.enabled)
            {
                float speed = truck.Speed;
                float movingVolume = Mathf.Lerp(0.065f, 0.20f, Mathf.InverseLerp(0f, 28f, speed));
                if (guilleCall.IsSpeaking) movingVolume *= .65f;
                motor.volume = Mathf.MoveTowards(motor.volume, movingVolume, Time.deltaTime * 0.5f);
                motor.pitch = Mathf.Lerp(0.87f, 1.06f, Mathf.InverseLerp(0f, 30f, speed));
            }
        }

        private void PlayVehicleImpact(float speed)
        {
            if (!IsDriving || !impactAudio.enabled) return;
            impactAudio.pitch = Mathf.Lerp(.96f, 1.04f, Mathf.InverseLerp(2f, 14f, speed));
            impactAudio.PlayOneShot(vehicleImpact, Mathf.Lerp(.10f, .40f, Mathf.InverseLerp(2f, 14f, speed)));
        }

        private void StartWorkshopTraining()
        {
            if (training == null || training.Started) return;
            guilleCall.HideGuardLine();
            guilleCall.Waypoint.Complete();
            training.Begin();
        }

        public static Pose GuardShotPose(Transform booth, float progress)
        {
            Vector3 from = new(0.04f, 1.83f, -4.95f);
            Vector3 to = new(0.18f, 1.81f, -4.15f);
            Vector3 point = booth.TransformPoint(Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, progress)));
            Vector3 face = booth.TransformPoint(0.26f, 1.80f, -1.75f);
            return new Pose(point, Quaternion.LookRotation(face - point, booth.up));
        }

        private void LockMaintenanceAccess()
        {
            if (maintenanceWaypoint == null) return;
            Transform access = maintenanceWaypoint.parent;
            maintenanceHinge = access.Find("PuertaExteriorMetalica/PuertaExteriorMetalica_Ensamble/PuertaExteriorMetalica_PivoteBisagra");
            if (maintenanceHinge != null)
            {
                maintenanceOpenRotation = maintenanceHinge.localRotation;
                maintenanceHinge.localRotation = Quaternion.identity;
            }

            var gate = new GameObject("Acceso pendiente de autorización");
            gate.transform.SetParent(access, false);
            gate.transform.localPosition = new Vector3(0f, 1.33f, -3.89f);
            maintenanceLock = gate.AddComponent<BoxCollider>();
            maintenanceLock.size = new Vector3(1.5f, 2.32f, 0.18f);
        }

        private void OpenMaintenanceAccess(bool playSound = false)
        {
            if (playSound && maintenanceLock != null && maintenanceLock.enabled && maintenanceHinge != null)
                GameplayAudio.PlayDoor(maintenanceHinge);
            if (maintenanceLock != null) maintenanceLock.enabled = false;
            if (maintenanceHinge != null) maintenanceHinge.localRotation = maintenanceOpenRotation;
        }

        private Vector3 ApplyOpeningPose(float distance)
        {
            sky.SampleRoad(distance, out Vector3 point, out Vector3 tangent);
            sky.SampleRoad(distance + 2f, out _, out Vector3 ahead);
            Vector3 forward = (tangent + ahead).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
            truck.SetCinematicPose(point + right * laneOffset + Vector3.up * roadHeightOffset,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, Vector3.up)), OpeningSpeed);
            return forward;
        }

        public void CutToCabin()
        {
            if (UnityEngine.Application.isPlaying && phase == Phase.Opening) ShowView(cockpit);
        }

        public void DeliverDriving()
        {
            if (!UnityEngine.Application.isPlaying || phase != Phase.Opening) return;
            guideStartDistance = (float)opening.time * OpeningSpeed;
            guideStartTime = Time.time;
            phase = Phase.DrivingGuide;
            ShowView(cockpit);
            guilleCall.ShowGuide(true);
        }

        private void StartDriving(Vector3 direction)
        {
            guilleCall.ShowGuide(false);
            phase = Phase.Driving;
            truck.ResumeDriving(direction * OpeningSpeed);
            dashboard?.Begin(truck.transform.position, truck.Speed);
            guilleCall.Ring();
        }

        internal void StartArrival(bool fromHighway)
        {
            if (!IsDriving) return;
            dashboard?.UpdateReadouts(truck.transform.position, truck.Speed);
            phase = Phase.Arrival;
            exitShot = false;
            settled = false;
            highwayArrival = fromHighway;
            truck.BeginCinematicMotion();
            ShowView(fromHighway ? cockpit : arrivalView.gameObject);
            arrivalSequence.initialTime = fromHighway ? 0f : ArrivalCabinDuration;
            arrivalSequence.time = arrivalSequence.initialTime;
            arrivalSequence.Play();
        }

        public void CutToFacade()
        {
            if (!UnityEngine.Application.isPlaying || phase != Phase.Arrival) return;
            sky.BeginNight();
            ShowView(arrivalView.gameObject);
            presentation.Show("Llegada al colegio", false);
        }

        public void CutToExit() => exitShot = UnityEngine.Application.isPlaying && phase == Phase.Arrival;

        public void DeliverWalking()
        {
            if (!UnityEngine.Application.isPlaying || phase != Phase.Arrival) return;
            ShowView(null);
            if (arrival.FinishArrival())
            {
                phase = Phase.Walking;
                MuteParkedVehicle();
                walkingView = arrival.Walker.GetComponentInChildren<Camera>();
                walkingExplorer = arrival.Walker.GetComponent<HorrorCorridorExplorer>();
                dashboard?.Hide();
            }
            else
                ResumeAfterObstruction();
        }

        private void MuteParkedVehicle()
        {
            vehicleAudio.UnionWith(truck.GetComponentsInChildren<AudioSource>(true));
            foreach (AudioSource source in vehicleAudio)
            {
                if (source == null || !source.enabled) continue;
                source.Stop();
                source.enabled = false;
                parkedAudio.Add(source);
            }
        }

        private void ResumeAfterObstruction()
        {
            phase = Phase.Driving;
            truck.ResumeDriving(Vector3.zero);
            foreach (AudioSource source in parkedAudio)
                if (source != null) source.enabled = true;
            parkedAudio.Clear();
            if (motor.clip != null && !motor.isPlaying) motor.Play();
            if (forest.clip != null && !forest.isPlaying) forest.Play();
            dashboard?.Begin(truck.transform.position, truck.Speed);
            guilleCall.Ring();
            ShowView(cockpit);
            arrivalSequence.Stop();
        }

        private void ShowView(GameObject view)
        {
            if (openingView.gameObject != view) openingView.gameObject.SetActive(false);
            if (arrivalView.gameObject != view) arrivalView.gameObject.SetActive(false);
            bool useCabin = view == cockpit;
            cabinCamera.enabled = useCabin;
            cabinListener.enabled = useCabin;
            truck.ShowCabinDriver(useCabin, cabinCamera.transform);
            if (view != null && !useCabin) view.SetActive(true);
        }

        private void OpeningStopped(PlayableDirector director)
        {
            if (phase == Phase.Opening)
            {
                director.time = director.duration;
                DeliverDriving();
            }
        }

        private void ArrivalStopped(PlayableDirector director)
        {
            if (phase == Phase.Arrival) DeliverWalking();
        }
    }
}
