---
name: unity-horror-ui-director
description: Dirige, diseña, implementa y revisa UI/UX del juego Unity de este proyecto. Úsala para HUD, mapas de niveles, tutoriales, diálogo, inventario y visores, menús, documentos, transiciones y acontecimientos audiovisuales de la interfaz.
---

# Dirección de UI/UX en Unity

Construye familiaridad y calma en el colegio rural. Deja que un acontecimiento inesperado cuestione esa normalidad por un instante y restáurala después. Protege siempre la legibilidad, el control, la navegación y el progreso. Mantén sin nombre el videojuego y su temática cuando el encargo no autorice definirlos.

## Referencias de esta skill

- Lee [Dirección artística](references/direccion-artistica.md) para composición, paletas, materiales, tipografía e influencias.
- Lee [Sistema de diseño y componentes](references/sistema-diseno.md) para HUD, controles, diálogo, tutorial e inspección.
- Lee [Menús, movimiento y sonido](references/menus-movimiento-audio.md) para escenas ambientales, acontecimientos sobrenaturales, microinteracciones y audio.
- Lee [Implementación y revisión](references/implementacion.md) para elegir herramientas, reutilizar la UI vigente y verificar el resultado.
- Lee [Mapas de nivel y validación](references/mapas-de-nivel.md) al crear, adaptar o corregir el mapa de un nivel.

## Antes de modificar una interfaz

1. Inspecciona la escena, su entrada, componentes y recursos visuales y sonoros. Resuelve las diferencias entre documentación histórica y flujo actual con evidencia del proyecto.
2. Si el usuario marca partes de una captura, trata esas marcas como correcciones concretas. Identifica el patrón visual que está rechazando y reemplázalo en composición, jerarquía y comportamiento. Cambiar color, fuente o radio conservando el mismo componente no resuelve esa corrección.
3. Antes de programar, elige qué mira primero el jugador, qué acciones tienen prioridad y qué medio pertenece a cada superficie. Un plano, una orden de trabajo, un instrumento y un subtítulo tienen lógicas visuales diferentes. Comparte tipografía, materiales o ritmo cuando ayuden a dar continuidad.
4. Busca primero componentes, prefabs, materiales, fuentes, efectos y sonidos que ya se usen en otras escenas o estén disponibles en el proyecto. Reutiliza y adapta sus variantes con el sistema que ya usa esa superficie de Unity. Si falta un recurso imprescindible, explica qué falta y pide autorización antes de generarlo.
5. Compara el antes y el después en Game View. Corrige cualquier ejemplo marcado que todavía se reconozca por su silueta o estructura. Comprueba escala, entrada, accesibilidad y rendimiento. Compilar es solo un paso de la revisión.

El contexto y las referencias sirven para futuras solicitudes de diseño. Una actualización de este protocolo no autoriza rediseñar interfaces existentes.
