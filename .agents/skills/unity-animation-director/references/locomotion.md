# Locomoción

- Localiza `FirstPersonBody`, su parcial `Running`, el controlador `HorrorCorridorExplorer` y la escena `LocomotionLab`. Inspecciona la cápsula, la velocidad efectiva, el estado de apoyo y la toma de control antes de atribuir un fallo a la pose.
- Usa el ciclo de apoyo, despegue, vuelo y aterrizaje para ordenar pelvis, torso, extremidades y sonido. Diferencia el vuelo visual de carrera del salto físico. En escaleras, bordes y pendientes comprueba cuándo cede un apoyo incompatible.
- Para caminar lateralmente conserva las fases de apertura y cruce existentes. Para diagonales mide por dirección de avance. Revisa giros continuos y bruscos, frenadas e inversión en vez de probar solo una recta.
- Con mayor velocidad incrementa alcance de zancada dentro del rig y verifica contactos por segundo y metro. Un ajuste de apoyo corto puede conservar su peso visual y quedar sin pisada sonora. Conserva los apoyos reales y los aterrizajes.
- Mide cada variante con la misma entrada, suelo y duración. Contrasta apoyo, avance, fase aérea, inclinación, amplitud de hombro y codo, cadencia y audio. Revisa antes de cambiar la cámara.
