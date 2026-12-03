# Integración del jugador, el equipo y las prácticas en niveles

La entrada principal reutiliza `PF_SchoolEntrance` en Level00 y Level01. Al cruzar desde Level00, el fundido cubre la carga y se restaura el equipo en el jugador de destino. `SurvivalRun` conserva la sesión de baterías y `WorkshopTraining` conserva la indumentaria, radio, cámara, registro de evidencias y herramienta de mano durante la partida. Level01 usa el estuche del taller con **I** y conserva el flujo de tareas y reparación con **J**. Usa **L → Tutorial Skip** para probar la entrada con el equipo colocado.

En Level00, abre `Markers/Level1Door` en la jerarquía para editar la geometría de la entrada. Debajo están las puertas, el vestíbulo y los remates del vano. El código referencia la puerta guardada y controla el waypoint, la apertura y la transición.

Referencia para reutilizar las mecánicas actuales y comprobar qué depende de cada escena. La configuración canónica del estuche y el procedimiento para añadir objetos están en [Inventario del taller M-01](Inventario-del-taller.md).

## Escenas y alcance

| Escena | Comportamiento actual y puntos de integración |
| --- | --- |
| `Startup` | Selección de personaje con vista previa. **Iniciar turno** abre el prólogo de pasillos. **Capítulos** permite entrar directamente en la introducción, planta baja y piso superior. Las pruebas de entrada directa deben comprobar el equipo inicial de cada escena. |
| `HorrorCorridorPrototype` | Flujo de escape, llave y susto en dos tiempos. Restringe linterna, inventario y sprint durante el prólogo. La transición a Level00 carga de forma asíncrona y usa estática y negro antes de activar la escena. Mantén estos bloqueos al compartir controles o equipo. |
| `Level00-Introduction` | Conducción, llegada, VHS y taller M-01. El taller aloja el estuche completo, protección, equipo de registro y práctica de tableros. El destino escolar configurado es Level01. |
| `Level01` | Usa `SurvivalScene` y los modelos compartidos de inspección. Conserva la reparación de fusibles, la linterna, el multímetro y el flujo de supervivencia. Verifica sus accesos de reparación y baterías si integras el estuche. |
| `Level02` | Usa el equipamiento portátil en modo `CampaignEquipment` con `SurvivalScene` y los modelos compartidos. Una futura transferencia del estuche requiere conectar explícitamente el estado de equipo y la entrada local. |
| `Development/LocomotionLab` y `Development/SandboxElectrical` | El laboratorio sirve para probar marcha, pendientes, escaleras y agarres desde varios ángulos. El entorno eléctrico sirve a los desarrolladores de mapas para componer y probar instalaciones. Conserva ambos como escenas de trabajo. |

Rutas de escenas, destinos y modos de equipo se verifican en los componentes serializados y en la lista de compilación. [Escenas de compilación](../ProjectSettings/EditorBuildSettings.asset) · [Menú de campaña](../Assets/EcoElectry/Runtime/Unity/Bootstrap/CampaignBootstrap.cs) · [Control del prólogo](../Assets/EcoElectry/Runtime/Unity/Player/HorrorPrologue.cs)

## Qué conservar al reutilizar los sistemas

### Jugador, agarres y montaje de equipo

- Reutiliza la selección de `FirstPersonAvatar` y los prefabs `PlayerMale` y `PlayerFemale`. Comprueba si el nivel tiene un `bodyPrefab` explícito, porque esa referencia se resuelve antes que la selección de avatar. Mantén los huesos, puntos de agarre, capas y referencias de indumentaria al reemplazar un modelo.
- La linterna cerrada es la variante de mano. La abierta es la variante para inspeccionar las baterías. Usa el asset compartido `InspectionModels` para ambas representaciones, el repuesto y las puntas. El haz sale del modelo por el anclaje cercano a la lente. Verifica orientación, colisiones, sombra y el apuntado al bajar la vista. Para objetos como la cinta VHS, respeta el agarre y las interacciones con su reproductor.
- La indumentaria se aplica con `IWorkshopProtection` al terminar la acción de `WorkshopDressing`. Los guantes se ponen por separado. Las botas se prueban desde el frente y en diagonal junto al banco. Si el mueble limita el recorrido visible, el gesto de agacharse termina con el equipo aplicado. Verifica que se oculte el calzado base y que el objetivo reconozca la prenda.
- Revisa primera y tercera persona con ambos avatares al modificar una pose compartida. Usa el laboratorio para probar giro, marcha lateral y diagonal, sprint, salto y aterrizaje. En la escena final vuelve a comprobar el agarre junto a paredes y objetos. [Skill de animación](../.agents/skills/unity-animation-director/SKILL.md)

