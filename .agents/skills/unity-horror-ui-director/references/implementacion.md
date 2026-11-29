# Implementación y revisión

## Enrutamiento

1. Usa el plugin oficial de Unity y su índice `using-unity` para guiar la implementación nativa. Consulta `create-ui` y la referencia del sistema que usa la superficie. La versión auditada de esa guía declara Unity 6000.7; el proyecto está en 6000.6. Comprueba la API y los paquetes de la versión del proyecto antes de adoptar ejemplos. Usa las guías de TMP, sprites y atlas, audio, shaders o URP cuando el cambio lo requiera.
2. Usa Scenario Unity como complemento para UI, arquitectura, 2D, animación, VFX, shaders, iluminación y rendimiento. Sus guías se probaron en Unity 6.3 sobre macOS. Adapta las rutas, comandos y APIs al editor y sistema actuales. Verifica la necesidad de un script y revísalo antes de ejecutarlo.
3. De Game Studio toma composición, jerarquía, protección del área jugable, revisión visual y normalización de sprites. De Google Modern Web Guidance toma escalado, accesibilidad, estados y movimiento. Implementa estos principios con Unity, sus componentes y el sistema de entrada existente; los ejemplos DOM, CSS, React, Phaser, Three.js y Playwright quedan para productos web.
4. Usa Unity CLI si el proyecto tiene Pipeline y la versión es compatible. Usa el Unity MCP existente para jerarquía, componentes, prefabs, consola y capturas. Comprueba primero instancia y escena. Evita ejecutar a la vez mutaciones por dos canales o instalar otro puente para la misma función.

Consulta el inventario de capacidades en `Docs/Ecosistema-Skills-Unity.md` para rutas y límites. Como ejemplos locales, revisa `IntroductionDrivingCall.cs`, `IntroductionWaypoint.cs`, `IntroductionVhs.cs`, `SurvivalScene.Hud.cs`, `SurvivalScene.CompartmentHud.cs` y `SurvivalScene.FuseHud.cs`. Level00 y Level01 combinan uGUI e IMGUI. La disponibilidad de UI Toolkit o TMP no justifica migrar una superficie existente.

## Revisión en Unity

- En una corrección visual, registra primero qué elementos marcó el usuario y cuál fue el cambio verificable de cada uno. Compara la misma escena antes y después. Si la única diferencia visible es la paleta, el grosor del borde, la fuente o el redondeo, revisa la composición antes de cerrar.

- Captura la vista jugable y los estados relevantes, como reposo, interacción, foco, modal, confirmación, error y, si aplica, suceso y recuperación. Revisa legibilidad sobre claros, penumbra y movimiento. Comprueba relaciones de aspecto y escalado representativos.
- Recorre el flujo con los dispositivos admitidos. Verifica foco, cierre, retorno del control, progreso y coherencia entre los estados del mundo y del visor. Comprueba que una perturbación nunca bloquee la acción, el subtítulo, la navegación ni una salida.
- Revisa contraste, alternativas al color, tamaños y símbolos, subtítulos y ajustes de movimiento, destellos, distorsión y sobresaltos. Corrige elementos genéricos y detalles que parezcan ajenos al colegio. Comprueba coste del panel, capturas, audio superpuesto y efectos con el Profiler si corresponde.
- Indica qué se comprobó visualmente, en qué escena y qué queda pendiente si la sesión no permite visualizarlo. Usa escenas temporales o pruebas existentes cuando proceda; el encargo define si se añaden pruebas nuevas.
