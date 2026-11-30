# Arquitectura de animación

- El controlador de movimiento y colisión comunica posición, velocidad real, estado y superficie. El evaluador de pose resuelve apoyos, pelvis y extremidades, y después la cámara y el audio leen el resultado.
- Asigna una autoridad por propiedad animada y explica el orden de ejecución donde se crucen Animator, física, IK y scripts. Separa ajustes serializados de estado de sesión.
- Usa Playables para composición o control temporal explícito cuando haga falta, y Timeline para secuencias de autoría. Declara quién posee cámara y jugador durante una cinemática y cómo cede el control.
- Conserva APIs, prefabs y metadatos existentes. Reutiliza la implementación general y concentra ajustes por personaje en el rig o sus perfiles.
