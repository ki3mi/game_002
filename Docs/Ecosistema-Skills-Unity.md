# Ecosistema de skills para interfaces de Unity

**Inventario del 29 de noviembre de 2026.** Windows 11 Home Single Language 10.0.26300, Unity 6000.6.0f1, URP 17.6.0, uGUI 2.6.0 e Input System 1.20.0. Herramientas disponibles: Codex CLI 0.162.1, Unity CLI 1.0.1, Git, Node 24.21.0, npx 11.19.0, Python 3.13.17 y uv/uvx 0.12.10. El repositorio comenzó limpio en `main`, alineado con `origin/main`. No se halló un `AGENTS.md` del proyecto ni en los directorios padre revisados. Se reutilizaron las configuraciones de Codex y MCP vigentes.

## Proyecto y selección de proveedor

El prólogo tiene Canvas/uGUI para diálogo y marcadores y usa IMGUI para avisos contextuales. El HUD y los visores de supervivencia de Level01 se dibujan con IMGUI. TMP está disponible en uGUI y aparece en recursos del tablero del vehículo. UI Toolkit está disponible como módulo de Unity; no se encontró como sistema de las interfaces principales de estos niveles. Conserva el sistema de cada superficie. La guía del proyecto elige el recurso especializado según el cambio.

| Herramienta | Estado, uso y límite |
| --- | --- |
| Unity CLI y `com.unity.pipeline` | CLI 1.0.1 en `C:/Users/Rick/AppData/Local/Unity/bin/unity.exe`. Pipeline 1.0.1 agregado desde el registro de Unity, importado y en el lock. `unity status` confirmó `ready` en el Editor de este proyecto; descubrimiento de comandos, jerarquía y consola respondieron por loopback. El puerto asignado en esta sesión fue 7800. CLI y versión del Editor son componentes distintos. |
| Unity MCP, CoplayDev | Paquete local 10.3.0; el lock al inicio fijaba `81542a7e86292b5c4c21b1782c5af23b567f45ce`. Entrada `unityMCP` habilitada en Codex y transportada por HTTP local en `127.0.0.1:8080/mcp`. Instancia `game_002`, escena activa `Level00-Introduction`; comprobados estado, jerarquía raíz y consola. El servidor anuncia componentes, prefabs, assets, cámaras y capturas, Play Mode y pruebas. Las operaciones que mutan el Editor se reservan para encargos que las necesitan. Mantener un solo canal de escritura por tarea y un solo registro MCP para Unity. |
| Otros MCP y plugins | La configuración local conserva Blender, LMMS, Context7, Node REPL, difusión y los conectores de Codex. Se inventarió su registro; su conectividad es ajena a esta preparación. No se añadieron servicios de generación de pago ni credenciales. |