[Modelos de inspección](../Assets/EcoElectry/Content/Definitions/Survival/InspectionModels.asset) · [Equipamiento del personaje](../Assets/EcoElectry/Content/Characters/Scripts/PlayerIndumentaria.cs) · [Secuencias de vestir](../Assets/EcoElectry/Runtime/Unity/Levels/WorkshopDressing.cs)

### Cámara de casco, radio y espejo

- Recoger la cámara y montarla son dos pasos. El registro arranca cuando la cámara queda anclada al casco. En Level00, el montaje habilita el indicador inferior de baterías cuando se tiene la linterna. El visor superior comparte encuadre, REC y contador con el jugador y la esquina inferior derecha muestra radio y evidencia. Mantén un solo indicador de batería en esta presentación y prueba que sus textos dejen espacio a los avisos del tutorial.
- La radio va al cinturón. **C** activa la respuesta contextual del canal del taller y **K** guarda una captura y una entrada local cuando está montada la cámara. El flujo actual de radio funciona con respuestas del juego. La cámara guarda capturas bajo `Application.persistentDataPath/RegistroM01` y muestra un contador de registro.
- Con la cámara equipada, **B** añade dos controles independientes de estática e interferencia al brillo y al grano. El filtro se aplica a la imagen antes del HUD y reduce la animación al activar movimiento reducido.
- El espejo usa una cámara secundaria de **320 × 668**, con un máximo de **24 actualizaciones por segundo** al mirarlo de cerca desde el frente. El reflejo muestra el cuerpo completo y la interacción con **E** verifica la indumentaria sin lanzar el gesto de alcance. Conserva la comprobación de visibilidad y la limpieza de la textura al descargar la escena.

[Registro de cámara](../Assets/EcoElectry/Runtime/Unity/Levels/WorkshopRecorder.cs) · [Espejo](../Assets/EcoElectry/Runtime/Unity/Levels/WorkshopMirror.cs) · [HUD de baterías](../Assets/EcoElectry/Runtime/Unity/Survival/SurvivalScene.Hud.cs)

### Tableros y ayudas de colocación

- Level00 tiene tres tableros. El secundario controla el interior y el acceso. El general tiene cinco ramales de alumbrado, tres interiores y dos exteriores. El de automatización permite observar el contactor y el medidor. Los fluorescentes, la lámpara y los faroles deben responder a su circuito real, junto con el brillo del difusor y el zumbido asociado.
- El interruptor de pared gobierna los tres ramales de luz interior sujetos a sus protecciones. El televisor y la videocasetera comparten el enchufe del banco mediante un adaptador y dos cables visibles.
- El interruptor se equipa desde el estuche. El fantasma usa el mismo prefab que `BoardSlot` y se muestra alineado con `TD_Circuito_03` mientras se apunta al interior del tablero secundario abierto. Ámbar indica circuito energizado y verde indica circuito aislado. El fantasma carece de collider. Para instalar con **E** hay que apuntar al anclaje libre y cumplir la regla de aislamiento. Al instalar se consume la pieza del estuche y se libera la mano. Retirarla requiere espacio para devolverla.
- Para añadir una práctica, conserva los IDs de los rieles, el tipo aceptado y el prefab local del anclaje. Conecta la guía al estado del tablero. Comprueba circuito energizado, aislado, alojamiento ocupado y retirada con el estuche lleno.

