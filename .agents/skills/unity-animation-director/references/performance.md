# Rendimiento

- Perfila en una ruta reproducible con el máximo de personajes esperado. Compara el coste del controlador, Animator, consultas de suelo, resolución IK y skinning por cuadro. Anota mediana, picos y asignaciones.
- Evita búsquedas de huesos o de recursos en cada cuadro. Reutiliza buffers y reduce frecuencia de capas secundarias cuando la distancia y la prioridad lo permitan.
- Comprueba 30, 60 y 120 Hz cuando cambie temporización, amortiguación o integración. Evalúa transición de LOD y reactiva pose y contactos con estado inicial coherente.
- Para una propuesta con Jobs o un nuevo paquete, registra la carga observada y vuelve a medir en una compilación de desarrollo cuando el objetivo sea rendimiento de distribución.
