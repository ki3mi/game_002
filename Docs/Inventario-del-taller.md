# Inventario del taller M-01

Esta guía describe el estuche jugable de `Level00-Introduction`, desde la recogida de un objeto hasta su uso en la mano, en el visor o en un tablero. Para trasladarlo a otra escena, consulta la [guía de integración de niveles](Integracion-de-niveles.md).

## Controles y comportamiento

| Acción | Resultado |
| --- | --- |
| **E** sobre un objeto recogible | Guarda el objeto si hay espacio en su categoría. Si el estuche está lleno, la pieza permanece en el escenario. |
| **I** | Abre o cierra el estuche. Usa el cursor para seleccionar una pieza. **Esc** también cierra el estuche. |
| Arrastrar sobre la ficha | Gira el modelo 3D de la pieza seleccionada. Los visores de linterna y cajas también aceptan la rueda para acercar. |
| **Equipar en mano** | La pieza queda en la mano derecha hasta que la guardes, la sustituyas por otra o la instales. La linterna usa la mano izquierda. |
| **Guardar en estuche** | Libera la mano sin eliminar el objeto. Al guardar la linterna se apaga el haz. |
| **F** | Si ya recogiste la linterna y está guardada, la equipa e intenta encenderla con la carga disponible. Con la linterna en mano, alterna el haz. |
| **Abrir compartimento** | Abre el visor de batería y multímetro desde la ficha de la linterna, incluso con la linterna guardada. **Confirmar montaje** aplica los cambios. **Esc** cancela el montaje en curso. |
| **E** sobre una caja de suministros | Abre el visor con el cierre orientado hacia el jugador. El cierre del modelo y el botón **Abrir caja** abren la misma caja física. |
| **Álbum de evidencias** | Abre las fotografías guardadas con **K**. Los controles **Anterior** y **Siguiente** recorren el registro local en modo de solo lectura. |

## Capacidad y datos

| Categoría | Alojamientos | Ejemplos |
| --- | ---: | --- |
| `Pocket` · Bolsillo | 6 | Repuestos de batería en grupos de hasta tres y cartuchos F-02 en grupos de hasta diez por alojamiento. |
| `Sleeve` · Fundas | 4 | Linterna, interruptor de práctica y herramientas medianas. |
| `Wearable` · Equipo personal | 6 | Guantes, casco, botas, radio y cámara. |

Cada objeto declara cuántas unidades caben en un alojamiento. Por ejemplo, cuatro unidades de una pieza apilable de tres ocupan dos alojamientos. Al añadir unidades, `TryStore` verifica la capacidad antes de cambiar la cantidad. `Remove` elimina la entrada al llegar a cero. Las categorías tienen alojamiento independiente y tamaño fijo en esta versión. La distribución la genera la interfaz a partir de las cantidades.

Los identificadores se comparan exactamente. Conserva el ID al renombrar la pieza visible. Reserva `linterna`, `baterias`, `interruptor`, `radio`, `camara` y `proteccion-0` a `proteccion-2` para el flujo actual. El orden de protección corresponde a guantes, casco y botas. [Reglas de capacidad](../Assets/EcoElectry/Runtime/Unity/Levels/WorkshopInventory.cs)

### Qué sistema mantiene cada estado

| Estado | Responsable | Implicación |
| --- | --- | --- |
| Cantidad, categoría y acción del objeto | `WorkshopInventory` | Vive en la instancia de `WorkshopTraining` de Level00. Sustituir de escena elimina esa instancia. |
| Objeto en la mano derecha | `WorkshopTraining` y `FirstPersonBody` | El taller mantiene el ID equipado y el cuerpo instancia la representación visual en el punto de agarre. |
| Linterna recogida, linterna en mano y haz | `SurvivalScene` y `SurvivalSession` | Son estados distintos. Comprueba los tres al adaptar **F** o inicializar al jugador en otra escena. |
| Carga y repuestos de batería | `SurvivalSession` | El estuche sincroniza la cantidad de repuestos al abrirse. La capacidad de Bolsillo limita la representación en el estuche, mientras que las recogidas de batería se validan en la sesión de supervivencia. |
| Montaje de baterías | `BatteryInspection` | La bandeja y las ranuras son temporales hasta confirmar. El tutorial exige dos baterías instaladas. |
| Cámara puesta, prenda puesta y módulo instalado | `WorkshopTraining`, `PlayerIndumentaria` y `WorkshopElectricalStation` | Los objetivos consultan el montaje, la revisión de equipo o la instalación real. Seleccionar una ficha por sí solo no completa la práctica. |