[Implementación del taller eléctrico](../Assets/ResourcePack/TablerosElectrico/Scripts/WorkshopElectricalStation.cs) · [Anclajes de tablero](../Assets/ResourcePack/TablerosElectrico/Scripts/BoardSlot.cs)

### Secuencias, sonido y recursos de escena

- El VHS de Sr. Black tiene 24 tomas ordenadas desde `Assets/EcoElectry/SoundTracks/Level00/SrBlack`. El vídeo y los subtítulos siguen las marcas de `Black_Cues.txt`. Antes de reemplazar una toma, comprueba el orden y los puntos de espera de `WorkshopInduction`. La locución se reanuda al cumplirse las acciones de equipo, protección, linterna, baterías, luces y tableros, incluida la prueba del haz y la restauración del diferencial. Los waypoints consultan el mismo progreso.
- La llamada de carretera puede contestarse automáticamente tras seis segundos. Los fragmentos dejan aproximadamente un segundo de pausa y el de llegada se encola hasta que corresponda reproducirlo. Conserva la prioridad de la voz al ajustar motor, lluvia o duración del recorrido. Comprueba audio amortiguado dentro del vehículo y colisión de lluvia al cambiar tejados o carrocería.
- En el prólogo, separa el grano de ajuste general de la interferencia del susto. La primera fase corta respiración y latidos. La segunda inicia el grito y da paso a estática y negro. Verifica la carga asíncrona y las opciones de movimiento reducido si modificas esa transición.
- El generador de Level00 contiene referencias de construcción, sonido, iluminación y escenas de práctica. Al mover recursos usa las herramientas de Unity o mueve su `.meta` junto al archivo para conservar las referencias. Antes de ejecutar un generador sobre una escena ajustada a mano revisa qué objetos vuelve a crear. [Composición del taller](../Assets/EcoElectry/Editor/Levels/Level00IntroductionBuilder.Training.cs)

[Guion de Sr. Black](Guion-Sr-Black-Level00.md) · [Marcas del VHS](../Assets/EcoElectry/Content/Video/Resources/Level00/Black_Cues.txt) · [Llamada de conducción](../Assets/EcoElectry/Runtime/Unity/Levels/IntroductionDrivingCall.cs)

## Verificación para una nueva integración

1. Abre el nivel desde **Startup** y prueba también la transición normal desde el anterior. Comprueba el avatar, una sola cámara de juego activa, la linterna disponible y el estado que se espera conservar. Repite una partida nueva para comprobar el reinicio.
2. Recoge una pieza con **E**, llénale la categoría, equipa y guarda. Comprueba que la mano, la ficha y el objeto del mundo cambian juntos. Repite después de cerrar el estuche con **I** y con **Esc**.
3. Guarda la linterna y pulsa **F** dos veces. Comprueba que la primera la equipa y la segunda apaga el haz. Abre el visor, monta una batería y cancela. Repite confirmando y compara la carga visible con las dos ranuras reales.
4. Revisa las cajas cerradas, abiertas y vacías. El pestillo debe quedar a la vista al entrar y al centrar. La tapa física debe conservar su estado al salir del visor.
5. Si la escena usa cámara, espejo o tablero, prueba sus estados sin equipo, con equipo y mientras hay otra ventana abierta. Verifica el reflejo, el indicador sin datos duplicados y la desaparición del fantasma al dejar de apuntar o instalar la pieza.
6. Si la escena usa tutorial, espera a que termine cada locución e intenta avanzar mediante un gesto incompleto. Confirma que el objetivo espera hasta que el montaje o la interacción correspondiente se completa.

En Level00 se verificaron en Play Mode el ciclo de **F**, el montaje de ambas baterías, las cinco cajas, la visibilidad del fantasma y la instalación del interruptor. La corrección de las botas se probó apuntando y activando la interacción desde tres posiciones junto al banco. Las demás escenas requieren repetir las pruebas al integrar el equipamiento.
