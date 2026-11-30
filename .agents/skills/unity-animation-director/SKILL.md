---
name: unity-animation-director
description: Diseña, implementa, depura y valida animaciones 3D en EcoElectry con Unity. Úsala para rigs y avatares, locomoción, pie y mano por IK, interacciones, personajes sobrenaturales, cámaras ligadas a poses y animación tradicional, procedural, física o híbrida.
---

# Dirección de animación de EcoElectry

## Protocolo

1. Lee las referencias pertinentes y consulta [las herramientas complementarias](references/skill-orchestration.md). Inspecciona la versión, los paquetes, el prefab efectivo, los modelos, la pose de reposo, el rig, el Avatar y el orden de evaluación actual.
2. Traduce la solicitud en poses, transiciones y contactos observables. Graba o mide el comportamiento inicial en los casos afectados. Conserva las variantes ya aprobadas y usa los recursos del proyecto como primera opción.
3. Elige la técnica más simple que resuelva el caso. Define qué sistema mueve la raíz, quién escribe cada cadena y cómo se dirige la cámara. Configura los parámetros que realmente se ajustarán y conserva los puntos de integración de escenas, guardado e interacciones.
4. Compila en el editor y prueba el resultado en Play Mode. Observa la secuencia completa desde primera persona y desde el ángulo externo que mejor muestre el fallo. Prueba también los bordes de la intervención y la vuelta a reposo.
5. Itera sobre rigidez, vibración, penetración, deformación, deslizamiento y cortes involuntarios. Usa la rúbrica para decidir qué alcanza el objetivo. Identifica qué comprobaste en Unity, qué mediste y qué quedó pendiente.

## Referencias por tarea

| Tarea | Referencias |
| --- | --- |
| Intención y referencias visuales | [Dirección artística](references/art-direction.md), [Terror](references/horror-animation.md) |
| Elegir sistema de animación | [Tradicional](references/traditional-animation.md), [Procedural](references/procedural-animation.md), [Híbrida](references/hybrid-animation.md), [Arquitectura](references/animation-architecture.md) |
| Cuerpo, terreno y contactos | [Rig](references/character-rigging.md), [Locomoción](references/locomotion.md), [IK](references/inverse-kinematics.md) |
| Manos, herramientas y mirada | [Interacciones](references/interaction-animation.md), [IK](references/inverse-kinematics.md) |
| Comprobación de entrega | [Validación visual](references/visual-validation.md), [Rúbrica](references/quality-rubric.md), [Rendimiento](references/performance.md) |

En menús, interfaz animada y sucesos ambientales de menú, consulta también [unity-horror-ui-director](../unity-horror-ui-director/SKILL.md) para respetar el ritmo audiovisual, la legibilidad y las opciones de accesibilidad.