La transferencia de campaña conserva el estuche, la indumentaria, los dispositivos y la mano ocupada al cruzar la entrada principal desde Level00. `SurvivalRun` conserva la carga y la reserva F-02 en memoria durante la partida. Tras diagnosticar el fusible abierto y consultar la caja de repuestos de Limpieza en Level01, **J** permite pasar un F-02 del estuche al inventario de reparación. La medición y el montaje siguen el flujo normal de Level01. Las fotos del álbum se leen del registro local. [Sesión de supervivencia](../Assets/EcoElectry/Runtime/Application/Survival/SurvivalSession.cs) · [Ciclo de sesión](../Assets/EcoElectry/Runtime/Unity/Survival/SurvivalRun.cs)

## Añadir una pieza recogible

1. Crea un asset desde **Create > EcoElectry > Equipo del estuche**. Asigna `itemId`, `displayName`, categoría, límite por alojamiento y el prefab visual. Usa un ID distinto para piezas con reglas o efectos diferentes.
2. Añade `WorkshopInventoryPickup` al objeto del nivel. Asigna la definición y la cantidad. Coloca un collider en el objeto o en un hijo que pueda alcanzar el rayo de interacción.
3. Reutiliza el modelo existente como referencia visual. Comprueba el pivote, los materiales y la pose en la mano. La miniatura admite mallas estáticas y el visor puede hornear una malla con esqueleto. El agarre genérico actual copia geometría estática. Para objetos con esqueleto o un contacto específico, comprueba el agarre y adapta la presentación si hace falta.
4. Prueba **E**, la ficha, **Equipar en mano** y **Guardar en estuche**. Con el compartimento lleno, confirma que el objeto no desaparece y que la cantidad permanece igual.
5. Si la pieza tiene un efecto en el juego, enlaza ese efecto en el sistema que lo valida. Para baterías usa `BatteryPickup` y `SurvivalSession`. Para una pieza instalable, verifica el anclaje y aplica el consumo solo al instalar correctamente. La recogida genérica ofrece almacenamiento y representación en mano.

[Definición de pieza](../Assets/EcoElectry/Runtime/Unity/Levels/WorkshopItemDefinition.cs) · [Componente de recogida](../Assets/EcoElectry/Runtime/Unity/Levels/WorkshopInventoryPickup.cs) · [Agarres del jugador](../Assets/EcoElectry/Runtime/Unity/Player/FirstPersonBody.cs)

## Interfaz y visores

- **Estuche.** `WorkshopToolCase` construye el Canvas con `MaintenanceUi`. Mantiene los alojamientos y la ficha lateral sobre un fondo ahumado translúcido. Los alojamientos vacíos quedan delineados y las acciones principales llevan el acento cálido. Reutiliza Alegreya para los títulos y texto de lectura para cantidades e instrucciones. Consulta [unity-horror-ui-director](../.agents/skills/unity-horror-ui-director/SKILL.md) al añadir controles o visores.
- **Vista 3D.** `WorkshopCaseModels` copia la geometría y los materiales de las piezas a una escena de render apartada en la capa 30. Cachea miniaturas y redibuja el modelo seleccionado al cambiar la selección o arrastrar. `ItemPreview.shader` ilumina el modelo con su textura y color base independientemente de la luz del nivel. Conserva el aislamiento respecto a la cámara del jugador y libera texturas y materiales al salir.
- **Entrada y foco.** Al abrir el estuche se desbloquea el cursor y se suspende el control del explorador. Se reutiliza el `EventSystem` disponible. Cerrar el estuche antes de abrir el compartimento evita que dos ventanas reclamen la entrada. Prueba cerrar con **I**, **Esc** y el botón, y comprueba que el ratón vuelve a controlar la mirada.
- **Cajas.** `BatteryCase` guarda la apertura, `SupplyCaseGeometry` describe la geometría compartida y `InspectionPreview` da al visor su orientación inicial y restablece la vista. Conserva la relación entre bisagra y cierre al reutilizar estos recursos. En Level00, suministros contiene una batería. Las cajas de fijaciones, conectores, cables y tubos son inspeccionables y aún carecen de piezas recogibles.

[Estuche y render de piezas](../Assets/EcoElectry/Runtime/Unity/Levels/WorkshopToolCase.cs) · [Visor 3D](../Assets/EcoElectry/Runtime/Unity/Survival/InspectionPreview.cs) · [Interfaz del compartimento](../Assets/EcoElectry/Runtime/Unity/Survival/SurvivalScene.CompartmentHud.cs)
