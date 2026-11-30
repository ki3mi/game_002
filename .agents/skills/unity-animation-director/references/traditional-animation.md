# Animación tradicional

- Valida escala, tipo de rig, Avatar y retargeting con una pose y un clip cortos antes de montar el controlador. Comprueba manos, rotaciones de raíz, costuras del loop y contactos.
- Usa estados y transiciones para cambios discretos, un Blend Tree 1D para una variable continua o 2D para direcciones si sus muestras cubren el espacio. Comprueba prioridades, interrupciones y tiempos de salida.
- Agrupa cuerpo completo, poses parciales y gestos aditivos por canal. Ajusta el peso de capa y Avatar Mask y confirma el efecto desde primera persona y desde fuera.
- Para un controlador que posea el desplazamiento, usa clips in-place. Cuando root motion esté justificado, pasa su delta por la autoridad de movimiento y colisión.
- Usa Animation Events para puntos expresivos como contacto o entrega del objeto. Las interacciones críticas deben seguir teniendo una salida si se interrumpe la animación.
