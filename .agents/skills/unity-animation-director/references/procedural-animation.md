# Animación procedural y física

- Parte de pose de reposo, intención de entrada, velocidad real, suelo y objetivo. Reconstruye cada pose desde referencias estables para evitar acumulación.
- Aplica FK a ritmos controlados, respiración y balanceo, e IK a puntos de apoyo, agarres o ajustes de mirada que dependan del mundo.
- Mantén movimiento secundario amortiguado con límites y recuperación. Introduce ruido solo donde tenga lectura artística. Reinicia temporizadores, posiciones y velocidades al reaparecer o cambiar de control.
- Usa físicas o ragdoll si la respuesta a un impacto o caída requiere colisiones dinámicas. Define el relevo entre animación, simulación y recuperación de control.
- Evalúa constraints o Animation Jobs cuando resuelvan una necesidad concreta del rig o una carga medida.