Origen del puente: [CoplayDev/unity-mcp](https://github.com/CoplayDev/unity-mcp). Si el puente está caído, en Unity abre **Window → MCP for Unity → Toggle MCP Window**. En la sección de conexión elige HTTP local, verifica el puerto 8080, pulsa **Start Server** y, si aparece desconectado, **Connect**. Comprueba primero el estado de la instancia. El servidor se queda en loopback.

Durante la importación, Unity volvió a señalar un GUID inválido en `Assets/EcoElectry/Tests/EditMode/SurvivalSessionTests.cs.meta`. El archivo ya estaba en el repositorio. El Editor quedó listo y sin fallo de compilación; esa prueba puede quedar fuera de la importación hasta corregir su metadata en un encargo separado. No se ejecutaron mutaciones de escena ni pruebas del juego durante esta auditoría.

## Unity Technologies

Plugin `unity@openai-curated-remote` 0.1.10-beta, preexistente, instalado y habilitado según Codex CLI. El origen original revisado fue [Unity-Technologies/unity-agent-plugin](https://github.com/Unity-Technologies/unity-agent-plugin/tree/70acf739a1614cc443f839ee311ee30966bb67b6), con el mismo número de versión. La ruta local es `C:/Users/Rick/.codex/plugins/cache/openai-curated-remote/unity/0.1.10-beta/skills/using-unity/SKILL.md`; el servicio de plugins de Codex reconoció `using-unity` como su skill de entrada. Sus guías se cargan por tema desde `references/`. [Documentación oficial del plugin](https://docs.unity.com/en-us/ai/unity-plugin/about-unity-plugin)

| Guía incluida | Cuándo usarla y dependencia o límite |
| --- | --- |
| `create-ui` | UI Toolkit, uGUI e IMGUI, con guías distintas para marcos, layout, tipografía, escalado y comprobación. La guía incluida declara 6000.7 o posterior; para este 6000.6 valida las APIs contra la documentación y los paquetes instalados. No migrar a otro marco por seguir un ejemplo. |
| `optimize-text-mesh-pro` | Fuentes SDF, fallback de caracteres y coste de texto TMP; requiere componentes TMP en la superficie. Para texto legacy, seguir la implementación actual. |
| `configure-2d-pixel-perfect`, `create-tile-palette-or-rule-tiles`, `create-2d-physics` | Cámara pixel perfect, tilemaps y física 2D. Útiles para sistemas 2D pertinentes, no como consideraciones obligatorias de un HUD de primera persona. |
| `sprite-editor`, `sprite-segment-3x3grid`, `manage-sprite-atlas` | Importación, recorte, pivotes, bordes y atlas. Úsalas cuando haya sprites reales o series de fotogramas; para animación de personajes o Timeline, consultar también Scenario. |
| `optimize-audio`, `route-audio-to-mixer-groups` | Importación, memoria, mezcla y clasificación de canales. Enrutamiento presupone grupos del proyecto o un encargo que los defina. |
| `shader-graph-create-custom-node`, `urp-postprocessing`, `validate-urp-render-graph-renderer-feature` | Shader Graph/HLSL, volúmenes URP y pases de Render Graph. Validar la versión de URP; para Particle System, VFX Graph y animación general usar los complementos de Scenario, con sus propias dependencias. |
| `unity-cli`, `unity-pipeline` | Inspección, automatización y validación en Unity. Requiere Pipeline para comandos del Editor en vivo. Verificar disponibilidad por comando antes de usarlo. |

Se comparó [Unity-Technologies/skills](https://github.com/Unity-Technologies/skills/tree/3e285ba9f31edd296d1da992d5d7cf1aa2f3ab7b). Su `create-ui` corresponde a la guía ya incluida en el plugin oficial. Las entradas adicionales de Cloud Build y Project Auditor quedan fuera del trabajo de interfaz solicitado. No hay una instalación independiente duplicada.

## OpenAI Game Studio

Plugin `game-studio@openai-curated-remote` 0.1.2, instalado y habilitado por Codex. Origen inspeccionado: [openai/plugins, Game Studio](https://github.com/openai/plugins/tree/981b02c0c44058b595f3b4180002c3ae3c806d40/plugins/game-studio). Ruta `C:/Users/Rick/.codex/plugins/cache/openai-curated-remote/game-studio/0.1.2`; cada skill tiene `skills/<nombre>/SKILL.md`. El servicio de plugins de Codex reconoció las nueve skills incluidas. El paquete conserva sus referencias y scripts compartidos.

| Skill | Uso en este entorno | Límite y dependencias |
| --- | --- | --- |
| `game-ui-frontend` | Dirección, retícula, jerarquía, contraste, densidad del HUD, cuidado de la cámara y de la zona jugable. | Sus ejemplos de DOM, CSS y diseño adaptable web son para navegador. La ejecución aquí es Unity nativo. |
| `game-playtest` | Recorrido de acciones principales, capturas por estado y reporte reproducible de defectos. | Playwright y diagnóstico WebGL pertenecen a las pruebas web. Para este proyecto usa Game View, Unity CLI o Unity MCP según la operación. |
| `sprite-pipeline` | Tiras 2D, silueta, escala, ancla común, transparencia y hojas de revisión. | Los tres scripts se ejecutaron con una muestra de cuatro fotogramas en una carpeta temporal. Usaron Pillow 13.0.0 en `C:/Users/Rick/.codex/tooling/unity-ui/.venv/Scripts/python.exe`. Generación de imágenes es una capacidad separada. |
| `game-studio`, `web-game-foundations`, `web-3d-asset-pipeline` | Índice y referencias incluidas para juegos web. | Usar solo si el encargo pide ese entorno. |
| `phaser-2d-game`, `react-three-fiber-game`, `three-webgl-game` | Flujos específicos de motores o bibliotecas web. | Quedan fuera de Unity. No se instalaron esos frameworks en el proyecto. |

## Scenario Unity

Nueve skills instaladas con el instalador recomendado `skills` 1.7.4 desde [scenario-labs/skills](https://github.com/scenario-labs/skills/tree/3c4d18cd0be2e5280a5accebfeef9ddc98b9a15b/skills/game-engines/unity), fijado a ese commit. Ruta `C:/Users/Rick/.agents/skills/<nombre>/SKILL.md`. Los nueve directorios incluyen scripts y el servicio local de Codex descubrió y marcó las nueve skills como habilitadas. Los especialistas comparten el toolkit Python de `scenario-unity-expert`. Los ejemplos se validaron en origen con Unity 6000.3.21f1, URP 17.3 y macOS; en el proyecto actual son referencia, y sus scripts requieren revisión de rutas y APIs antes de ejecutarse. No se ejecutó la suite de Scenario ni se instaló su MCP de generación.

| Skill | Cuándo usarla | Límite o requisito particular |
| --- | --- | --- |
| `scenario-unity-expert` | Plan de trabajo, ejecución por editor/batch y evidencia por captura. | Adaptar rutas y arranque de macOS; usar la instancia y los canales actuales. |
| `scenario-unity-ui` | HUD, menús, layout, escalado y evaluación de uGUI/UI Toolkit. | Aplicar al sistema existente. Revisar diferencias de editor y de dispositivos. |
| `scenario-unity-2d` | PPU, sprites, atlas, Tilemap, animación y luces 2D. | Secciones de Renderer 2D e iluminación requieren su configuración concreta. |
| `scenario-unity-animation` | Animator, Timeline, cámaras, retargeting y mezclas. | Animation Rigging y Cinemachine requieren los paquetes pertinentes; instalar solo cuando el trabajo los necesita. |
| `scenario-unity-vfx` | Particle System, VFX Graph y coste de efectos. | VFX Graph es opcional; no se agregó para preparar skills. |
| `scenario-unity-shaders` | Shader Graph, HLSL y efectos URP. | Verificar versiones de URP y Render Graph antes de reutilizar código. |
| `scenario-unity-rendering-lighting` | Iluminación, exposición, sombras, probes y perfiles. | Ajustes y bakes deben corresponder al perfil activo de la escena. |
| `scenario-unity-performance` | Profiler, Frame Debugger, CPU/GPU, GC y overdraw. | Medir con el objetivo y configuración representativos. |
| `scenario-unity-architecture` | Estados, eventos, datos, Input System, persistencia y ensamblados. | Adoptar patrones compatibles con la arquitectura existente. |

## Google y skill del proyecto

| Skill | Origen y ruta | Estado, aplicación y límites |
| --- | --- | --- |
| `modern-web-guidance` | [GoogleChrome/modern-web-guidance](https://github.com/GoogleChrome/modern-web-guidance) · `C:/Users/Rick/.agents/skills/modern-web-guidance/SKILL.md`. Marcador de versión instalado `2026_11_10-47b4c80e`; origen principal comparado `2b4aa13a72dd47cd135b06ce5abfccd92e19b24f`. | Preexistente y habilitada en el descubrimiento de Codex. Se preservó su versión. Node 24 satisface el requisito de Node 22+. El CLI oficial 1.0.2 se probó desde una copia temporal y devolvió recomendaciones de movimiento y navegación. Usar principios de accesibilidad, escalado, estados, movimiento y rendimiento; las APIs de navegador corresponden a proyectos web. La skill hermana de extensiones de Chrome queda fuera de alcance. [Documentación de Google](https://developer.chrome.com/docs/modern-web-guidance) |
| `unity-horror-ui-director` | [Skill de este repositorio](../.agents/skills/unity-horror-ui-director/SKILL.md). | No se encontró una copia anterior en el proyecto ni entre las skills de usuario. Se creó en el ámbito del repositorio y pasó la validación de frontmatter. Codex la descubrió como habilitada. Define el protocolo artístico, sonoro y de UI para futuros encargos. Su actualización no activa rediseños por sí sola. |

No se modificaron escenas, prefabs, recursos gráficos, controles ni tecnología de interfaz. Los cambios del repositorio son el registro, la skill y la dependencia de soporte de Unity CLI.
