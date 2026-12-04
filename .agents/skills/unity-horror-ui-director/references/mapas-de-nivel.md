# Mapas de nivel y validación

Usa el **Mapa de mantenimiento** de Level01 como referencia. Reutiliza el papel, Alegreya, las paredes en tinta oscura, el arco de puerta, la chinche de posición y los círculos de avería. Ajusta nombres, orientación y escala a la escena destino. En la interfaz usa «Mapa», también en la pestaña `[M]`, los avisos y las instrucciones. Si el nivel tiene el cuaderno de revisiones, conserva su navegación con `J`.

## Adaptación a otro nivel

1. **Inspecciona la planta en Unity.** Desde arriba, localiza paredes interiores y exteriores, aberturas, marcos, bisagras, ventanales y conexiones entre plantas. Contrasta la vista con la jerarquía y los colliders donde haya dudas. Usa la arquitectura real como fuente del dibujo.
2. **Registra el suelo que se descubre.** Define las áreas transitables y su estado de exploración según la escena. Las áreas pueden solaparse para cubrir encuentros entre corredores y salones. Úsalas para revelar y recortar el plano. Si dibujas solo el perímetro de su unión, los tabiques interiores desaparecen, que fue el fallo original de Level01.
3. **Proyecta las paredes desde su geometría.** Toma la huella de cada tramo estructural, incluidos los tabiques entre aulas, las jambas y los antepechos bajo ventanales. Excluye del dibujo los muebles, zócalos decorativos, techos y dinteles sobre pasos. Mantén una separación en cada abertura real. Una ventana con muro debajo debe seguir leyéndose como pared.
4. **Dibuja las puertas desde el marco y la bisagra fija.** Coloca la hoja en su abertura y traza el arco hacia el lado de apertura. Comprueba el lado de la bisagra y representa las dos hojas cuando existan. La simbología describe el paso aunque la hoja 3D cambie de pose. Un paso libre se representa como una abertura sin arco.
5. **Comparte la misma proyección.** Convierte geometría, puertas, jugador y averías al mismo origen local, con una escala uniforme y la orientación indicada por el mapa. La proyección de Level01 usa X/Z y su extractor supone muros alineados con esos ejes. Si el destino tiene muros diagonales, raíces rotadas o escaladas, proyecta extremos o vértices reales. Si hay plantas superpuestas, filtra la arquitectura y los marcadores según la planta mostrada.
6. **Adapta la detección a la jerarquía local.** Level01 reconoce nombres de sus propios modelos, como `Muro/Yeso`, `Ventanal/Antepecho` y `PuertaInterior_Marco`. Antes de reutilizar el extractor, verifica qué nombres, referencias o componentes identifican la arquitectura en el nivel destino. Prepara esos datos una vez al cargar la escena o al guardar el plano en el editor. Durante el dibujo, revela los tramos dentro de las zonas visitadas y deja un margen pequeño para conservar el grosor de las paredes en sus bordes.

El código de referencia está en [Level01Maintenance.MapArchitecture.cs](../../../../Assets/EcoElectry/Runtime/Unity/Levels/Level01Maintenance.MapArchitecture.cs) para paredes y puertas, [Level01Maintenance.Hud.cs](../../../../Assets/EcoElectry/Runtime/Unity/Levels/Level01Maintenance.Hud.cs) para la presentación y [Level01Maintenance.cs](../../../../Assets/EcoElectry/Runtime/Unity/Levels/Level01Maintenance.cs) para el descubrimiento.

## Validación en Game View

| Comprueba | Criterio de aceptación |
| --- | --- |
| Entrada y exploración parcial | El mapa muestra el entorno descubierto. Al pasar de un pasillo a un salón se añade la nueva zona y sus límites encajan con los que ya estaban dibujados. La chinche coincide con la posición y la planta del jugador. |
| Planta completamente descubierta | Compara el mapa con una vista cenital de la escena. Cada tabique visible separa los mismos espacios. Las paredes bajo los ventanales cierran su contorno y todo hueco que parece transitable tiene un paso real. |
| Puertas y conexiones | Contrasta en Unity un acceso a un aula, una puerta doble y una conexión entre plantas cuando existan. La abertura, la bisagra y el arco coinciden con la escena. Al abrir y cerrar una hoja, el símbolo sigue anclado al marco. |
| Lectura y navegación | En las resoluciones objetivo, los arcos se distinguen de los muros y los rótulos quedan completos. La geometría, la chinche y las averías comparten escala. Comprueba que abrir y cerrar con `M` y `Esc`, y cambiar a `J` si aplica, devuelve correctamente el control al jugador. |

Conserva capturas de una exploración parcial y de la planta completa. Para la segunda captura puedes revelar las zonas durante la prueba sin modificar el progreso de una partida. Si falta una pared o aparece una puerta falsa, corrige primero los datos de arquitectura o la proyección y repite la comparación en Game View.
